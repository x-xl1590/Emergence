#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>手机操作层的只读布局和 GPU 预览；仅改隔离 Canvas 副本，不进入游戏或发送输入事件。</summary>
    [InitializeOnLoad]
    public static class PlayerSprintPreview
    {
        [Serializable] private sealed class Request { public string outputDirectory; }
        [Serializable] private sealed class TextCheck
        {
            public string path, text, font, missingCharacters;
            public float fontSize;
            public bool overflow;
            public Rect screenRect;
        }
        [Serializable] private sealed class RectCheck
        {
            public string role, path;
            public Rect screenRect;
            public bool viewportContained, safeAreaContained, touchSizeAtLeast44Pixels;
        }
        [Serializable] private sealed class Frame
        {
            public string file, actionLabel, safeAreaNote;
            public int width, height, nonBackgroundPixels, distinctColors;
            public Rect viewport, simulatedSafeArea;
            public bool nonBlank, noOverlap, controlsWithinSafeArea, allWithinViewport, textsReadable, scriptsDisabled, passed;
            public bool originalSenseButtonsWithinSimulatedSafeArea;
            public List<RectCheck> controls = new List<RectCheck>();
            public List<TextCheck> texts = new List<TextCheck>();
        }
        [Serializable] private sealed class Report
        {
            public string status, error, utc, scene, hashBefore, hashAfter, activeBefore, activeAfter;
            public bool sceneLoadedBefore, dirtyBefore, dirtyAfter, sceneHashPreserved, loadedScenesPreserved, activeScenePreserved, dirtyStatesPreserved;
            public bool enteredPlayMode, sentInputEvents, savedProductionScene;
            public int originalSenseButtonCount, disabledGameScriptCount;
            public string safetyScope;
            public List<Frame> frames = new List<Frame>();
        }

        private const string ScenePath = "Assets/Scenes/GameScenes.unity";
        private const string MobileRootName = "Mobile Controls 手机操作";
        private const int Layer = 31;
        private static bool _running;
        private static double _nextPoll;
        private static string RequestPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PlayerSprint/preview.json"));

        public static void RunMobileUiBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许在隔离工程生成手机界面预览。");
            var request = new Request { outputDirectory = Path.GetFullPath("Logs/MobileUiPreview") };
            Directory.CreateDirectory(request.outputDirectory);
            var report = new Report();
            try { Run(request, report); }
            catch (Exception error) { report.status = "failed"; report.error = error.ToString(); Debug.LogException(error); }
            File.WriteAllText(Path.Combine(request.outputDirectory, "mobile-preview-report.json"), JsonUtility.ToJson(report, true));
            EditorApplication.Exit(report.status == "passed" ? 0 : 1);
        }

        static PlayerSprintPreview()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RequestPath));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestPath), "preview-compiled.json"), "{\"utc\":\"" + DateTime.UtcNow.ToString("O") + "\"}", new UTF8Encoding(false));
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (_running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + .5;
            if (!File.Exists(RequestPath)) return;
            _running = true;
            string runningPath = RequestPath + ".running";
            var report = new Report
            {
                status = "running", utc = DateTime.UtcNow.ToString("O"), scene = ScenePath,
                    safetyScope = "检查摇杆、动作键、四感官和暂停按钮的安全区、触控尺寸及重叠；缺口为模拟值。"
            };
            Request request = null;
            try
            {
                if (File.Exists(runningPath)) throw new InvalidOperationException("前一份手机预览请求未完成，保留请求并停止。");
                request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8));
                if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) throw new InvalidOperationException("手机预览缺少 outputDirectory。");
                Directory.CreateDirectory(request.outputDirectory);
                File.Move(RequestPath, runningPath);
                Run(request, report);
            }
            catch (Exception error) { report.status = "failed"; report.error = error.ToString(); Debug.LogError("PLAYER_SPRINT_PREVIEW_FAILED " + error); }
            finally
            {
                if (request != null && !string.IsNullOrWhiteSpace(request.outputDirectory))
                    File.WriteAllText(Path.Combine(request.outputDirectory, "mobile-preview-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (File.Exists(runningPath)) File.Move(runningPath, RequestPath + ".completed-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                _running = false;
            }
        }

        private static void Run(Request request, Report report)
        {
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            var loaded = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            var dirty = loaded.ToDictionary(s => s.handle, s => s.isDirty);
            var styleHashes = new Dictionary<TMP_Text, int>();
            foreach (var scene in loaded)
                foreach (var text in All<TMP_Text>(scene))
                {
                    var property = new SerializedObject(text).FindProperty("m_TextStyleHashCode");
                    if (property != null) styleHashes[text] = property.intValue;
                }
            Scene source = SceneManager.GetSceneByPath(ScenePath);
            report.sceneLoadedBefore = source.IsValid() && source.isLoaded;
            report.dirtyBefore = report.sceneLoadedBefore && source.isDirty;
            report.hashBefore = Hash(ScenePath);
            bool opened = false; bool asyncShaders = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                if (!report.sceneLoadedBefore) { source = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
                var mobile = All<RectTransform>(source).SingleOrDefault(t => t.name == MobileRootName);
                if (mobile == null) throw new InvalidOperationException("真实 GameScenes 尚未接入 Mobile Controls 手机操作；等待 Setup 成功后再请求预览。");
                var view = mobile.GetComponents<MonoBehaviour>().Single(b => b != null && b.GetType().FullName == "Perception.UI.MobileControlsView");
                var safe = Read<RectTransform>(view, "_safeAreaRoot");
                var stick = Read<MonoBehaviour>(view, "_joystick");
                var action = Read<MonoBehaviour>(view, "_actionButton");
                var stickRect = Read<RectTransform>(stick, "_baseRect");
                var actionButton = Read<Button>(action, "_button");
                var actionLabel = Read<TMP_Text>(action, "_label");
                var canvas = mobile.GetComponentInParent<Canvas>(true).rootCanvas;
                var senseDrivers = All<MonoBehaviour>(source).Where(b => b != null && b.GetType().FullName == "Perception.UI.SenseToggleButton" && b.GetComponentInParent<Canvas>(true).rootCanvas == canvas).ToArray();
                var senseButtons = senseDrivers.Select(b => Read<Button>(b, "_button")).Where(b => b != null).Distinct().ToArray();
                report.originalSenseButtonCount = senseButtons.Length;
                if (senseButtons.Length != 4) throw new InvalidOperationException("预期同一原 HUD 的四个感官 Button，实际：" + senseButtons.Length);
                foreach (int width in new[] { 1280, 2340, 2400, 2048 })
                {
                    int height = width == 1280 ? 720 : width == 2048 ? 1536 : 1080;
                    Rect safeArea = width == 1280 ? new Rect(0, 0, width, height) :
                        new Rect(width == 2400 ? 20 : 100, 24, width - 120, height - 24);
                    using (var preview = new Preview(canvas, width, height))
                    {
                        var branches = new List<Transform> { preview.Copy(mobile), preview.Copy(senseButtons[0].transform.parent) };
                        var pause = All<MonoBehaviour>(source).FirstOrDefault(b => b != null && b.GetType().FullName == "Perception.UI.PauseMenuController");
                        Button pauseButton = null;
                        if (pause != null)
                        {
                            pauseButton = Read<Button>(pause, "_pauseButton");
                            if (pauseButton != null && pauseButton.transform.IsChildOf(canvas.transform)) branches.Add(preview.Copy(pauseButton.transform));
                        }
                        KeepBranches(preview.Canvas.transform, branches);
                        var copiedMobile = preview.Copy(mobile); EnablePath(copiedMobile, preview.Parent.transform);
                        var group = copiedMobile.GetComponent<CanvasGroup>(); group.alpha = 1f; group.interactable = false; group.blocksRaycasts = false;
                        var copiedSafe = preview.Copy(safe);
                        copiedSafe.anchorMin = new Vector2(safeArea.xMin / width, safeArea.yMin / height);
                        copiedSafe.anchorMax = new Vector2(safeArea.xMax / width, safeArea.yMax / height);
                        copiedSafe.offsetMin = copiedSafe.offsetMax = Vector2.zero;
                        foreach (var button in senseButtons) { var copy = preview.Copy(button); EnablePath(copy.transform, preview.Parent.transform); copy.interactable = true; }
                        EnablePath(preview.Copy(stickRect), preview.Parent.transform);
                        EnablePath(preview.Copy(actionButton).transform, preview.Parent.transform);
                        preview.Activate();
                        if (pauseButton != null) EnablePath(preview.Copy(pauseButton).transform, preview.Parent.transform);
                        var hudSafeArea = preview.Canvas.GetComponent<Perception.UI.SafeAreaLayout>();
                        if (hudSafeArea == null) throw new InvalidOperationException("常驻 HUD 缺少安全区布局。");
                        // 只驱动副本的布局函数；所有玩法脚本仍禁用，不触碰玩家或暂停状态。
                        typeof(Perception.UI.SafeAreaLayout).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hudSafeArea, null);
                        typeof(Perception.UI.SafeAreaLayout).GetMethod("ApplySafeArea", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(hudSafeArea, new object[] { safeArea, new Vector2(width, height) });
                        report.disabledGameScriptCount = Mathf.Max(report.disabledGameScriptCount, preview.DisabledGameScripts);
                        foreach (string label in new[] { "疾跑", "交互" })
                        {
                            preview.Copy(actionLabel).text = label;
                            var frame = preview.Capture(request.outputDirectory, label, safeArea);
                            frame.controls.Add(RectAudit("joystick", preview.Copy(stickRect), preview, safeArea));
                            frame.controls.Add(RectAudit("contextAction", (RectTransform)preview.Copy(actionButton).transform, preview, safeArea));
                            for (int i = 0; i < senseButtons.Length; i++) frame.controls.Add(RectAudit("existingSense" + i, (RectTransform)preview.Copy(senseButtons[i]).transform, preview, safeArea));
                            if (pauseButton != null) frame.controls.Add(RectAudit("pause", (RectTransform)preview.Copy(pauseButton).transform, preview, safeArea));
                            frame.noOverlap = true;
                            for (int i = 0; i < frame.controls.Count; i++)
                                for (int j = i + 1; j < frame.controls.Count; j++) if (frame.controls[i].screenRect.Overlaps(frame.controls[j].screenRect, true)) frame.noOverlap = false;
                            frame.allWithinViewport = frame.controls.All(c => c.viewportContained);
                            frame.controlsWithinSafeArea = frame.controls.All(c => c.safeAreaContained);
                            frame.originalSenseButtonsWithinSimulatedSafeArea = frame.controls.Skip(2).All(c => c.safeAreaContained);
                            foreach (var text in preview.Parent.GetComponentsInChildren<TMP_Text>(true)) if (text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(text.text)) frame.texts.Add(TextAudit(text, preview));
                            frame.textsReadable = frame.texts.All(t => !t.overflow && string.IsNullOrEmpty(t.missingCharacters));
                            frame.passed = frame.nonBlank && frame.noOverlap && frame.allWithinViewport && frame.controlsWithinSafeArea && frame.textsReadable && frame.scriptsDisabled && frame.controls.All(c => c.touchSizeAtLeast44Pixels);
                            report.frames.Add(frame);
                        }
                    }
                }
            }
            finally
            {
                var cache = typeof(TMP_Text).GetField("m_TextStyleHashCode", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (var item in styleHashes) if (item.Key != null && cache != null && (int)cache.GetValue(item.Key) != item.Value) cache.SetValue(item.Key, item.Value);
                report.dirtyAfter = source.IsValid() && source.isLoaded && source.isDirty;
                if (opened && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                ShaderUtil.allowAsyncCompilation = asyncShaders;
                report.hashAfter = Hash(ScenePath); report.sceneHashPreserved = report.hashBefore == report.hashAfter;
                report.activeAfter = SceneManager.GetActiveScene().path; report.activeScenePreserved = SceneManager.GetActiveScene() == active;
                report.loadedScenesPreserved = SceneManager.sceneCount == loaded.Length && loaded.All(s => s.IsValid() && s.isLoaded);
                report.dirtyStatesPreserved = loaded.All(s => s.IsValid() && s.isLoaded && s.isDirty == dirty[s.handle]) && (!opened || !report.dirtyAfter);
            }
            report.status = report.frames.Count == 8 && report.frames.All(f => f.passed) && report.sceneHashPreserved && report.activeScenePreserved && report.loadedScenesPreserved && report.dirtyStatesPreserved ? "passed" : "failed";
            Debug.Log(report.status == "passed" ? "PLAYER_SPRINT_PREVIEW_PASS" : "PLAYER_SPRINT_PREVIEW_CHECK_FAILED: 见 mobile-preview-report.json");
        }

        private static RectCheck RectAudit(string role, RectTransform rect, Preview preview, Rect safe)
        {
            Rect screen = preview.ScreenRect(rect);
            return new RectCheck { role = role, path = Hierarchy(rect), screenRect = screen, viewportContained = Contains(new Rect(0, 0, preview.Width, preview.Height), screen), safeAreaContained = Contains(safe, screen), touchSizeAtLeast44Pixels = Mathf.Min(screen.width, screen.height) >= 44f };
        }
        private static TextCheck TextAudit(TMP_Text text, Preview preview)
        {
            text.ForceMeshUpdate(true, true);
            var missing = new HashSet<char>();
            foreach (char c in text.GetParsedText()) if (!char.IsWhiteSpace(c) && (text.font == null || !text.font.HasCharacter(c, true, false))) missing.Add(c);
            return new TextCheck { path = Hierarchy(text.transform), text = text.text, font = text.font != null ? text.font.name : "null", fontSize = text.fontSize, overflow = text.isTextOverflowing, missingCharacters = new string(missing.ToArray()), screenRect = preview.ScreenRect(text.rectTransform) };
        }
        private static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 1f && inner.yMin >= outer.yMin - 1f && inner.xMax <= outer.xMax + 1f && inner.yMax <= outer.yMax + 1f;
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
        private static T Read<T>(Object component, string field) where T : Object => (T)new SerializedObject(component).FindProperty(field).objectReferenceValue;
        private static string Hierarchy(Transform value) => value.parent == null ? value.name : Hierarchy(value.parent) + "/" + value.name;
        private static void EnablePath(Transform node, Transform stop) { for (var t = node; t != null && t != stop; t = t.parent) t.gameObject.SetActive(true); }
        private static void KeepBranches(Transform root, List<Transform> branches)
        {
            if (branches.Contains(root)) return;
            foreach (Transform child in root) { if (branches.Any(b => b == child || b.IsChildOf(child))) KeepBranches(child, branches); else child.gameObject.SetActive(false); }
        }
        private static string Hash(string path) { using (var sha = SHA256.Create()) using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""); }

        private sealed class Preview : IDisposable
        {
            public readonly GameObject Parent;
            public readonly Canvas Canvas;
            public readonly int Width, Height;
            public int DisabledGameScripts { get; private set; }
            private readonly Scene _scene;
            private readonly Camera _camera;
            private readonly RenderTexture _target;
            private readonly Dictionary<Object, Object> _copies = new Dictionary<Object, Object>();
            private readonly Color _background = new Color(.08f, .09f, .10f, 1f);

            public Preview(Canvas source, int width, int height)
            {
                Width = width; Height = height; _scene = EditorSceneManager.NewPreviewScene();
                Parent = new GameObject("Isolated mobile layout preview"); SceneManager.MoveGameObjectToScene(Parent, _scene); Parent.SetActive(false);
                var cameraObject = new GameObject("Mobile layout camera"); SceneManager.MoveGameObjectToScene(cameraObject, _scene);
                _camera = cameraObject.AddComponent<Camera>(); _camera.scene = _scene; _camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(_scene);
                _camera.transform.position = new Vector3(0, 0, -10f); _camera.orthographic = true; _camera.orthographicSize = 5f;
                _camera.aspect = width / (float)height; _camera.nearClipPlane = .01f; _camera.farClipPlane = 100f;
                _camera.clearFlags = CameraClearFlags.SolidColor; _camera.backgroundColor = _background; _camera.cullingMask = 1 << Layer;
                _camera.allowHDR = false; _camera.allowMSAA = false;
                var data = cameraObject.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None;
                _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); _target.Create(); _camera.targetTexture = _target;
                var clone = Object.Instantiate(source.gameObject, Parent.transform, false); Map(source.transform, clone.transform); Canvas = clone.GetComponent<Canvas>();
                // 副本中的外部场景引用先断开，再关闭游戏脚本，避免禁用回调碰到真实玩家输入等对象。
                foreach (var script in clone.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (script == null || script is UnityEngine.EventSystems.UIBehaviour) continue;
                    var serialized = new SerializedObject(script); var property = serialized.GetIterator();
                    while (property.NextVisible(true))
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        Object reference = property.objectReferenceValue;
                        GameObject host = reference is GameObject go ? go : reference is Component component ? component.gameObject : null;
                        if (host != null && host.scene.IsValid() && host.scene != _scene) property.objectReferenceValue = null;
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo(); script.enabled = false; DisabledGameScripts++;
                }
                foreach (var animator in clone.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var audio in clone.GetComponentsInChildren<AudioSource>(true)) { audio.playOnAwake = false; audio.enabled = false; }
                foreach (var video in clone.GetComponentsInChildren<VideoPlayer>(true)) { video.playOnAwake = false; video.enabled = false; }
                foreach (var canvas in clone.GetComponentsInChildren<Canvas>(true))
                {
                    canvas.enabled = true; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _camera; canvas.planeDistance = 1f;
                    canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
                }
            }
            private void Map(Transform source, Transform clone)
            {
                _copies[source] = clone; _copies[source.gameObject] = clone.gameObject;
                foreach (var component in source.GetComponents<Component>())
                {
                    if (component == null || component is Transform) continue;
                    int index = Array.IndexOf(source.GetComponents(component.GetType()), component);
                    _copies[component] = clone.GetComponents(component.GetType())[index];
                }
                for (int i = 0; i < source.childCount; i++) Map(source.GetChild(i), clone.GetChild(i));
            }
            public T Copy<T>(T source) where T : Object => source == null ? null : (T)_copies[source];
            public void Activate()
            {
                foreach (var t in Parent.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                Parent.SetActive(true);
            }
            public Rect ScreenRect(RectTransform transform)
            {
                var corners = new Vector3[4]; transform.GetWorldCorners(corners);
                var points = corners.Select(c => RectTransformUtility.WorldToScreenPoint(_camera, c)).ToArray();
                return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
            }
            public Frame Capture(string output, string actionLabel, Rect safeArea)
            {
                foreach (var text in Parent.GetComponentsInChildren<TMP_Text>(true)) if (text.gameObject.activeInHierarchy) { text.maxVisibleCharacters = int.MaxValue; text.SetAllDirty(); text.ForceMeshUpdate(true); }
                UnityEngine.Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                var previous = RenderTexture.active; var pixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                try
                {
                    RenderTexture.active = _target; pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); pixels.Apply();
                    string file = "mobile_" + Width + "x" + Height + "_" + (actionLabel == "疾跑" ? "sprint" : "interact") + ".png";
                    File.WriteAllBytes(Path.Combine(output, file), pixels.EncodeToPNG());
                    var colors = new HashSet<int>(); int visible = 0;
                    Color32[] values = pixels.GetPixels32(); Color32 background = values[0];
                    foreach (var p in values)
                    {
                        if (Math.Abs(p.r - background.r) + Math.Abs(p.g - background.g) + Math.Abs(p.b - background.b) > 18) visible++;
                        colors.Add((p.r >> 3) << 10 | (p.g >> 3) << 5 | (p.b >> 3));
                    }
                    bool scriptsDisabled = Parent.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b != null && !(b is UnityEngine.EventSystems.UIBehaviour)).All(b => !b.enabled);
                    return new Frame
                    {
                        file = file, width = Width, height = Height, actionLabel = actionLabel,
                        viewport = new Rect(0, 0, Width, Height), simulatedSafeArea = safeArea,
                        safeAreaNote = "模拟安全区；常驻HUD与触屏层分别适配，同一组控件不重复收缩。",
                        nonBackgroundPixels = visible, distinctColors = colors.Count, nonBlank = visible > 500 && colors.Count > 5, scriptsDisabled = scriptsDisabled
                    };
                }
                finally { RenderTexture.active = previous; Object.DestroyImmediate(pixels); }
            }
            public void Dispose()
            {
                _camera.targetTexture = null; _target.Release(); Object.DestroyImmediate(_target); EditorSceneManager.ClosePreviewScene(_scene);
            }
        }
    }
}
#endif
