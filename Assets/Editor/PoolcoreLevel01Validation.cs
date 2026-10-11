using System;
using System.IO;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>仅用于编辑器搭建后的真实 Play Mode 验证和预览，不加入运行时组件。</summary>
    [InitializeOnLoad]
    public static class PoolcoreLevel01Validation
    {
        private const string ScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string ArtPath = "World/Room Grid/Poolcore Level 01";
        private const string WallsPath = "World/Room Grid/Walls";
        private const string Prefix = "Perception.PoolcoreLevel01Validation.";
        private static string OutputDirectory => PoolcoreLevel01Builder.OutputDirectory;

        [Serializable]
        private sealed class SavedState
        {
            public Vector3 PlayerPosition;
            public Quaternion PlayerRotation;
            public Vector3 PlayerScale;
            public Vector3 CameraPosition;
            public Quaternion CameraRotation;
            public float CameraSize;
            public int InitialUnlocked;
            public int InitialEnabled;
            public bool SkipOpening;
        }

        static PoolcoreLevel01Validation()
        {
            // SessionState 会跨 Play Mode 的域重载保留，避免修改项目的 Enter Play Mode 设置。
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        public static void RunBatch()
        {
            try
            {
                if (!Application.isBatchMode)
                    throw new InvalidOperationException("RunBatch 仅用于独立 batch 编辑器；交互预览请用 OpenEditorPreview。");
                PoolcoreLevel01Builder.Build();
                Directory.CreateDirectory(OutputDirectory);
                SessionState.SetString(Prefix + "Saved", JsonUtility.ToJson(ReadSavedState()));
                SessionState.SetString(Prefix + "Error", string.Empty);
                SessionState.SetInt(Prefix + "Stage", 0);
                SessionState.SetFloat(Prefix + "Started", (float)EditorApplication.timeSinceStartup);
                SessionState.SetFloat(Prefix + "StageStarted", (float)EditorApplication.timeSinceStartup);
                SessionState.SetBool(Prefix + "Pending", true);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        [MenuItem("Perception/池核第一关/查看下层迷宫")]
        public static void OpenEditorPreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出 Play Mode，再打开关卡编辑预览。");
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                if (activeScene.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            var artRoot = GameObject.Find(ArtPath);
            if (artRoot == null) throw new InvalidOperationException("主场景尚未找到池核美术层：" + ArtPath);
            Selection.activeGameObject = artRoot;
            var view = SceneView.lastActiveSceneView;
            if (view == null) view = EditorWindow.GetWindow<SceneView>();
            view.in2DMode = true;
            view.orthographic = true;
            view.drawGizmos = false;
            view.LookAtDirect(new Vector3(-1.3f, -6.4f, 0f), Quaternion.identity, 8f);
            view.Focus();
            SceneView.RepaintAll();
            Debug.Log("第一关池核美术已在 Scene 视图打开，可继续编辑；正式出生、感官与开场设置保持原值。");
        }

        [MenuItem("Perception/池核第一关/查看上层池厅")]
        public static void FocusUpper()
        {
            OpenEditorPreview();
            SceneView.lastActiveSceneView.LookAtDirect(new Vector3(3f, 13.3f, 0f), Quaternion.identity, 7f);
        }

        [MenuItem("Perception/池核第一关/查看全关布局")]
        public static void FocusWhole()
        {
            OpenEditorPreview();
            SceneView.lastActiveSceneView.LookAtDirect(new Vector3(0f, -0.5f, 0f), Quaternion.identity, 24f);
        }

        [MenuItem("Perception/池核第一关/试玩第一关（临时跳开场）")]
        public static void StartInteractivePreview()
        {
            OpenEditorPreview();
            SessionState.SetBool(Prefix + "InteractivePending", true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                SessionState.SetBool(Prefix + "InteractivePending", false);
            if (!SessionState.GetBool(Prefix + "Pending", false)) return;
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(Prefix + "Stage", 0) == 4)
                FinishAfterPlay();
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(Prefix + "Pending", false)) return;
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (string.IsNullOrEmpty(SessionState.GetString(Prefix + "Error", string.Empty)))
                SessionState.SetString(Prefix + "Error", message + "\n" + stackTrace);
        }

        private static void Tick()
        {
            if (SessionState.GetBool(Prefix + "InteractivePending", false))
            {
                try
                {
                    if (!EditorApplication.isPlaying) return;
                    var previewFlow = Object.FindObjectOfType<LevelFlow>(true);
                    if (previewFlow == null) throw new InvalidOperationException("找不到第一关流程。");
                    var previewData = new SerializedObject(previewFlow);
                    previewData.FindProperty("_skipOpening").boolValue = true;
                    previewData.ApplyModifiedPropertiesWithoutUndo();
                    if (previewFlow.CurrentPhase != LevelFlow.Phase.Playing) return;
                    var previewPlayer = RequirePlayer();
                    var previewSenses = previewPlayer.GetComponent<SenseController>();
                    previewSenses.Unlock(SenseKind.Vision);
                    previewSenses.TrySetEnabled(SenseKind.Vision, true);
                    SetFrame(previewPlayer, new Vector3(-1.3f, -6.4f, 0f), 6.5f, false);
                    Time.timeScale = 1f;
                    SessionState.SetBool(Prefix + "InteractivePending", false);
                    var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                    if (gameViewType != null) EditorWindow.GetWindow(gameViewType).Focus();
                    Debug.Log("池核第一关试玩已就绪：移动与感官沿用原操作；退出 Play 自动恢复正式开场配置。");
                }
                catch (Exception exception)
                {
                    SessionState.SetBool(Prefix + "InteractivePending", false);
                    Debug.LogException(exception);
                }
                return;
            }
            if (!SessionState.GetBool(Prefix + "Pending", false)) return;
            try
            {
                string runtimeError = SessionState.GetString(Prefix + "Error", string.Empty);
                if (!string.IsNullOrEmpty(runtimeError)) throw new InvalidOperationException("Play Mode Console 出错：\n" + runtimeError);
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefix + "Started", 0f) > 120d)
                    throw new TimeoutException("池核 Play Mode 验证超时，阶段 " + SessionState.GetInt(Prefix + "Stage", 0));
                int stage = SessionState.GetInt(Prefix + "Stage", 0);
                if (!EditorApplication.isPlaying)
                {
                    if (stage == 4 && !EditorApplication.isPlayingOrWillChangePlaymode) FinishAfterPlay();
                    return;
                }

                var flow = Object.FindObjectOfType<LevelFlow>(true);
                if (flow == null) throw new InvalidOperationException("找不到 LevelFlow。");
                if (stage == 0)
                {
                    var flowData = new SerializedObject(flow);
                    flowData.FindProperty("_skipOpening").boolValue = true;
                    flowData.ApplyModifiedPropertiesWithoutUndo();
                    if (flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                    var player = RequirePlayer();
                    var senses = player.GetComponent<SenseController>();
                    senses.Unlock(SenseKind.Vision);
                    Check(senses.TrySetEnabled(SenseKind.Vision, true), "演示中能开启已获得视觉");
                    // 暂停世界时间仅为稳定截图，编辑器 update 继续推进验证。
                    Time.timeScale = 0f;
                    SetFrame(player, new Vector3(-1.3f, -6.4f, 0f), 6.5f, false);
                    SetStage(1);
                }
                else if (stage == 1 && StageElapsed > 0.5d)
                {
                    CheckArtVisibility(false);
                    Capture("01_Play_下庭.png");
                    SetFrame(RequirePlayer(), new Vector3(3f, 13.3f, 0f), 7f, true);
                    SetStage(2);
                }
                else if (stage == 2 && StageElapsed > 0.4d)
                {
                    CheckArtVisibility(false);
                    Capture("02_Play_上庭.png");
                    var senses = RequirePlayer().GetComponent<SenseController>();
                    Check(senses.TrySetEnabled(SenseKind.Vision, false), "演示中能关闭视觉");
                    CheckArtVisibility(true);
                    CheckOriginalColliders();
                    SetStage(3);
                }
                else if (stage == 3 && StageElapsed > 0.3d)
                {
                    CheckArtVisibility(true);
                    Capture("03_Play_闭眼.png");
                    SetStage(4);
                    Time.timeScale = 1f;
                    EditorApplication.ExitPlaymode();
                }
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static double StageElapsed => EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefix + "StageStarted", 0f);

        private static void SetStage(int stage)
        {
            SessionState.SetInt(Prefix + "Stage", stage);
            SessionState.SetFloat(Prefix + "StageStarted", (float)EditorApplication.timeSinceStartup);
        }

        private static PlayerController RequirePlayer()
        {
            var player = Object.FindObjectOfType<PlayerController>(true);
            if (player == null) throw new InvalidOperationException("找不到 PlayerController。");
            return player;
        }

        private static Camera RequireCamera()
        {
            var camera = Camera.main;
            if (camera == null) camera = Object.FindObjectOfType<Camera>(true);
            if (camera == null) throw new InvalidOperationException("找不到主摄像机。");
            return camera;
        }

        private static void SetFrame(PlayerController player, Vector3 center, float size, bool movePlayer)
        {
            var camera = RequireCamera();
            if (movePlayer)
            {
                var walls = GameObject.Find(WallsPath).GetComponent<Tilemap>();
                var cell = walls.WorldToCell(center);
                bool found = false;
                Vector3 destination = center;
                for (int radius = 0; radius <= 20 && !found; radius++)
                    for (int y = -radius; y <= radius && !found; y++)
                        for (int x = -radius; x <= radius && !found; x++)
                        {
                            var candidate = cell + new Vector3Int(x, y, 0);
                            bool clear = true;
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                    clear &= !walls.HasTile(candidate + new Vector3Int(dx, dy, 0));
                            if (!clear) continue;
                            destination = walls.GetCellCenterWorld(candidate);
                            found = true;
                        }
                Check(found, "上庭截图找到足够主角站立的空格");
                var respawn = Object.FindObjectOfType<PlayerRespawn>(true);
                Check(respawn != null && respawn.TryRelocate(player, destination), "临时上庭位移使用现有 PlayerRespawn API");
            }
            camera.transform.position = new Vector3(center.x, center.y, -10f);
            camera.transform.rotation = Quaternion.identity;
            camera.orthographic = true;
            camera.orthographicSize = size;
            var follow = camera.GetComponent<PlayerCameraFollow>();
            Check(follow != null, "摄像机保留 PlayerCameraFollow");
            follow.BeginFollowing(player.transform);
            Physics2D.SyncTransforms();
        }

        private static void CheckArtVisibility(bool hidden)
        {
            var root = GameObject.Find(ArtPath);
            Check(root != null, "池核美术根对象保留");
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Check(renderers.Length > 0, "池核美术包含渲染器");
            foreach (var renderer in renderers)
                Check(renderer.forceRenderingOff == hidden, "池核渲染随视觉状态切换：" + renderer.name);
        }

        private static void CheckOriginalColliders()
        {
            var walls = GameObject.Find(WallsPath);
            Check(walls != null, "原 Walls 对象保留");
            var composite = walls.GetComponent<CompositeCollider2D>();
            var tileCollider = walls.GetComponent<TilemapCollider2D>();
            Check(composite != null && composite.enabled && composite.gameObject.activeInHierarchy,
                "关闭视觉仍保留原 CompositeCollider2D");
            Check(tileCollider != null && tileCollider.enabled, "关闭视觉仍保留原 TilemapCollider2D");
        }

        private static SavedState ReadSavedState()
        {
            var player = RequirePlayer();
            var camera = RequireCamera();
            var senses = new SerializedObject(player.GetComponent<SenseController>());
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>(true));
            return new SavedState
            {
                PlayerPosition = player.transform.position,
                PlayerRotation = player.transform.rotation,
                PlayerScale = player.transform.localScale,
                CameraPosition = camera.transform.position,
                CameraRotation = camera.transform.rotation,
                CameraSize = camera.orthographicSize,
                InitialUnlocked = senses.FindProperty("_initialUnlocked").intValue,
                InitialEnabled = senses.FindProperty("_initialEnabled").intValue,
                SkipOpening = flow.FindProperty("_skipOpening").boolValue
            };
        }

        private static void FinishAfterPlay()
        {
            try
            {
                var expected = JsonUtility.FromJson<SavedState>(SessionState.GetString(Prefix + "Saved", string.Empty));
                Check(expected != null, "保留编辑期状态基线");
                var actual = ReadSavedState();
                Check(actual.PlayerPosition == expected.PlayerPosition && actual.PlayerRotation == expected.PlayerRotation &&
                    actual.PlayerScale == expected.PlayerScale, "Play 后原玩家出生和尺度恢复");
                Check(actual.CameraPosition == expected.CameraPosition && actual.CameraRotation == expected.CameraRotation &&
                    Mathf.Approximately(actual.CameraSize, expected.CameraSize), "Play 后原镜头构图恢复");
                Check(actual.InitialUnlocked == expected.InitialUnlocked && actual.InitialEnabled == expected.InitialEnabled,
                    "Play 后原初始感官配置恢复");
                Check(actual.SkipOpening == expected.SkipOpening, "Play 后原开场设置恢复");
                File.WriteAllText(Path.Combine(OutputDirectory, "Validation_PASS.txt"),
                    "POOLCORE_PLAYMODE_PASS\n真实 Play Mode 已完成下庭、上庭和闭眼截图。\n" +
                    "新增美术全部随视觉开关隐藏；原墙体碰撞保持启用。\n" +
                    "退出 Play Mode 后核对原玩家出生、玩家尺度、主镜头、初始感官与开场设置均已恢复。\n");
                SessionState.SetBool(Prefix + "Pending", false);
                Debug.Log("POOLCORE_PLAYMODE_PASS：真实游戏截图、闭眼隐藏、墙体碰撞与编辑期状态恢复通过。");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static void Capture(string name)
        {
            var camera = RequireCamera();
            const int width = 1600;
            const int height = 900;
            var target = new RenderTexture(width, height, 24);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            float previousAspect = camera.aspect;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(OutputDirectory, name), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(image);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("池核验证失败：" + message);
        }

        private static void Fail(Exception exception)
        {
            SessionState.SetBool(Prefix + "Pending", false);
            try
            {
                Directory.CreateDirectory(OutputDirectory);
                File.WriteAllText(Path.Combine(OutputDirectory, "Validation_ERROR.txt"), exception.ToString());
            }
            catch (Exception writeException)
            {
                Debug.LogError("无法写入池核验证错误报告：" + writeException.Message);
            }
            Debug.LogException(exception);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
