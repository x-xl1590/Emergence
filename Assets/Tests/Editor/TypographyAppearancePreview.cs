using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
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
    /// <summary>只读验证三场景字体，在独立预览场景渲染真实 UGUI 副本；不执行游戏流程、不保存正式场景。</summary>
    [InitializeOnLoad]
    public static class TypographyAppearancePreview
    {
        [Serializable] private sealed class Request { public string outputDirectory; public int width = 1280; public int height = 720; }
        [Serializable] private sealed class TextAudit
        {
            public string scene, path, text, font, material, shader;
            public Color vertexColor, faceColor, outlineColor;
            public float outlineWidth, outlinePixels, fontSize;
            public bool targetedNpcStyle, titleButtonTarget, fontCorrect, black, titleDarkException, noOutline, shaderSupported, sevenColorException, overflow;
            public string missingCharacters;
            public int characterCount;
        }
        [Serializable] private sealed class ImageAudit { public string file; public int nonBackgroundPixels, distinctColors; public bool nonBlank; }
        [Serializable] private sealed class SceneAudit { public string path, hashBefore, hashAfter; public bool wasLoaded, wasDirty, dirtyAfter, unchanged; }
        [Serializable] private sealed class BloodAudit { public string shader; public bool shaderSupported, noShaderErrors, centerTransparent, redEdgeVisible; public float maximumCenterAlpha; public int redPixels; }
        [Serializable] private sealed class OutlinePixelAudit
        {
            public string file, glyph;
            public int width, height, visibleBlackPixels, nonNeutralPixels;
            public float referenceFontSize, screenFontSize, configuredPixels, configuredWidth;
            public bool passed;
        }
        [Serializable] private sealed class Report
        {
            public string time, error;
            public bool passed, originalActiveSceneRestored, originalLoadedScenesRestored;
            public int targetedNpcStyleCount, titleDarkButtonCount;
            public bool targetedNpcStylePassed, titleDarkButtonsPassed;
            public List<TextAudit> sceneTexts = new List<TextAudit>();
            public List<TextAudit> previewTexts = new List<TextAudit>();
            public List<ImageAudit> images = new List<ImageAudit>();
            public List<SceneAudit> scenes = new List<SceneAudit>();
            public List<OutlinePixelAudit> outlinePixelProfiles = new List<OutlinePixelAudit>();
            public BloodAudit blood = new BloodAudit();
        }

        private const string RequestPath = "Logs/Typography1018/preview.json";
        private const int PreviewLayer = 31;
        private static bool _running;
        private static double _nextPoll;
        private static readonly string[] Paths = { "Assets/Scenes/Start Scene.unity", "Assets/Scenes/GameScenes.unity", "Assets/Scenes/EndingScene.unity" };

        static TypographyAppearancePreview() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (_running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + .5;
            if (!File.Exists(RequestPath)) return;
            _running = true;
            var report = new Report { time = DateTimeOffset.Now.ToString("O") };
            Request request = null;
            string running = RequestPath + ".running";
            try
            {
                request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath));
                if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) throw new InvalidOperationException("预览请求缺少 outputDirectory。");
                request.width = Mathf.Clamp(request.width, 640, 1920); request.height = Mathf.Clamp(request.height, 360, 1080);
                Directory.CreateDirectory(request.outputDirectory);
                if (File.Exists(running)) File.Delete(running);
                File.Move(RequestPath, running);
                Run(request, report);
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogError("TYPOGRAPHY_APPEARANCE_PREVIEW_FAIL " + error); }
            finally
            {
                if (request != null && !string.IsNullOrWhiteSpace(request.outputDirectory))
                {
                    Directory.CreateDirectory(request.outputDirectory);
                    File.WriteAllText(Path.Combine(request.outputDirectory, "typography-preview-report.json"), JsonUtility.ToJson(report, true));
                }
                if (File.Exists(running)) File.Move(running, RequestPath + ".completed-" + DateTime.Now.ToString("yyyyMMddHHmmssfff"));
                _running = false;
            }
        }

        private static void Run(Request request, Report report)
        {
            Scene originalActive = SceneManager.GetActiveScene();
            var originalScenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            var originalDirties = originalScenes.ToDictionary(s => s.handle, s => s.isDirty);
            var styleHashes = new Dictionary<TMP_Text, int>();
            foreach (var scene in originalScenes)
                foreach (var label in Components<TMP_Text>(scene))
                {
                    var property = new SerializedObject(label).FindProperty("m_TextStyleHashCode");
                    if (property != null) styleHashes[label] = property.intValue;
                }
            var opened = new List<Scene>();
            bool previousAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                for (int index = 0; index < Paths.Length; index++)
                {
                    string path = Paths[index];
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool loaded = scene.IsValid() && scene.isLoaded;
                    var audit = new SceneAudit { path = path, hashBefore = Hash(path), wasLoaded = loaded, wasDirty = loaded && scene.isDirty };
                    report.scenes.Add(audit);
                    if (!loaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened.Add(scene); }
                    var npcTargets = NpcStyleTargets(scene);
                    foreach (var text in Components<TMP_Text>(scene)) report.sceneTexts.Add(Audit(text, path, false, npcTargets.Contains(text)));
                    if (index == 0) PreviewTitle(scene, request, report);
                    else if (index == 1) PreviewDialogue(scene, request, report);
                    else PreviewEnding(scene, request, report);
                    audit.hashAfter = Hash(path); audit.dirtyAfter = scene.isDirty;
                    audit.unchanged = audit.hashBefore == audit.hashAfter && (audit.wasLoaded ? audit.wasDirty == audit.dirtyAfter : !audit.dirtyAfter);
                }
                PreviewOutlinePixels(request, report);
            }
            finally
            {
                // Canvas 更新会规范 TMP 的旧样式缓存；逐项恢复这些缓存，不序列化到正式场景。
                foreach (var pair in styleHashes)
                {
                    if (pair.Key == null) continue;
                    // 只恢复 TMP 私有缓存字段，避免 SerializedObject 写入把原场景标脏。
                    var field = typeof(TMP_Text).GetField("m_TextStyleHashCode", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (field != null && (int)field.GetValue(pair.Key) != pair.Value) field.SetValue(pair.Key, pair.Value);
                }
                foreach (var scene in opened.AsEnumerable().Reverse()) if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
                ShaderUtil.allowAsyncCompilation = previousAsync;
                report.originalActiveSceneRestored = SceneManager.GetActiveScene() == originalActive;
                report.originalLoadedScenesRestored = SceneManager.sceneCount == originalScenes.Length && originalScenes.All(s => s.IsValid() && s.isLoaded && s.isDirty == originalDirties[s.handle]);
                foreach (var audit in report.scenes) { audit.hashAfter = Hash(audit.path); audit.unchanged &= audit.hashBefore == audit.hashAfter; }
            }
            report.targetedNpcStyleCount = report.sceneTexts.Count(t => t.targetedNpcStyle);
            report.targetedNpcStylePassed = report.targetedNpcStyleCount >= 2 && report.sceneTexts.Where(t => t.targetedNpcStyle).All(t => t.fontCorrect && t.black && t.noOutline && t.shaderSupported);
            report.titleDarkButtonCount = report.sceneTexts.Count(t => t.titleButtonTarget);
            report.titleDarkButtonsPassed = report.titleDarkButtonCount >= 4 && report.sceneTexts.Where(t => t.titleButtonTarget).All(t => t.titleDarkException);
            report.passed = report.originalActiveSceneRestored && report.originalLoadedScenesRestored && report.scenes.All(s => s.unchanged)
                && report.targetedNpcStylePassed && report.titleDarkButtonsPassed
                && report.images.Count >= 5 && report.images.All(i => i.nonBlank)
                && report.previewTexts.All(t => !t.overflow && string.IsNullOrEmpty(t.missingCharacters))
                && report.previewTexts.Count(t => t.targetedNpcStyle) >= 2
                && report.previewTexts.Where(t => t.targetedNpcStyle).All(t => t.fontCorrect && t.black && t.noOutline && t.shaderSupported)
                && report.outlinePixelProfiles.Count == 6 && report.outlinePixelProfiles.All(p => p.passed)
                && report.blood.shaderSupported && report.blood.noShaderErrors && report.blood.centerTransparent && report.blood.redEdgeVisible;
            Debug.Log(report.passed ? "TYPOGRAPHY_APPEARANCE_PREVIEW_PASS" : "TYPOGRAPHY_APPEARANCE_PREVIEW_CHECK_FAILED: 详情见 typography-preview-report.json");
        }

        private static IEnumerable<T> Components<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));
        private static HashSet<TMP_Text> NpcStyleTargets(Scene scene)
        {
            var targets = new HashSet<TMP_Text>();
            foreach (var view in Components<MonoBehaviour>(scene).Where(b => b != null && b.GetType().FullName == "Perception.UI.NpcDialogueView"))
                foreach (string field in new[] { "_speakerName", "_line" })
                {
                    var target = Reference<TMP_Text>(view, field);
                    if (target != null) targets.Add(target);
                }
            return targets;
        }

        private static void PreviewTitle(Scene source, Request request, Report report)
        {
            var canvases = Components<Canvas>(source).Where(c => c.isRootCanvas).ToArray();
            if (canvases.Length == 0) throw new InvalidOperationException("标题场景没有根 Canvas。");
            foreach (int width in new[] { 1280, 1920 })
            {
                var titleRequest = new Request { outputDirectory = request.outputDirectory, width = width, height = width * 9 / 16 };
                using (var preview = new Preview(titleRequest))
                {
                    foreach (var canvas in canvases) preview.Clone(canvas);
                    preview.Activate();
                    report.images.Add(preview.Capture(width == 1280 ? "01_title.png" : "01_title_1920x1080.png"));
                    AuditVisible(preview, source.path, report);
                }
            }
        }

        private static void PreviewDialogue(Scene source, Request request, Report report)
        {
            var view = Components<MonoBehaviour>(source).Where(b => b != null && b.GetType().FullName == "Perception.UI.NpcDialogueView")
                .OrderByDescending(b => b.enabled && b.gameObject.activeInHierarchy).ThenByDescending(b => Reference<Object>(b, "_flow") != null).FirstOrDefault();
            if (view == null) throw new InvalidOperationException("找不到 NpcDialogueView。");
            var root = Reference<GameObject>(view, "_dialogueRoot");
            var canvas = root.GetComponentInParent<Canvas>(true).rootCanvas;
            using (var preview = new Preview(request))
            {
                preview.Clone(canvas);
                // 保留真正对白框及其祖先，隐藏同 Canvas 的字幕、暂停和密码面板。
                var clonedRoot = preview.Copy(root);
                KeepBranch(preview.Copy(canvas.gameObject).transform, clonedRoot.transform);
                SetAncestorsActive(clonedRoot, preview.Parent.transform);
                foreach (var group in clonedRoot.GetComponentsInParent<CanvasGroup>(true)) { group.alpha = 1f; group.enabled = true; }
                foreach (var group in clonedRoot.GetComponentsInChildren<CanvasGroup>(true)) { group.alpha = 1f; group.enabled = true; }
                var name = preview.Copy(Reference<TMP_Text>(view, "_speakerName"));
                var line = preview.Copy(Reference<TMP_Text>(view, "_line"));
                preview.NpcTargets.Add(name); preview.NpcTargets.Add(line);
                name.text = "歌者"; name.maxVisibleCharacters = int.MaxValue; name.gameObject.SetActive(true);
                line.text = "若道路尽头没有歌声，就不要再深入了。"; line.maxVisibleCharacters = int.MaxValue; line.gameObject.SetActive(true);
                var hint = preview.Copy(Reference<TMP_Text>(view, "_continueHint"));
                if (hint != null) { hint.text = "E / 点击 · 继续"; hint.maxVisibleCharacters = int.MaxValue; hint.gameObject.SetActive(true); }
                foreach (string field in new[] { "_playerPortrait", "_npcPortrait" })
                {
                    var portrait = preview.Copy(Reference<Image>(view, field));
                    if (portrait != null && portrait.sprite != null) { portrait.gameObject.SetActive(true); portrait.preserveAspect = true; portrait.color = field == "_npcPortrait" ? Color.white : new Color(.55f, .55f, .55f, .8f); }
                }
                preview.Activate();
                report.images.Add(preview.Capture("02_npc_dialogue.png"));
                AuditVisible(preview, source.path, report);
            }
        }

        private static void PreviewEnding(Scene source, Request request, Report report)
        {
            var view = Components<MonoBehaviour>(source).FirstOrDefault(b => b != null && b.GetType().FullName == "Perception.Ending.EndingView");
            if (view == null) throw new InvalidOperationException("找不到 EndingView。");
            var menu = Reference<GameObject>(view, "_menu");
            var canvas = menu.GetComponentInParent<Canvas>(true).rootCanvas;
            using (var preview = new Preview(request))
            {
                preview.Clone(canvas);
                var clonedMenu = preview.Copy(menu);
                KeepBranch(preview.Copy(canvas.gameObject).transform, clonedMenu.transform);
                foreach (var button in clonedMenu.GetComponentsInChildren<Button>(true)) button.gameObject.SetActive(false);
                foreach (var panel in ReferenceArray<GameObject>(view, "_actionPanels")) if (panel != null) preview.Copy(panel).SetActive(false);
                foreach (string field in new[] { "_continue", "_abandon" })
                {
                    var button = preview.Copy(Reference<Button>(view, field));
                    SetAncestorsActive(button.gameObject, preview.Parent.transform);
                    button.interactable = true;
                }
                var heading = preview.Copy(Reference<TMP_Text>(view, "_heading"));
                var description = preview.Copy(Reference<TMP_Text>(view, "_description"));
                heading.text = "你还要继续感受这个世界吗？";
                description.text = "保留感官，重试当前阶段；或放弃一种感官，减少一种危险。";
                foreach (var text in new[] { heading, description }) { SetAncestorsActive(text.gameObject, preview.Parent.transform); text.maxVisibleCharacters = int.MaxValue; }
                foreach (var group in clonedMenu.GetComponentsInParent<CanvasGroup>(true)) group.alpha = 1f;
                preview.Activate();
                foreach (var script in preview.Parent.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b != null && b.GetType().FullName == "Perception.Ending.EndingBloodBorder"))
                    script.GetType().GetMethod("ApplyAtTime", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(script, new object[] { 1.75f });
                var flow = preview.Parent.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(b => b != null && b.GetType().FullName == "Perception.Ending.EndingContinueTextFlow");
                if (flow == null) throw new InvalidOperationException("继续感受按钮没有 EndingContinueTextFlow。");
                var apply = flow.GetType().GetMethod("ApplyAtTime", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (apply == null) throw new InvalidOperationException("继续感受缺少可预览的 ApplyAtTime。");
                for (int i = 0; i < 3; i++)
                {
                    apply.Invoke(flow, new object[] { i * 2f });
                    report.images.Add(preview.Capture("03_ending_choice_color" + i + ".png"));
                }
                AuditVisible(preview, source.path, report);
                var blood = preview.Copy(Reference<Button>(view, "_abandon")).GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.material != null && i.material.shader != null && i.material.shader.name == "Perception/UI/EndingBloodEdge");
                if (blood == null) throw new InvalidOperationException("放弃感官按钮缺少边缘血色 Image。");
                PreviewBlood(blood, request, report);
            }
        }

        private static void PreviewBlood(Image actual, Request request, Report report)
        {
            Material material = new Material(actual.material);
            try
            {
                if (material.HasProperty("_FlowTime")) material.SetFloat("_FlowTime", 1.75f);
                if (material.HasProperty("_RectSize")) material.SetVector("_RectSize", new Vector4(request.width * .625f, request.height * .3055f, 0f, 0f));
                report.blood.shader = material.shader.name;
                report.blood.shaderSupported = material.shader.isSupported;
                report.blood.noShaderErrors = !ShaderUtil.ShaderHasError(material.shader);
                using (var preview = new Preview(request, Color.clear))
                {
                    var canvasObject = new GameObject("Blood unit canvas", typeof(RectTransform), typeof(Canvas));
                    canvasObject.transform.SetParent(preview.Parent.transform, false);
                    var canvas = canvasObject.GetComponent<Canvas>(); preview.ConfigureCanvas(canvas);
                    var imageObject = new GameObject("Blood ring only", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    imageObject.transform.SetParent(canvas.transform, false);
                    var image = imageObject.GetComponent<Image>(); image.color = Color.white; image.material = material;
                    var rect = image.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(request.width * .625f, request.height * .3055f);
                    preview.Activate();
                    Texture2D pixels;
                    report.images.Add(preview.Capture("04_blood_edge_only.png", out pixels));
                    try
                    {
                        float center = 0f; int red = 0;
                        for (int y = request.height / 2 - 30; y <= request.height / 2 + 30; y++)
                            for (int x = request.width / 2 - 80; x <= request.width / 2 + 80; x++) center = Mathf.Max(center, pixels.GetPixel(x, y).a);
                        foreach (var pixel in pixels.GetPixels32()) if (pixel.r > 40 && pixel.r > pixel.g * 1.5f && pixel.r > pixel.b * 1.4f && pixel.a > 10) red++;
                        report.blood.maximumCenterAlpha = center; report.blood.centerTransparent = center <= 1f / 255f;
                        report.blood.redPixels = red; report.blood.redEdgeVisible = red > 100;
                    }
                    finally { Object.DestroyImmediate(pixels); }
                }
            }
            finally { Object.DestroyImmediate(material); }
        }

        private static void PreviewOutlinePixels(Request request, Report report)
        {
            var font = Resources.Load<TMP_FontAsset>("UI/SmileySans-Oblique SDF");
            var material = Resources.Load<Material>("UI/SmileySans-PlainBlack");
            if (font == null || material == null) throw new InvalidOperationException("纯黑无描边检查缺少真实得意体字库或共享材质。");
            foreach (int width in new[] { 1280, 1920 })
            {
                var sampleRequest = new Request { outputDirectory = request.outputDirectory, width = width, height = width * 9 / 16 };
                // 白底检查黑字及灰度抗锯齿；无描边标准由真实材质的零宽度参数共同验证。
                using (var preview = new Preview(sampleRequest, Color.white, true))
                {
                    var canvasObject = new GameObject("Plain black glyph unit canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                    canvasObject.transform.SetParent(preview.Parent.transform, false);
                    var canvas = canvasObject.GetComponent<Canvas>(); preview.ConfigureCanvas(canvas);
                    var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = .5f;
                    var labels = new List<TextMeshProUGUI>();
                    float[] sizes = { 24f, 48f, 96f };
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        var host = new GameObject("Actual plain black sample " + sizes[i], typeof(RectTransform));
                        host.transform.SetParent(canvas.transform, false);
                        var label = host.AddComponent<TextMeshProUGUI>(); label.font = font; label.fontSharedMaterial = material;
                        label.color = Color.black; label.text = "口"; label.fontSize = sizes[i]; label.enableAutoSizing = false;
                        label.alignment = TextAlignmentOptions.Center; label.overflowMode = TextOverflowModes.Overflow;
                        label.extraPadding = true; label.raycastTarget = false;
                        var rect = label.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                        rect.sizeDelta = new Vector2(240f, 240f); rect.anchoredPosition = new Vector2((i - 1) * 500f, 0f);
                        labels.Add(label);
                    }
                    preview.Activate();
                    Texture2D pixels;
                    string file = "05_plain_black_pixels_" + width + "x" + sampleRequest.height + ".png";
                    var imageAudit = preview.Capture(file, out pixels);
                    // 三个独立字形的总面积比完整界面小，仍要求真实可见且有抗锯齿色阶。
                    imageAudit.nonBlank = imageAudit.nonBackgroundPixels > 20 && imageAudit.distinctColors > 5;
                    report.images.Add(imageAudit);
                    try
                    {
                        foreach (var label in labels)
                        {
                            Vector2 center = preview.ScreenPosition(label.rectTransform.position);
                            float screenScale = canvas.scaleFactor;
                            var bounds = new RectInt(Mathf.RoundToInt(center.x - 120f * screenScale), Mathf.RoundToInt(center.y - 120f * screenScale), Mathf.RoundToInt(240f * screenScale), Mathf.RoundToInt(240f * screenScale));
                            var measured = MeasurePlainBlack(pixels, bounds);
                            measured.file = file; measured.glyph = label.text; measured.width = sampleRequest.width; measured.height = sampleRequest.height;
                            measured.referenceFontSize = label.fontSize; measured.screenFontSize = label.fontSize * screenScale;
                            measured.configuredPixels = material.HasProperty("_OutlinePixels") ? material.GetFloat("_OutlinePixels") : 0f;
                            measured.configuredWidth = material.HasProperty("_OutlineWidth") ? material.GetFloat("_OutlineWidth") : 0f;
                            measured.passed = Mathf.Approximately(measured.configuredPixels, 0f) && Mathf.Approximately(measured.configuredWidth, 0f)
                                && measured.visibleBlackPixels > 8 && measured.nonNeutralPixels == 0;
                            report.outlinePixelProfiles.Add(measured);
                        }
                    }
                    finally { Object.DestroyImmediate(pixels); }
                }
            }
        }

        private static OutlinePixelAudit MeasurePlainBlack(Texture2D pixels, RectInt bounds)
        {
            bounds.xMin = Mathf.Clamp(bounds.xMin, 0, pixels.width - 1); bounds.xMax = Mathf.Clamp(bounds.xMax, bounds.xMin + 1, pixels.width);
            bounds.yMin = Mathf.Clamp(bounds.yMin, 0, pixels.height - 1); bounds.yMax = Mathf.Clamp(bounds.yMax, bounds.yMin + 1, pixels.height);
            var audit = new OutlinePixelAudit();
            for (int y = bounds.yMin; y < bounds.yMax; y++)
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    Color pixel = pixels.GetPixel(x, y);
                    if (pixel.r < .5f && pixel.g < .5f && pixel.b < .5f) audit.visibleBlackPixels++;
                    if (Mathf.Abs(pixel.r - pixel.g) > .02f || Mathf.Abs(pixel.g - pixel.b) > .02f) audit.nonNeutralPixels++;
                }
            return audit;
        }

        private static TextAudit Audit(TMP_Text text, string scene, bool geometry, bool targetedNpcStyle = false)
        {
            Material material = text.fontSharedMaterial;
            var audit = new TextAudit { scene = scene, path = Hierarchy(text.transform), text = text.text, font = text.font != null ? text.font.name : "null", material = material != null ? material.name : "null", vertexColor = text.color, fontSize = text.fontSize };
            audit.targetedNpcStyle = targetedNpcStyle;
            audit.sevenColorException = text.GetComponentsInParent<MonoBehaviour>(true).Any(b => b != null && b.GetType().FullName == "Perception.Ending.EndingContinueTextFlow");
            audit.faceColor = material != null && material.HasProperty("_FaceColor") ? material.GetColor("_FaceColor") : Color.clear;
            audit.outlineColor = material != null && material.HasProperty("_OutlineColor") ? material.GetColor("_OutlineColor") : Color.clear;
            audit.outlineWidth = material != null && material.HasProperty("_OutlineWidth") ? material.GetFloat("_OutlineWidth") : 0f;
            audit.outlinePixels = material != null && material.HasProperty("_OutlinePixels") ? material.GetFloat("_OutlinePixels") : 0f;
            audit.shader = material != null && material.shader != null ? material.shader.name : "null";
            audit.shaderSupported = material != null && material.shader != null && material.shader.isSupported && !ShaderUtil.ShaderHasError(material.shader);
            audit.fontCorrect = audit.font.StartsWith("SmileySans-Oblique", StringComparison.Ordinal);
            audit.black = IsBlack(text.color) && IsBlack(audit.faceColor);
            string titleLabel = (text.text ?? "").Trim();
            bool titleButton = scene == "Assets/Scenes/Start Scene.unity"
                && new[] { "开始游戏", "继续游戏", "设置", "退出游戏" }.Contains(titleLabel);
            audit.titleButtonTarget = titleButton;
            audit.titleDarkException = titleButton && Mathf.Abs(text.color.r - 31f / 255f) <= .01f
                && Mathf.Abs(text.color.g - 42f / 255f) <= .01f && Mathf.Abs(text.color.b - 45f / 255f) <= .01f
                && text.color.a > .99f && IsWhite(audit.faceColor);
            audit.noOutline = Mathf.Approximately(audit.outlinePixels, 0f) && Mathf.Approximately(audit.outlineWidth, 0f) && audit.outlineColor.a < .01f;
            if (geometry)
            {
                text.ForceMeshUpdate(true, true); audit.overflow = text.isTextOverflowing; audit.characterCount = text.textInfo.characterCount;
                var missing = new HashSet<char>();
                foreach (char character in text.GetParsedText()) if (!char.IsWhiteSpace(character) && !text.font.HasCharacter(character, true, false)) missing.Add(character);
                audit.missingCharacters = new string(missing.ToArray());
            }
            return audit;
        }

        private static void AuditVisible(Preview preview, string source, Report report)
        {
            foreach (var label in preview.Parent.GetComponentsInChildren<TMP_Text>(true)) if (label.gameObject.activeInHierarchy && label.enabled && !string.IsNullOrWhiteSpace(label.text)) report.previewTexts.Add(Audit(label, source, true, preview.NpcTargets.Contains(label)));
        }
        private static bool IsBlack(Color color) => color.r < .01f && color.g < .01f && color.b < .01f && color.a > .99f;
        private static bool IsWhite(Color color) => color.r > .99f && color.g > .99f && color.b > .99f && color.a > .99f;
        private static string Hierarchy(Transform value) => value.parent == null ? value.name : Hierarchy(value.parent) + "/" + value.name;
        private static T Reference<T>(Object owner, string field) where T : Object => (T)new SerializedObject(owner).FindProperty(field).objectReferenceValue;
        private static IEnumerable<T> ReferenceArray<T>(Object owner, string field) where T : Object
        {
            var property = new SerializedObject(owner).FindProperty(field);
            for (int i = 0; i < property.arraySize; i++) yield return (T)property.GetArrayElementAtIndex(i).objectReferenceValue;
        }
        private static void SetAncestorsActive(GameObject value, Transform stop) { for (Transform current = value.transform; current != null && current != stop; current = current.parent) current.gameObject.SetActive(true); }
        private static void KeepBranch(Transform root, Transform branch)
        {
            if (root == branch) return;
            foreach (Transform child in root) { if (branch.IsChildOf(child)) KeepBranch(child, branch); else child.gameObject.SetActive(false); }
        }
        private static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }

        private sealed class Preview : IDisposable
        {
            public readonly GameObject Parent;
            public readonly HashSet<TMP_Text> NpcTargets = new HashSet<TMP_Text>();
            private readonly Scene _scene;
            private readonly Camera _camera;
            private readonly Request _request;
            private readonly Color _background;
            private readonly RenderTexture _target;
            private readonly Dictionary<Object, Object> _copies = new Dictionary<Object, Object>();
            public Preview(Request request, Color? background = null, bool linearBuffer = false)
            {
                _request = request; _background = background ?? new Color(.025f, .028f, .035f, 1f);
                _scene = EditorSceneManager.NewPreviewScene();
                Parent = new GameObject("Isolated typography preview"); SceneManager.MoveGameObjectToScene(Parent, _scene); Parent.SetActive(false);
                var cameraObject = new GameObject("Typography preview camera"); SceneManager.MoveGameObjectToScene(cameraObject, _scene);
                _camera = cameraObject.AddComponent<Camera>(); _camera.scene = _scene; _camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(_scene);
                _camera.orthographic = true; _camera.orthographicSize = 5f; _camera.transform.position = new Vector3(0, 0, -10f); _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = _background; _camera.cullingMask = 1 << PreviewLayer; _camera.aspect = request.width / (float)request.height;
                _camera.nearClipPlane = .01f; _camera.farClipPlane = 100f; _camera.allowHDR = false; _camera.allowMSAA = false;
                _target = new RenderTexture(request.width, request.height, 24, RenderTextureFormat.ARGB32, linearBuffer ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.Default); _target.Create(); _camera.targetTexture = _target;
                var data = cameraObject.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None;
            }
            public void Clone(Canvas source)
            {
                var clone = Object.Instantiate(source.gameObject, Parent.transform, false);
                Map(source.transform, clone.transform);
                foreach (var script in clone.GetComponentsInChildren<MonoBehaviour>(true)) if (script != null && !(script is UnityEngine.EventSystems.UIBehaviour)) script.enabled = false;
                foreach (var audio in clone.GetComponentsInChildren<AudioSource>(true)) { audio.playOnAwake = false; audio.enabled = false; }
                foreach (var video in clone.GetComponentsInChildren<VideoPlayer>(true)) { video.playOnAwake = false; video.enabled = false; }
                foreach (var animator in clone.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var canvas in clone.GetComponentsInChildren<Canvas>(true)) ConfigureCanvas(canvas);
            }
            private void Map(Transform source, Transform clone)
            {
                _copies[source.gameObject] = clone.gameObject; _copies[source] = clone;
                foreach (var component in source.GetComponents<Component>())
                {
                    if (component == null || component is Transform) continue;
                    var sameTypes = source.GetComponents(component.GetType()); int ordinal = Array.IndexOf(sameTypes, component);
                    _copies[component] = clone.GetComponents(component.GetType())[ordinal];
                }
                for (int i = 0; i < source.childCount; i++) Map(source.GetChild(i), clone.GetChild(i));
            }
            public T Copy<T>(T source) where T : Object => source == null ? null : (T)_copies[source];
            public void ConfigureCanvas(Canvas canvas)
            {
                canvas.enabled = true; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _camera; canvas.planeDistance = 1f;
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            }
            public void Activate()
            {
                foreach (var transform in Parent.GetComponentsInChildren<Transform>(true)) transform.gameObject.layer = PreviewLayer;
                Parent.SetActive(true);
            }
            public Vector2 ScreenPosition(Vector3 world) => RectTransformUtility.WorldToScreenPoint(_camera, world);
            public ImageAudit Capture(string file)
            {
                Texture2D pixels; var audit = Capture(file, out pixels); Object.DestroyImmediate(pixels); return audit;
            }
            public ImageAudit Capture(string file, out Texture2D pixels)
            {
                foreach (var label in Parent.GetComponentsInChildren<TMP_Text>(true)) if (label.gameObject.activeInHierarchy) { label.maxVisibleCharacters = int.MaxValue; label.SetAllDirty(); label.ForceMeshUpdate(true); }
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                RenderPipeline.SubmitRenderRequest(_camera, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                var previous = RenderTexture.active;
                pixels = new Texture2D(_request.width, _request.height, TextureFormat.RGBA32, false);
                try { RenderTexture.active = _target; pixels.ReadPixels(new Rect(0, 0, _request.width, _request.height), 0, 0); pixels.Apply(); }
                finally { RenderTexture.active = previous; }
                File.WriteAllBytes(Path.Combine(_request.outputDirectory, file), pixels.EncodeToPNG());
                int visible = 0; var colors = new HashSet<int>(); var background = (Color32)_background;
                foreach (var p in pixels.GetPixels32())
                {
                    if (Math.Abs(p.r - background.r) + Math.Abs(p.g - background.g) + Math.Abs(p.b - background.b) > 18 && p.a > 8) visible++;
                    colors.Add((p.r >> 3) << 10 | (p.g >> 3) << 5 | (p.b >> 3));
                }
                return new ImageAudit { file = file, nonBackgroundPixels = visible, distinctColors = colors.Count, nonBlank = visible > 500 && colors.Count > 5 };
            }
            public void Dispose()
            {
                _camera.targetTexture = null; _target.Release(); Object.DestroyImmediate(_target); EditorSceneManager.ClosePreviewScene(_scene);
            }
        }
    }
}
