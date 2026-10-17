#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在编辑期把封面四个原生按钮接到用户 PNG；不增加运行时控制器。</summary>
    [InitializeOnLoad]
    public static class TitleButtonPngInstaller
    {
        public const string ScenePath = "Assets/Scenes/Start Scene.unity";
        public const string NormalPath = "Assets/Art/UI/TitleButtons/TitleButton_Normal.png";
        public const string PressedPath = "Assets/Art/UI/TitleButtons/TitleButton_Pressed.png";
        public const string RequestPath = "Assets/Art/UI/TitleButtons/Install.request.json";
        private const string ExpectedProject = "C:/Users/hecai65647/Documents/GitHub/Emergence";
        private const string Workspace = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261015_封面按钮PNG替换";
        private const string ResultPath = Workspace + "/Validation/Title-button-install-result.json";
        private static readonly string[] Names = { "StartButton", "ContinueButton", "SettingButton", "ExitButton" };
        private static readonly string[] Methods = { "NewGame", "ContinueGame", "OpenSettings", "QuitGame" };
        private static readonly Color32 TextColor = new Color32(31, 42, 45, 255);
        private static bool _running;
        private static double _nextCheck;

        [Serializable] private sealed class Request
        {
            public string requestId;
            public bool previewOnly;
            public bool renderPreview = true;
        }
        [Serializable] private sealed class ObjectSnapshot
        {
            public string name;
            public string type;
            public long fileId;
            public string editorJson;
        }
        [Serializable] private sealed class ButtonResult
        {
            public string name;
            public string text;
            public string font;
            public long rectFileId;
            public long imageFileId;
            public long buttonFileId;
            public long labelFileId;
            public Vector2 center;
            public Vector2 beforeSize;
            public Vector2 afterSize;
            public bool clickAndNavigationUnchanged;
            public bool textAndFontAndLabelRectUnchanged;
            public string normalSprite;
            public string pressedSprite;
            public int onClickCount;
        }
        [Serializable] private sealed class LabelResult
        {
            public bool usesLettering;
            public string button;
            public string text;
            public float fontSize;
            public bool overflow;
            public int characters;
            public bool allCharactersPresent;
            public Vector4 margins;
            public bool insideButton;
        }
        [Serializable] private sealed class PreviewResult
        {
            public int width;
            public int height;
            public string state;
            public string path;
            public bool pressedSpriteVerified;
            public bool releasedSpriteVerified;
            public int functionalTextCharacters;
            public List<LabelResult> labels = new List<LabelResult>();
            public string error;
        }
        [Serializable] private sealed class Result
        {
            public string requestId;
            public string status = "running";
            public string phase;
            public string utc;
            public string unityVersion;
            public bool wasLoaded;
            public bool wasDirty;
            public bool sceneSaved;
            public bool sceneDeltaAllowed;
            public bool runtimeLogicUnchanged;
            public string sceneBeforeCopy;
            public string sceneAfterCopy;
            public string normalTextureSha256Before;
            public string normalTextureSha256After;
            public string pressedTextureSha256Before;
            public string pressedTextureSha256After;
            public bool pngBytesUnchanged;
            public List<long> allowedExistingBlockIds = new List<long>();
            public List<long> changedBlockIds = new List<long>();
            public List<long> addedBlockIds = new List<long>();
            public List<long> deletedBlockIds = new List<long>();
            public List<long> unexpectedChangedBlockIds = new List<long>();
            public List<ObjectSnapshot> originalFields = new List<ObjectSnapshot>();
            public List<ButtonResult> buttons = new List<ButtonResult>();
            public List<PreviewResult> previews = new List<PreviewResult>();
            public List<string> warnings = new List<string>();
            public string error;
        }
        private sealed class Targets
        {
            public Button button;
            public Image image;
            public RectTransform rect;
            public TMP_Text label;
            public string originalButtonFlow;
            public string originalLabelLayout;
        }

        static TitleButtonPngInstaller()
        {
            _nextCheck = EditorApplication.timeSinceStartup + 3d;
            EditorApplication.update += CheckRequest;
        }
        private static void CheckRequest()
        {
            if (_running || EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + 2d;
            if (!File.Exists(RequestPath) || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            Request request;
            try
            {
                request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8));
                if (request == null || string.IsNullOrWhiteSpace(request.requestId)) return;
                if (File.Exists(ResultPath))
                {
                    var previous = JsonUtility.FromJson<Result>(File.ReadAllText(ResultPath, Encoding.UTF8));
                    if (previous != null && previous.requestId == request.requestId && previous.status != "running") return;
                }
            }
            catch (Exception exception) { Debug.LogException(exception); return; }
            _running = true;
            EditorApplication.delayCall += () => Run(request);
        }

        [MenuItem("Perception/封面/替换四个按钮PNG")]
        public static void InstallFromMenu()
        {
            if (_running) return;
            _running = true;
            Run(new Request { requestId = "manual-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") });
        }
        [MenuItem("Perception/封面/导出按钮常态和按下态预览")]
        public static void RenderPreviewsFromMenu()
        {
            if (_running) return;
            _running = true;
            Run(new Request { requestId = "preview-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff"), previewOnly = true });
        }
        public static void RunBatch()
        {
            _running = true;
            Run(new Request { requestId = "batch-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") });
            var result = JsonUtility.FromJson<Result>(File.ReadAllText(ResultPath, Encoding.UTF8));
            if (Application.isBatchMode) EditorApplication.Exit(result.status == "passed" ? 0 : 1);
        }

        private static void Run(Request request)
        {
            var result = new Result { requestId = request.requestId, utc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion };
            var activeBefore = SceneManager.GetActiveScene();
            Scene scene = default(Scene);
            int undoGroup = -1;
            bool saved = false;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("仅在编辑模式、资源导入和编译完成后接线。");
                string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/');
                if (!string.Equals(project, ExpectedProject, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("本工具只操作指定 Emergence 工程。");
                Directory.CreateDirectory(Workspace + "/Validation");
                Directory.CreateDirectory(Workspace + "/Preview");
                Directory.CreateDirectory(Workspace + "/SceneBackups");
                scene = SceneManager.GetSceneByPath(ScenePath);
                result.wasLoaded = scene.IsValid() && scene.isLoaded;
                if (!result.wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                result.wasDirty = scene.isDirty;
                var canvas = scene.GetRootGameObjects().Single(g => g.name == "UI").GetComponent<Canvas>();
                if (canvas == null || !canvas.isRootCanvas) throw new InvalidOperationException("标题原始根 Canvas 未找到。");
                Targets[] targets = FindTargets(canvas);
                var targetLabels = new HashSet<TMP_Text>(targets.Select(t => t.label));
                var untouchedStyles = All<TMP_Text>(scene).Where(t => !targetLabels.Contains(t)).ToDictionary(
                    t => t, t => new SerializedObject(t).FindProperty("m_TextStyleHashCode").intValue);
                if (!request.previewOnly)
                {
                    string stamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff");
                    result.phase = "backup-current-title-memory"; Write(result);
                    RestoreStyles(untouchedStyles);
                    result.sceneBeforeCopy = Workspace + "/SceneBackups/Start-Scene-before-" + stamp + ".unity";
                    if (!EditorSceneManager.SaveScene(scene, result.sceneBeforeCopy, true))
                        throw new IOException("不能备份当前内存标题场景，未开始改动。");
                    foreach (var target in targets)
                    {
                        foreach (Object obj in new Object[] { target.rect, target.image, target.button, target.label })
                        {
                            result.allowedExistingBlockIds.Add(LocalId(obj));
                            result.originalFields.Add(new ObjectSnapshot { name = obj.name, type = obj.GetType().FullName,
                                fileId = LocalId(obj), editorJson = EditorJsonUtility.ToJson(obj, true) });
                        }
                        result.buttons.Add(new ButtonResult { name = target.button.name, text = target.label.text,
                            font = target.label.font.name, rectFileId = LocalId(target.rect), imageFileId = LocalId(target.image),
                            buttonFileId = LocalId(target.button), labelFileId = LocalId(target.label),
                            center = target.rect.anchoredPosition, beforeSize = target.rect.sizeDelta,
                            onClickCount = target.button.onClick.GetPersistentEventCount() });
                    }
                    result.phase = "import-original-png-slices"; Write(result);
                    result.normalTextureSha256Before = FileHash(NormalPath);
                    result.pressedTextureSha256Before = FileHash(PressedPath);
                    Sprite normal = ImportSprite(NormalPath, "TitleButton_Normal");
                    Sprite pressed = ImportSprite(PressedPath, "TitleButton_Pressed");
                    result.normalTextureSha256After = FileHash(NormalPath);
                    result.pressedTextureSha256After = FileHash(PressedPath);
                    result.pngBytesUnchanged = result.normalTextureSha256Before == result.normalTextureSha256After &&
                        result.pressedTextureSha256Before == result.pressedTextureSha256After;
                    if (!result.pngBytesUnchanged) throw new IOException("PNG 原始字节发生变化，停止接线。");

                    Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup();
                    Undo.SetCurrentGroupName("封面四按钮 PNG 常态/按下态替换");
                    for (int i = 0; i < targets.Length; i++)
                    {
                        var target = targets[i];
                        Undo.RecordObjects(new Object[] { target.rect, target.image, target.button, target.label }, "封面按钮原图适配");
                        Vector2 size = target.rect.sizeDelta; size.y = 86.3f; target.rect.sizeDelta = size;
                        target.image.sprite = normal; target.image.overrideSprite = null;
                        target.image.type = Image.Type.Simple; target.image.preserveAspect = true;
                        target.image.material = null; target.image.color = Color.white;
                        target.button.transition = Selectable.Transition.SpriteSwap;
                        target.button.spriteState = new SpriteState { highlightedSprite = normal, selectedSprite = normal,
                            disabledSprite = normal, pressedSprite = pressed };
                        target.label.color = TextColor;
                        foreach (Object obj in new Object[] { target.rect, target.image, target.button, target.label }) EditorUtility.SetDirty(obj);
                        var entry = result.buttons[i];
                        entry.afterSize = target.rect.sizeDelta;
                        entry.normalSprite = AssetDatabase.GetAssetPath(target.image.sprite);
                        entry.pressedSprite = AssetDatabase.GetAssetPath(target.button.spriteState.pressedSprite);
                        entry.clickAndNavigationUnchanged = target.originalButtonFlow == ButtonFlow(target.button);
                        entry.textAndFontAndLabelRectUnchanged = target.originalLabelLayout == LabelLayout(target.label);
                        if (!entry.clickAndNavigationUnchanged || !entry.textAndFontAndLabelRectUnchanged)
                            throw new InvalidOperationException("封面原点击流程或字体/文字/布局发生意外变化：" + target.button.name);
                    }
                    // 这里不强制刷新真实 Canvas：保存前保持非目标 TMP 缓存的原序列化状态。
                    EditorSceneManager.MarkSceneDirty(scene);
                    RestoreStyles(untouchedStyles);
                    result.phase = "verify-only-sixteen-target-blocks"; Write(result);
                    result.sceneAfterCopy = Workspace + "/SceneBackups/Start-Scene-after-" + stamp + ".unity";
                    if (!EditorSceneManager.SaveScene(scene, result.sceneAfterCopy, true)) throw new IOException("不能保存修改后核对副本。");
                    CompareSceneCopies(result);
                    if (!result.sceneDeltaAllowed)
                        throw new InvalidOperationException("检测到四个按钮之外的场景变化，已撤销本次接线；详见报告。");
                    RestoreStyles(untouchedStyles);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("正式标题场景未能保存。");
                    saved = true; result.sceneSaved = true; result.runtimeLogicUnchanged = true;
                    Undo.CollapseUndoOperations(undoGroup);
                    if (result.wasDirty) EditorSceneManager.MarkSceneDirty(scene);
                }
                if (request.renderPreview)
                {
                    result.phase = "render-original-canvas-without-playing"; Write(result);
                    result.previews.Add(RenderPreview(canvas, 1920, 1080, false));
                    result.previews.Add(RenderPreview(canvas, 1280, 720, false));
                    result.previews.Add(RenderPreview(canvas, 1280, 720, true));
                    foreach (var preview in result.previews)
                    {
                        if (!string.IsNullOrEmpty(preview.error) || preview.labels.Any(l => l.overflow || !l.insideButton || !l.allCharactersPresent) ||
                            (preview.state == "pressed" && (!preview.pressedSpriteVerified || !preview.releasedSpriteVerified)))
                            result.warnings.Add("预览需核对：" + preview.width + "×" + preview.height + " " + preview.state + " " + preview.error);
                    }
                }
                result.status = result.warnings.Count == 0 ? "passed" : "passed-with-preview-warning";
                result.phase = "complete"; Write(result);
                Debug.Log("TITLE_BUTTON_PNG_INSTALL_" + result.status.ToUpperInvariant() + "：封面四按钮蓝色常态、灰色按下态；原背景、字体、点击和存档逻辑保持。报告：" + ResultPath);
            }
            catch (Exception exception)
            {
                if (!saved && undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
                result.status = "failed"; result.error = exception.ToString(); Write(result); Debug.LogException(exception);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded && result.wasDirty) EditorSceneManager.MarkSceneDirty(scene);
                if (!result.wasLoaded && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (activeBefore.IsValid() && activeBefore.isLoaded) SceneManager.SetActiveScene(activeBefore);
                _running = false;
            }
        }

        private static Targets[] FindTargets(Canvas canvas)
        {
            var targets = new Targets[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                Transform child = canvas.transform.Find("Panel/" + Names[i]);
                if (child == null) throw new MissingReferenceException("缺少原始标题按钮：" + Names[i]);
                var button = child.GetComponent<Button>(); var image = child.GetComponent<Image>();
                var label = child.Find("Menu Label").GetComponent<TMP_Text>();
                if (button == null || image == null || label == null || button.targetGraphic != image)
                    throw new InvalidOperationException("原按钮/Image/TMP 接线异常：" + Names[i]);
                if (button.onClick.GetPersistentEventCount() != 1 || button.onClick.GetPersistentMethodName(0) != Methods[i])
                    throw new InvalidOperationException("标题按钮点击回调已变化，停止猜测：" + Names[i]);
                targets[i] = new Targets { button = button, image = image, rect = child.GetComponent<RectTransform>(),
                    label = label, originalButtonFlow = ButtonFlow(button), originalLabelLayout = LabelLayout(label) };
            }
            return targets;
        }
        private static string ButtonFlow(Button button)
        {
            var data = new SerializedObject(button);
            return data.FindProperty("m_OnClick").FindPropertyRelative("m_PersistentCalls").FindPropertyRelative("m_Calls").arraySize + "|" +
                EditorJsonUtility.ToJson(button).Split(new[] { "\"m_OnClick\":" }, StringSplitOptions.None).Last() + "|" +
                JsonUtility.ToJson(button.navigation) + "|" + button.interactable + "|" + LocalId(button.targetGraphic);
        }
        private static string LabelLayout(TMP_Text label)
        {
            return label.text + "|" + LocalId(label.font) + "|" + LocalId(label.fontSharedMaterial) + "|" + label.fontSize + "|" +
                label.fontStyle + "|" + label.fontWeight + "|" + label.enableAutoSizing + "|" + label.margin + "|" +
                EditorJsonUtility.ToJson(label.rectTransform);
        }
        private static void RestoreStyles(Dictionary<TMP_Text, int> styles)
        {
            foreach (var entry in styles)
            {
                var data = new SerializedObject(entry.Key); var property = data.FindProperty("m_TextStyleHashCode");
                if (property.intValue == entry.Value) continue;
                property.intValue = entry.Value; data.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        private static Sprite ImportSprite(string path, string name)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("用户 PNG 尚未导入。", path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f; importer.spritePivot = new Vector2(.5f, .5f);
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
#pragma warning disable 618
            importer.spritesheet = new[] { new SpriteMetaData { name = name, rect = new Rect(485, 392, 950, 296),
                alignment = (int)SpriteAlignment.Center, pivot = new Vector2(.5f, .5f), border = Vector4.zero } };
#pragma warning restore 618
            foreach (string platform in new[] { "Standalone", "Android", "iPhone", "WebGL" })
            {
                var value = importer.GetPlatformTextureSettings(platform); value.overridden = false; importer.SetPlatformTextureSettings(value);
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == name);
        }
        private static T[] All<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        }
        private static long LocalId(Object obj)
        {
            return obj == null ? 0L : unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(obj).targetObjectId);
        }
        private static string FileHash(string path)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        private static void Write(Result result)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ResultPath));
            File.WriteAllText(ResultPath, JsonUtility.ToJson(result, true), new UTF8Encoding(false));
        }
        private static Dictionary<long, string> BlockHashes(string path)
        {
            var values = new Dictionary<long, string>(); long id = long.MinValue;
            using (var sha = SHA256.Create())
            using (var reader = new StreamReader(path, Encoding.UTF8, true))
            {
                var buffer = new StringBuilder();
                Action flush = () => { if (id != long.MinValue) values.Add(id, Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(buffer.ToString())))); buffer.Length = 0; };
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var match = Regex.Match(line, @"^--- !u!\d+ &(-?\d+)");
                    if (match.Success) { flush(); id = long.Parse(match.Groups[1].Value); }
                    buffer.AppendLine(line);
                }
                flush();
            }
            return values;
        }
        private static void CompareSceneCopies(Result result)
        {
            var before = BlockHashes(result.sceneBeforeCopy); var after = BlockHashes(result.sceneAfterCopy);
            var allowed = new HashSet<long>(result.allowedExistingBlockIds);
            foreach (var entry in before)
            {
                if (!after.ContainsKey(entry.Key)) result.deletedBlockIds.Add(entry.Key);
                else if (after[entry.Key] != entry.Value)
                {
                    result.changedBlockIds.Add(entry.Key);
                    if (!allowed.Contains(entry.Key)) result.unexpectedChangedBlockIds.Add(entry.Key);
                }
            }
            foreach (long id in after.Keys) if (!before.ContainsKey(id)) result.addedBlockIds.Add(id);
            result.sceneDeltaAllowed = result.deletedBlockIds.Count == 0 && result.addedBlockIds.Count == 0 && result.unexpectedChangedBlockIds.Count == 0;
        }

        private static PreviewResult RenderPreview(Canvas original, int width, int height, bool pressed)
        {
            var result = new PreviewResult { width = width, height = height, state = pressed ? "pressed" : "normal",
                path = Workspace + "/Preview/Title-" + width + "x" + height + (pressed ? "-pressed" : "-normal") + ".png" };
            GameObject cameraObject = null, clone = null;
            RenderTexture texture = null; Texture2D image = null;
            var oldActive = RenderTexture.active;
            try
            {
                cameraObject = new GameObject("Title Preview Camera 临时", typeof(Camera));
                cameraObject.hideFlags = HideFlags.HideAndDontSave;
                var camera = cameraObject.GetComponent<Camera>();
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.orthographic = true; camera.orthographicSize = 5f;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << 31; camera.nearClipPlane = .1f; camera.farClipPlane = 100f;
                texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                texture.Create(); camera.targetTexture = texture;
                clone = Object.Instantiate(original.gameObject);
                clone.name = "Title PNG Preview Canvas 不保存"; clone.hideFlags = HideFlags.HideAndDontSave;
                foreach (var transform in clone.GetComponentsInChildren<Transform>(true))
                {
                    transform.gameObject.layer = 31; transform.gameObject.hideFlags = HideFlags.HideAndDontSave;
                }
                foreach (var scaler in clone.GetComponentsInChildren<CanvasScaler>(true)) scaler.enabled = false;
                foreach (var raycaster in clone.GetComponentsInChildren<GraphicRaycaster>(true)) raycaster.enabled = false;
                var canvas = clone.GetComponent<Canvas>();
                canvas.enabled = true; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera;
                canvas.planeDistance = 1f; canvas.sortingOrder = 32760; canvas.scaleFactor = width / 1920f;
                clone.SetActive(true);
                var cloneTargets = FindTargets(canvas);
                // 只在临时副本模拟指针态，避免真实 EventSystem 把键盘焦点移到预览按钮。
                foreach (var target in cloneTargets)
                {
                    var navigation = target.button.navigation; navigation.mode = Navigation.Mode.None;
                    target.button.navigation = navigation;
                }
                foreach (var group in clone.GetComponentsInChildren<CanvasGroup>(true))
                {
                    group.alpha = 1f; group.interactable = true; group.blocksRaycasts = false;
                }
                var start = cloneTargets[0].button;
                var eventData = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                if (pressed) { start.OnPointerEnter(eventData); start.OnPointerDown(eventData); }
                result.pressedSpriteVerified = !pressed || start.image.overrideSprite == start.spriteState.pressedSprite;
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvas.GetComponent<RectTransform>());
                Canvas.ForceUpdateCanvases();
                foreach (var target in cloneTargets)
                {
                    // 新字图已经接管显示时，不强制生成隐藏 TMP 的 mesh/textInfo。
                    var lettering = target.button.GetComponentsInChildren<Image>(false).FirstOrDefault(candidate =>
                        candidate != target.image && candidate.isActiveAndEnabled &&
                        candidate.name.EndsWith(" Lettering", StringComparison.Ordinal));
                    if (lettering != null)
                    {
                        bool spriteValid = lettering.sprite != null && lettering.sprite.rect.width > 0f && lettering.sprite.rect.height > 0f;
                        result.labels.Add(new LabelResult { usesLettering = true, button = target.button.name, text = target.label.text,
                            fontSize = target.label.fontSize, overflow = !spriteValid, characters = target.label.text.Length,
                            allCharactersPresent = spriteValid, margins = Vector4.zero,
                            insideButton = Inside(lettering.rectTransform, target.rect) });
                        continue;
                    }
                    target.label.ForceMeshUpdate(true, true);
                    result.labels.Add(new LabelResult { button = target.button.name, text = target.label.text,
                        fontSize = target.label.fontSize, overflow = target.label.isTextOverflowing,
                        characters = target.label.textInfo.characterCount,
                        allCharactersPresent = target.label.textInfo.characterCount == target.label.text.Length,
                        margins = target.label.margin, insideButton = Inside(target.label.rectTransform, target.rect) });
                }
                result.functionalTextCharacters = clone.GetComponentsInChildren<TMP_Text>(false).Where(t => t.enabled).Sum(t => t.text.Length)
                    + result.labels.Where(label => label.usesLettering).Sum(label => label.characters);
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    var renderRequest = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
                    if (!RenderPipeline.SupportsRenderRequest(camera, renderRequest)) throw new NotSupportedException("当前 URP 不支持编辑期单相机预览。");
                    RenderPipeline.SubmitRenderRequest(camera, renderRequest);
                }
                else camera.Render();
                RenderTexture.active = texture;
                image = new Texture2D(width, height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                File.WriteAllBytes(result.path, image.EncodeToPNG());
                if (pressed)
                {
                    start.OnPointerUp(eventData);
                    result.releasedSpriteVerified = start.image.overrideSprite == start.image.sprite && start.image.sprite == start.spriteState.highlightedSprite;
                }
                else result.releasedSpriteVerified = true;
            }
            catch (Exception exception) { result.error = exception.ToString(); }
            finally
            {
                RenderTexture.active = oldActive;
                if (image != null) Object.DestroyImmediate(image);
                if (clone != null) Object.DestroyImmediate(clone);
                if (cameraObject != null) Object.DestroyImmediate(cameraObject);
                if (texture != null) { texture.Release(); Object.DestroyImmediate(texture); }
            }
            return result;
        }
        private static bool Inside(RectTransform rect, RectTransform bounds)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners); Rect area = bounds.rect;
            foreach (var point in corners)
            {
                Vector3 local = bounds.InverseTransformPoint(point);
                if (local.x < area.xMin - 1f || local.x > area.xMax + 1f || local.y < area.yMin - 1f || local.y > area.yMax + 1f) return false;
            }
            return true;
        }
    }
}
#endif
