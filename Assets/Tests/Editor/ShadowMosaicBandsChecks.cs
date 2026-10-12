using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.EditorTools;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在临时场景运行身体 Animator 与条带，不启动关卡、开场或死亡流程。</summary>
    public static class ShadowMosaicBandsChecks
    {
        private const float BodyScale = 0.36363637f;
        private static readonly string[] Directions = { "down", "up", "left", "right" };
        private static readonly Vector2[] MoveDirections = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
        private static readonly Actor[] Actors = new Actor[4];
        private static int _stage, _lastFrame, _captureIndex;
        private static double _started, _realUntil;
        private static float _until, _cycleStart, _savedCaptureDeltaTime;
        private static bool _savedPlayOptionsEnabled;
        private static EnterPlayModeOptions _savedPlayOptions;
        private static string _output;
        private static Camera _camera;
        private static Material _material;
        private static Sprite[] _effectSprites, _shadowSprites;
        private static readonly List<FrameRecord> Captures = new List<FrameRecord>();

        private sealed class Actor
        {
            public GameObject Root;
            public Rigidbody2D Body;
            public CircleCollider2D Collider;
            public ActorMotor2D Motor;
            public EnemyBrain Brain;
            public FourDirectionAnimator Driver;
            public SpriteRenderer Image;
            public Animator Animator;
            public ShadowMosaicBands Bands;
            public Vector2[] UpperAnchors, LowerAnchors;
            public Vector2 UpperSize, LowerSize;
            public readonly HashSet<int> SeenPoses = new HashSet<int>();
            public readonly HashSet<int> SeenUpperFrames = new HashSet<int>();
            public Vector3 PausedRootPosition, PausedUpperPosition, PausedLowerPosition;
            public Sprite PausedUpperSprite, PausedLowerSprite;
            public float PausedTime;
        }

        [Serializable] private sealed class FrameRecord
        {
            public string file;
            public float elapsed;
            public string[] bodySprites;
            public string[] upperSprites;
            public string[] lowerSprites;
        }

        [Serializable] private sealed class Result
        {
            public bool success;
            public string error;
            public string output;
            public string[] directions;
            public float bodyWorldHeight;
            public int loopPngCount;
            public string preview;
            public FrameRecord[] frames;
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode || Application.isPlaying)
                throw new InvalidOperationException("仅在带图形的隔离 Unity batch 工程运行此检查。");
            _output = ReadOutputDirectory();
            Directory.CreateDirectory(_output);
            try
            {
                _effectSprites = ShadowMosaicBandsSetup.ImportSprites();
                Check(_effectSprites.Length == 8 && _effectSprites.Distinct().Count() == 8,
                    "马赛克应有八个独立效果帧");
                for (int i = 0; i < 8; i++)
                    Check(_effectSprites[i].rect == new Rect(i % 4 * 384, (1 - i / 4) * 256, 384, 256) &&
                        Mathf.Approximately(_effectSprites[i].pixelsPerUnit, 1024f), "马赛克切片尺寸、顺序或 PPU 错误");
                var all = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimationSetup.ShadowTexturePath).OfType<Sprite>().ToArray();
                _shadowSprites = Directions.SelectMany(direction => Enumerable.Range(0, 4)
                    .Select(pose => all.Single(sprite => sprite.name == "Shadow_" + direction + "_" + pose))).ToArray();
                Check(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterAnimationSetup.ShadowControllerPath) != null,
                    "缺少已经接入的黑影状态机");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                _savedPlayOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
                _savedPlayOptions = EditorSettings.enterPlayModeOptions;
                _savedCaptureDeltaTime = Time.captureDeltaTime;
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                _stage = 0;
                _lastFrame = -1;
                _started = EditorApplication.timeSinceStartup;
                Captures.Clear();
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                WriteResult(false, error.ToString());
                EditorApplication.Exit(1);
            }
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 80)
                    throw new InvalidOperationException("条带检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying || Time.frameCount == _lastFrame) return;
                _lastFrame = Time.frameCount;
                switch (_stage)
                {
                    case 0:
                        Time.timeScale = 1f;
                        Time.captureDeltaTime = 0.02f;
                        BuildActors();
                        foreach (Actor actor in Actors) CheckConfigureIdempotence(actor);
                        for (int i = 0; i < Actors.Length; i++) Actors[i].Motor.BeginMoving(MoveDirections[i]);
                        Wait(0.16f);
                        break;
                    case 1:
                        if (!Ready()) return;
                        for (int i = 0; i < Actors.Length; i++)
                        {
                            Check(Actors[i].Driver.IsMoving && Actors[i].Driver.FacingDirection == MoveDirections[i],
                                Directions[i] + " 应由真实物理位移驱动行走朝向");
                            Actors[i].Animator.Play("Walk", 0, 0f);
                            Actors[i].Animator.Update(0f);
                            Actors[i].Bands.Refresh();
                        }
                        _cycleStart = Time.time;
                        _captureIndex = 0;
                        CaptureFrame();
                        _stage = 2;
                        break;
                    case 2:
                        foreach (Actor actor in Actors) Probe(actor, true);
                        if (_captureIndex < 8 && Time.time - _cycleStart >= _captureIndex * 0.1f - 0.0001f)
                            CaptureFrame();
                        if (Time.time - _cycleStart < 0.92f) return;
                        Check(_captureIndex == 8 && Captures.Count == 8, "应保存完整的一轮八帧 PNG 预览序列");
                        foreach (Actor actor in Actors)
                        {
                            Check(actor.SeenPoses.Count == 4, "每个朝向必须实际播放四个身体姿势");
                            Check(actor.SeenUpperFrames.Count == 8, "每个朝向的行走条带必须实际播放八帧");
                            actor.Motor.Stop();
                            actor.SeenUpperFrames.Clear();
                        }
                        Wait(0.12f);
                        break;
                    case 3:
                        if (!Ready()) return;
                        foreach (Actor actor in Actors) Check(!actor.Driver.IsMoving, "停步后身体应进入原待机状态");
                        _until = Time.time + 0.92f;
                        _stage = 4;
                        break;
                    case 4:
                        foreach (Actor actor in Actors) Probe(actor, false);
                        if (!Ready()) return;
                        foreach (Actor actor in Actors)
                            Check(actor.SeenUpperFrames.Count == 8, "身体待机时两道条带也应持续完整八帧变化");
                        Time.timeScale = 0f;
                        _realUntil = EditorApplication.timeSinceStartup + 0.08d;
                        _stage = 5;
                        break;
                    case 5:
                        if (EditorApplication.timeSinceStartup < _realUntil) return;
                        foreach (Actor actor in Actors)
                        {
                            actor.Bands.Refresh();
                            actor.PausedRootPosition = actor.Root.transform.position;
                            actor.PausedUpperPosition = actor.Bands.UpperRenderer.transform.position;
                            actor.PausedLowerPosition = actor.Bands.LowerRenderer.transform.position;
                            actor.PausedUpperSprite = actor.Bands.UpperRenderer.sprite;
                            actor.PausedLowerSprite = actor.Bands.LowerRenderer.sprite;
                            actor.PausedTime = actor.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        }
                        _realUntil = EditorApplication.timeSinceStartup + 0.25d;
                        _stage = 6;
                        break;
                    case 6:
                        if (EditorApplication.timeSinceStartup < _realUntil) return;
                        foreach (Actor actor in Actors)
                        {
                            actor.Bands.Refresh();
                            Check(actor.Root.transform.position == actor.PausedRootPosition &&
                                actor.Bands.UpperRenderer.transform.position == actor.PausedUpperPosition &&
                                actor.Bands.LowerRenderer.transform.position == actor.PausedLowerPosition &&
                                actor.Bands.UpperRenderer.sprite == actor.PausedUpperSprite &&
                                actor.Bands.LowerRenderer.sprite == actor.PausedLowerSprite &&
                                Mathf.Abs(actor.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime - actor.PausedTime) < 0.0001f,
                                "普通时间暂停必须冻结 Animator、条带帧和锚点位置");
                            CheckVisibilityAndLifecycle(actor);
                        }
                        Time.timeScale = 1f;
                        Debug.Log("SHADOW_MOSAIC_BANDS_PASS：真实四向行走/待机八帧、姿势锚点、下条错相、暂停、显隐、生命周期和幂等保护通过；已输出四向 RenderTexture 预览与八帧 PNG 循环。");
                        Finish(true, null);
                        break;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(false, error.ToString());
            }
        }

        private static void BuildActors()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            Check(shader != null, "缺少可用的 Sprite Unlit 材质 Shader");
            _material = new Material(shader);
            for (int i = 0; i < Actors.Length; i++)
            {
                var actor = new Actor();
                actor.Root = new GameObject("Mosaic Check " + Directions[i]);
                actor.Root.SetActive(false);
                actor.Root.transform.position = new Vector3(i * 10f, 0f);
                actor.Motor = actor.Root.AddComponent<ActorMotor2D>();
                var motorData = new SerializedObject(actor.Motor);
                motorData.FindProperty("_moveSpeed").floatValue = 0.35f;
                motorData.ApplyModifiedPropertiesWithoutUndo();
                actor.Body = actor.Root.GetComponent<Rigidbody2D>();
                actor.Body.interpolation = RigidbodyInterpolation2D.None;
                actor.Collider = actor.Root.AddComponent<CircleCollider2D>();
                actor.Collider.radius = 0.1f;
                // 保留真实 AI 配置组件但不运行其目标决策，测试只驱动移动和表现。
                actor.Brain = actor.Root.AddComponent<EnemyBrain>();
                actor.Brain.enabled = false;
                actor.Root.GetComponent<VisionLink>().enabled = false;
                var bodyObject = new GameObject("Body", typeof(SpriteRenderer), typeof(Animator));
                bodyObject.transform.SetParent(actor.Root.transform, false);
                bodyObject.transform.localScale = Vector3.one * BodyScale;
                actor.Image = bodyObject.GetComponent<SpriteRenderer>();
                actor.Image.sprite = _shadowSprites[i * 4];
                actor.Image.sharedMaterial = _material;
                actor.Image.sortingOrder = 12;
                actor.Animator = bodyObject.GetComponent<Animator>();
                actor.Animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterAnimationSetup.ShadowControllerPath);
                actor.Driver = actor.Root.AddComponent<FourDirectionAnimator>();
                actor.Driver.Configure(actor.Animator);
                ShadowMosaicBandsSetup.ConfigureForBody(actor.Image, actor.Driver);
                actor.Bands = bodyObject.GetComponent<ShadowMosaicBands>();
                var data = new SerializedObject(actor.Bands);
                actor.UpperAnchors = ReadAnchors(data.FindProperty("_upperAnchors"));
                actor.LowerAnchors = ReadAnchors(data.FindProperty("_lowerAnchors"));
                actor.UpperSize = data.FindProperty("_upperSizePixels").vector2Value;
                actor.LowerSize = data.FindProperty("_lowerSizePixels").vector2Value;
                actor.Root.SetActive(true);
                Check(Mathf.Abs(actor.Image.sprite.bounds.size.y * actor.Image.transform.TransformVector(Vector3.up).magnitude - 0.5f) < 0.00001f,
                    "预览必须使用正式 Body 缩放和 0.5 世界单位整格高度");
                Actors[i] = actor;
            }
            _camera = new GameObject("Mosaic Check Camera", typeof(Camera)).GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 0.38f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.82f, 0.86f, 0.92f, 1f);
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 30f;
            _camera.enabled = false;
        }

        private static Vector2[] ReadAnchors(SerializedProperty property)
        {
            Check(property != null && property.arraySize == 16, "正式配置应为每个身体帧提供锚点");
            return Enumerable.Range(0, 16).Select(i => property.GetArrayElementAtIndex(i).vector2Value).ToArray();
        }

        private static void CheckConfigureIdempotence(Actor actor)
        {
            var protectedObjects = actor.Root.GetComponents<Component>().Concat(new Component[] { actor.Image, actor.Animator }).ToArray();
            var before = protectedObjects.ToDictionary(component => component, component => EditorJsonUtility.ToJson(component));
            Vector3 position = actor.Image.transform.localPosition;
            Vector3 scale = actor.Image.transform.localScale;
            Quaternion rotation = actor.Image.transform.localRotation;
            for (int i = 0; i < 12; i++) ShadowMosaicBandsSetup.ConfigureForBody(actor.Image, actor.Driver);
            Check(actor.Image.GetComponentsInChildren<SpriteRenderer>(true).Length == 3 && actor.Image.transform.childCount == 2,
                "重复 Configure 应始终只有 Body 和两个条带 Renderer");
            Check(actor.Image.transform.localPosition == position && actor.Image.transform.localScale == scale &&
                actor.Image.transform.localRotation == rotation, "条带配置不能改变原 Body 变换");
            foreach (var pair in before)
                Check(EditorJsonUtility.ToJson(pair.Key) == pair.Value, "条带配置改变了原组件：" + pair.Key.GetType().Name);
        }

        private static void Probe(Actor actor, bool walking)
        {
            actor.Bands.Refresh();
            int frame = Array.IndexOf(_shadowSprites, actor.Image.sprite);
            Check(frame >= 0 && frame / 4 == Array.IndexOf(Actors, actor), "Animator 必须实际输出对应朝向身体帧");
            int pose = frame % 4;
            float phase = Mathf.Repeat(actor.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
            int expected = walking ? pose * 2 + (Mathf.Repeat(phase * 4f, 1f) >= 0.5f ? 1 : 0)
                : Mathf.Min(7, Mathf.FloorToInt(phase * 8f));
            Check(actor.Driver.IsMoving == walking && actor.Bands.UpperRenderer.sprite == _effectSprites[expected] &&
                actor.Bands.LowerRenderer.sprite == _effectSprites[(expected + 4) % 8],
                "上下条带必须使用身体姿势/同一 Animator 相位，并错开四个效果帧");
            CheckLayer(actor, actor.Bands.UpperRenderer, actor.UpperAnchors[frame], actor.UpperSize, 1);
            CheckLayer(actor, actor.Bands.LowerRenderer, actor.LowerAnchors[frame], actor.LowerSize, 2);
            actor.SeenPoses.Add(pose);
            actor.SeenUpperFrames.Add(expected);
        }

        private static void CheckLayer(Actor actor, SpriteRenderer layer, Vector2 pixelAnchor, Vector2 pixelSize, int sortingOffset)
        {
            Sprite bodySprite = actor.Image.sprite;
            Vector2 expectedPosition = new Vector2((pixelAnchor.x - bodySprite.pivot.x) / bodySprite.pixelsPerUnit,
                (bodySprite.rect.height - pixelAnchor.y - bodySprite.pivot.y) / bodySprite.pixelsPerUnit);
            Check(layer.enabled && !layer.forceRenderingOff && layer.transform.parent == actor.Image.transform &&
                Vector2.Distance(layer.transform.localPosition, expectedPosition) < 0.00001f,
                "条带锚点必须跟随实际身体 Sprite，而不是独立全局时间或固定世界坐标");
            Vector2 actualLocalSize = new Vector2(layer.sprite.rect.width * Mathf.Abs(layer.transform.localScale.x) / layer.sprite.pixelsPerUnit,
                layer.sprite.rect.height * Mathf.Abs(layer.transform.localScale.y) / layer.sprite.pixelsPerUnit);
            Check(Vector2.Distance(actualLocalSize, pixelSize / bodySprite.pixelsPerUnit) < 0.00001f,
                "条带尺寸应使用身体原图像素单位，随 Body 缩放继承世界大小");
            Check(layer.sharedMaterial == actor.Image.sharedMaterial && layer.sortingLayerID == actor.Image.sortingLayerID &&
                layer.sortingOrder == actor.Image.sortingOrder + sortingOffset, "条带应沿用 Body 材质并在其前方绘制");
        }

        private static void CheckVisibilityAndLifecycle(Actor actor)
        {
            actor.Image.enabled = false;
            actor.Bands.Refresh();
            CheckHidden(actor);
            actor.Image.enabled = true;
            actor.Bands.Refresh();
            CheckVisible(actor);
            actor.Image.forceRenderingOff = true;
            actor.Bands.Refresh();
            CheckHidden(actor);
            actor.Image.forceRenderingOff = false;
            actor.Bands.Refresh();
            CheckVisible(actor);
            for (int i = 0; i < 12; i++)
            {
                actor.Bands.enabled = false;
                CheckHidden(actor);
                Check(actor.Image.enabled && actor.Body.simulated && actor.Collider.enabled && actor.Motor.enabled && !actor.Brain.enabled,
                    "关闭条带组件不能改变身体、物理或 AI 启用状态");
                actor.Bands.enabled = true;
                actor.Bands.Refresh();
                CheckVisible(actor);
            }
            Check(actor.Image.transform.childCount == 2 && actor.Image.GetComponentsInChildren<SpriteRenderer>(true).Length == 3,
                "重新启用组件不能重复创建条带子节点");
        }

        private static void CheckHidden(Actor actor) => Check(!actor.Bands.UpperRenderer.enabled && !actor.Bands.LowerRenderer.enabled,
            "Body 隐藏或条带组件关闭后所有条带层都应隐藏");

        private static void CheckVisible(Actor actor) => Check(actor.Bands.UpperRenderer.enabled && actor.Bands.LowerRenderer.enabled &&
            !actor.Bands.UpperRenderer.forceRenderingOff && !actor.Bands.LowerRenderer.forceRenderingOff,
            "Body 恢复后条带应恢复当前相位和位置");

        private static void CaptureFrame()
        {
            foreach (Actor actor in Actors) { actor.Bands.Refresh(); Probe(actor, true); }
            string file = "walk_" + _captureIndex.ToString("00") + ".png";
            CaptureFourDirections(Path.Combine(_output, file));
            if (_captureIndex == 0) File.Copy(Path.Combine(_output, file), Path.Combine(_output, "four_directions.png"), true);
            Captures.Add(new FrameRecord
            {
                file = file, elapsed = Time.time - _cycleStart,
                bodySprites = Actors.Select(actor => actor.Image.sprite.name).ToArray(),
                upperSprites = Actors.Select(actor => actor.Bands.UpperRenderer.sprite.name).ToArray(),
                lowerSprites = Actors.Select(actor => actor.Bands.LowerRenderer.sprite.name).ToArray()
            });
            _captureIndex++;
        }

        private static void CaptureFourDirections(string file)
        {
            const int panelWidth = 400, height = 720;
            var target = new RenderTexture(panelWidth, height, 24, RenderTextureFormat.ARGB32);
            var panel = new Texture2D(panelWidth, height, TextureFormat.RGBA32, false);
            var combined = new Texture2D(panelWidth * 4, height, TextureFormat.RGBA32, false);
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                target.Create();
                _camera.aspect = (float)panelWidth / height;
                for (int i = 0; i < Actors.Length; i++)
                {
                    _camera.transform.position = Actors[i].Root.transform.position + Vector3.back * 10f;
                    if (GraphicsSettings.currentRenderPipeline != null)
                        RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    else
                    {
                        _camera.targetTexture = target;
                        _camera.Render();
                        _camera.targetTexture = null;
                    }
                    RenderTexture.active = target;
                    panel.ReadPixels(new Rect(0, 0, panelWidth, height), 0, 0);
                    panel.Apply();
                    Color32[] pixels = panel.GetPixels32();
                    Check(pixels.Count(pixel => pixel.r < 45 && pixel.g < 45 && pixel.b < 45) > 100,
                        "RenderTexture 必须实际渲染黑影，不能输出空白背景");
                    Check(pixels.Count(pixel => pixel.r > pixel.g + 12 && pixel.b > pixel.g + 12) > 8,
                        "RenderTexture 应实际显示紫红马赛克，不能只渲染身体");
                    combined.SetPixels(i * panelWidth, 0, panelWidth, height, panel.GetPixels());
                }
                combined.Apply();
                File.WriteAllBytes(file, combined.EncodeToPNG());
            }
            finally
            {
                _camera.targetTexture = null;
                RenderTexture.active = previousActive;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(panel);
                Object.DestroyImmediate(combined);
            }
        }

        private static string ReadOutputDirectory()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-mosaicBandOutput");
            if (index >= 0 && index + 1 < args.Length) return Path.GetFullPath(args[index + 1]);
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../../MosaicBandChecks"));
        }

        private static void Wait(float seconds) { _until = Time.time + seconds; _stage++; }
        private static bool Ready() => Time.time >= _until;

        private static void WriteResult(bool success, string error)
        {
            File.WriteAllText(Path.Combine(_output, "ChecksResult.json"), JsonUtility.ToJson(new Result
            {
                success = success, error = error, output = _output, directions = Directions,
                bodyWorldHeight = 0.5f, loopPngCount = Captures.Count,
                preview = Path.Combine(_output, "four_directions.png"), frames = Captures.ToArray()
            }, true));
        }

        private static void Finish(bool success, string error)
        {
            EditorApplication.update -= Tick;
            Time.timeScale = 1f;
            Time.captureDeltaTime = _savedCaptureDeltaTime;
            EditorSettings.enterPlayModeOptionsEnabled = _savedPlayOptionsEnabled;
            EditorSettings.enterPlayModeOptions = _savedPlayOptions;
            WriteResult(success, error);
            EditorApplication.Exit(success ? 0 : 1);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("马赛克长条检查失败：" + message);
        }
    }
}
