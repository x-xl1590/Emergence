using System;
using System.IO;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class VisionIntegrationChecks
    {
        private static double _started;
        private static double _stageStarted;
        private static int _stage;
        private static bool _advancedOpening;
        private static bool _sawImpact;
        private static bool _capturedHandoff;
        private static Vector2 _handoffOffset;
        private static string _output;
        private static bool _tilemapMode;

        [MenuItem("Perception/验证墙体轮廓")]
        public static void CheckOutline()
        {
            var wall = new GameObject("轮廓检查临时对象");
            try
            {
                var collider = wall.AddComponent<BoxCollider2D>();
                collider.size = new Vector2(4f, 2f);
                var outline = wall.AddComponent<WallOutline>();
                var points = new Vector3[6];
                int count = outline.WriteContactSpan(new Vector2(0f, -1f), 0.8f, points);
                Check(count == 2 && Mathf.Abs(Vector3.Distance(points[0], points[1]) - 1.6f) < 0.001f, "直边只显示 1.6 单位局部线段");
                count = outline.WriteContactSpan(new Vector2(2f, -1f), 0.8f, points);
                Check(count == 3 && Vector3.Distance(points[1], new Vector3(2f, -1f)) < 0.001f, "拐角必须保留顶点");
                wall.transform.SetPositionAndRotation(new Vector3(3, 7, 0), Quaternion.Euler(0, 0, 35));
                wall.transform.localScale = new Vector3(2, 0.5f, 1);
                count = outline.WriteContactSpan(wall.transform.TransformPoint(new Vector3(0, -1, 0)), 0.8f, points);
                Check(Mathf.Abs(Vector3.Distance(points[0], points[count - 1]) - 1.6f) < 0.001f, "旋转缩放后仍以世界单位计算长度");
            }
            finally { UnityEngine.Object.DestroyImmediate(wall); }
            Debug.Log("墙体轮廓检查通过。");
        }

        // 隔离工程自动验证入口，使用真实 Play Mode 物理；不模拟用户键盘。
        public static void RunBatch()
        {
            Run(false);
        }

        public static void RunTilemapBatch()
        {
            Run(true);
        }

        private static void Run(bool tilemapMode)
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("此入口只供隔离批处理工程使用。");
            _tilemapMode = tilemapMode;
            CheckOutline();
            PlayerFoundationChecks.Run();
            OpeningSequenceChecks.Run();
            if (tilemapMode)
            {
                TilemapRoomBuilder.Build();
                TilemapBoundaryChecks.Run();
            }
            else VisionSceneBuilder.Build();
            _output = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ValidationImages");
            Directory.CreateDirectory(_output);
            _started = EditorApplication.timeSinceStartup;
            _stageStarted = _started;
            _stage = 0;
            _advancedOpening = false;
            _sawImpact = false;
            _capturedHandoff = false;
            // 仅修改隔离工程设置，保持检查回调跨进入播放模式有效。
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 110)
                    throw new InvalidOperationException("整合检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var opening = UnityEngine.Object.FindObjectOfType<OpeningSequenceController>();
                var flow = UnityEngine.Object.FindObjectOfType<LevelFlow>();
                if (opening == null || opening.State == null || flow == null) return;
                if (!_advancedOpening)
                {
                    // 加速纯开场状态，随后让真实 Update/LateUpdate 执行镜头与控制交接。
                    for (int i = 0; i < 5000; i++) opening.State.Step(0.02f, !opening.State.AwaitingRelease);
                    _advancedOpening = true;
                    _stageStarted = EditorApplication.timeSinceStartup;
                }
                if (flow.CurrentPhase == LevelFlow.Phase.ContactPause) _sawImpact = true;
                var viewCamera = UnityEngine.Object.FindObjectOfType<Camera>();
                var player = UnityEngine.Object.FindObjectOfType<PlayerController>();
                // 接管那一帧的镜头偏移是构图基准：自动接近期间镜头跟随玩家，Playing 时应当回到同一偏移。
                if (!_capturedHandoff && player != null && flow.CurrentPhase != LevelFlow.Phase.Opening)
                {
                    _handoffOffset = (Vector2)viewCamera.transform.position - (Vector2)player.transform.position;
                    _capturedHandoff = true;
                }
                if (flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var senses = player.GetComponent<SenseController>();
                var body = player.GetComponent<Rigidbody2D>();
                var group = UnityEngine.Object.FindObjectOfType<WorldVisualGroup>();
                if (_stage == 0)
                {
                    Check(_sawImpact, "必须真实碰到墙并短暂停留，不能由超时接管");
                    Vector2 followOffset = (Vector2)viewCamera.transform.position - (Vector2)player.transform.position;
                    Check(Vector2.Distance(followOffset, _handoffOffset) < 0.4f,
                        "Playing 时镜头相对玩家的偏移应与接管瞬间一致，不能把自动接近距离算进跟随偏移：接管 " +
                        _handoffOffset + "，当前 " + followOffset);
                    Check(senses.Enabled == SenseKind.None, "撞墙后仍然无视觉");
                    GameObject wallObject = GameObject.Find(_tilemapMode ? "Walls" : "Arrival Wall");
                    Check(wallObject.GetComponent<Collider2D>().enabled, "隐藏墙体仍保留碰撞");
                    if (_tilemapMode)
                    {
                        var grid = wallObject.GetComponentInParent<Grid>();
                        Check(grid.cellSize.x == 0.5f && grid.cellSize.y == 0.5f, "每格为半单位");
                        Check(wallObject.GetComponent<BoxCollider2D>() == null, "Tilemap 不应混入矩形碰撞箱");
                        Check(wallObject.GetComponent<CompositeCollider2D>().pathCount >= 2, "房间内外边界应保留独立路径");
                        Check(player.transform.localScale == Vector3.one && Mathf.Abs(player.GetComponent<CircleCollider2D>().radius - 0.2f) < 0.001f, "玩家尺寸保持不变");
                    }
                    var gold = wallObject.transform.Find("Contact Gold").GetComponent<LineRenderer>();
                    Check(gold.enabled && gold.positionCount >= 2, "撞墙显示局部金线");
                    Check(Vector3.Distance(gold.GetPosition(0), gold.GetPosition(gold.positionCount - 1)) <= 1.61f, "金线没有显示整面墙");
                    CheckHidden(group, true);
                    Capture("01-contact.png");
                    player.GetComponent<PlayerInputReader>().enabled = false;
                    body.position = UnityEngine.Object.FindObjectOfType<SensePickup>().transform.position;
                    body.velocity = Vector2.zero;
                    _stage = 1;
                    _stageStarted = EditorApplication.timeSinceStartup;
                }
                else if (_stage == 1 && senses.IsEnabled(SenseKind.Vision))
                {
                    Check(senses.IsUnlocked(SenseKind.Vision), "拾取自动解锁并开启视觉");
                    CheckHidden(group, false);
                    Capture("02-vision-on.png");
                    senses.TrySetEnabled(SenseKind.Vision, false);
                    CheckHidden(group, true);
                    body.position += Vector2.down;
                    _stage = 2;
                    _stageStarted = EditorApplication.timeSinceStartup;
                }
                else if (_stage == 1 && EditorApplication.timeSinceStartup - _stageStarted > 5)
                {
                    throw new InvalidOperationException("拾取触发器没有自动开启视觉。");
                }
                else if (_stage == 2 && EditorApplication.timeSinceStartup - _stageStarted > 1.4)
                {
                    foreach (WallContactPresenter wall in UnityEngine.Object.FindObjectsOfType<WallContactPresenter>())
                        Check(!wall.transform.Find("Contact Gold").GetComponent<LineRenderer>().enabled, "离开后金线应消失");
                    Capture("03-vision-off.png");
                    Debug.Log("VISION_INTEGRATION_PASS：开场接管、真实碰撞、局部轮廓、拾取开视觉、关闭世界渲染、轮廓消退均通过。");
                    EditorApplication.update -= Tick;
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static void CheckHidden(WorldVisualGroup group, bool hidden)
        {
            var data = new SerializedObject(group).FindProperty("_renderers");
            for (int i = 0; i < data.arraySize; i++)
                Check(((Renderer)data.GetArrayElementAtIndex(i).objectReferenceValue).forceRenderingOff == hidden, "普通世界渲染状态一致");
        }

        private static void Capture(string name)
        {
            var camera = UnityEngine.Object.FindObjectOfType<Camera>();
            var target = new RenderTexture(1280, 720, 24);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            float previousAspect = camera.aspect;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.aspect = 1280f / 720f;
                // 离屏截图改变宽高比后，同步背景覆盖范围再渲染。
                var openingVisual = UnityEngine.Object.FindObjectOfType<OpeningSuspendedDiamond>();
                if (openingVisual != null)
                {
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    float elapsed = (float)typeof(OpeningSuspendedDiamond).GetField("_elapsed", flags).GetValue(openingVisual);
                    typeof(OpeningSuspendedDiamond).GetMethod("RenderFrame", flags).Invoke(openingVisual, new object[] { elapsed, 1f });
                }
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(_output, name), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                RenderTexture.active = previousActive;
                UnityEngine.Object.DestroyImmediate(image);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("视觉整合检查失败：" + message);
        }
    }
}
