#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// <summary>仅隔离批处理可运行的实际 UGUI 黑场诗句与章节标题 GPU 预览；从不进入 Play 或保存源场景。</summary>
    public static class StarNightArrivalPreview
    {
        [Serializable] private sealed class TextAudit
        {
            public string path, text, font, missingCharacters;
            public float fontSize, alpha;
            public Rect screenRect;
            public bool overflow, rectWithinViewport, meshWithinTextRect;
        }

        [Serializable] private sealed class Frame
        {
            public string file, state;
            public int width = 1280, height = 720, nonBackgroundPixels, distinctColors;
            public bool nonBlank, textsReadable, graphicsReadable, gameScriptsDisabled, audioDisabled, passed;
            public List<TextAudit> texts = new List<TextAudit>();
            public List<GraphicAudit> graphics = new List<GraphicAudit>();
        }

        [Serializable] private sealed class GraphicAudit
        {
            public string path, graphicType, spritePath;
            public Vector2 spriteSize, sizeDelta;
            public Rect screenRect;
            public float alpha;
            public bool active, spriteAvailable, preserveAspect, rectWithinViewport, passed;
        }

        [Serializable] private sealed class Report
        {
            public string utc, status, error, scene, hashBefore, hashAfter, activeBefore, activeAfter, safetyScope;
            public bool isolatedGuard, enteredPlayMode, savedSourceScene, invokedProductionEvents;
            public bool sceneHashPreserved, activeScenePreserved, loadedScenesPreserved, dirtyStatesPreserved;
            public bool chapterTitleReferenceValid, introductionCopiedFromView, continuationCopiedFromView;
            public int disabledGameScripts;
            public List<Frame> frames = new List<Frame>();
        }

        private const string ScenePath = "Assets/Scenes/EndingScene.unity";
        private const int Layer = 31;

        public static void RunBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            string output = Argument(args, "-starNightArrivalPreviewOutput");
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("O"), status = "running", scene = ScenePath,
                safetyScope = "仅隔离工程 EditMode：读取 EndingScene 副本，克隆真实 Canvas 到 PreviewScene，停用游戏脚本/音视频，只显示黑幕、旁白与章节标题。没有 Play、输入、生产事件或场景保存。"
            };
            int exitCode = 1;
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                report.isolatedGuard = Application.isBatchMode && args.Contains("-starNightArrivalPreviewIsolated") &&
                    projectRoot.IndexOf("Isolated", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!report.isolatedGuard) throw new InvalidOperationException("只允许带显式 isolated 参数的隔离 Unity 批处理预览；拒绝主工程运行。");
                if (args.Contains("-nographics")) throw new InvalidOperationException("实际 GPU 预览不能使用 -nographics。");
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("预览必须在 EditMode。");
                if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("缺少 -starNightArrivalPreviewOutput 路径。");
                Directory.CreateDirectory(output);
                Run(output, report);
                exitCode = report.status == "passed" ? 0 : 1;
            }
            catch (Exception error)
            {
                report.status = "failed"; report.error = error.ToString();
                Debug.LogError("STAR_NIGHT_ARRIVAL_PREVIEW_FAILED " + error);
            }
            finally
            {
                if (!string.IsNullOrWhiteSpace(output))
                {
                    Directory.CreateDirectory(output);
                    File.WriteAllText(Path.Combine(output, "preview-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                }
                if (report.isolatedGuard) EditorApplication.Exit(exitCode);
            }
        }

        private static void Run(string output, Report report)
        {
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            Scene[] loaded = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            var dirty = loaded.ToDictionary(s => s.handle, s => s.isDirty);
            Scene source = SceneManager.GetSceneByPath(ScenePath);
            bool wasLoaded = source.IsValid() && source.isLoaded, opened = false;
            bool asyncShaders = ShaderUtil.allowAsyncCompilation;
            report.hashBefore = Hash(ScenePath);
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                if (!wasLoaded) { source = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
                var view = All<MonoBehaviour>(source).Single(b => b != null && b.GetType().FullName == "Perception.Ending.EndingView");
                var serializedView = new SerializedObject(view);
                string introduction = serializedView.FindProperty("_introduction").stringValue;
                var continuations = serializedView.FindProperty("_introductionContinuation");
                if (string.IsNullOrWhiteSpace(introduction) || continuations.arraySize != 1)
                    throw new InvalidOperationException("预期真实 View 中配置两段非空诗句。");
                string continuation = continuations.GetArrayElementAtIndex(0).stringValue;
                if (string.IsNullOrWhiteSpace(continuation)) throw new InvalidOperationException("第二段诗句为空。");
                report.introductionCopiedFromView = report.continuationCopiedFromView = true;
                var presenter = Read<MonoBehaviour>(view, "_text");
                var narration = Read<TMP_Text>(presenter, "_label");
                var curtain = Read<CanvasGroup>(view, "_curtain");
                var title = Read<Graphic>(view, "_chapterTitle");
                var titleImage = title as Image;
                report.chapterTitleReferenceValid = titleImage != null && title.name == "Chapter Title 星野" && titleImage.sprite != null &&
                    AssetDatabase.GetAssetPath(titleImage.sprite) == "Assets/Art/UI/ChapterTitles/Starfield_Title_Gold.png";
                if (!report.chapterTitleReferenceValid || narration == null || curtain == null)
                    throw new InvalidOperationException("真实黑幕/旁白/艺术字章节标题 Image 及 PNG 引用不完整。");
                var canvas = view.GetComponent<Canvas>().rootCanvas;
                using (var preview = new Preview(canvas))
                {
                    var narrationCopy = preview.Copy(narration);
                    var curtainCopy = preview.Copy(curtain);
                    var titleCopy = preview.Copy(title);
                    KeepBranches(preview.Canvas.transform, new[] { curtainCopy.transform, narrationCopy.transform, titleCopy.transform });
                    foreach (Transform node in new[] { curtainCopy.transform, narrationCopy.transform, titleCopy.transform }) EnablePath(node, preview.Parent.transform);
                    foreach (var group in preview.Parent.GetComponentsInChildren<CanvasGroup>(true))
                    {
                        group.alpha = 1f; group.interactable = false; group.blocksRaycasts = false;
                    }
                    var curtainImage = curtainCopy.GetComponent<Image>();
                    if (curtainImage == null || curtainImage.color != Color.black)
                        throw new InvalidOperationException("实际章节黑幕 Image 必须纯黑且不透明。");
                    preview.Activate(); report.disabledGameScripts = preview.DisabledGameScripts;
                    narrationCopy.alpha = 1f; SetAlpha(titleCopy, 0f);
                    narrationCopy.text = introduction;
                    report.frames.Add(preview.Capture(output, "01_poem_first", "第一段旁白", narrationCopy));
                    narrationCopy.text = continuation;
                    report.frames.Add(preview.Capture(output, "02_poem_second", "第二段旁白", narrationCopy));
                    narrationCopy.text = string.Empty; narrationCopy.alpha = 0f;
                    SetAlpha(titleCopy, .5f);
                    report.frames.Add(preview.Capture(output, "03_starfield_title_half", "星野标题淡入一半", titleCopy));
                    SetAlpha(titleCopy, 1f);
                    report.frames.Add(preview.Capture(output, "04_starfield_title_full", "星野标题完全显示", titleCopy));
                }
            }
            finally
            {
                // 源场景仅在隔离工程打开，关闭时也不调用任何保存。
                if (opened && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                ShaderUtil.allowAsyncCompilation = asyncShaders;
                report.hashAfter = Hash(ScenePath); report.sceneHashPreserved = report.hashBefore == report.hashAfter;
                report.activeAfter = SceneManager.GetActiveScene().path; report.activeScenePreserved = SceneManager.GetActiveScene() == active;
                report.loadedScenesPreserved = SceneManager.sceneCount == loaded.Length && loaded.All(s => s.IsValid() && s.isLoaded);
                report.dirtyStatesPreserved = loaded.All(s => s.IsValid() && s.isLoaded && s.isDirty == dirty[s.handle]);
            }
            report.status = report.frames.Count == 4 && report.frames.All(f => f.passed) && report.sceneHashPreserved &&
                report.activeScenePreserved && report.loadedScenesPreserved && report.dirtyStatesPreserved ? "passed" : "failed";
            Debug.Log(report.status == "passed" ? "STAR_NIGHT_ARRIVAL_PREVIEW_PASS" : "STAR_NIGHT_ARRIVAL_PREVIEW_CHECK_FAILED: 见 preview-report.json");
        }

        private static string Argument(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
        private static T Read<T>(Object component, string field) where T : Object => (T)new SerializedObject(component).FindProperty(field).objectReferenceValue;
        private static void SetAlpha(Graphic graphic, float alpha) { Color color = graphic.color; color.a = alpha; graphic.color = color; }
        private static string Hash(string path) { using (var sha = SHA256.Create()) using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""); }
        private static string Hierarchy(Transform value) => value.parent == null ? value.name : Hierarchy(value.parent) + "/" + value.name;
        private static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 1f && inner.yMin >= outer.yMin - 1f && inner.xMax <= outer.xMax + 1f && inner.yMax <= outer.yMax + 1f;
        private static void EnablePath(Transform node, Transform stop) { for (var t = node; t != null && t != stop; t = t.parent) t.gameObject.SetActive(true); }
        private static void KeepBranches(Transform root, Transform[] branches)
        {
            if (branches.Contains(root)) return;
            foreach (Transform child in root) { if (branches.Any(b => b == child || b.IsChildOf(child))) KeepBranches(child, branches); else child.gameObject.SetActive(false); }
        }

        private sealed class Preview : IDisposable
        {
            public readonly GameObject Parent;
            public readonly Canvas Canvas;
            public int DisabledGameScripts { get; private set; }
            private readonly Scene _scene;
            private readonly Camera _camera;
            private readonly RenderTexture _target;
            private readonly Dictionary<Object, Object> _copies = new Dictionary<Object, Object>();

            public Preview(Canvas source)
            {
                _scene = EditorSceneManager.NewPreviewScene();
                Parent = new GameObject("Isolated star night arrival preview"); SceneManager.MoveGameObjectToScene(Parent, _scene); Parent.SetActive(false);
                var cameraObject = new GameObject("Arrival preview camera"); SceneManager.MoveGameObjectToScene(cameraObject, _scene);
                _camera = cameraObject.AddComponent<Camera>(); _camera.scene = _scene; _camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(_scene);
                _camera.transform.position = new Vector3(0, 0, -10f); _camera.orthographic = true; _camera.orthographicSize = 5f;
                _camera.aspect = 1280f / 720f; _camera.nearClipPlane = .01f; _camera.farClipPlane = 100f;
                _camera.clearFlags = CameraClearFlags.SolidColor; _camera.backgroundColor = Color.black; _camera.cullingMask = 1 << Layer;
                _camera.allowHDR = false; _camera.allowMSAA = false;
                var data = cameraObject.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None;
                _target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32); _target.Create(); _camera.targetTexture = _target;
                var clone = Object.Instantiate(source.gameObject, Parent.transform, false); Map(source.transform, clone.transform); Canvas = clone.GetComponent<Canvas>();
                // 断开外部场景引用后再禁用，避免组件禁用时触碰源场景对象。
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
            public void Activate()
            {
                foreach (var t in Parent.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                Parent.SetActive(true);
            }
            private Rect ScreenRect(RectTransform transform)
            {
                var corners = new Vector3[4]; transform.GetWorldCorners(corners);
                var points = corners.Select(c => RectTransformUtility.WorldToScreenPoint(_camera, c)).ToArray();
                return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
            }
            private TextAudit Audit(TMP_Text text)
            {
                text.ForceMeshUpdate(true, true);
                var missing = new HashSet<char>();
                foreach (char c in text.GetParsedText()) if (!char.IsWhiteSpace(c) && (text.font == null || !text.font.HasCharacter(c, true, false))) missing.Add(c);
                Rect screen = ScreenRect(text.rectTransform); var bounds = text.textBounds;
                Rect local = text.rectTransform.rect;
                Rect mesh = Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
                return new TextAudit
                {
                    path = Hierarchy(text.transform), text = text.text, font = text.font != null ? text.font.name : "null",
                    fontSize = text.fontSize, alpha = text.alpha, overflow = text.isTextOverflowing,
                    missingCharacters = new string(missing.ToArray()), screenRect = screen,
                    rectWithinViewport = Contains(new Rect(0, 0, 1280, 720), screen), meshWithinTextRect = Contains(local, mesh)
                };
            }
            private GraphicAudit Audit(Graphic graphic)
            {
                var image = graphic as Image;
                var sprite = image != null ? image.sprite : null;
                Rect screen = ScreenRect(graphic.rectTransform);
                var audit = new GraphicAudit
                {
                    path = Hierarchy(graphic.transform), graphicType = graphic.GetType().Name,
                    spritePath = sprite != null ? AssetDatabase.GetAssetPath(sprite) : string.Empty,
                    spriteSize = sprite != null ? sprite.rect.size : Vector2.zero,
                    sizeDelta = graphic.rectTransform.sizeDelta, screenRect = screen, alpha = graphic.color.a,
                    active = graphic.isActiveAndEnabled, spriteAvailable = sprite != null,
                    preserveAspect = image != null && image.preserveAspect,
                    rectWithinViewport = Contains(new Rect(0, 0, 1280, 720), screen)
                };
                audit.passed = audit.active && audit.rectWithinViewport && audit.alpha > 0f &&
                    (image == null || audit.spriteAvailable && audit.preserveAspect && audit.spriteSize.x > 0 && audit.spriteSize.y > 0);
                return audit;
            }
            public Frame Capture(string output, string fileStem, string state, Graphic visible)
            {
                var text = visible as TMP_Text;
                if (text != null) { text.maxVisibleCharacters = int.MaxValue; text.SetAllDirty(); text.ForceMeshUpdate(true, true); }
                else visible.SetAllDirty();
                UnityEngine.Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                var frame = new Frame { file = fileStem + "_1280x720.png", state = state };
                var previous = RenderTexture.active; var pixels = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
                try
                {
                    RenderTexture.active = _target; pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
                    File.WriteAllBytes(Path.Combine(output, frame.file), pixels.EncodeToPNG());
                    var colors = new HashSet<int>(); int count = 0;
                    foreach (var p in pixels.GetPixels32())
                    {
                        if (p.r + p.g + p.b > 30) count++;
                        colors.Add((p.r >> 3) << 10 | (p.g >> 3) << 5 | (p.b >> 3));
                    }
                    frame.nonBackgroundPixels = count; frame.distinctColors = colors.Count; frame.nonBlank = count > 200 && colors.Count > 5;
                    frame.gameScriptsDisabled = Parent.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b != null && !(b is UIBehaviour)).All(b => !b.enabled);
                    frame.audioDisabled = Parent.GetComponentsInChildren<AudioSource>(true).All(a => !a.enabled) && Parent.GetComponentsInChildren<VideoPlayer>(true).All(v => !v.enabled);
                    if (text != null) frame.texts.Add(Audit(text));
                    else frame.graphics.Add(Audit(visible));
                    frame.textsReadable = frame.texts.All(t => !t.overflow && string.IsNullOrEmpty(t.missingCharacters) && t.rectWithinViewport && t.meshWithinTextRect);
                    frame.graphicsReadable = frame.graphics.All(g => g.passed);
                    frame.passed = frame.nonBlank && frame.textsReadable && frame.graphicsReadable && frame.gameScriptsDisabled && frame.audioDisabled;
                    return frame;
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
