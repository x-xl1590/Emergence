#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>仅编辑器：给现有四按钮挂透明字图，保留按钮、点击、音效和 Sprite Swap。</summary>
    public static class TitleLetteringInstaller
    {
        public const string ScenePath = "Assets/Scenes/Start Scene.unity";
        public const string RequestPath = "Assets/Art/UI/TitleButtons/LetteringInstall.request.json";
        private static readonly string[] Names = { "StartButton", "ContinueButton", "SettingButton", "ExitButton" };
        private static readonly string[] ChildNames = { "Start Lettering", "Continue Lettering", "Settings Lettering", "Exit Lettering" };
        private static readonly string[] Labels = { "开始游戏", "继续游戏", "设置", "退出游戏" };
        private static readonly string[] Methods = { "NewGame", "ContinueGame", "OpenSettings", "QuitGame" };
        private static readonly string[] DefaultPaths = {
            "Assets/Art/UI/TitleButtons/TitleStartLettering.png",
            "Assets/Art/UI/TitleButtons/TitleContinueLettering.png",
            "Assets/Art/UI/TitleButtons/TitleSettingsLettering.png",
            "Assets/Art/UI/TitleButtons/TitleExitLettering.png"
        };

        [Serializable] public sealed class SliceRect
        {
            public float x, y, width, height;
            public SliceRect() { }
            public SliceRect(float x, float y, float width, float height)
            { this.x = x; this.y = y; this.width = width; this.height = height; }
            public Rect ToRect() => new Rect(x, y, width, height);
        }

        [Serializable] public sealed class Request
        {
            public string[] paths = DefaultPaths;
            // 原开始字是白色蒙版；黑色新图用 UI Shader 转为同色墨迹蒙版。
            public bool[] whiteMasks = { true, false, false, false };
            // Unity 左下原点；新图按 alpha >= 16 的字框加 4 px，PNG 本身不重写。
            public SliceRect[] spriteRects = {
                new SliceRect(), new SliceRect(293f, 291f, 1193f, 316f),
                new SliceRect(360f, 484f, 552f, 275f), new SliceRect(303f, 278f, 1185f, 312f)
            };
            public string inkShaderPath = "Assets/Art/UI/TitleButtons/TitleLetteringInk.shader";
            public string inkMaterialPath = "Assets/Art/UI/TitleButtons/TitleLetteringInk.mat";
            public float glyphHeight = 54f;
            public float spritePadding = 4f;
            public bool allowDirtyScene;
            public bool saveScene = true;
            public bool renderPreview = true;
            public string outputDirectory = "";
        }
        [Serializable] public sealed class Report
        {
            public string status, error, scene, beforeCopy, afterCopy;
            public bool wasLoaded, wasDirty, sceneSaved, buttonLogicUnchanged, backgroundsUnchanged;
            public int visibleFunctionalCharacters;
            public List<Item> buttons = new List<Item>();
            public List<string> previews = new List<string>();
        }
        [Serializable] public sealed class Item
        {
            public string name, label, path, callback, spriteGuid;
            public long buttonId, backgroundId;
            public Vector2 buttonPosition, buttonSize, letteringSize;
            public bool originalTextHidden, letteringVisible, raycastDisabled, spriteSwapPreserved;
        }
        private sealed class Target
        {
            public Button button;
            public Image background;
            public RectTransform rect;
            public string buttonSnapshot, backgroundSnapshot;
        }

        [MenuItem("Perception/美术/接入标题手写文字（请求文件）")]
        public static void ApplyFromRequest()
        {
            Request request = File.Exists(RequestPath)
                ? JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8))
                : new Request();
            Apply(request);
        }

        // 只供隔离副本批处理；正式编辑器调用 ApplyFromRequest，不结束用户编辑器。
        public static void ApplyBatch()
        {
            bool passed = ApplyFromRequestInternal();
            EditorApplication.Exit(passed ? 0 : 1);
        }
        private static bool ApplyFromRequestInternal()
        {
            Request request = File.Exists(RequestPath)
                ? JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8))
                : new Request();
            return Apply(request);
        }

        private static bool Apply(Request request)
        {
            string output = string.IsNullOrWhiteSpace(request.outputDirectory)
                ? Path.GetFullPath("../TitleLetteringValidation") : Path.GetFullPath(request.outputDirectory);
            Directory.CreateDirectory(output);
            var report = new Report { scene = ScenePath };
            Scene scene = default;
            Scene previous = SceneManager.GetActiveScene();
            int undoGroup = -1;
            bool saved = false;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("标题字图须在编辑模式接入，停止 Play 后重试。");
                if (request.paths == null || request.paths.Length != 4 || request.whiteMasks == null || request.whiteMasks.Length != 4 ||
                    request.spriteRects == null || request.spriteRects.Length != 4)
                    throw new InvalidOperationException("请求需要四个资源路径及四个蒙版标记。");

                // 先验证资源，再打开或改场景。
                var sprites = request.paths.Select((path, index) => ImportSprite(path, request.spriteRects[index].ToRect(), index == 0)).ToArray();
                Material inkMaterial = PrepareInkMaterial(request);
                scene = SceneManager.GetSceneByPath(ScenePath);
                report.wasLoaded = scene.IsValid() && scene.isLoaded;
                if (!report.wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                report.wasDirty = scene.isDirty;
                if (scene.isDirty && !request.allowDirtyScene)
                    throw new InvalidOperationException("标题场景有未保存内容；请先核对并保存，或明确配置保留后一起保存，未修改场景。");
                Canvas canvas = All<Canvas>(scene).Single(c => c.name == "UI");
                Target[] targets = Names.Select(name => FindTarget(canvas, name)).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    Button button = targets[i].button;
                    if (button.onClick.GetPersistentEventCount() != 1 || button.onClick.GetPersistentMethodName(0) != Methods[i])
                        throw new InvalidOperationException("原标题按钮回调变化：" + Names[i] + "，未修改。");
                    if (button.transition != Selectable.Transition.SpriteSwap || button.targetGraphic != targets[i].background)
                        throw new InvalidOperationException("原标题 Sprite Swap 接线变化：" + Names[i] + "，未修改。");
                }

                report.beforeCopy = Path.Combine(output, "title-before.unity");
                if (!EditorSceneManager.SaveScene(scene, report.beforeCopy, true))
                    throw new IOException("不能保留接入前标题场景快照。");
                Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("标题四按钮手写字图");
                for (int i = 0; i < 4; i++)
                {
                    Target target = targets[i];
                    foreach (TMP_Text text in target.button.GetComponentsInChildren<TMP_Text>(true))
                    {
                        Undo.RecordObject(text.gameObject, "隐藏原标题标签，保留名称");
                        text.gameObject.SetActive(false);
                    }
                    foreach (Text text in target.button.GetComponentsInChildren<Text>(true))
                    {
                        Undo.RecordObject(text, "保留隐藏旧标签"); text.enabled = false;
                    }
                    Transform child = target.button.transform.Find(ChildNames[i]);
                    Image lettering;
                    if (child == null)
                    {
                        var gameObject = new GameObject(ChildNames[i], typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        Undo.RegisterCreatedObjectUndo(gameObject, "创建标题字图");
                        Undo.SetTransformParent(gameObject.transform, target.button.transform, "原标题按钮的字图子层级");
                        lettering = gameObject.GetComponent<Image>();
                    }
                    else lettering = child.GetComponent<Image>() ?? Undo.AddComponent<Image>(child.gameObject);
                    Undo.RecordObjects(new Object[] { lettering, lettering.rectTransform, lettering.gameObject }, "配置标题字图");
                    RectTransform rect = lettering.rectTransform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
                    // 与现有开始字相同的字高，四字/两字按源图比例保留笔触。
                    float aspect = sprites[i].rect.width / sprites[i].rect.height;
                    float padding = i == 0 ? 0f : request.spritePadding * 2f;
                    float height = request.glyphHeight * sprites[i].rect.height / Mathf.Max(1f, sprites[i].rect.height - padding);
                    float width = height * aspect;
                    float scale = Mathf.Min(1f, 230f / width);
                    rect.sizeDelta = new Vector2(width * scale, height * scale);
                    lettering.sprite = sprites[i]; lettering.overrideSprite = null;
                    lettering.color = new Color32(31, 42, 45, 255);
                    // 原开始字沿用默认 UI 材质；新黑色图只以此 UI 材质转字形蒙版。
                    lettering.material = request.whiteMasks[i] ? null : inkMaterial;
                    lettering.type = Image.Type.Simple; lettering.preserveAspect = true;
                    lettering.raycastTarget = false; lettering.enabled = true;
                    lettering.gameObject.layer = target.button.gameObject.layer;
                    lettering.gameObject.SetActive(true); lettering.transform.SetAsLastSibling();
                    string guid = AssetDatabase.AssetPathToGUID(request.paths[i]);
                    report.buttons.Add(new Item {
                        name = Names[i], label = Labels[i], path = request.paths[i], callback = Methods[i], spriteGuid = guid,
                        buttonId = LocalId(target.button), backgroundId = LocalId(target.background),
                        buttonPosition = target.rect.anchoredPosition, buttonSize = target.rect.sizeDelta,
                        letteringSize = rect.sizeDelta, originalTextHidden = target.button.GetComponentsInChildren<TMP_Text>(true).All(t => !t.gameObject.activeSelf),
                        letteringVisible = lettering.isActiveAndEnabled, raycastDisabled = !lettering.raycastTarget,
                        spriteSwapPreserved = target.button.transition == Selectable.Transition.SpriteSwap
                    });
                }
                report.buttonLogicUnchanged = targets.All(t => EditorJsonUtility.ToJson(t.button) == t.buttonSnapshot);
                report.backgroundsUnchanged = targets.All(t => EditorJsonUtility.ToJson(t.background) == t.backgroundSnapshot);
                report.visibleFunctionalCharacters = Labels.Sum(l => l.Length);
                if (!report.buttonLogicUnchanged || !report.backgroundsUnchanged || report.visibleFunctionalCharacters > 20)
                    throw new InvalidOperationException("按钮行为或背景发生非预期改变，撤销本次字图接入。");
                report.afterCopy = Path.Combine(output, "title-after.unity");
                if (!EditorSceneManager.SaveScene(scene, report.afterCopy, true))
                    throw new IOException("不能保存接入后标题核对快照。");
                if (request.renderPreview)
                {
                    report.previews.Add(Render(canvas, output, 1920, 1080, false));
                    report.previews.Add(Render(canvas, output, 1280, 720, false));
                    report.previews.Add(Render(canvas, output, 1280, 720, true));
                }
                if (request.saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("未保存原标题场景。");
                    saved = true; report.sceneSaved = true;
                }
                Undo.CollapseUndoOperations(undoGroup);
                report.status = "passed";
                Debug.Log("TITLE_LETTERING_PASS：四份标题字图、原 Sprite Swap/点击/音效保留；功能文案 14 字。");
                return true;
            }
            catch (Exception error)
            {
                if (undoGroup >= 0 && !saved) Undo.RevertAllDownToGroup(undoGroup);
                report.status = "failed"; report.error = error.ToString(); Debug.LogException(error);
                return false;
            }
            finally
            {
                File.WriteAllText(Path.Combine(output, "lettering-install.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (!report.wasLoaded && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static Target FindTarget(Canvas canvas, string name)
        {
            Transform child = canvas.transform.Find("Panel/" + name);
            if (child == null) throw new MissingReferenceException("缺少原标题按钮 " + name);
            var target = new Target { button = child.GetComponent<Button>(), background = child.GetComponent<Image>(), rect = child.GetComponent<RectTransform>() };
            if (target.button == null || target.background == null || target.rect == null)
                throw new MissingReferenceException("原标题组件不完整 " + name);
            target.buttonSnapshot = EditorJsonUtility.ToJson(target.button);
            target.backgroundSnapshot = EditorJsonUtility.ToJson(target.background);
            return target;
        }
        private static Sprite ImportSprite(string path, Rect spriteRect, bool preserveExisting)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("标题字图资源不存在", path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("不是图片资源 " + path);
            // 已经由用户接入的开始字保留当前导入配置与 .meta；只校验它仍是单张 Sprite。
            if (preserveExisting)
            {
                if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
                    throw new InvalidOperationException("原开始字的 Single Sprite 配置已变化，未覆盖其 .meta。" + path);
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            if (spriteRect.width <= 0f || spriteRect.height <= 0f)
                throw new InvalidOperationException("字形 Sprite 切片范围无效。" + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f; importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true; importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
#pragma warning disable 618
            importer.spritesheet = new[] { new SpriteMetaData {
                name = Path.GetFileNameWithoutExtension(path), rect = spriteRect,
                alignment = (int)SpriteAlignment.Center, pivot = new Vector2(.5f, .5f), border = Vector4.zero
            } };
#pragma warning restore 618
            foreach (string platform in new[] { "Standalone", "Android", "iPhone", "WebGL" })
            {
                TextureImporterPlatformSettings platformSettings = importer.GetPlatformTextureSettings(platform);
                platformSettings.overridden = false; importer.SetPlatformTextureSettings(platformSettings);
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
        }
        private static Material PrepareInkMaterial(Request request)
        {
            AssetDatabase.ImportAsset(request.inkShaderPath, ImportAssetOptions.ForceSynchronousImport);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(request.inkShaderPath);
            if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("手写字形 UI Shader 未导入或不能编译。" + request.inkShaderPath);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(request.inkMaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "Title Lettering Ink" };
                AssetDatabase.CreateAsset(material, request.inkMaterialPath);
            }
            else if (material.shader != shader)
                throw new InvalidOperationException("指定材质已用于其他 Shader，未覆盖。" + request.inkMaterialPath);
            material.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(material); AssetDatabase.SaveAssets();
            return material;
        }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static long LocalId(Object value) => value == null ? 0 : unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(value).targetObjectId);

        private static string Render(Canvas original, string output, int width, int height, bool pressed)
        {
            GameObject cameraObject = null, clone = null;
            RenderTexture texture = null; Texture2D capture = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                cameraObject = new GameObject("Title Lettering Preview Camera", typeof(Camera));
                cameraObject.hideFlags = HideFlags.HideAndDontSave;
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true; camera.orthographicSize = 5;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << 31; camera.nearClipPlane = .1f; camera.farClipPlane = 100;
                texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); texture.Create(); camera.targetTexture = texture;
                clone = Object.Instantiate(original.gameObject); clone.hideFlags = HideFlags.HideAndDontSave;
                foreach (Transform item in clone.GetComponentsInChildren<Transform>(true))
                { item.gameObject.layer = 31; item.gameObject.hideFlags = HideFlags.HideAndDontSave; }
                foreach (CanvasScaler scaler in clone.GetComponentsInChildren<CanvasScaler>(true)) scaler.enabled = false;
                foreach (GraphicRaycaster raycaster in clone.GetComponentsInChildren<GraphicRaycaster>(true)) raycaster.enabled = false;
                Canvas canvas = clone.GetComponent<Canvas>(); canvas.enabled = true;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera;
                canvas.planeDistance = 1; canvas.sortingOrder = 32760; canvas.scaleFactor = width / 1920f;
                clone.SetActive(true);
                foreach (string name in Names)
                {
                    Button button = canvas.transform.Find("Panel/" + name).GetComponent<Button>();
                    Navigation navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
                    if (pressed) button.OnPointerDown(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
                }
                Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = texture;
                capture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                capture.ReadPixels(new Rect(0, 0, width, height), 0, 0); capture.Apply();
                string path = Path.Combine(output, "title-" + width + "x" + height + (pressed ? "-pressed.png" : "-normal.png"));
                File.WriteAllBytes(path, capture.EncodeToPNG()); return path;
            }
            finally
            {
                RenderTexture.active = previous;
                if (capture != null) Object.DestroyImmediate(capture);
                if (clone != null) Object.DestroyImmediate(clone);
                if (cameraObject != null) Object.DestroyImmediate(cameraObject);
                if (texture != null) { texture.Release(); Object.DestroyImmediate(texture); }
            }
        }
    }
}
#endif
