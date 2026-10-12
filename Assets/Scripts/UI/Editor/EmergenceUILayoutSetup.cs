using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.Audio;
using Perception.Flow;
using Perception.Senses;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>增量配置正式五关已有 HUD，并提供旧整合场景的明确兼容入口；不重建世界、玩家、字幕或场景流程。</summary>
    public static class EmergenceUILayoutSetup
    {
        private const string LegacyReferencePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string Art = "Assets/Art/UI/EmergenceV18/";
        private const string FontPath = "Assets/Art/fonts/SmileySans-Oblique SDF.asset";
        private static readonly Color Paper = new Color(0.894f, 0.890f, 0.910f, 1f);
        private static readonly Color Cyan = new Color(0.776f, 0.961f, 0.984f, 1f);
        private static readonly Color CameraColor = new Color(0.1f, 0.135f, 0.145f, 1f);
        private static readonly SenseKind[] Kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };

        [Serializable]
        public sealed class SceneReport
        {
            public string scenePath;
            public string originalSceneSHA256;
            public string installedSceneSHA256;
            public string backupPath;
            public long[] oldUIIds;
            public long[] newUIIds;
            public long[] addedUIIds;
            public long cameraID;
            public Color cameraOldColor;
            public Color cameraNewColor;
            public int cameraClearFlags;
            public bool cameraClearFlagsUnchanged;
            public bool reusedLayout;
        }

        [Serializable]
        public sealed class InstallReport
        {
            public string createdUtc;
            public string scope = "Existing HUD Canvas subtrees and explicit main-camera backgroundColor only";
            public SceneReport[] scenes;
        }

        /// <summary>在隔离工程逐场增量接入；报告中的 ID 用于仅合并 UI 文本块。</summary>
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("批处理只供隔离工程使用。");
            if (Application.isPlaying) throw new InvalidOperationException("不能在 Play Mode 保存 UI 接入。");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var reports = new List<SceneReport>();
            try
            {
                foreach (string scenePath in LevelPaths())
                {
                    if (!File.Exists(scenePath)) throw new FileNotFoundException("正式关卡场景不存在。", scenePath);
                    Scene scene = SceneManager.GetSceneByPath(scenePath);
                    bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
                    if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    reports.Add(InstallAndSave(scene));
                    if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
                }
                AssetDatabase.SaveAssets();
                WriteReport(reports);
                Debug.Log("EMERGENCE_UI_LAYOUT_SETUP_PASS");
            }
            finally
            {
                if (setup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Perception/UI/为当前正式关卡接入双端布局")]
        public static void InstallCurrentScene()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请退出 Play Mode 后接入 UI。");
            Scene scene = SceneManager.GetActiveScene();
            RequireLevelScene(scene);
            var report = InstallAndSave(scene);
            WriteReport(new[] { report });
            Debug.Log("已增量接入双端 UI：" + scene.path);
        }

        /// <summary>仅补齐用户仍从旧整合场景运行时缺失的相同 UI；正式批处理范围保持五关。</summary>
        public static void InstallLegacyReferenceBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("批处理只供隔离工程使用。");
            if (Application.isPlaying) throw new InvalidOperationException("不能在 Play Mode 保存 UI 接入。");
            if (!File.Exists(LegacyReferencePath)) throw new FileNotFoundException("旧整合参考场景不存在。", LegacyReferencePath);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            Scene scene = SceneManager.GetSceneByPath(LegacyReferencePath);
            bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
            try
            {
                if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(LegacyReferencePath, OpenSceneMode.Additive);
                var report = InstallAndSave(scene, true);
                AssetDatabase.SaveAssets();
                WriteReport(new[] { report });
                Debug.Log("EMERGENCE_UI_LAYOUT_LEGACY_SETUP_PASS");
            }
            finally
            {
                if (!alreadyLoaded && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (setup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Perception/UI/为当前旧整合场景补齐双端布局（兼容）")]
        public static void InstallLegacyReferenceCurrentScene()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请退出 Play Mode 后接入 UI。");
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.path != LegacyReferencePath)
                throw new InvalidOperationException("此兼容入口仅允许更新旧整合参考场景 PerceptionWatcher。");
            var report = InstallAndSave(scene, true);
            WriteReport(new[] { report });
            Debug.Log("已为旧整合参考场景补齐双端 UI：" + scene.path);
        }

        private static SceneReport InstallAndSave(Scene scene, bool allowLegacy = false)
        {
            RequireLevelScene(scene, allowLegacy);
            var huds = InScene<EmergenceHudView>(scene);
            if (huds.Length != 1) throw new InvalidOperationException(scene.path + " 必须恰有一个已有 EmergenceHudView。");
            var hud = huds[0];
            Canvas canvas = hud.GetComponent<Canvas>();
            if (canvas == null) throw new InvalidOperationException("HUD 必须挂在其既有 Canvas 上。");
            var menus = InScene<EmergencePauseMenu>(scene);
            if (menus.Length != 1) throw new InvalidOperationException("本关必须恰有一个已有暂停控制器。");
            var cameras = InScene<Camera>(scene).Where(c => c.CompareTag("MainCamera")).ToArray();
            if (cameras.Length != 1) throw new InvalidOperationException("本关必须恰有一个 MainCamera，不自动猜测目标相机。");
            Camera camera = cameras[0];
            var report = new SceneReport
            {
                scenePath = scene.path,
                originalSceneSHA256 = HashFile(scene.path),
                oldUIIds = CanvasIds(canvas),
                cameraID = FileId(camera),
                cameraOldColor = camera.backgroundColor,
                cameraClearFlags = (int)camera.clearFlags,
                reusedLayout = hud.GetComponent<EmergenceUILayout>() != null
            };
            report.backupPath = BackupScene(scene.path, report.originalSceneSHA256);
            InstallObjects(scene, hud, menus[0]);
            Undo.RecordObject(camera, "恢复原相机底色");
            camera.backgroundColor = CameraColor;
            EditorUtility.SetDirty(camera);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("场景保存失败：" + scene.path);
            report.newUIIds = CanvasIds(canvas);
            report.addedUIIds = report.newUIIds.Except(report.oldUIIds).OrderBy(v => v).ToArray();
            report.cameraNewColor = camera.backgroundColor;
            report.cameraClearFlagsUnchanged = (int)camera.clearFlags == report.cameraClearFlags;
            if (!report.cameraClearFlagsUnchanged) throw new InvalidOperationException("接入不得改变相机 Clear Flags。");
            report.installedSceneSHA256 = HashFile(scene.path);
            return report;
        }

        private static void InstallObjects(Scene scene, EmergenceHudView hud, EmergencePauseMenu menu)
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) throw new InvalidOperationException("缺少既有得意斜体 TMP 字体：" + FontPath);
            var hudData = new SerializedObject(hud);
            var senses = hudData.FindProperty("_senses").objectReferenceValue as SenseController;
            var gameGroup = hudData.FindProperty("_gameHud").objectReferenceValue as CanvasGroup;
            var mobileObject = hudData.FindProperty("_senseSlots").objectReferenceValue as GameObject;
            var mobileHandle = hudData.FindProperty("_handle").objectReferenceValue as GameObject;
            var interactObject = hudData.FindProperty("_interact").objectReferenceValue as GameObject;
            if (senses == null || gameGroup == null || mobileObject == null || mobileHandle == null || interactObject == null)
                throw new InvalidOperationException("既有 HUD 接线不完整，不重建或猜测玩家对象。");
            if (senses.gameObject.scene != scene || gameGroup.gameObject.scene != scene || mobileObject.scene != scene ||
                mobileHandle.scene != scene || interactObject.scene != scene)
                throw new InvalidOperationException("HUD 引用必须来自当前关卡，拒绝跨场景对象。");
            RectTransform gameHud = gameGroup.transform as RectTransform;
            RectTransform mobile = mobileObject.transform as RectTransform;
            RectTransform interact = interactObject.transform as RectTransform;
            if (gameHud == null || mobile == null || interact == null) throw new InvalidOperationException("既有 HUD 缺少 RectTransform。");
            var views = hud.GetComponentsInChildren<SenseToggleButton>(true);
            if (views.Length != 4) throw new InvalidOperationException("保留现有四感官槽位，不新增精神能力或重复按钮。");
            var slots = new RectTransform[4];
            for (int i = 0; i < Kinds.Length; i++)
            {
                var matches = views.Where(v => new SerializedObject(v).FindProperty("_kind").intValue == (int)Kinds[i]).ToArray();
                if (matches.Length != 1) throw new InvalidOperationException("感官槽位缺失或重复：" + Kinds[i]);
                slots[i] = matches[0].transform as RectTransform;
                if (slots[i] == null) throw new InvalidOperationException("感官槽位必须是 RectTransform。");
            }
            var menuData = new SerializedObject(menu);
            var pauseOverlay = menuData.FindProperty("_pausePanel").objectReferenceValue as GameObject;
            if (pauseOverlay == null || pauseOverlay.scene != scene) throw new InvalidOperationException("当前关卡缺少原暂停面板。");
            var pauseCard = pauseOverlay.transform.Find("Panel") as RectTransform;
            if (pauseCard == null) throw new InvalidOperationException("保留原 Pause Overlay/Panel，不能用新面板替代。");

            var layout = Ensure<EmergenceUILayout>(hud.gameObject);
            var mobileGroup = Ensure<CanvasGroup>(mobileObject);
            var desktopRoot = Rect("Desktop Sense Trays", gameHud, Vector2.zero, Vector2.zero);
            Stretch(desktopRoot);
            var leftBody = Rect("Left Tray Body", desktopRoot, new Vector2(24, 0), new Vector2(136, 264));
            Anchor(leftBody, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(136, 264));
            var rightBody = Rect("Right Tray Body", desktopRoot, new Vector2(-24, 0), new Vector2(136, 264));
            Anchor(rightBody, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(136, 264));
            var leftGroup = Ensure<CanvasGroup>(leftBody.gameObject);
            var rightGroup = Ensure<CanvasGroup>(rightBody.gameObject);
            var leftHandle = Drawer("Left Tray Handle", desktopRoot, hud, layout, true, font, out TMP_Text leftChevron);
            var rightHandle = Drawer("Right Tray Handle", desktopRoot, hud, layout, false, font, out TMP_Text rightChevron);
            RemoveGenericAudio(mobileHandle);

            Image hintImage = Image("Key Hint", gameHud, new Vector2(-215, 54), new Vector2(360, 64), Sprite("Button_Normal.png"));
            Anchor(hintImage.rectTransform, new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-215, 54), new Vector2(360, 64));
            hintImage.type = UnityEngine.UI.Image.Type.Sliced;
            hintImage.raycastTarget = false;
            Text("State Label", hintImage.transform, "开/关", new Vector2(-147, 0), new Vector2(54, 44), 20, font);
            var keyItems = new GameObject[4];
            var keyIcons = new Image[4];
            var onSprites = new Sprite[4];
            var offSprites = new Sprite[4];
            for (int i = 0; i < Kinds.Length; i++)
            {
                string id = Kinds[i].ToString().ToLowerInvariant();
                var item = Rect(Kinds[i] + " Key Hint", hintImage.transform, new Vector2(-94 + i * 64, 0), new Vector2(64, 48));
                keyItems[i] = item.gameObject;
                onSprites[i] = Sprite("sense_" + id + "_on.png");
                offSprites[i] = Sprite("sense_" + id + "_off.png");
                keyIcons[i] = Image("Icon", item, new Vector2(-13, 0), new Vector2(28, 28), offSprites[i]);
                keyIcons[i].preserveAspect = true;
                keyIcons[i].raycastTarget = false;
                Text("Key", item, (i + 1).ToString(), new Vector2(16, 0), new Vector2(24, 40), 20, font);
            }

            // 原暂停标题与三个主操作位置、事件全部保留；只在下方追加布局选项。
            var row = Rect("UI Layout Options", pauseCard, new Vector2(0, -266), new Vector2(520, 56));
            Text("UI Label", row, "UI", new Vector2(-190, 0), new Vector2(64, 48), 22, font);
            var desktopButton = DarkButton("Desktop Option", row, new Vector2(-45, 0), new Vector2(150, 56), "电脑", 26, font);
            var mobileButton = DarkButton("Mobile Option", row, new Vector2(125, 0), new Vector2(150, 56), "手机", 26, font);
            SetClick(desktopButton, layout.UseDesktop);
            SetClick(mobileButton, layout.UseMobile);
            var desktopSelected = Image("Selected", desktopButton.transform, new Vector2(0, -24), new Vector2(106, 3), null);
            var mobileSelected = Image("Selected", mobileButton.transform, new Vector2(0, -24), new Vector2(106, 3), null);
            desktopSelected.color = mobileSelected.color = Cyan;
            desktopSelected.raycastTarget = mobileSelected.raycastTarget = false;
            var retry = pauseCard.Find("Retry");
            var retryAudio = retry != null ? retry.GetComponent<UiAudioFeedback>() : null;
            CopyAudioFields(retryAudio, desktopButton.gameObject);
            CopyAudioFields(retryAudio, mobileButton.gameObject);

            Set(hud, "_layout", layout);
            Set(layout, "_hud", hud);
            Set(layout, "_senses", senses);
            Set(layout, "_mobileContainer", mobile);
            Set(layout, "_mobileGroup", mobileGroup);
            Set(layout, "_mobileHandle", mobileHandle);
            SetArray(layout, "_slots", slots.Cast<Object>().ToArray());
            Set(layout, "_desktopRoot", desktopRoot.gameObject);
            Set(layout, "_leftBody", leftBody); Set(layout, "_rightBody", rightBody);
            Set(layout, "_leftGroup", leftGroup); Set(layout, "_rightGroup", rightGroup);
            Set(layout, "_leftHandle", leftHandle); Set(layout, "_rightHandle", rightHandle);
            Set(layout, "_leftChevron", leftChevron); Set(layout, "_rightChevron", rightChevron);
            Set(layout, "_keyHint", hintImage.gameObject);
            SetArray(layout, "_keyItems", keyItems.Cast<Object>().ToArray());
            SetArray(layout, "_keyIcons", keyIcons.Cast<Object>().ToArray());
            SetArray(layout, "_keyOnSprites", onSprites.Cast<Object>().ToArray());
            SetArray(layout, "_keyOffSprites", offSprites.Cast<Object>().ToArray());
            Set(layout, "_desktopSelected", desktopSelected.gameObject);
            Set(layout, "_mobileSelected", mobileSelected.gameObject);
            Set(layout, "_interact", interact);
            // 编辑期保留原手机扇区外观；实际平台/偏好由运行时组件统一应用。
            desktopRoot.gameObject.SetActive(false);
            hintImage.gameObject.SetActive(false);
            desktopSelected.gameObject.SetActive(true);
            mobileSelected.gameObject.SetActive(false);
            foreach (Transform node in desktopRoot.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            foreach (Transform node in hintImage.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            foreach (Transform node in row.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
        }

        private static RectTransform Drawer(string name, Transform parent, EmergenceHudView hud, EmergenceUILayout layout,
            bool left, TMP_FontAsset font, out TMP_Text chevron)
        {
            var button = DarkButton(name, parent, new Vector2(left ? 164 : -164, 0), new Vector2(40, 76), left ? "‹" : "›", 26, font);
            var rect = button.transform as RectTransform;
            Anchor(rect, new Vector2(left ? 0 : 1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(left ? 164 : -164, 0), new Vector2(40, 76));
            var label = button.transform.Find("Chevron") ?? button.transform.Find("Label");
            label.name = "Chevron";
            chevron = label.GetComponent<TMP_Text>();
            // 重跑时 DarkButton 使用同一 Chevron，避免重复文字节点。
            var drawer = Ensure<EmergenceDrawerHandle>(button.gameObject);
            Set(drawer, "_hud", hud); Set(drawer, "_layout", layout); Bool(drawer, "_isLeft", left);
            SetClick(button, drawer.Click);
            RemoveGenericAudio(button.gameObject);
            return rect;
        }

        private static Button DarkButton(string name, Transform parent, Vector2 position, Vector2 size,
            string label, float fontSize, TMP_FontAsset font)
        {
            Image image = Image(name, parent, position, size, Sprite("Button_Normal.png"));
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = new Color(0.85f, 0.85f, 0.85f, 1f);
            image.raycastTarget = true;
            var button = Ensure<Button>(image.gameObject);
            Undo.RecordObject(button, "更新布局按钮状态");
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Sprite dark = Sprite("Button_Normal.png");
            button.spriteState = new SpriteState { highlightedSprite = dark, pressedSprite = dark, selectedSprite = dark, disabledSprite = dark };
            // 箭头与选项都使用深底浅字，悬停不切为会吞掉浅字的浅底。
            string textName = image.transform.Find("Chevron") != null ? "Chevron" : "Label";
            var text = Text(textName, image.transform, label, Vector2.zero, size - new Vector2(8, 6), fontSize, font);
            var motion = Ensure<EmergenceButtonMotion>(image.gameObject);
            Set(motion, "_visual", text.rectTransform);
            Set(motion, "_pressedTintGraphic", image);
            Float(motion, "_pressedBrightness", 0.84f);
            Float(motion, "_hoverBrightness", 1.18f);
            return button;
        }

        private static void SetClick(Button button, UnityAction action)
        {
            Undo.RecordObject(button, "设置唯一布局按钮事件");
            button.onClick = new Button.ButtonClickedEvent();
            UnityEventTools.AddPersistentListener(button.onClick, action);
            EditorUtility.SetDirty(button);
        }

        private static void RemoveGenericAudio(GameObject gameObject)
        {
            var feedback = gameObject.GetComponent<UiAudioFeedback>();
            if (feedback != null) Undo.DestroyObjectImmediate(feedback);
        }

        private static void CopyAudioFields(UiAudioFeedback source, GameObject target)
        {
            if (source == null) return;
            var feedback = Ensure<UiAudioFeedback>(target);
            var from = new SerializedObject(source);
            var to = new SerializedObject(feedback);
            foreach (string property in new[] { "_sfx", "_director" })
                to.FindProperty(property).objectReferenceValue = from.FindProperty(property).objectReferenceValue;
            to.FindProperty("_cueId").stringValue = from.FindProperty("_cueId").stringValue;
            foreach (string property in new[] { "_independentOfHearing", "_ignoreListenerPause" })
                to.FindProperty(property).boolValue = from.FindProperty(property).boolValue;
            to.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(feedback);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var existing = parent.Find(name);
            RectTransform rect;
            if (existing != null)
            {
                rect = existing as RectTransform;
                if (rect == null) throw new InvalidOperationException("已存在的 UI 节点不是 RectTransform：" + name);
                Undo.RecordObject(rect, "更新双端 UI 几何");
            }
            else
            {
                var item = new GameObject(name, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(item, "新增双端 UI 节点");
                item.layer = 5;
                rect = item.GetComponent<RectTransform>();
                rect.SetParent(parent, false);
            }
            Anchor(rect, Vector2.one * 0.5f, Vector2.one * 0.5f, position, size);
            return rect;
        }

        private static Image Image(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite)
        {
            var image = Ensure<Image>(Rect(name, parent, position, size).gameObject);
            Undo.RecordObject(image, "更新双端 UI 图片");
            image.sprite = sprite;
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Text(string name, Transform parent, string value, Vector2 position, Vector2 size,
            float fontSize, TMP_FontAsset font)
        {
            var text = Ensure<TextMeshProUGUI>(Rect(name, parent, position, size).gameObject);
            Undo.RecordObject(text, "配置原生得意斜体文字");
            text.text = value;
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.fontStyle = FontStyles.Normal;
            text.fontSize = fontSize;
            text.enableAutoSizing = false;
            text.enableWordWrapping = false;
            text.color = Paper;
            text.alignment = TextAlignmentOptions.Center;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one * 0.5f;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static T Ensure<T>(GameObject target) where T : Component
        {
            var existing = target.GetComponent<T>();
            return existing != null ? existing : Undo.AddComponent<T>(target);
        }

        private static Sprite Sprite(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + name);
            if (sprite == null) throw new InvalidOperationException("缺少既有 UI 图片：" + Art + name);
            return sprite;
        }

        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            var property = data.FindProperty(field);
            if (property == null) throw new MissingFieldException(target.GetType().Name, field);
            property.objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetArray(Object target, string field, Object[] values)
        {
            var data = new SerializedObject(target);
            var property = data.FindProperty(field);
            if (property == null) throw new MissingFieldException(target.GetType().Name, field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void Bool(Object target, string field, bool value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).boolValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Float(Object target, string field, float value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T[] InScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static IEnumerable<string> LevelPaths()
        {
            // 开场、结局与旧 PerceptionWatcher 不在此次接入范围内。
            for (int i = 1; i <= 5; i++) yield return GameSceneCatalog.GetAt(i).Path;
        }

        private static void RequireLevelScene(Scene scene, bool allowLegacy = false)
        {
            bool permitted = LevelPaths().Contains(scene.path) || (allowLegacy && scene.path == LegacyReferencePath);
            if (!scene.IsValid() || !scene.isLoaded || !permitted)
                throw new InvalidOperationException("仅允许更新既有五个正式关卡；旧 PerceptionWatcher 须使用明确的兼容入口。");
        }

        private static long FileId(Object item)
        {
            long id = unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(item).targetObjectId);
            if (id == 0) throw new InvalidOperationException("场景对象还没有稳定 fileID：" + item.name);
            return id;
        }

        private static long[] CanvasIds(Canvas canvas)
        {
            var result = new HashSet<long>();
            foreach (Transform node in canvas.GetComponentsInChildren<Transform>(true))
            {
                // TMP can create a transient fallback-atlas submesh after SaveScene.
                // It is rebuilt from its parent text and has no serialized scene block.
                long nodeId = unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(node.gameObject).targetObjectId);
                if (nodeId == 0 && node.GetComponent<TMP_SubMeshUI>() != null) continue;
                result.Add(FileId(node.gameObject));
                foreach (var component in node.GetComponents<Component>())
                    if (component != null) result.Add(FileId(component));
            }
            return result.OrderBy(id => id).ToArray();
        }

        private static string ReportPath()
        {
            string configured = Environment.GetEnvironmentVariable("CODEX_UI_LAYOUT_REPORT");
            return Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ? "UILayoutInstallReport.json" : configured);
        }

        private static string BackupScene(string scenePath, string hash)
        {
            string directory = Path.Combine(Path.GetDirectoryName(ReportPath()), "SceneBackups");
            Directory.CreateDirectory(directory);
            string file = Path.GetFileNameWithoutExtension(scenePath) + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff") + "_" + hash.Substring(0, 12) + ".unity";
            string destination = Path.Combine(directory, file);
            File.Copy(scenePath, destination, false);
            return destination;
        }

        private static string HashFile(string path)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", string.Empty).ToLowerInvariant();
        }

        private static void WriteReport(IEnumerable<SceneReport> scenes)
        {
            string path = ReportPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = new InstallReport { createdUtc = DateTime.UtcNow.ToString("O"), scenes = scenes.ToArray() };
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            Debug.Log("双端 UI 接入报告：" + path);
        }
    }
}
