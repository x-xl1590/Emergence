#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Perception.Ending;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>编辑器专用：新增标题名单、替换实际第五关继续字图，不重建原按钮或玩法。</summary>
    [InitializeOnLoad]
    public static class CreditsAndContinueInstaller
    {
        public const string RequestPath = "Logs/UiReliability/credits-request.json";
        private const string TitleScene = "Assets/Scenes/Start Scene.unity";
        private const string FinalScene = "Assets/Scenes/Level05_Starfield_Prototype.unity";
        private const string CreditsArt = "Assets/Art/UI/TitleButtons/TitleCreditsLettering.png";
        private const string ContinueArt = "Assets/Art/UI/TitleButtons/EndingContinueLettering.png";
        private const string FontPath = "Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-Regular SDF.asset";
        private const string InkMaterialPath = "Assets/Art/UI/TitleButtons/TitleLetteringInk.mat";
        private static bool _running;

        [Serializable]
        public sealed class Request
        {
            public string outputDirectory = "";
            public bool allowDirtyScenes;
            public bool installTitle = true;
            public bool installContinue = true;
        }

        [Serializable]
        public sealed class Report
        {
            public string status, error;
            public bool titleSaved, finalSaved, existingTitleButtonsUnchanged, continueBehaviourUnchanged;
            public string titleBefore, titleAfter, finalBefore, finalAfter;
            public long entryId, creditsControllerId, continueButtonId, continueAnimationId, continueLabelId;
            public string[] people = { "尊下一式", "阿妍", "喝彩", "热风", "芥岛", "飞机" };
        }

        static CreditsAndContinueInstaller() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (_running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(RequestPath)) return;
            string running = RequestPath + ".running";
            if (File.Exists(running)) return;
            File.Move(RequestPath, running);
            try
            {
                Request request = JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8));
                Apply(request);
            }
            finally { File.Move(running, RequestPath + ".completed-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); }
        }

        [MenuItem("Perception/UI/接入制作名单与第五关手写继续")]
        public static void ApplyFromRequest()
        {
            Request request = File.Exists(RequestPath)
                ? JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8)) : new Request();
            Apply(request);
        }

        public static bool Apply(Request request)
        {
            _running = true;
            string output = string.IsNullOrWhiteSpace(request.outputDirectory)
                ? Path.GetFullPath("Logs/UiReliability/CreditsValidation") : Path.GetFullPath(request.outputDirectory);
            Directory.CreateDirectory(output);
            var report = new Report();
            Scene previous = SceneManager.GetActiveScene();
            var opened = new List<Scene>();
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑模式安装制作名单。");
                Sprite creditsSprite = ImportCredits();
                Texture2D continueTexture = ImportContinue();
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                Material ink = AssetDatabase.LoadAssetAtPath<Material>(InkMaterialPath);
                if (font == null || ink == null) throw new MissingReferenceException("原标题字图材质或当前圆体字体缺失。");
                if (request.installTitle)
                {
                    Scene scene = Open(TitleScene, request, opened);
                    report.titleBefore = Path.Combine(output, "credits-title-before.unity");
                    if (!EditorSceneManager.SaveScene(scene, report.titleBefore, true)) throw new IOException("不能备份原标题场景。");
                    InstallTitle(scene, creditsSprite, font, ink, report);
                    report.titleAfter = Path.Combine(output, "credits-title-after.unity");
                    if (!EditorSceneManager.SaveScene(scene, report.titleAfter, true) || !EditorSceneManager.SaveScene(scene)) throw new IOException("不能保存制作名单。");
                    report.titleSaved = true;
                }
                if (request.installContinue)
                {
                    Scene scene = Open(FinalScene, request, opened);
                    report.finalBefore = Path.Combine(output, "credits-final-before.unity");
                    if (!EditorSceneManager.SaveScene(scene, report.finalBefore, true)) throw new IOException("不能备份实际第五关。");
                    InstallContinue(scene, continueTexture, report);
                    report.finalAfter = Path.Combine(output, "credits-final-after.unity");
                    if (!EditorSceneManager.SaveScene(scene, report.finalAfter, true) || !EditorSceneManager.SaveScene(scene)) throw new IOException("不能保存第五关字图。");
                    report.finalSaved = true;
                }
                report.status = "passed";
                Debug.Log("CREDITS_CONTINUE_PASS：标题左下制作名单及6人署名已接入；第五关继续字图已换、流彩与原按钮动作保留。");
                return true;
            }
            catch (Exception error)
            {
                report.status = "failed"; report.error = error.ToString();
                Debug.LogException(error);
                return false;
            }
            finally
            {
                File.WriteAllText(Path.Combine(output, "credits-continue-install.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                foreach (Scene scene in opened) if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                _running = false;
            }
        }

        private static Scene Open(string path, Request request, List<Scene> opened)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                opened.Add(scene);
            }
            if (scene.isDirty && !request.allowDirtyScenes) throw new InvalidOperationException(path + " 有未保存改动；未覆盖。可配置允许保留当前内容后一起保存。");
            return scene;
        }

        private static Sprite ImportCredits()
        {
            AssetDatabase.ImportAsset(CreditsArt, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(CreditsArt) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("缺少制作名单透明字图", CreditsArt);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.maxTextureSize = 4096; importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true; importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
#pragma warning disable 618
            importer.spritesheet = new[] { new SpriteMetaData { name = "TitleCreditsLettering", rect = new Rect(42f, 70f, 2094f, 585f), pivot = new Vector2(.5f, .5f), alignment = 0 } };
#pragma warning restore 618
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(CreditsArt).OfType<Sprite>().Single();
        }

        private static Texture2D ImportContinue()
        {
            AssetDatabase.ImportAsset(ContinueArt, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(ContinueArt) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("缺少继续感受透明字图", ContinueArt);
            importer.textureType = TextureImporterType.Default;
            importer.maxTextureSize = 4096; importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true; importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ContinueArt);
        }

        private static void InstallTitle(Scene scene, Sprite sprite, TMP_FontAsset font, Material ink, Report report)
        {
            Canvas canvas = All<Canvas>(scene).Single(c => c.name == "UI");
            if (canvas.transform.Find("CreditsController") != null) throw new InvalidOperationException("制作名单已经接入，请修改现有 CreditsController，未重复创建。");
            Button[] originals = All<Button>(scene);
            string[] snapshots = originals.Select(b => EditorJsonUtility.ToJson(b)).ToArray();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("标题左下制作名单");
            var entry = NewRect("CreditsButton", canvas.transform, new Vector2(235f, 68f), new Vector2(42f, 42f));
            entry.anchorMin = entry.anchorMax = new Vector2(0f, 0f); entry.pivot = new Vector2(0f, .5f);
            Image hit = Undo.AddComponent<Image>(entry.gameObject); hit.color = Color.clear; hit.raycastTarget = true;
            Button button = Undo.AddComponent<Button>(entry.gameObject);
            Image lettering = Art("Credits Lettering", entry, sprite, ink, new Vector2(220f, 61.46f), Vector2.zero, Color.white);
            button.targetGraphic = lettering; button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color32(23, 35, 38, 255); colors.highlightedColor = colors.selectedColor = new Color32(32, 91, 99, 255);
            colors.pressedColor = new Color32(7, 15, 17, 255); colors.fadeDuration = .08f; button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };

            RectTransform overlay = NewRect("CreditsOverlay", canvas.transform, Vector2.zero, Vector2.zero);
            Stretch(overlay); Image dim = Undo.AddComponent<Image>(overlay.gameObject); dim.color = new Color(0f, .025f, .035f, .72f); dim.raycastTarget = true;
            RectTransform panel = NewRect("Credits Panel", overlay, new Vector2(820f, 800f), Vector2.zero);
            Image panelImage = Undo.AddComponent<Image>(panel.gameObject); panelImage.color = new Color32(24, 36, 40, 250); panelImage.raycastTarget = true;
            Art("Heading 制作名单", panel, sprite, ink, new Vector2(310f, 86.6f), new Vector2(0f, 303f), new Color32(227, 240, 238, 255));
            TMP_Text people = Text("People 六人署名", panel, font, 30f, new Vector2(720f, 545f), new Vector2(0f, -8f),
                "程序\n尊下一式\n\n美术\n阿妍 · 芥岛 · 飞机\n\nUI\n喝彩\n\n策划与文案\n喝彩 · 热风", new Color32(227, 240, 238, 255));
            people.enableWordWrapping = false;
            RectTransform close = NewRect("Credits Close", panel, new Vector2(240f, 74.8f), new Vector2(0f, -325f));
            Image closeImage = Undo.AddComponent<Image>(close.gameObject);
            Sprite normal = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/TitleButtons/TitleButton_Normal.png").OfType<Sprite>().Single();
            Sprite pressed = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/TitleButtons/TitleButton_Pressed.png").OfType<Sprite>().Single();
            closeImage.sprite = normal; closeImage.preserveAspect = true; closeImage.color = Color.white;
            Button closeButton = Undo.AddComponent<Button>(close.gameObject); closeButton.targetGraphic = closeImage;
            closeButton.transition = Selectable.Transition.SpriteSwap;
            closeButton.spriteState = new SpriteState { highlightedSprite = normal, selectedSprite = normal, pressedSprite = pressed };
            Text("Label 返回", close, font, 30f, new Vector2(220f, 62f), Vector2.zero, "返回", new Color32(23, 35, 38, 255));

            RectTransform controllerRoot = NewRect("CreditsController", canvas.transform, Vector2.zero, Vector2.zero);
            CreditsPanel controller = Undo.AddComponent<CreditsPanel>(controllerRoot.gameObject);
            var serialized = new SerializedObject(controller);
            Set(serialized, "_entry", button); Set(serialized, "_close", closeButton); Set(serialized, "_root", overlay.gameObject);
            Set(serialized, "_content", people); Set(serialized, "_titleMenu", All<SaveMenuController>(scene).Single());
            serialized.ApplyModifiedPropertiesWithoutUndo();
            overlay.gameObject.SetActive(false);
            report.existingTitleButtonsUnchanged = originals.Select((b, i) => EditorJsonUtility.ToJson(b) == snapshots[i]).All(x => x);
            if (!report.existingTitleButtonsUnchanged) { Undo.RevertAllDownToGroup(group); throw new InvalidOperationException("原标题按钮出现意外改变，已撤销新增名单。"); }
            report.entryId = Id(button); report.creditsControllerId = Id(controller);
            EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
        }

        private static void InstallContinue(Scene scene, Texture2D texture, Report report)
        {
            EndingContinueAnimation animation = All<EndingContinueAnimation>(scene).Single();
            Button button = animation.GetComponent<Button>();
            var animationSerialized = new SerializedObject(animation);
            RawImage label = animationSerialized.FindProperty("_label").objectReferenceValue as RawImage;
            if (button == null || label == null) throw new MissingReferenceException("第五关继续按钮流彩字图引用不完整，未更改。");
            string behaviour = EditorJsonUtility.ToJson(animation), buttonState = EditorJsonUtility.ToJson(button);
            Undo.RecordObjects(new Object[] { label, label.rectTransform }, "第五关继续的手写字图");
            HandwrittenContinueLabel handwriting = animation.GetComponent<HandwrittenContinueLabel>();
            if (handwriting == null) handwriting = Undo.AddComponent<HandwrittenContinueLabel>(animation.gameObject);
            var serialized = new SerializedObject(handwriting);
            Set(serialized, "_label", label); Set(serialized, "_lettering", texture);
            serialized.ApplyModifiedPropertiesWithoutUndo(); handwriting.Apply();
            report.continueBehaviourUnchanged = EditorJsonUtility.ToJson(animation) == behaviour && EditorJsonUtility.ToJson(button) == buttonState;
            if (!report.continueBehaviourUnchanged) throw new InvalidOperationException("继续按钮原事件/动效出现意外变化。");
            report.continueButtonId = Id(button); report.continueAnimationId = Id(animation); report.continueLabelId = Id(label);
            EditorUtility.SetDirty(handwriting); EditorUtility.SetDirty(label); EditorUtility.SetDirty(label.rectTransform);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, name); Undo.SetTransformParent(go.transform, parent, name);
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size; rect.anchoredPosition = position; rect.localScale = Vector3.one;
            return rect;
        }
        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static Image Art(string name, Transform parent, Sprite sprite, Material material, Vector2 size, Vector2 position, Color color)
        {
            RectTransform rect = NewRect(name, parent, size, position);
            Image image = Undo.AddComponent<Image>(rect.gameObject); image.sprite = sprite; image.material = material;
            image.color = color; image.preserveAspect = true; image.raycastTarget = false; return image;
        }
        private static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, float size, Vector2 bounds, Vector2 position, string content, Color color)
        {
            RectTransform rect = NewRect(name, parent, bounds, position);
            TextMeshProUGUI text = Undo.AddComponent<TextMeshProUGUI>(rect.gameObject);
            text.font = font; text.fontSize = size; text.text = content; text.color = color;
            text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false; return text;
        }
        private static void Set(SerializedObject serialized, string property, Object value) => serialized.FindProperty(property).objectReferenceValue = value;
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static long Id(Object obj) { AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string _, out long id); return id; }
    }
}
#endif
