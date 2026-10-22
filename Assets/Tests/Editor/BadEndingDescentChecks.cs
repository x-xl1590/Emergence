#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Perception.Ending;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在隔离批处理空场景检查实际 BE CG；动态证据使用真实协程与真实 unscaled 时间。</summary>
    public static class BadEndingDescentChecks
    {
        private const string PrefabPath = "Assets/Prefabs/Ending/BadEndingCG.prefab";
        private const string Key = "BadEndingDescentChecks.Running";
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Report Evidence = new Report();
        private static readonly List<string> Checks = new List<string>();
        private static readonly Dictionary<string, string> Hashes = new Dictionary<string, string>();
        private static string _output;
        private static int _stage, _recordingIndex;
        private static double _started, _until, _sequenceBegan;
        private static float _nextFrame;
        private static Fixture _fixture;
        private static bool _previousOptionsEnabled, _previousPause, _previousAsyncShaders;
        private static EnterPlayModeOptions _previousOptions;
        private static float _previousScale;
        private static Exception _runtimeError;

        [Serializable] private sealed class Report
        {
            public string utc, status, error, safetyScope;
            public bool isolatedGuard, formalSceneLoaded, sceneSaved, saveApiUsed, sourceHashesPreserved;
            public bool recordingUsesRealSequenceTime = true;
            public string[] checks;
            public List<SequenceAudit> sequences = new List<SequenceAudit>();
            public List<FrameAudit> frames = new List<FrameAudit>();
            public List<RecordingFrame> recording = new List<RecordingFrame>();
            public List<string> runtimeErrors = new List<string>();
        }
        [Serializable] private sealed class SequenceAudit
        {
            public string name;
            public int width, height, samples;
            public float duration, maxActorCenterError, maxActorScaleError, maxActorRotationError;
            public float nearDisplacementPixels, farDisplacementPixels, minCoverageMargin;
            public float minNightness = 1f, maxNightness;
            public bool allCovered = true, allActorFixed = true, allRainGeometryValid = true, allPaused = true, allDirectionValid = true;
            public bool allRainMoving = true;
            public bool completed, naturalReset;
        }
        [Serializable] private sealed class FrameAudit
        {
            public string file, label, mode;
            public int width, height, distinctColors, nonBlackPixels;
            public float elapsed, alpha, nightness, rainClock;
            public Rect viewport, character, near, far;
            public Vector2 nearOffset, farOffset, actorLocalPosition, firstRainTop, firstRainBottom;
            public int rainVertexCount, rainIndexCount;
            public Color32 rainColor;
            public bool covered, actorFixed, rainGeometryValid, rainMoving, nonBlank;
        }
        [Serializable] private sealed class RecordingFrame
        {
            public string file;
            public float sequenceElapsed;
            public double wallElapsed;
        }

        public static void RunBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            string root = Directory.GetParent(Application.dataPath).FullName;
            Evidence.isolatedGuard = Application.isBatchMode && args.Contains("-badEndingDescentIsolated") &&
                root.IndexOf("Isolated", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!Evidence.isolatedGuard) throw new InvalidOperationException("仅允许显式隔离 Unity batch 工程，拒绝主工程运行。");
            if (args.Contains("-nographics")) throw new InvalidOperationException("需要真实 GPU，不能使用 -nographics。");
            int index = Array.IndexOf(args, "-badEndingDescentOutput");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("缺少 -badEndingDescentOutput。");
            _output = Path.GetFullPath(args[index + 1]);
            Directory.CreateDirectory(_output); Directory.CreateDirectory(Path.Combine(_output, "Frames16x9"));
            Evidence.utc = DateTime.UtcNow.ToString("O"); Evidence.status = "running";
            Evidence.safetyScope = "隔离工程未保存空 Play 场景，仅实例化真实 BadEndingCG.prefab。16:9 与 4:3 使用真实 PlaySequence，检查恢复原构图、静止人物、轻微环境位移及170条程序雨；21:9/portrait 明确为静态 Render。没有 EndingView/Battle、存档、正式关卡、GameView 偏好或资源保存。";
            foreach (string path in new[] { PrefabPath, "Assets/Scripts/Ending/BadEndingCgSequence.cs", "Assets/Scripts/Ending/BadEndingRainGraphic.cs" }
                .Concat(Directory.GetFiles("Assets/Art/Ending/BadEndingCG", "*", SearchOption.AllDirectories)))
                Hashes[path] = Hash(path);
            _previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            _previousOptions = EditorSettings.enterPlayModeOptions;
            _previousAsyncShaders = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            _started = EditorApplication.timeSinceStartup;
            SessionState.SetBool(Key, true);
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 120) throw new TimeoutException("BE CG 检查超时，stage=" + _stage);
                if (!EditorApplication.isPlaying) return;
                if (_runtimeError != null) throw _runtimeError;
                if (EditorApplication.timeSinceStartup < _until) return;
                switch (_stage)
                {
                    case 0:
                        _previousScale = Time.timeScale; _previousPause = AudioListener.pause;
                        Time.timeScale = 0f; AudioListener.pause = true;
                        Check(string.IsNullOrEmpty(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path), "仅未保存空 Play 场景，无正式 Scene/EndingBattle/存档");
                        _fixture = new Fixture(1280, 720); Defaults(_fixture.Sequence);
                        _fixture.Prepare(); Delay(.15); _stage++; break;
                    case 1:
                        _fixture.Start(); BeginAudit("16x9 dynamic", true); _stage++; break;
                    case 2:
                        Sample(true);
                        if (!_fixture.Done) return;
                        FinishAudit(); _fixture.Dispose();
                        _fixture = new Fixture(960, 720); _fixture.Prepare(); Delay(.15); _stage++; break;
                    case 3:
                        _fixture.Start(); BeginAudit("4x3 dynamic", false); _stage++; break;
                    case 4:
                        Sample(false);
                        if (!_fixture.Done) return;
                        FinishAudit();
                        _fixture.Start(); Delay(.65); _stage++; break;
                    case 5:
                        Check(_fixture.Sequence.IsPresenting && _fixture.Sequence.Elapsed > .3f, "自然结束后可重播，使用真实 unscaled 时间");
                        _fixture.Sequence.Cancel(); Delay(.18); _stage++; break;
                    case 6:
                        CheckReset("主动 Cancel"); _fixture.Start(); Delay(.65); _stage++; break;
                    case 7:
                        Check(_fixture.Sequence.IsPresenting, "Cancel 后可再次启动");
                        _fixture.Sequence.enabled = false; Delay(.18); _stage++; break;
                    case 8:
                        CheckReset("组件 OnDisable"); _fixture.Sequence.enabled = true; _fixture.Start(); Delay(.65); _stage++; break;
                    case 9:
                        Check(_fixture.Sequence.IsPresenting, "重新启用后可再次启动");
                        _fixture.Sequence.gameObject.SetActive(false); Delay(.18); _stage++; break;
                    case 10:
                        CheckReset("对象禁用"); _fixture.Sequence.gameObject.SetActive(true); _fixture.Start(); Delay(.35); _stage++; break;
                    case 11:
                        Object.Destroy(_fixture.Sequence.gameObject); Delay(.25); _stage++; break;
                    case 12:
                        Check(_runtimeError == null, "播出中销毁无旧协程 MissingReference/NullReference");
                        _fixture.Dispose(); _fixture = new Fixture(1680, 720); _fixture.Prepare(); Delay(.15); _stage++; break;
                    case 13:
                        StaticAspect("21x9 static"); _fixture.Dispose(); _fixture = new Fixture(720, 1280); _fixture.Prepare(); Delay(.15); _stage++; break;
                    case 14:
                        StaticAspect("portrait static"); _fixture.Dispose(); _fixture = null;
                        Check(Time.timeScale == 0f && AudioListener.pause, "所有播放与生命周期操作均未改变暂停时间/Listener 状态");
                        Evidence.sourceHashesPreserved = Hashes.All(pair => File.Exists(pair.Key) && Hash(pair.Key) == pair.Value);
                        Check(Evidence.sourceHashesPreserved, "Prefab、脚本与全部 CG 图片/meta 哈希均未改变");
                        Finish(null); break;
                }
            }
            catch (Exception error) { Finish(error); }
        }

        private static void Defaults(BadEndingCgSequence sequence)
        {
            Check(sequence.IsReady, "实际 Prefab 三张原画引用完整，程序雨不依赖雨 PNG");
            Check(sequence.GetType().GetField("_framingZoom", Private) == null && sequence.GetType().GetField("_groundProfile", Private) == null &&
                sequence.GetType().GetField("_rainLines", Private) == null, "恢复旧版，无局部放大、坡线追随或黑雨纹理字段");
            Check((Read<Vector2>(sequence, "_nearShift") - new Vector2(-28f, 20f)).sqrMagnitude < .001f &&
                (Read<Vector2>(sequence, "_farShift") - new Vector2(-90f, 65f)).sqrMagnitude < .001f, "恢复原轻微位移：近景(-28,20)、远景(-90,65)");
            Check(Mathf.Approximately(Duration(sequence), 14f) && Mathf.Approximately(Read<float>(sequence, "_fadeIn"), 1f) &&
                Mathf.Approximately(Read<float>(sequence, "_fadeOut"), 1f), "总时长 14 秒、1 秒淡入淡出保持");
            Check((Read<Vector2>(sequence, "_sourceSize") - new Vector2(2101f, 2040f)).sqrMagnitude < .0001f,
                "原画2101×2040等比完整取景");
        }

        private static SequenceAudit Current => Evidence.sequences[Evidence.sequences.Count - 1];
        private static void BeginAudit(string name, bool record)
        {
            _fixture.SnapshotActor(); _fixture.NearStart = _fixture.ScreenRect(_fixture.Near).center;
            _fixture.FarStart = _fixture.ScreenRect(_fixture.Far).center;
            _sequenceBegan = EditorApplication.timeSinceStartup; _nextFrame = 0f; _recordingIndex = 0;
            Evidence.sequences.Add(new SequenceAudit { name = name, width = _fixture.Width, height = _fixture.Height, minCoverageMargin = float.PositiveInfinity });
            Check(_fixture.Content.GetComponent<RectMask2D>() != null && _fixture.Rain.transform.parent == _fixture.Sequence.transform &&
                _fixture.Sequence.GetComponentsInChildren<RectMask2D>().Length == 1,
                name + ": 只恢复原图遮罩，程序雨位于CG全屏层且不拦截输入");
            var safe = Read<RectTransform>(_fixture.Sequence, "_safe"); var sourceSize = Read<Vector2>(_fixture.Sequence, "_sourceSize");
            var root = (RectTransform)_fixture.Sequence.transform;
            float fit = Mathf.Min(root.rect.width * (safe.anchorMax.x - safe.anchorMin.x) / sourceSize.x,
                root.rect.height * (safe.anchorMax.y - safe.anchorMin.y) / sourceSize.y) * .94f;
            Check(Mathf.Abs(_fixture.Content.localScale.x - fit) < .00001f &&
                (_fixture.Near.localScale - Vector3.one * 1.06f).sqrMagnitude < .00001f,
                name + ": 恢复94%安全区等比全图和原环境1.06倍边缘余量");
        }
        private static void Sample(bool record)
        {
            if (_fixture.Done || !_fixture.Sequence.IsPresenting) return;
            var frame = _fixture.Audit(); var audit = Current; audit.samples++;
            audit.maxActorCenterError = Mathf.Max(audit.maxActorCenterError, _fixture.ActorCenterError);
            audit.maxActorScaleError = Mathf.Max(audit.maxActorScaleError, _fixture.ActorScaleError);
            audit.maxActorRotationError = Mathf.Max(audit.maxActorRotationError, _fixture.ActorRotationError);
            audit.allCovered &= frame.covered; audit.allActorFixed &= frame.actorFixed;
            audit.allRainGeometryValid &= frame.rainGeometryValid && Mathf.Abs(frame.rainClock - frame.elapsed) < .002f;
            audit.allRainMoving &= frame.rainMoving;
            audit.minNightness = Mathf.Min(audit.minNightness, frame.nightness); audit.maxNightness = Mathf.Max(audit.maxNightness, frame.nightness);
            audit.allPaused &= Time.timeScale == 0 && AudioListener.pause;
            Vector2 nearDelta = _fixture.ScreenRect(_fixture.Near).center - _fixture.NearStart;
            Vector2 farDelta = _fixture.ScreenRect(_fixture.Far).center - _fixture.FarStart;
            audit.allDirectionValid &= nearDelta.x <= .1f && nearDelta.y >= -.1f && farDelta.x <= .1f && farDelta.y >= -.1f;
            audit.minCoverageMargin = Mathf.Min(audit.minCoverageMargin, _fixture.CoverageMargin);
            audit.nearDisplacementPixels = Mathf.Max(audit.nearDisplacementPixels, (_fixture.ScreenRect(_fixture.Near).center - _fixture.NearStart).magnitude);
            audit.farDisplacementPixels = Mathf.Max(audit.farDisplacementPixels, (_fixture.ScreenRect(_fixture.Far).center - _fixture.FarStart).magnitude);
            float elapsed = _fixture.Sequence.Elapsed;
            foreach (float at in new[] { 1.2f, 7f, 12.6f })
            {
                string label = audit.width + "x" + audit.height + "_" + at.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                if (elapsed >= at && !Evidence.frames.Any(f => f.label == label))
                {
                    frame = _fixture.Capture(_output, label, "actual PlaySequence"); Evidence.frames.Add(frame);
                }
            }
            if (record && elapsed >= _nextFrame)
            {
                string file = "Frames16x9/frame_" + _recordingIndex.ToString("D5") + ".png";
                _fixture.WritePng(Path.Combine(_output, file));
                Evidence.recording.Add(new RecordingFrame { file = file, sequenceElapsed = elapsed, wallElapsed = EditorApplication.timeSinceStartup - _sequenceBegan });
                _recordingIndex++; _nextFrame = elapsed + 1f / 30f;
            }
        }
        private static void FinishAudit()
        {
            var audit = Current; audit.duration = _fixture.CompletedAt; audit.completed = _fixture.Done;
            audit.naturalReset = IsReset(_fixture);
            Check(audit.completed && Mathf.Abs(audit.duration - 14f) < .45f, audit.name + ": 真协程自然完成约 14 秒");
            Check(audit.samples > 40 && audit.allActorFixed, audit.name + ": 人物相对取景坐标、原 localScale 与朝向全程不漂移");
            Check(audit.allCovered, audit.name + ": 原画取景保持安全区内，人物全身可见");
            Check(audit.nearDisplacementPixels > 1f && audit.nearDisplacementPixels < 15f && audit.farDisplacementPixels < 42f,
                audit.name + ": 近景只轻移不到15px、远景不到42px，不再局部大幅追随");
            Check(audit.allDirectionValid, audit.name + ": 山体环境全程只向左上，不反向漂移");
            Check(audit.allRainGeometryValid, audit.name + ": 170条程序雨、680顶点和1020索引，细雨形状/昼夜颜色正确");
            Check(audit.allRainMoving && audit.minNightness < .01f && audit.maxNightness > .99f,
                audit.name + ": 程序雨持续下落且实际经历白昼到夜晚，随演出时钟着色");
            Check(audit.allPaused && audit.naturalReset, audit.name + ": 暂停条件下正常播完并复位 alpha/偏移/雨时钟");
            var actualFrames = Evidence.frames.Where(f => f.mode == "actual PlaySequence" && f.width == audit.width && f.height == audit.height).ToArray();
            Check(actualFrames.Length == 3 && actualFrames.All(f => f.nonBlank), audit.name + ": 开始/中间/后期三张实际 GPU 帧均非空");
        }
        private static void CheckReset(string label) { Check(IsReset(_fixture), label + " 清空代次、显隐、环境偏移和雨时钟"); }
        private static bool IsReset(Fixture fixture) => !fixture.Sequence.IsPresenting && fixture.Sequence.Elapsed == 0f &&
            fixture.Sequence.Nightness == 0f && fixture.Sequence.RainClock == 0f && fixture.Group.alpha == 0f &&
            fixture.Near.anchoredPosition == Vector2.zero && fixture.Far.anchoredPosition == Vector2.zero;
        private static void StaticAspect(string label)
        {
            _fixture.SnapshotActor();
            foreach (float at in new[] { 0f, 7f, 12.9f })
            {
                Invoke(_fixture.Sequence, "Render", at); _fixture.Group.alpha = 1f;
                var frame = _fixture.Capture(_output, label.Replace(' ', '_') + "_" + at.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                    "reflection static layout only, not timing proof");
                Evidence.frames.Add(frame); Check(frame.covered && frame.actorFixed && frame.rainGeometryValid && frame.rainMoving && frame.nonBlank,
                    label + " t=" + at + ": 原图完整安全取景、静止人物及程序雨正确");
            }
            _fixture.Sequence.Cancel();
        }

        private static void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            Evidence.runtimeErrors.Add(condition + "\n" + stack); _runtimeError = new InvalidOperationException(condition + "\n" + stack);
        }
        private static void Finish(Exception error)
        {
            if (!SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
            try { _fixture?.Dispose(); } catch (Exception cleanup) { error = error ?? cleanup; }
            Time.timeScale = _previousScale; AudioListener.pause = _previousPause;
            EditorSettings.enterPlayModeOptionsEnabled = _previousOptionsEnabled; EditorSettings.enterPlayModeOptions = _previousOptions;
            ShaderUtil.allowAsyncCompilation = _previousAsyncShaders;
            Evidence.status = error == null ? "passed" : "failed"; Evidence.error = error?.ToString(); Evidence.checks = Checks.ToArray();
            File.WriteAllText(Path.Combine(_output, "descent-report.json"), JsonUtility.ToJson(Evidence, true), new UTF8Encoding(false));
            if (error != null) Debug.LogError("BAD_ENDING_DESCENT_FAILED " + error);
            else Debug.Log("BAD_ENDING_DESCENT_PASS " + Checks.Count);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("CHECK FAILED: " + name);
            Checks.Add(name);
        }
        private static void Delay(double seconds) { _until = EditorApplication.timeSinceStartup + seconds; }
        private static T Read<T>(object source, string field) => (T)source.GetType().GetField(field, Private).GetValue(source);
        private static void Invoke(object source, string method, params object[] args) => source.GetType()
            .GetMethod(method, Private, null, args.Select(value => value.GetType()).ToArray(), null).Invoke(source, args);
        private static float Duration(BadEndingCgSequence s) => Read<float>(s, "_fadeIn") + Read<float>(s, "_dayHold") + Read<float>(s, "_dayToNight") + Read<float>(s, "_nightHold") + Read<float>(s, "_fadeOut");
        private static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }

        private sealed class Fixture : IDisposable
        {
            public readonly int Width, Height;
            public readonly GameObject Root;
            public readonly Camera Camera;
            public readonly Canvas Canvas;
            public readonly BadEndingCgSequence Sequence;
            public readonly CanvasGroup Group;
            public readonly RenderTexture Target;
            public RectTransform Viewport, Content, Actor, Near, Far;
            public BadEndingRainGraphic Rain;
            public Vector2 NearStart, FarStart;
            public float ActorCenterError, ActorScaleError, ActorRotationError, CoverageMargin, CompletedAt;
            public bool Done;
            private Vector2 _actorCenter;
            private Vector3 _actorScale;
            private Quaternion _actorRotation;
            private readonly BadEndingDescentDriver _driver;
            private int _run;
            private bool _disposed;
            public Fixture(int width, int height)
            {
                Width = width; Height = height;
                Root = new GameObject("Isolated BE CG " + width + "x" + height);
                _driver = Root.AddComponent<BadEndingDescentDriver>();
                var cameraGo = new GameObject("Actual CG GPU camera"); cameraGo.transform.SetParent(Root.transform, false);
                Camera = cameraGo.AddComponent<Camera>(); Camera.transform.position = new Vector3(0, 0, -10f);
                Camera.orthographic = true; Camera.orthographicSize = 5f; Camera.aspect = width / (float)height;
                Camera.clearFlags = CameraClearFlags.SolidColor; Camera.backgroundColor = Color.black;
                Camera.nearClipPlane = .01f; Camera.farClipPlane = 100f; Camera.allowHDR = Camera.allowMSAA = false;
                var data = cameraGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None;
                Target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); Target.Create(); Camera.targetTexture = Target;
                var canvasGo = new GameObject("Isolated CG Canvas", typeof(RectTransform), typeof(Canvas)); canvasGo.transform.SetParent(Root.transform, false);
                Canvas = canvasGo.GetComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceCamera; Canvas.worldCamera = Camera; Canvas.planeDistance = 1f;
                Canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (asset == null) throw new InvalidOperationException("实际 CG Prefab 缺失。");
                var instance = Object.Instantiate(asset, Canvas.transform, false);
                var rect = (RectTransform)instance.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                instance.SetActive(true); Sequence = instance.GetComponent<BadEndingCgSequence>(); Sequence.EnsureInitialized();
                Group = instance.GetComponent<CanvasGroup>();
            }
            public void Prepare()
            {
                UnityEngine.Canvas.ForceUpdateCanvases(); Invoke(Sequence, "Render", 0f); UnityEngine.Canvas.ForceUpdateCanvases();
                Content = Read<RectTransform>(Sequence, "_content"); Viewport = Content;
                Actor = Read<RectTransform>(Sequence, "_characterRect"); Near = Read<RectTransform>(Sequence, "_nearRect"); Far = Read<RectTransform>(Sequence, "_farRect");
                Rain = Read<BadEndingRainGraphic>(Sequence, "_rain");
            }
            public void Start()
            {
                Done = false; CompletedAt = 0f; int run = ++_run;
                _driver.StartCoroutine(Track(run));
            }
            private IEnumerator Track(int run)
            {
                float start = Time.realtimeSinceStartup;
                yield return Sequence.PlaySequence();
                if (run == _run) { CompletedAt = Time.realtimeSinceStartup - start; Done = true; }
            }
            public void SnapshotActor()
            {
                UnityEngine.Canvas.ForceUpdateCanvases(); Invoke(Sequence, "Render", 0f); UnityEngine.Canvas.ForceUpdateCanvases();
                _actorCenter = RelativeActor(); _actorScale = Actor.localScale; _actorRotation = Actor.localRotation;
            }
            private Vector2 RelativeActor()
            {
                Rect viewport = ScreenRect(Viewport), actor = ScreenRect(Actor);
                return new Vector2((actor.center.x - viewport.xMin) / viewport.width, (actor.center.y - viewport.yMin) / viewport.height);
            }
            public Rect ScreenRect(RectTransform rect)
            {
                var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                var points = corners.Select(p => RectTransformUtility.WorldToScreenPoint(Camera, p)).ToArray();
                return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
            }
            public FrameAudit Audit()
            {
                UnityEngine.Canvas.ForceUpdateCanvases();
                var frame = new FrameAudit
                {
                    width = Width, height = Height, elapsed = Sequence.Elapsed, alpha = Group.alpha, nightness = Sequence.Nightness, rainClock = Sequence.RainClock,
                    viewport = ScreenRect(Viewport), character = ScreenRect(Actor), near = ScreenRect(Near), far = ScreenRect(Far),
                    nearOffset = Near.anchoredPosition, farOffset = Far.anchoredPosition, actorLocalPosition = Actor.anchoredPosition
                };
                ActorCenterError = (RelativeActor() - _actorCenter).magnitude;
                ActorScaleError = (Actor.localScale - _actorScale).magnitude;
                ActorRotationError = Quaternion.Angle(Actor.localRotation, _actorRotation);
                frame.actorFixed = ActorCenterError < .001f && ActorScaleError < .0001f && ActorRotationError < .001f && Actor.localScale.x > 0f;
                CoverageMargin = new[] { frame.near.xMax - frame.viewport.xMax, frame.viewport.xMin - frame.near.xMin, frame.near.yMax - frame.viewport.yMax,
                    frame.viewport.yMin - frame.near.yMin, frame.far.xMax - frame.viewport.xMax, frame.viewport.xMin - frame.far.xMin,
                    frame.far.yMax - frame.viewport.yMax, frame.viewport.yMin - frame.far.yMin }.Min();
                // 恢复旧版原图取景；远景轻移仍由原 Content 遮罩裁切。这里检查原图及人物完整可见，
                // 不误套已撤销的放大版“动态层覆盖整个独立视口”标准。
                frame.covered = frame.viewport.xMin >= -.1f && frame.viewport.yMin >= -.1f &&
                    frame.viewport.xMax <= Width + .1f && frame.viewport.yMax <= Height + .1f &&
                    frame.character.xMin >= frame.viewport.xMin && frame.character.xMax <= frame.viewport.xMax &&
                    frame.character.yMin >= frame.viewport.yMin && frame.character.yMax <= frame.viewport.yMax;
                frame.rainGeometryValid = RainGeometry(frame);
                return frame;
            }
            private bool RainGeometry(FrameAudit frame)
            {
                using (var helper = new VertexHelper())
                {
                    Invoke(Rain, "OnPopulateMesh", helper);
                    frame.rainVertexCount = helper.currentVertCount; frame.rainIndexCount = helper.currentIndexCount;
                    if (helper.currentVertCount != 680 || helper.currentIndexCount != 1020) return false;
                    Color32 expected = Color.Lerp(new Color(.12f, .17f, .22f, .25f), new Color(.65f, .75f, .9f, .32f), Sequence.Nightness);
                    bool valid = Rain.mainTexture == Texture2D.whiteTexture && !Rain.raycastTarget;
                    var firstTops = new Vector2[170]; int advancing = 0;
                    for (int drop = 0; drop < 170; drop++)
                    {
                        var points = new UIVertex[4];
                        for (int corner = 0; corner < 4; corner++)
                        {
                            helper.PopulateUIVertex(ref points[corner], drop * 4 + corner);
                            valid &= points[corner].color.Equals(expected) && !float.IsNaN(points[corner].position.x) && !float.IsInfinity(points[corner].position.x) &&
                                !float.IsNaN(points[corner].position.y) && !float.IsInfinity(points[corner].position.y);
                        }
                        Vector2 top = (points[0].position + points[1].position) * .5f;
                        Vector2 bottom = (points[2].position + points[3].position) * .5f;
                        float width = points[1].position.x - points[0].position.x;
                        float length = top.y - bottom.y;
                        valid &= width >= 1.09f && width <= 2.31f && length >= 8.99f && length <= 31.01f && Mathf.Abs(top.x - bottom.x - 2f) < .01f;
                        firstTops[drop] = top;
                        if (drop == 0) { frame.firstRainTop = top; frame.firstRainBottom = bottom; frame.rainColor = points[0].color; }
                    }
                    // 对真正网格增加极短时钟再读一次；绝大部分雨滴应向下前进，少数环绕重生不计。
                    // 此探针随即恢复同一时刻，不改变 PlaySequence 时间、截图或录帧。
                    float clock = Rain.Clock;
                    try
                    {
                        Rain.SetTime(clock + .01f, Sequence.Nightness); helper.Clear(); Invoke(Rain, "OnPopulateMesh", helper);
                        for (int drop = 0; drop < 170; drop++)
                        {
                            var a = new UIVertex(); var b = new UIVertex();
                            helper.PopulateUIVertex(ref a, drop * 4); helper.PopulateUIVertex(ref b, drop * 4 + 1);
                            Vector2 delta = (Vector2)(a.position + b.position) * .5f - firstTops[drop];
                            if (delta.y < -1.2f && delta.y > -3.1f && delta.x < -.04f && delta.x > -.14f) advancing++;
                        }
                    }
                    finally { Rain.SetTime(clock, Sequence.Nightness); }
                    frame.rainMoving = advancing >= 160;
                    return valid;
                }
            }
            public FrameAudit Capture(string output, string label, string mode)
            {
                var frame = Audit(); frame.label = label; frame.mode = mode; frame.file = label + ".png";
                var pixels = RenderPixels();
                try
                {
                    File.WriteAllBytes(Path.Combine(output, frame.file), pixels.EncodeToPNG());
                    var colors = new HashSet<int>(); int count = 0;
                    foreach (var pixel in pixels.GetPixels32())
                    {
                        if (pixel.r + pixel.g + pixel.b > 25) count++;
                        colors.Add((pixel.r >> 3) << 10 | (pixel.g >> 3) << 5 | (pixel.b >> 3));
                    }
                    frame.nonBlackPixels = count; frame.distinctColors = colors.Count;
                    frame.nonBlank = count > Width * Height * .2f && colors.Count > 10;
                }
                finally { Object.DestroyImmediate(pixels); }
                return frame;
            }
            public void WritePng(string path)
            {
                var pixels = RenderPixels();
                try { File.WriteAllBytes(path, pixels.EncodeToPNG()); } finally { Object.DestroyImmediate(pixels); }
            }
            private Texture2D RenderPixels()
            {
                UnityEngine.Canvas.ForceUpdateCanvases();
                if (RenderPipelineManager.currentPipeline == null) Camera.Render();
                else RenderPipeline.SubmitRenderRequest(Camera, new UniversalRenderPipeline.SingleCameraRequest { destination = Target });
                var pixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false, false); var previous = RenderTexture.active;
                try { RenderTexture.active = Target; pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); pixels.Apply(); }
                finally { RenderTexture.active = previous; }
                return pixels;
            }
            public void Dispose()
            {
                if (_disposed) return; _disposed = true; _run++;
                if (Sequence != null) Sequence.Cancel();
                if (_driver != null) _driver.StopAllCoroutines();
                Camera.targetTexture = null; Target.Release(); Object.Destroy(Target); Object.Destroy(Root);
            }
        }
    }

    // Editor 检查专用协程宿主：只在显式隔离 batch 空场景实例化，不挂正式场景。
    public sealed class BadEndingDescentDriver : MonoBehaviour { }
}
#endif
