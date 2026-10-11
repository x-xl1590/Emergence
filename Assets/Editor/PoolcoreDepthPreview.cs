using System;
using System.IO;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>当前编辑器内重拼第一关伪立体美术、临时 Play 验收并返回 Scene 视图。</summary>
    [InitializeOnLoad]
    public static class PoolcoreDepthPreview
    {
        private const string ScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string ArtPath = "World/Room Grid/Poolcore Level 01";
        private const string WaterPath = ArtPath + "/02 Shallow Water - Visual Only";
        private const string Prefix = "Perception.PoolcoreDepthPreview.";
        private static double _nextPoll;
        private static string RequestPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../.PoolcoreDepthRequest.json"));
        private static string OutputPath => SessionState.GetString(Prefix + "OutputPath",
            Path.GetFullPath(Path.Combine(Application.dataPath, "../PoolcorePreviewEvidence/Depth")));
        private static int Stage => SessionState.GetInt(Prefix + "Stage", 0);
        private static bool Pending => SessionState.GetBool(Prefix + "Pending", false);
        private static double StageElapsed => EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefix + "StageStarted", 0f);

        [Serializable]
        private sealed class Job
        {
            public string action;
            public string outputPath;
        }

        [Serializable]
        private sealed class SavedState
        {
            public Vector3 PlayerPosition;
            public Quaternion PlayerRotation;
            public Vector3 PlayerScale;
            public Vector3 CameraPosition;
            public Quaternion CameraRotation;
            public float CameraSize;
            public Rect CameraRect;
            public bool CameraOrthographic;
            public bool FollowEnabled;
            public int InitialUnlocked;
            public int InitialEnabled;
            public bool SkipOpening;
            public bool RunInBackground;
        }

        static PoolcoreDepthPreview()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        private static void Tick()
        {
            try
            {
                if (!Pending)
                {
                    PollRequest();
                    return;
                }
                EditorApplication.QueuePlayerLoopUpdate();
                string consoleError = SessionState.GetString(Prefix + "Error", string.Empty);
                if (!string.IsNullOrEmpty(consoleError)) throw new InvalidOperationException("Unity Console 错误：\n" + consoleError);
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefix + "Started", 0f) > 150d)
                    throw new TimeoutException("第一关伪立体预览超过 150 秒，阶段 " + Stage);

                if (Stage == 0)
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    RebuildScene();
                    SetStage(1);
                    EditorApplication.isPaused = false;
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Stage == 6)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode) CompleteAfterPlay();
                    return;
                }
                if (!EditorApplication.isPlaying) return;

                Application.runInBackground = true;
                if (Stage == 1)
                {
                    EditorApplication.isPaused = false;
                    var flow = Require<LevelFlow>();
                    var data = new SerializedObject(flow);
                    data.FindProperty("_skipOpening").boolValue = true;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    if (flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                    var player = Require<PlayerController>();
                    player.GetComponent<ActorMotor2D>().Stop();
                    var senses = player.GetComponent<SenseController>();
                    senses.Unlock(SenseKind.Vision);
                    Check(senses.TrySetEnabled(SenseKind.Vision, true), "临时试玩解锁并开启视觉");
                    CheckWiringAndArt();
                    CheckArtVisible(true);
                    // 仅本次 Play 固定世界时间取景，不驱动水花或其它物理验收。
                    Time.timeScale = 0f;
                    SetCamera(new Vector3(-1.3f, -6.4f, 0f), 8.5f);
                    SetStage(2);
                }
                else if (Stage == 2 && StageElapsed > 0.35d)
                {
                    Capture("01_Play_下庭_伪立体.png", 2000, 1600);
                    SetCamera(new Vector3(0f, -0.5f, 0f), 23f);
                    SetStage(3);
                }
                else if (Stage == 3 && StageElapsed > 0.25d)
                {
                    Capture("02_Play_全关_伪立体.png", 1200, 1800);
                    SetCamera(new Vector3(3f, 13.3f, 0f), 7f);
                    SetStage(4);
                }
                else if (Stage == 4 && StageElapsed > 0.25d)
                {
                    Capture("03_Play_上厅_伪立体.png", 1600, 1000);
                    var senses = Require<PlayerController>().GetComponent<SenseController>();
                    Check(senses.TrySetEnabled(SenseKind.Vision, false), "临时关闭视觉");
                    CheckArtVisible(false);
                    Check(senses.TrySetEnabled(SenseKind.Vision, true), "临时重新开启视觉");
                    CheckArtVisible(true);
                    SetStage(5);
                }
                else if (Stage == 5 && StageElapsed > 0.15d)
                {
                    CheckWiringAndArt();
                    Time.timeScale = 1f;
                    SetStage(6);
                    EditorApplication.ExitPlaymode();
                }
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static void PollRequest()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            if (!File.Exists(RequestPath)) return;
            Job job = JsonUtility.FromJson<Job>(File.ReadAllText(RequestPath));
            File.Delete(RequestPath);
            if (job == null || job.action != "build-preview")
                throw new InvalidOperationException("伪立体预览只接受 action=build-preview。");
            if (string.IsNullOrWhiteSpace(job.outputPath) || !Path.IsPathRooted(job.outputPath))
                throw new InvalidOperationException("伪立体预览 outputPath 必须为绝对路径。");
            SessionState.SetString(Prefix + "OutputPath", Path.GetFullPath(job.outputPath));
            Directory.CreateDirectory(OutputPath);
            SessionState.SetString(Prefix + "Error", string.Empty);
            SessionState.SetString(Prefix + "Saved", string.Empty);
            SessionState.SetFloat(Prefix + "Started", (float)EditorApplication.timeSinceStartup);
            SessionState.SetBool(Prefix + "Pending", true);
            File.WriteAllText(Path.Combine(OutputPath, "progress.txt"), "收到第一关伪立体重拼请求。\n");
            File.WriteAllText(Path.Combine(OutputPath, "checks.txt"), string.Empty);
            SetStage(0);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Time.timeScale = 1f;
                EditorApplication.ExitPlaymode();
            }
        }

        private static void RebuildScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("为保留用户工作，此工具要求已打开主场景 " + ScenePath);
            string sceneAbsolute = Path.GetFullPath(Path.Combine(Application.dataPath, "../", ScenePath));
            string backupDirectory = Path.Combine(OutputPath, "重拼前备份");
            Directory.CreateDirectory(backupDirectory);
            string name = "PerceptionWatcher_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            File.Copy(sceneAbsolute, Path.Combine(backupDirectory, name), false);
            if (File.Exists(sceneAbsolute + ".meta")) File.Copy(sceneAbsolute + ".meta", Path.Combine(backupDirectory, name + ".meta"), false);
            if (scene.isDirty)
            {
                Check(EditorSceneManager.SaveScene(scene), "保存用户当前未保存的主场景修改");
                File.Copy(sceneAbsolute, Path.Combine(backupDirectory, "Unsaved_" + name), false);
            }
            var state = ReadEditorState();
            SessionState.SetString(Prefix + "Saved", JsonUtility.ToJson(state));
            Application.runInBackground = true;
            PoolcoreLevel01Builder.OutputDirectoryOverride = OutputPath;
            PoolcoreLevel01Builder.Build();
            Check(EditorApplication.ExecuteMenuItem("Perception/池核第一关/添加参考池沿栏杆"), "执行参考池沿栏杆拼装菜单");
            scene = SceneManager.GetActiveScene();
            Check(EditorSceneManager.SaveScene(scene), "伪立体美术和参考池沿栏杆保存到主场景");
            AssetDatabase.SaveAssets();
            CheckSavedState(false);
            CheckWiringAndArt();
        }

        private static T Require<T>() where T : Object
        {
            var result = Object.FindObjectOfType<T>(true);
            if (result == null) throw new InvalidOperationException("找不到组件 " + typeof(T).Name);
            return result;
        }

        private static GameObject FindSceneObject(string path)
        {
            string[] parts = path.Split('/');
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name != parts[0]) continue;
                Transform cursor = root.transform;
                for (int i = 1; i < parts.Length && cursor != null; i++) cursor = cursor.Find(parts[i]);
                if (cursor != null) return cursor.gameObject;
            }
            throw new InvalidOperationException("主场景中找不到对象 " + path);
        }

        private static Camera RequireCamera()
        {
            var camera = Camera.main;
            return camera != null ? camera : Require<Camera>();
        }

        private static void CheckWiringAndArt()
        {
            var art = FindSceneObject(ArtPath);
            Check(art.GetComponentsInChildren<Collider2D>(true).Length == 0, "新艺术层没有 2D 碰撞");
            Check(art.GetComponentsInChildren<Collider>(true).Length == 0, "新艺术层没有 3D 碰撞");
            var water = FindSceneObject(WaterPath).GetComponent<Tilemap>();
            var player = Require<PlayerController>();
            var splash = player.GetComponent<PlayerWaterSplash>();
            Check(splash != null, "保留 PlayerWaterSplash");
            var data = new SerializedObject(splash);
            var waterField = data.FindProperty("_waterTiles");
            Check(water != null && waterField != null && waterField.objectReferenceValue == water,
                "踩水效果仍引用当前第一关水面 Tilemap");
            var originalWalls = FindSceneObject("World/Room Grid/Walls");
            var composite = originalWalls.GetComponent<CompositeCollider2D>();
            var tileCollider = originalWalls.GetComponent<TilemapCollider2D>();
            Check(composite != null && composite.enabled && tileCollider != null && tileCollider.enabled,
                "原墙体碰撞保持启用");
        }

        private static void CheckArtVisible(bool visible)
        {
            var renderers = FindSceneObject(ArtPath).GetComponentsInChildren<Renderer>(true);
            Check(renderers.Length > 0, "艺术层包含渲染器");
            foreach (var renderer in renderers)
                if (renderer.forceRenderingOff == visible)
                    throw new InvalidOperationException("视觉开关没有同步艺术渲染器：" + renderer.name);
            Check(true, visible ? "重新开眼时全部艺术渲染器恢复" : "闭眼时全部艺术渲染器隐藏");
        }

        private static void SetCamera(Vector3 center, float size)
        {
            var camera = RequireCamera();
            var follow = camera.GetComponent<PlayerCameraFollow>();
            if (follow != null) follow.enabled = false;
            camera.transform.position = new Vector3(center.x, center.y, -10f);
            camera.transform.rotation = Quaternion.identity;
            camera.orthographic = true;
            camera.orthographicSize = size;
        }

        private static void Capture(string name, int width, int height)
        {
            var camera = RequireCamera();
            var target = new RenderTexture(width, height, 24);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            float previousAspect = camera.aspect;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                // 与项目旧验收工具一致：离屏宽高比变化后同步仍保留的开场背景。
                var opening = Object.FindObjectOfType<OpeningSuspendedDiamond>(true);
                if (opening != null)
                {
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var elapsed = typeof(OpeningSuspendedDiamond).GetField("_elapsed", flags);
                    var render = typeof(OpeningSuspendedDiamond).GetMethod("RenderFrame", flags);
                    if (elapsed != null && render != null)
                        render.Invoke(opening, new object[] { (float)elapsed.GetValue(opening), 1f });
                }
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(OutputPath, name), image.EncodeToPNG());
                Check(true, "导出真实 Play Mode 取景 " + name);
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

        private static SavedState ReadEditorState()
        {
            var player = Require<PlayerController>();
            var camera = RequireCamera();
            var follow = camera.GetComponent<PlayerCameraFollow>();
            var senses = new SerializedObject(player.GetComponent<SenseController>());
            var flow = new SerializedObject(Require<LevelFlow>());
            return new SavedState
            {
                PlayerPosition = player.transform.position,
                PlayerRotation = player.transform.rotation,
                PlayerScale = player.transform.localScale,
                CameraPosition = camera.transform.position,
                CameraRotation = camera.transform.rotation,
                CameraSize = camera.orthographicSize,
                CameraRect = camera.rect,
                CameraOrthographic = camera.orthographic,
                FollowEnabled = follow != null && follow.enabled,
                InitialUnlocked = senses.FindProperty("_initialUnlocked").intValue,
                InitialEnabled = senses.FindProperty("_initialEnabled").intValue,
                SkipOpening = flow.FindProperty("_skipOpening").boolValue,
                RunInBackground = Application.runInBackground
            };
        }

        private static SavedState ReadSavedState()
        {
            string json = SessionState.GetString(Prefix + "Saved", string.Empty);
            return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<SavedState>(json);
        }

        private static void CheckSavedState(bool checkBackground)
        {
            var expected = ReadSavedState();
            Check(expected != null, "保留正式编辑状态基线");
            var actual = ReadEditorState();
            Check(actual.PlayerPosition == expected.PlayerPosition && actual.PlayerRotation == expected.PlayerRotation &&
                actual.PlayerScale == expected.PlayerScale, "正式玩家出生、朝向和尺度保持原值");
            Check(actual.CameraPosition == expected.CameraPosition && actual.CameraRotation == expected.CameraRotation &&
                Mathf.Approximately(actual.CameraSize, expected.CameraSize) && actual.CameraRect == expected.CameraRect &&
                actual.CameraOrthographic == expected.CameraOrthographic && actual.FollowEnabled == expected.FollowEnabled,
                "正式镜头与跟随组件保持原值");
            Check(actual.InitialUnlocked == expected.InitialUnlocked && actual.InitialEnabled == expected.InitialEnabled,
                "正式初始感官保持原值");
            Check(actual.SkipOpening == expected.SkipOpening, "正式开场设置保持原值");
            if (checkBackground) Check(actual.RunInBackground == expected.RunInBackground, "恢复后台运行设置");
        }

        private static void CompleteAfterPlay()
        {
            var saved = ReadSavedState();
            Check(saved != null, "退出 Play 后保留编辑状态基线");
            Application.runInBackground = saved.RunInBackground;
            CheckSavedState(true);
            CheckWiringAndArt();
            var art = FindSceneObject(ArtPath);
            Selection.activeGameObject = art;
            var view = SceneView.lastActiveSceneView;
            if (view == null) view = EditorWindow.GetWindow<SceneView>();
            view.in2DMode = true;
            view.orthographic = true;
            view.LookAtDirect(new Vector3(-1.3f, -6.4f, 0f), Quaternion.identity, 8f);
            view.Focus();
            SceneView.RepaintAll();
            SessionState.SetBool(Prefix + "Pending", false);
            File.WriteAllText(Path.Combine(OutputPath, "Validation_PASS.txt"),
                "POOLCORE_DEPTH_PREVIEW_PASS\n第一关伪立体美术与参考池沿栏杆已保存。\n" +
                "真实 Play Mode 已导出下庭、全关、上厅取景；视觉关开隐藏、踩水水面引用、艺术无碰撞检查通过。\n" +
                "退出 Play 后原玩家、镜头、初始感官、开场及后台运行设置均已恢复，Scene 视图已聚焦下庭。\n" +
                "本轮未执行水花物理测试。\n");
            File.AppendAllText(Path.Combine(OutputPath, "progress.txt"), "PASS，已返回编辑状态并聚焦下庭。\n");
            Debug.Log("POOLCORE_DEPTH_PREVIEW_PASS：伪立体重拼、取景和引用恢复检查通过。");
        }

        private static void SetStage(int stage)
        {
            SessionState.SetInt(Prefix + "Stage", stage);
            SessionState.SetFloat(Prefix + "StageStarted", (float)EditorApplication.timeSinceStartup);
            File.AppendAllText(Path.Combine(OutputPath, "progress.txt"), "阶段 " + stage + "\n");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("伪立体预览验证失败：" + message);
            File.AppendAllText(Path.Combine(OutputPath, "checks.txt"), "PASS " + message + "\n");
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (!Pending || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
            if (string.IsNullOrEmpty(SessionState.GetString(Prefix + "Error", string.Empty)))
                SessionState.SetString(Prefix + "Error", message + "\n" + stackTrace);
        }

        private static void Fail(Exception exception)
        {
            SessionState.SetBool(Prefix + "Pending", false);
            try
            {
                Directory.CreateDirectory(OutputPath);
                File.WriteAllText(Path.Combine(OutputPath, "Validation_ERROR.txt"), exception.ToString());
                File.AppendAllText(Path.Combine(OutputPath, "progress.txt"), "ERROR：" + exception.Message + "\n");
            }
            catch (Exception reportException)
            {
                Debug.LogError("无法写入伪立体预览错误报告：" + reportException.Message);
            }
            Time.timeScale = 1f;
            var saved = ReadSavedState();
            if (saved != null) Application.runInBackground = saved.RunInBackground;
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
            Debug.LogException(exception);
        }
    }
}
