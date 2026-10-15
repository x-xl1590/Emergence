#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>一次性编辑期 PNG 接线；没有运行时覆盖器，不修改对话流程。</summary>
    [InitializeOnLoad]
    public static class NpcDialoguePngInstaller
    {
        public const string ScenePath = "Assets/Scenes/GameScenes.unity";
        public const string TexturePath = "Assets/Art/UI/NpcDialoguePanel/NPC_DialoguePanel.png";
        public const string RequestPath = "Assets/Art/UI/NpcDialoguePanel/Install.request.json";
        private const string ExpectedProject = "C:/Users/hecai65647/Documents/GitHub/Emergence";
        private const string Workspace = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261015_NPC对话PNG替换";
        private const string ResultPath = Workspace + "/Validation/NPC-panel-install-result.json";
        private const string FrameName = "Frame Surface PNG约束";
        private const string ArtworkName = "PNG Artwork 原图";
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
        [Serializable] private sealed class PreviewResult
        {
            public int width;
            public int height;
            public string path;
            public bool nameInsideFrame;
            public bool bodyInsideFrame;
            public bool hintInsideFrame;
            public bool nameOverflow;
            public bool bodyOverflow;
            public bool hintOverflow;
            public bool completeNameCharacters;
            public bool completeBodyCharacters;
            public int nameCharacters;
            public int bodyCharacters;
            public float nameFontSize;
            public float bodyFontSize;
            public string error;
        }
        [Serializable] private sealed class Result
        {
            public string requestId;
            public string status = "running";
            public string phase;
            public string utc;
            public string unityVersion;
            public string sceneBeforeCopy;
            public string sceneAfterCopy;
            public bool wasLoaded;
            public bool wasDirty;
            public bool sceneSaved;
            public bool sceneDeltaAllowed;
            public bool runtimeLogicUnchanged;
            public string error;
            public List<long> allowedExistingBlockIds = new List<long>();
            public List<long> changedBlockIds = new List<long>();
            public List<long> addedBlockIds = new List<long>();
            public List<long> deletedBlockIds = new List<long>();
            public List<long> unexpectedChangedBlockIds = new List<long>();
            public List<ObjectSnapshot> originalFields = new List<ObjectSnapshot>();
            public List<PreviewResult> previews = new List<PreviewResult>();
            public List<string> warnings = new List<string>();
        }

        static NpcDialoguePngInstaller()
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

        [MenuItem("Perception/对话/替换NPC对话PNG面板")]
        public static void InstallFromMenu()
        {
            if (_running) return;
            _running = true;
            Run(new Request { requestId = "manual-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") });
        }

        [MenuItem("Perception/对话/导出NPC对话PNG面板预览")]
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
            Scene scene = default(Scene);
            Scene activeBefore = SceneManager.GetActiveScene();
            int undoGroup = -1;
            bool saved = false;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("仅在编辑模式且导入/编译完成后执行；工具不会退出运行模式。");
                string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/');
                if (!string.Equals(project, ExpectedProject, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("本工具只用于指定 Emergence 工程。");
                Directory.CreateDirectory(Workspace + "/Validation");
                Directory.CreateDirectory(Workspace + "/Preview");
                Directory.CreateDirectory(Workspace + "/SceneBackups");
                scene = SceneManager.GetSceneByPath(ScenePath);
                result.wasLoaded = scene.IsValid() && scene.isLoaded;
                if (!result.wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                result.wasDirty = scene.isDirty;
                var view = All<NpcDialogueView>(scene).Single();
                var viewData = new SerializedObject(view);
                var content = Read<GameObject>(viewData, "_dialogueRoot");
                var name = Read<TMP_Text>(viewData, "_speakerName");
                var body = Read<TMP_Text>(viewData, "_line");
                var hint = Read<TMP_Text>(viewData, "_continueHint");
                if (content == null || name == null || body == null || hint == null)
                    throw new InvalidOperationException("当前 NpcDialogueView 缺少真实面板/姓名/正文/提示引用。");
                var panel = name.transform.parent as RectTransform;
                if (panel != null && panel.name == FrameName) panel = panel.parent as RectTransform;
                if (panel == null || !panel.IsChildOf(content.transform))
                    throw new InvalidOperationException("当前姓名不属于实际对话内容，停止猜测替换目标。");

                if (!request.previewOnly)
                {
                    result.phase = "backup-current-memory"; Write(result);
                    string stamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff");
                    result.sceneBeforeCopy = Workspace + "/SceneBackups/GameScenes-before-" + stamp + ".unity";
                    if (!EditorSceneManager.SaveScene(scene, result.sceneBeforeCopy, true))
                        throw new IOException("不能保存当前内存场景副本，未开始修改。");
                    // TMP 资源刷新可能将未显示标签的默认样式缓存由 0 正规化。
                    // 保留其原序列化值，避免无关组件混入这次面板保存。
                    var untouchedStyles = All<TMP_Text>(scene)
                        .Where(label => label != name && label != body && label != hint)
                        .ToDictionary(label => label, label => new SerializedObject(label)
                            .FindProperty("m_TextStyleHashCode").intValue);
                    var oldImage = panel.GetComponent<Image>();
                    if (oldImage == null) throw new InvalidOperationException("实际面板缺少原 Image。");
                    var lines = panel.GetComponentsInChildren<Transform>(true)
                        .Where(t => t.name == "Upper Gold Line 上边线" || t.name == "Lower Gold Line 下边线").ToArray();
                    foreach (Object obj in new Object[] { panel, oldImage, name.rectTransform, name, body.rectTransform, body, hint.rectTransform, hint })
                    {
                        Snapshot(result, obj);
                        result.allowedExistingBlockIds.Add(LocalId(obj));
                    }
                    foreach (var line in lines)
                    {
                        Snapshot(result, line.gameObject);
                        result.allowedExistingBlockIds.Add(LocalId(line.gameObject));
                    }
                    var existingFrame = panel.Find(FrameName);
                    if (existingFrame != null)
                    {
                        foreach (var transform in existingFrame.GetComponentsInChildren<Transform>(true))
                        {
                            result.allowedExistingBlockIds.Add(LocalId(transform.gameObject));
                            foreach (var component in transform.GetComponents<Component>())
                                if (component != null) result.allowedExistingBlockIds.Add(LocalId(component));
                        }
                    }
                    result.phase = "import-png-and-constrain-ugui"; Write(result);
                    Sprite sprite = ImportSprite();
                    Undo.IncrementCurrentGroup();
                    undoGroup = Undo.GetCurrentGroup();
                    Undo.SetCurrentGroupName("NPC 对话原图 PNG 适配");
                    Undo.RecordObjects(new Object[] { panel, oldImage, name, body, hint }, "适配对话 PNG");
                    panel.anchorMin = new Vector2(.06f, .025f);
                    panel.anchorMax = new Vector2(.94f, .43f);
                    panel.anchoredPosition = Vector2.zero;
                    panel.sizeDelta = Vector2.zero;
                    panel.pivot = new Vector2(.5f, .5f);
                    oldImage.enabled = false;
                    foreach (var line in lines) { Undo.RecordObject(line.gameObject, "收起旧金线"); line.gameObject.SetActive(false); }
                    RectTransform frame = Rect(panel, FrameName);
                    Stretch(frame);
                    var fitter = frame.GetComponent<AspectRatioFitter>();
                    if (fitter == null) fitter = Undo.AddComponent<AspectRatioFitter>(frame.gameObject);
                    Undo.RecordObject(fitter, "约束 PNG 比例");
                    fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    fitter.aspectRatio = 1858f / 604f;
                    RectTransform artwork = Rect(frame, ArtworkName);
                    Stretch(artwork);
                    artwork.localScale = new Vector3(-1f, 1f, 1f);
                    var image = artwork.GetComponent<Image>();
                    if (image == null) image = Undo.AddComponent<Image>(artwork.gameObject);
                    Undo.RecordObject(image, "引用用户原 PNG");
                    image.sprite = sprite;
                    image.type = Image.Type.Simple;
                    image.material = null;
                    image.color = Color.white;
                    image.preserveAspect = false;
                    image.raycastTarget = false;
                    artwork.SetAsFirstSibling();
                    Reparent(name.rectTransform, frame);
                    Reparent(body.rectTransform, frame);
                    Reparent(hint.rectTransform, frame);
                    Place(name.rectTransform, new Vector2(.886f, .755f), new Vector2(.977f, .906f));
                    Place(body.rectTransform, new Vector2(.055f, .285f), new Vector2(.945f, .735f));
                    Place(hint.rectTransform, new Vector2(.60f, .18f), new Vector2(.94f, .255f));
                    ConfigureText(name, new Color32(48, 63, 68, 255), 30f, TextAlignmentOptions.Center, false);
                    name.enableAutoSizing = true; name.fontSizeMin = 28f; name.fontSizeMax = 30f;
                    ConfigureText(body, new Color32(48, 63, 68, 255), 34f, TextAlignmentOptions.TopLeft, true);
                    ConfigureText(hint, new Color32(65, 85, 91, 255), 22f, TextAlignmentOptions.Right, false);
                    EditorSceneManager.MarkSceneDirty(scene);
                    foreach (var entry in untouchedStyles)
                    {
                        var data = new SerializedObject(entry.Key);
                        var property = data.FindProperty("m_TextStyleHashCode");
                        if (property.intValue == entry.Value) continue;
                        property.intValue = entry.Value;
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                    result.phase = "verify-scene-delta"; Write(result);
                    result.sceneAfterCopy = Workspace + "/SceneBackups/GameScenes-after-" + stamp + ".unity";
                    if (!EditorSceneManager.SaveScene(scene, result.sceneAfterCopy, true)) throw new IOException("不能保存修改后核对副本。");
                    CompareSceneCopies(result);
                    if (!result.sceneDeltaAllowed)
                        throw new InvalidOperationException("检测到允许视图对象之外的场景变化，已撤销本次接线；详见报告。");
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存正式场景。");
                    saved = true; result.sceneSaved = true; result.runtimeLogicUnchanged = true;
                    Undo.CollapseUndoOperations(undoGroup);
                    if (result.wasDirty) EditorSceneManager.MarkSceneDirty(scene);
                }
                if (request.renderPreview)
                {
                    result.phase = "render-edit-mode-preview"; Write(result);
                    foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720) })
                        result.previews.Add(RenderPreview(content, size.x, size.y));
                    foreach (var preview in result.previews)
                        if (!string.IsNullOrEmpty(preview.error) || preview.nameOverflow || preview.bodyOverflow || preview.hintOverflow ||
                            !preview.completeNameCharacters || !preview.completeBodyCharacters ||
                            !preview.nameInsideFrame || !preview.bodyInsideFrame || !preview.hintInsideFrame)
                            result.warnings.Add("预览需复核：" + preview.width + "×" + preview.height + "，" + preview.error);
                }
                result.status = result.warnings.Count == 0 ? "passed" : "passed-with-preview-warning";
                result.phase = "complete";
                Write(result);
                Debug.Log("NPC_DIALOGUE_PNG_INSTALL_" + result.status.ToUpperInvariant() + "：仅替换真实对话底图和文字约束，姓名右上；原剧情/立绘/输入保持。" );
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

        private static Sprite ImportSprite()
        {
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("PNG 未导入。", TexturePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f;
            importer.spritePivot = new Vector2(.5f, .5f);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
#pragma warning disable 618
            importer.spritesheet = new[] { new SpriteMetaData { name = "NPC_DialoguePanel", rect = new Rect(31, 238, 1858, 604), alignment = (int)SpriteAlignment.Center, pivot = new Vector2(.5f, .5f), border = Vector4.zero } };
#pragma warning restore 618
            foreach (string platform in new[] { "Standalone", "Android", "iPhone", "WebGL" })
            {
                var platformSettings = importer.GetPlatformTextureSettings(platform);
                platformSettings.overridden = false;
                importer.SetPlatformTextureSettings(platformSettings);
            }
            importer.SaveAndReimport();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(TexturePath).OfType<Sprite>().ToArray();
            return sprites.Single(s => s.name == "NPC_DialoguePanel");
        }

        private static void ConfigureText(TMP_Text text, Color color, float size, TextAlignmentOptions alignment, bool wrap)
        {
            text.color = color; text.fontSize = size; text.enableAutoSizing = false;
            text.alignment = alignment; text.enableWordWrapping = wrap;
            text.overflowMode = TextOverflowModes.Overflow; text.margin = Vector4.zero;
            text.raycastTarget = false;
            EditorUtility.SetDirty(text);
        }

        private static RectTransform Rect(Transform parent, string name)
        {
            var found = parent.Find(name) as RectTransform;
            if (found != null) { Undo.RecordObject(found, "适配 PNG 约束"); return found; }
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(go, "创建标准 UGUI PNG 层");
            var rect = (RectTransform)go.transform;
            Undo.SetTransformParent(rect, parent, "放置 PNG 层");
            rect.localRotation = Quaternion.identity; rect.localScale = Vector3.one;
            return rect;
        }

        private static void Reparent(RectTransform rect, RectTransform parent)
        {
            Undo.RecordObject(rect, "约束原 TMP");
            if (rect.parent != parent) Undo.SetTransformParent(rect, parent, "保留原 TMP 引用");
            rect.localRotation = Quaternion.identity; rect.localScale = Vector3.one;
        }
        private static void Stretch(RectTransform rect) => Place(rect, Vector2.zero, Vector2.one);
        private static void Place(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min; rect.anchorMax = max;
            rect.anchoredPosition = Vector2.zero; rect.sizeDelta = Vector2.zero; rect.pivot = new Vector2(.5f, .5f);
        }
        private static T Read<T>(SerializedObject data, string name) where T : Object
        {
            var property = data.FindProperty(name);
            if (property == null) throw new MissingFieldException(name);
            return property.objectReferenceValue as T;
        }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static long LocalId(Object obj) => unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(obj).targetObjectId);
        private static void Snapshot(Result result, Object obj) => result.originalFields.Add(new ObjectSnapshot { name = obj.name, type = obj.GetType().FullName, fileId = LocalId(obj), editorJson = EditorJsonUtility.ToJson(obj, true) });
        private static void Write(Result result)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ResultPath));
            File.WriteAllText(ResultPath, JsonUtility.ToJson(result, true), new UTF8Encoding(false));
        }

        private static Dictionary<long, string> BlockHashes(string path)
        {
            var values = new Dictionary<long, string>();
            long id = long.MinValue;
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
            var before = BlockHashes(result.sceneBeforeCopy);
            var after = BlockHashes(result.sceneAfterCopy);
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
            result.sceneDeltaAllowed = result.deletedBlockIds.Count == 0 && result.unexpectedChangedBlockIds.Count == 0;
        }

        private static PreviewResult RenderPreview(GameObject original, int width, int height)
        {
            var result = new PreviewResult { width = width, height = height, path = Workspace + "/Preview/NPC-dialogue-" + width + "x" + height + ".png" };
            GameObject cameraObject = null, canvasObject = null, clone = null;
            RenderTexture renderTexture = null;
            Texture2D image = null;
            var oldActive = RenderTexture.active;
            try
            {
                cameraObject = new GameObject("NPC PNG Preview Camera 临时", typeof(Camera));
                cameraObject.hideFlags = HideFlags.HideAndDontSave;
                var camera = cameraObject.GetComponent<Camera>();
                camera.transform.position = new Vector3(0, 0, -10);
                camera.orthographic = true; camera.orthographicSize = 5;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(216, 229, 233, 255);
                camera.cullingMask = 1 << 31;
                camera.nearClipPlane = .1f; camera.farClipPlane = 100f;
                renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                renderTexture.Create(); camera.targetTexture = renderTexture;
                canvasObject = new GameObject("NPC PNG Preview Canvas 临时", typeof(RectTransform), typeof(Canvas));
                canvasObject.hideFlags = HideFlags.HideAndDontSave;
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera;
                canvas.planeDistance = 1f; canvas.sortingOrder = 32760; canvas.scaleFactor = width / 1920f;
                clone = Object.Instantiate(original, canvasObject.transform, false);
                clone.name = "Preview only 不保存"; clone.hideFlags = HideFlags.HideAndDontSave;
                foreach (var transform in clone.GetComponentsInChildren<Transform>(true)) transform.gameObject.layer = 31;
                canvasObject.layer = 31;
                clone.SetActive(true);
                var cloneRect = clone.GetComponent<RectTransform>(); Stretch(cloneRect); cloneRect.localScale = Vector3.one;
                foreach (var group in clone.GetComponentsInChildren<CanvasGroup>(true)) { group.alpha = 1; group.interactable = false; group.blocksRaycasts = false; }
                var texts = clone.GetComponentsInChildren<TMP_Text>(true);
                var name = texts.Single(t => t.name == "Speaker Name 说话人");
                var body = texts.Single(t => t.name == "Dialogue Text 台词");
                var hint = texts.Single(t => t.name == "Continue Hint 继续提示");
                name.text = "歌者";
                body.text = "（不能相信他的话，他身后是熟悉的气味，并且通向了左边，这只狐狸又在骗我）";
                hint.text = "E / 点击 · 继续";
                foreach (var text in texts) { text.maxVisibleCharacters = int.MaxValue; text.gameObject.SetActive(true); }
                Canvas.ForceUpdateCanvases();
                var frame = name.rectTransform.parent as RectTransform;
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
                Canvas.ForceUpdateCanvases();
                foreach (var text in texts) text.ForceMeshUpdate(true, true);
                result.nameInsideFrame = Inside(name.rectTransform, frame);
                result.bodyInsideFrame = Inside(body.rectTransform, frame);
                result.hintInsideFrame = Inside(hint.rectTransform, frame);
                result.nameOverflow = name.isTextOverflowing; result.bodyOverflow = body.isTextOverflowing; result.hintOverflow = hint.isTextOverflowing;
                result.nameCharacters = name.textInfo.characterCount; result.bodyCharacters = body.textInfo.characterCount;
                result.completeNameCharacters = name.textInfo.characterCount == name.text.Length;
                result.completeBodyCharacters = body.textInfo.characterCount == body.text.Length;
                result.nameFontSize = name.fontSize; result.bodyFontSize = body.fontSize;
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    var renderRequest = new UniversalRenderPipeline.SingleCameraRequest { destination = renderTexture };
                    if (!RenderPipeline.SupportsRenderRequest(camera, renderRequest))
                        throw new NotSupportedException("当前渲染管线不支持单相机离线预览；正式 UGUI 接线已保存。");
                    RenderPipeline.SubmitRenderRequest(camera, renderRequest);
                }
                else camera.Render();
                RenderTexture.active = renderTexture;
                image = new Texture2D(width, height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                File.WriteAllBytes(result.path, image.EncodeToPNG());
            }
            catch (Exception exception) { result.error = exception.ToString(); }
            finally
            {
                RenderTexture.active = oldActive;
                if (image != null) Object.DestroyImmediate(image);
                if (clone != null) Object.DestroyImmediate(clone);
                if (canvasObject != null) Object.DestroyImmediate(canvasObject);
                if (cameraObject != null) Object.DestroyImmediate(cameraObject);
                if (renderTexture != null) { renderTexture.Release(); Object.DestroyImmediate(renderTexture); }
            }
            return result;
        }
        private static bool Inside(RectTransform rect, RectTransform frame)
        {
            if (frame == null) return false;
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Rect bounds = frame.rect;
            foreach (var point in corners)
            {
                Vector3 local = frame.InverseTransformPoint(point);
                if (local.x < bounds.xMin - 1f || local.x > bounds.xMax + 1f || local.y < bounds.yMin - 1f || local.y > bounds.yMax + 1f) return false;
            }
            return true;
        }
    }
}
#endif
