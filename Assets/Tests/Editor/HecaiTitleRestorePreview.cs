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
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只读标题核对：GPU 渲染独立 Canvas 副本，名单事件也仅调用副本，不进入游戏或保存正式场景。</summary>
    [InitializeOnLoad]
    public static class HecaiTitleRestorePreview
    {
        [Serializable] private sealed class Request { public string outputDirectory; }
        [Serializable] private sealed class LetteringAudit
        {
            public string button, path, spritePath, spriteGuid;
            public Color color;
            public bool imageActive, expectedPng, originalDarkColor, legacyLabelInactive, pressedSpriteAvailable, passed;
        }
        [Serializable] private sealed class TextAudit
        {
            public string path, font, missingCharacters;
            public float fontSize;
            public bool overflow;
        }
        [Serializable] private sealed class Frame
        {
            public string file, state;
            public int width, height, nonBackgroundPixels, distinctColors;
            public bool nonBlank, controlsWithinViewport, noMissingCharacters, gameScriptsDisabled, passed;
            public List<TextAudit> texts = new List<TextAudit>();
        }
        [Serializable] private sealed class Report
        {
            public string utc, status, error, scene, hashBefore, hashAfter, activeBefore, activeAfter;
            public bool sourceLoadedBefore, sourceDirtyBefore, sourceDirtyAfter;
            public bool sceneHashPreserved, loadedScenesPreserved, dirtyStatesPreserved, activeScenePreserved;
            public bool enteredPlayMode, savedProductionScene, invokedProductionEvents;
            public bool creditsReferencesValid, creditsEntryIconAvailable, allSixNamesPresent, entryClickOpens, closeClickCloses, eventSystemRestored;
            public int missingScriptCount, disabledGameScriptCount;
            public string creditsText, scope;
            public List<LetteringAudit> lettering = new List<LetteringAudit>();
            public List<Frame> frames = new List<Frame>();
        }

        private const string ScenePath = "Assets/Scenes/Start Scene.unity";
        private const string CreditsTypeName = "Perception.UI.CreditsPanel";
        private const int Layer = 31;
        private static readonly string[] ButtonNames = { "StartButton", "SettingButton", "ContinueButton", "ExitButton" };
        private static readonly string[] LetterNames = { "Start Lettering", "Settings Lettering", "Continue Lettering", "Exit Lettering" };
        private static readonly string[] LetterGuids = { "2371bd7137bf49d8bcc4ae83ccabce50", "e4e3ce75119a0cf41bd10409e0e9a26e", "b81840bbb791ae04d84033690daee315", "5b3faf4ea78a73c48b46927ab6db56b6" };
        private static readonly string[] CreditsNames = { "尊下一式", "阿妍", "喝彩", "热风", "芥岛", "飞机" };
        private static bool _running;
        private static double _nextPoll;
        private static string RequestPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/HecaiTitleRestore/preview.json"));

        static HecaiTitleRestorePreview()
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
            string running = RequestPath + ".running";
            Request request = null;
            var report = new Report { utc = DateTime.UtcNow.ToString("O"), status = "running", scene = ScenePath,
                scope = "只读正式场景；独立 PreviewScene Canvas 副本；仅名单副本暂时绑定并调用 Entry/Close；捕捉时所有游戏脚本停用；宽屏使用完整视口，非真机缺口测试。" };
            try
            {
                if (File.Exists(running)) throw new InvalidOperationException("上一份标题预览请求尚未完成。");
                request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8));
                if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) throw new InvalidOperationException("标题预览请求缺少 outputDirectory。");
                Directory.CreateDirectory(request.outputDirectory);
                File.Move(RequestPath, running);
                Run(request, report);
            }
            catch (Exception error) { report.status = "failed"; report.error = error.ToString(); Debug.LogError("HECAI_TITLE_RESTORE_PREVIEW_FAILED " + error); }
            finally
            {
                if (request != null && !string.IsNullOrWhiteSpace(request.outputDirectory))
                    File.WriteAllText(Path.Combine(request.outputDirectory, "title-restore-preview-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (File.Exists(running)) File.Move(running, RequestPath + ".completed-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                _running = false;
            }
        }

        private static void Run(Request request, Report report)
        {
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            Scene[] loaded = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            var dirty = loaded.ToDictionary(s => s.handle, s => s.isDirty);
            var styleHashes = new Dictionary<TMP_Text, int>();
            foreach (var scene in loaded)
                foreach (var text in All<TMP_Text>(scene))
                {
                    var property = new SerializedObject(text).FindProperty("m_TextStyleHashCode");
                    if (property != null) styleHashes[text] = property.intValue;
                }
            Scene source = SceneManager.GetSceneByPath(ScenePath);
            report.sourceLoadedBefore = source.IsValid() && source.isLoaded;
            report.sourceDirtyBefore = report.sourceLoadedBefore && source.isDirty;
            report.hashBefore = Hash(ScenePath);
            bool opened = false, asyncShaders = ShaderUtil.allowAsyncCompilation;
            EventSystem previousEventSystem = EventSystem.current;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                if (!report.sourceLoadedBefore) { source = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
                report.missingScriptCount = source.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
                var credits = All<MonoBehaviour>(source).SingleOrDefault(b => b != null && b.GetType().FullName == CreditsTypeName);
                if (credits == null) throw new InvalidOperationException("标题 CreditsPanel 脚本仍未恢复；等待恢复完成后再预览。");
                var entry = Read<Button>(credits, "_entry"); var close = Read<Button>(credits, "_close");
                var overlay = Read<GameObject>(credits, "_root"); var content = Read<TMP_Text>(credits, "_content");
                var titleMenu = Read<MonoBehaviour>(credits, "_titleMenu");
                var entryIcon = Read<Texture2D>(credits, "_entryIcon");
                var canvas = credits.GetComponentInParent<Canvas>(true).rootCanvas;
                report.creditsReferencesValid = entry != null && close != null && overlay != null && content != null && titleMenu != null &&
                    new[] { entry.transform, close.transform, overlay.transform, content.transform, titleMenu.transform }.All(t => t.IsChildOf(canvas.transform));
                report.creditsEntryIconAvailable = entryIcon != null;
                report.creditsText = new SerializedObject(credits).FindProperty("_credits").stringValue;
                report.allSixNamesPresent = CreditsNames.All(name => report.creditsText.Contains(name));
                if (!report.creditsReferencesValid) throw new InvalidOperationException("CreditsPanel 引用缺失或不在标题 Canvas 内。");
                var buttons = new List<Button>();
                for (int i = 0; i < ButtonNames.Length; i++)
                {
                    var button = All<Button>(source).Single(b => b.name == ButtonNames[i]); buttons.Add(button);
                    var image = button.GetComponentsInChildren<Image>(true).SingleOrDefault(x => x.name == LetterNames[i]);
                    string spritePath = image != null && image.sprite != null ? AssetDatabase.GetAssetPath(image.sprite) : "";
                    var labels = button.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name == "Menu Label").ToArray();
                    var audit = new LetteringAudit { button = button.name, path = image == null ? "" : Hierarchy(image.transform), spritePath = spritePath,
                        spriteGuid = AssetDatabase.AssetPathToGUID(spritePath), color = image == null ? Color.clear : image.color,
                        imageActive = image != null && image.isActiveAndEnabled,
                        legacyLabelInactive = labels.Length == 1 && labels.All(t => !t.gameObject.activeSelf),
                        pressedSpriteAvailable = button.transition == Selectable.Transition.SpriteSwap && button.spriteState.pressedSprite != null };
                    audit.expectedPng = audit.spriteGuid == LetterGuids[i];
                    audit.originalDarkColor = image != null && Vector4.Distance(image.color, new Color(31 / 255f, 42 / 255f, 45 / 255f, 1)) < .002f;
                    audit.passed = audit.imageActive && audit.expectedPng && audit.originalDarkColor && audit.legacyLabelInactive && audit.pressedSpriteAvailable;
                    report.lettering.Add(audit);
                }
                foreach (int width in new[] { 1280, 2340 })
                {
                    int height = width == 1280 ? 720 : 1080;
                    using (var preview = new Preview(canvas, width, height))
                    {
                        var clonedCredits = preview.Copy(credits); var clonedEntry = preview.Copy(entry); var clonedClose = preview.Copy(close);
                        var clonedRoot = preview.Copy(overlay); var clonedContent = preview.Copy(content);
                        preview.Activate();
                        EventSystem.current = preview.Events;
                        // 拆掉所有副本按钮的正式事件；名单事件由自己的 OnEnable 重新建立。
                        foreach (var button in preview.Parent.GetComponentsInChildren<Button>(true)) button.onClick = new Button.ButtonClickedEvent();
                        WriteReference(clonedCredits, "_titleMenu", null);
                        clonedCredits.enabled = true;
                        Call(clonedCredits, "Awake");
                        clonedEntry.onClick = new Button.ButtonClickedEvent(); clonedClose.onClick = new Button.ButtonClickedEvent();
                        Call(clonedCredits, "OnEnable");
                        clonedEntry.onClick.Invoke();
                        bool opens = clonedRoot.activeInHierarchy && CreditsNames.All(name => clonedContent.text.Contains(name));
                        clonedClose.onClick.Invoke(); bool closes = !clonedRoot.activeSelf;
                        report.entryClickOpens = width == 1280 ? opens : report.entryClickOpens && opens;
                        report.closeClickCloses = width == 1280 ? closes : report.closeClickCloses && closes;
                        clonedCredits.enabled = false;
                        Call(clonedCredits, "OnDisable");
                        clonedRoot.SetActive(false);
                        report.disabledGameScriptCount = Mathf.Max(report.disabledGameScriptCount, preview.DisabledGameScripts);
                        if (width == 1280)
                        {
                            report.frames.Add(preview.Capture(request.outputDirectory, "title_normal", buttons.Select(b => (RectTransform)preview.Copy(b).transform).Concat(new[] { (RectTransform)clonedEntry.transform }).ToArray()));
                            foreach (var button in buttons)
                            {
                                var clone = preview.Copy(button); var graphic = clone.targetGraphic as Image;
                                if (graphic != null) graphic.overrideSprite = clone.spriteState.pressedSprite;
                            }
                            report.frames.Add(preview.Capture(request.outputDirectory, "title_pressed", buttons.Select(b => (RectTransform)preview.Copy(b).transform).ToArray()));
                            foreach (var button in buttons) { var graphic = preview.Copy(button).targetGraphic as Image; if (graphic != null) graphic.overrideSprite = null; }
                        }
                        clonedRoot.SetActive(true); clonedRoot.transform.SetAsLastSibling();
                        Call(clonedCredits, "UpdateLayout", true);
                        var scroll = clonedRoot.GetComponentInChildren<ScrollRect>(true);
                        if (scroll == null) throw new InvalidOperationException("名单副本缺少动态 ScrollRect。");
                        scroll.StopMovement(); scroll.verticalNormalizedPosition = 1f;
                        report.frames.Add(preview.Capture(request.outputDirectory, "credits_top", new[] { (RectTransform)clonedRoot.transform, (RectTransform)clonedClose.transform, (RectTransform)scroll.viewport.parent }));
                        if (width == 1280)
                        {
                            scroll.verticalNormalizedPosition = 0f;
                            report.frames.Add(preview.Capture(request.outputDirectory, "credits_bottom", new[] { (RectTransform)clonedRoot.transform, (RectTransform)clonedClose.transform, (RectTransform)scroll.viewport.parent }));
                        }
                        EventSystem.current = previousEventSystem;
                    }
                }
            }
            finally
            {
                EventSystem.current = previousEventSystem; report.eventSystemRestored = EventSystem.current == previousEventSystem;
                var cache = typeof(TMP_Text).GetField("m_TextStyleHashCode", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (var item in styleHashes) if (item.Key != null && cache != null && (int)cache.GetValue(item.Key) != item.Value) cache.SetValue(item.Key, item.Value);
                report.sourceDirtyAfter = source.IsValid() && source.isLoaded && source.isDirty;
                if (opened && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                ShaderUtil.allowAsyncCompilation = asyncShaders;
                report.hashAfter = Hash(ScenePath); report.sceneHashPreserved = report.hashBefore == report.hashAfter;
                report.activeAfter = SceneManager.GetActiveScene().path; report.activeScenePreserved = SceneManager.GetActiveScene() == active;
                report.loadedScenesPreserved = SceneManager.sceneCount == loaded.Length && loaded.All(s => s.IsValid() && s.isLoaded);
                report.dirtyStatesPreserved = loaded.All(s => s.IsValid() && s.isLoaded && s.isDirty == dirty[s.handle]) && (!opened || !report.sourceDirtyAfter);
            }
            report.status = report.missingScriptCount == 0 && report.creditsReferencesValid && report.creditsEntryIconAvailable && report.allSixNamesPresent &&
                report.entryClickOpens && report.closeClickCloses && report.eventSystemRestored && report.lettering.Count == 4 && report.lettering.All(x => x.passed) &&
                report.frames.Count == 5 && report.frames.All(f => f.passed) && report.sceneHashPreserved && report.activeScenePreserved && report.loadedScenesPreserved && report.dirtyStatesPreserved ? "passed" : "failed";
            Debug.Log(report.status == "passed" ? "HECAI_TITLE_RESTORE_PREVIEW_PASS" : "HECAI_TITLE_RESTORE_PREVIEW_CHECK_FAILED: 见 title-restore-preview-report.json");
        }

        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
        private static T Read<T>(Object component, string name) where T : Object
        {
            var field = new SerializedObject(component).FindProperty(name);
            if (field == null) throw new InvalidOperationException(component.GetType().Name + " 缺少字段 " + name);
            return (T)field.objectReferenceValue;
        }
        private static void WriteReference(Object component, string name, Object value)
        {
            var serialized = new SerializedObject(component); var field = serialized.FindProperty(name);
            if (field != null) { field.objectReferenceValue = value; serialized.ApplyModifiedPropertiesWithoutUndo(); }
        }
        private static void Call(Object component, string method, params object[] args)
        {
            var member = component.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (member == null) throw new InvalidOperationException(component.GetType().Name + " 缺少方法 " + method);
            member.Invoke(component, args);
        }
        private static string Hierarchy(Transform value) => value.parent == null ? value.name : Hierarchy(value.parent) + "/" + value.name;
        private static string Hash(string path) { using (var sha = SHA256.Create()) using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""); }
        private static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 2f && inner.yMin >= outer.yMin - 2f && inner.xMax <= outer.xMax + 2f && inner.yMax <= outer.yMax + 2f;

        private sealed class Preview : IDisposable
        {
            public readonly GameObject Parent;
            public readonly Canvas Canvas;
            public readonly EventSystem Events;
            public int DisabledGameScripts { get; private set; }
            private readonly int _width, _height;
            private readonly Scene _scene;
            private readonly Camera _camera;
            private readonly RenderTexture _target;
            private readonly Dictionary<Object, Object> _copies = new Dictionary<Object, Object>();
            private readonly Color _background = new Color(.06f, .07f, .08f, 1);

            public Preview(Canvas source, int width, int height)
            {
                _width = width; _height = height; _scene = EditorSceneManager.NewPreviewScene();
                Parent = new GameObject("Isolated hecai title preview"); SceneManager.MoveGameObjectToScene(Parent, _scene); Parent.SetActive(false);
                var eventObject = new GameObject("Isolated title events"); SceneManager.MoveGameObjectToScene(eventObject, _scene); Events = eventObject.AddComponent<EventSystem>();
                var cameraObject = new GameObject("Title preview camera"); SceneManager.MoveGameObjectToScene(cameraObject, _scene);
                _camera = cameraObject.AddComponent<Camera>(); _camera.scene = _scene; _camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(_scene);
                _camera.transform.position = new Vector3(0, 0, -10f); _camera.orthographic = true; _camera.orthographicSize = 5f;
                _camera.aspect = width / (float)height; _camera.nearClipPlane = .01f; _camera.farClipPlane = 100f;
                _camera.clearFlags = CameraClearFlags.SolidColor; _camera.backgroundColor = _background; _camera.cullingMask = 1 << Layer;
                _camera.allowHDR = false; _camera.allowMSAA = false;
                var data = cameraObject.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None;
                _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); _target.Create(); _camera.targetTexture = _target;
                var clone = Object.Instantiate(source.gameObject, Parent.transform, false); Map(source.transform, clone.transform); Canvas = clone.GetComponent<Canvas>();
                foreach (var script in clone.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (script == null || script is UIBehaviour) continue;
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
            public void Activate() { foreach (var t in Parent.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer; Parent.SetActive(true); UnityEngine.Canvas.ForceUpdateCanvases(); }
            private Rect ScreenRect(RectTransform transform)
            {
                var corners = new Vector3[4]; transform.GetWorldCorners(corners);
                var points = corners.Select(c => RectTransformUtility.WorldToScreenPoint(_camera, c)).ToArray();
                return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
            }
            public Frame Capture(string output, string state, RectTransform[] controls)
            {
                foreach (var text in Parent.GetComponentsInChildren<TMP_Text>(true)) if (text.gameObject.activeInHierarchy) { text.maxVisibleCharacters = int.MaxValue; text.SetAllDirty(); text.ForceMeshUpdate(true); }
                UnityEngine.Canvas.ForceUpdateCanvases();
                // 动态创建的名单 viewport / 图标也收进独立图层。
                foreach (var t in Parent.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                var frame = new Frame { width = _width, height = _height, state = state, file = state + "_" + _width + "x" + _height + ".png" };
                var previous = RenderTexture.active; var pixels = new Texture2D(_width, _height, TextureFormat.RGBA32, false);
                try
                {
                    RenderTexture.active = _target; pixels.ReadPixels(new Rect(0, 0, _width, _height), 0, 0); pixels.Apply();
                    File.WriteAllBytes(Path.Combine(output, frame.file), pixels.EncodeToPNG());
                    var colors = new HashSet<int>(); int visible = 0; var values = pixels.GetPixels32(); Color32 background = values[0];
                    foreach (var p in values) { if (Math.Abs(p.r - background.r) + Math.Abs(p.g - background.g) + Math.Abs(p.b - background.b) > 18) visible++; colors.Add((p.r >> 3) << 10 | (p.g >> 3) << 5 | (p.b >> 3)); }
                    frame.nonBackgroundPixels = visible; frame.distinctColors = colors.Count; frame.nonBlank = visible > 500 && colors.Count > 5;
                }
                finally { RenderTexture.active = previous; Object.DestroyImmediate(pixels); }
                frame.controlsWithinViewport = controls.All(c => Contains(new Rect(0, 0, _width, _height), ScreenRect(c)));
                frame.gameScriptsDisabled = Parent.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b != null && !(b is UIBehaviour)).All(b => !b.enabled);
                foreach (var text in Parent.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (!text.isActiveAndEnabled || string.IsNullOrWhiteSpace(text.text)) continue;
                    var missing = new HashSet<char>();
                    foreach (char c in text.GetParsedText()) if (!char.IsWhiteSpace(c) && (text.font == null || !text.font.HasCharacter(c, true, false))) missing.Add(c);
                    frame.texts.Add(new TextAudit { path = Hierarchy(text.transform), font = text.font == null ? "null" : text.font.name, fontSize = text.fontSize, overflow = text.isTextOverflowing, missingCharacters = new string(missing.ToArray()) });
                }
                frame.noMissingCharacters = frame.texts.All(t => string.IsNullOrEmpty(t.missingCharacters));
                frame.passed = frame.nonBlank && frame.controlsWithinViewport && frame.gameScriptsDisabled && frame.noMissingCharacters;
                return frame;
            }
            public void Dispose()
            {
                _camera.targetTexture = null; _target.Release(); Object.DestroyImmediate(_target); EditorSceneManager.ClosePreviewScene(_scene);
            }
        }
    }
}
#endif
