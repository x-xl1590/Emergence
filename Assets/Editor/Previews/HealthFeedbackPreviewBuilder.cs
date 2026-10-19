using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Previews;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>只生成/打开预览，不修改源关卡、构建场景列表或存档。</summary>
    public static class HealthFeedbackPreviewBuilder
    {
        public const string PreviewScenePath = "Assets/Scenes/Previews/HealthFeedbackPreview.unity";
        public const string HudPrefabPath = "Assets/Prefabs/UI/PlayerHealthHUD.prefab";
        public const string BackgroundPath = "Assets/Art/Previews/HealthFeedback/FactoryPreviewBackground.png";
        private const string SourceScenePath = "Assets/Scenes/GameScenes.unity";

        [MenuItem("Perception/预览/低血泛红")]
        public static void OpenPreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(PreviewScenePath)) BuildDefault();
            EditorSceneManager.OpenScene(PreviewScenePath, OpenSceneMode.Single);
        }

        public static void BuildDefault()
        {
            var background = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
            if (background == null)
                throw new InvalidOperationException("预览需要正式工厂截图：" + BackgroundPath);
            Scene source = SceneManager.GetSceneByPath(SourceScenePath);
            bool openedHere = !source.IsValid() || !source.isLoaded;
            if (openedHere) source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
            try { Build(source, background); }
            finally { if (openedHere && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true); }
        }

        /// <summary>从实际场景读取当前 HUD/颜色/排序/回血参数；不写死红边强度。</summary>
        public static Scene Build(Scene sourceScene, Texture2D background)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式生成预览。");
            if (!sourceScene.IsValid() || !sourceScene.isLoaded || background == null)
                throw new ArgumentException("需要已加载的正式场景和工厂背景截图。");
            var sourcePresenter = sourceScene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerHealthPresenter>(true)).Single();
            var sourceHealth = sourcePresenter.GetComponent<Health>();
            var sourceRecovery = sourcePresenter.GetComponent<PlayerHealthRecovery>();
            if (sourceHealth == null || sourceRecovery == null)
                throw new InvalidOperationException("正式角色缺少 Health / PlayerHealthRecovery，先完成正式接线。");
            var source = new SerializedObject(sourcePresenter);
            Canvas originalHud = source.FindProperty("_hudCanvas").objectReferenceValue as Canvas;
            var originalVignette = source.FindProperty("_vignette").objectReferenceValue as LowHealthVignetteGraphic;
            if (originalHud == null || originalVignette == null)
                throw new InvalidOperationException("正式角色尚未引用完整血条和红边。");
            var originalPips = source.FindProperty("_healthPips");
            if (originalPips.arraySize != 5 || sourceHealth.MaxHealth != 5)
                throw new InvalidOperationException("正式角色必须已经配置五滴血。");

            Scene preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(preview);
            var camera = new GameObject("Preview Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.06f, .09f, .11f, 1f);
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);

            var roots = new List<GameObject> { originalHud.gameObject };
            IncludeCanvas(originalVignette, roots);
            for (int i = 0; i < originalPips.arraySize; i++)
                IncludeCanvas(originalPips.GetArrayElementAtIndex(i).objectReferenceValue as Component, roots);
            var map = new Dictionary<Object, Object>();
            foreach (GameObject root in roots)
            {
                GameObject copy = Object.Instantiate(root);
                copy.name = root.name;
                copy.transform.SetParent(null, false);
                copy.SetActive(true);
                MapHierarchy(root.transform, copy.transform, map);
                foreach (Canvas canvas in copy.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas.renderMode == RenderMode.ScreenSpaceCamera) canvas.worldCamera = camera;
                }
            }
            Canvas hud = Remap(originalHud, map);
            LowHealthVignetteGraphic vignette = Remap(originalVignette, map);
            // 同一份实际 HUD 同时成为可重用预制体，供正式场景补线工具使用。
            // 这里不保存或修改来源场景，也不把源对象转成预制体实例。
            GameObject prefabRoot = hud.gameObject;
            if (roots.Count > 1)
            {
                prefabRoot = new GameObject("Player Health HUD");
                foreach (GameObject original in roots)
                    Remap(original, map).transform.SetParent(prefabRoot.transform, true);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(HudPrefabPath));
            if (PrefabUtility.SaveAsPrefabAsset(prefabRoot, HudPrefabPath) == null)
                throw new IOException("无法生成完整生命 HUD 预制体。");
            Canvas[] feedbackCanvases = map.Values.OfType<Canvas>().ToArray();
            int minimumOrder = feedbackCanvases.Min(item => item.sortingOrder);
            int maximumOrder = feedbackCanvases.Max(item => item.sortingOrder);
            Canvas backgroundCanvas = CreateCanvas("Factory Preview Background", minimumOrder - 10);
            var image = new GameObject("Factory Capture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(backgroundCanvas.transform, false);
            image.texture = background;
            image.raycastTarget = false;
            Stretch(image.rectTransform);

            var player = new GameObject("Preview Player — actual health components");
            player.SetActive(false);
            var health = player.AddComponent<Health>();
            EditorUtility.CopySerialized(sourceHealth, health);
            health.enabled = true;
            var controller = player.AddComponent<PlayerController>();
            controller.enabled = true;
            player.GetComponent<PlayerInputReader>().enabled = false;
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeAll;
            body.simulated = true;
            var presenter = player.AddComponent<PlayerHealthPresenter>();
            EditorUtility.CopySerialized(sourcePresenter, presenter);
            var target = new SerializedObject(presenter);
            target.FindProperty("_hudCanvas").objectReferenceValue = hud;
            target.FindProperty("_vignette").objectReferenceValue = vignette;
            target.FindProperty("_showDebugHealth").boolValue = false;
            SerializedProperty targetPips = target.FindProperty("_healthPips");
            for (int i = 0; i < originalPips.arraySize; i++)
                targetPips.GetArrayElementAtIndex(i).objectReferenceValue = Remap(
                    originalPips.GetArrayElementAtIndex(i).objectReferenceValue as Image, map);
            target.ApplyModifiedPropertiesWithoutUndo();
            presenter.enabled = true;
            var recovery = player.AddComponent<PlayerHealthRecovery>();
            EditorUtility.CopySerialized(sourceRecovery, recovery);
            var recoveryData = new SerializedObject(recovery);
            recoveryData.FindProperty("_health").objectReferenceValue = health;
            recoveryData.FindProperty("_player").objectReferenceValue = controller;
            recoveryData.FindProperty("_body").objectReferenceValue = body;
            recoveryData.ApplyModifiedPropertiesWithoutUndo();
            recovery.enabled = false;
            player.SetActive(true);

            var previewController = new GameObject("Preview Controls").AddComponent<HealthFeedbackPreviewController>();
            var controlsData = new SerializedObject(previewController);
            controlsData.FindProperty("_health").objectReferenceValue = health;
            controlsData.FindProperty("_recovery").objectReferenceValue = recovery;
            Canvas controls = CreateCanvas("Preview Buttons", maximumOrder + 10);
            controls.gameObject.AddComponent<GraphicRaycaster>();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/UI/SmileySans-Oblique SDF.asset");
            if (font == null) throw new InvalidOperationException("未找到工程既有得意体字体。");
            controlsData.FindProperty("_fiveHealth").objectReferenceValue = MakeButton(controls.transform, font, "5血", -225f, previewController.ShowFiveHealth);
            controlsData.FindProperty("_twoHealth").objectReferenceValue = MakeButton(controls.transform, font, "2血", -75f, previewController.ShowTwoHealth);
            controlsData.FindProperty("_oneHealth").objectReferenceValue = MakeButton(controls.transform, font, "1血", 75f, previewController.ShowOneHealth);
            controlsData.FindProperty("_recover").objectReferenceValue = MakeButton(controls.transform, font, "回血", 225f, previewController.BeginRecovery);
            controlsData.ApplyModifiedPropertiesWithoutUndo();
            var events = new GameObject("Preview EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
            Directory.CreateDirectory(Path.GetDirectoryName(PreviewScenePath));
            if (!EditorSceneManager.SaveScene(preview, PreviewScenePath))
                throw new IOException("无法保存低血反馈预览场景。");
            AssetDatabase.ImportAsset(PreviewScenePath, ImportAssetOptions.ForceSynchronousImport);
            return preview;
        }

        private static void IncludeCanvas(Component component, List<GameObject> roots)
        {
            if (component == null) throw new InvalidOperationException("正式 HUD 存在空组件引用。");
            if (roots.Any(root => component.transform == root.transform || component.transform.IsChildOf(root.transform))) return;
            Canvas canvas = component.GetComponentInParent<Canvas>();
            if (canvas == null) throw new InvalidOperationException("生命表现必须放在 Canvas 下。");
            roots.RemoveAll(root => root.transform.IsChildOf(canvas.transform));
            roots.Add(canvas.gameObject);
        }

        private static T Remap<T>(T source, Dictionary<Object, Object> map) where T : Object
        {
            if (source == null || !map.TryGetValue(source, out Object copy) || !(copy is T))
                throw new InvalidOperationException("预览无法重连原 HUD 引用：" + source);
            return (T)copy;
        }

        private static void MapHierarchy(Transform source, Transform copy, Dictionary<Object, Object> map)
        {
            map[source.gameObject] = copy.gameObject;
            Component[] originals = source.GetComponents<Component>();
            Component[] copies = copy.GetComponents<Component>();
            if (originals.Length != copies.Length) throw new InvalidOperationException("克隆 HUD 组件结构不一致。");
            for (int i = 0; i < originals.Length; i++)
            {
                if (originals[i] == null || copies[i] == null) throw new InvalidOperationException("HUD 有丢失脚本。");
                map[originals[i]] = copies[i];
            }
            for (int i = 0; i < source.childCount; i++) MapHierarchy(source.GetChild(i), copy.GetChild(i), map);
        }

        private static Canvas CreateCanvas(string name, int order)
        {
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            return canvas;
        }

        private static Button MakeButton(Transform parent, TMP_FontAsset font, string label, float x, UnityAction action)
        {
            var button = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            button.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.sizeDelta = new Vector2(136f, 60f);
            rect.anchoredPosition = new Vector2(x, 50f);
            button.targetGraphic = button.GetComponent<Image>();
            button.targetGraphic.color = new Color(.09f, .15f, .17f, .96f);
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(.75f, .75f, .75f, 1f);
            button.colors = colors;
            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(button.transform, false);
            Stretch(text.rectTransform);
            text.font = font;
            text.text = label;
            text.fontSize = 30f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(.93f, .91f, .79f, 1f);
            text.raycastTarget = false;
            UnityEventTools.AddPersistentListener(button.onClick, action);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
