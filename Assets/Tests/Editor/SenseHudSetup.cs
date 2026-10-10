using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class SenseHudSetup
    {
        public static void BuildBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Perception/UI/接入右下角感官按钮")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            if (Object.FindObjectOfType<SenseToggleButton>(true) != null)
                throw new InvalidOperationException("场景已存在感官按钮，请直接调整现有 Sense HUD。");
            var player = Object.FindObjectOfType<PlayerController>(true);
            if (player == null) throw new InvalidOperationException("场景缺少 PlayerController。");
            var senses = player.GetComponent<SenseController>();
            var root = new GameObject("Sense HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(root, "添加感官 UI");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var row = new GameObject("Sense Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(root.transform, false);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-32, 32);
            rect.sizeDelta = new Vector2(420, 96);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var kinds = new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
            foreach (var kind in kinds)
            {
                var slot = new GameObject(kind + " Slot", typeof(RectTransform), typeof(SenseToggleButton));
                slot.transform.SetParent(row.transform, false);
                ((RectTransform)slot.transform).sizeDelta = new Vector2(96, 96);
                var buttonObject = new GameObject(kind + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
                buttonObject.transform.SetParent(slot.transform, false);
                var buttonRect = (RectTransform)buttonObject.transform;
                buttonRect.anchorMin = Vector2.zero;
                buttonRect.anchorMax = Vector2.one;
                buttonRect.sizeDelta = Vector2.zero;
                string id = kind.ToString().ToLowerInvariant();
                var image = buttonObject.GetComponent<Image>();
                image.sprite = Sprite(id, "off");
                image.preserveAspect = true;
                var button = buttonObject.GetComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.SpriteSwap;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.spriteState = new SpriteState
                {
                    highlightedSprite = Sprite(id, "focused"),
                    pressedSprite = Sprite(id, "pressed"),
                    selectedSprite = Sprite(id, "off")
                };
                var view = slot.GetComponent<SenseToggleButton>();
                Set(view, "_player", player);
                Set(view, "_senses", senses);
                Set(view, "_button", button);
                Set(view, "_offSprite", Sprite(id, "off"));
                Set(view, "_onSprite", Sprite(id, "on"));
                var data = new SerializedObject(view);
                data.FindProperty("_kind").intValue = (int)kind;
                data.ApplyModifiedPropertiesWithoutUndo();
                // Inspector 中可见的持久点击事件；不在运行时偷偷追加第二份监听。
                UnityEventTools.AddPersistentListener(button.onClick, view.Toggle);
            }
            if (Object.FindObjectOfType<EventSystem>(true) == null)
            {
                var events = new GameObject("UI EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                events.GetComponent<EventSystem>().sendNavigationEvents = false;
                Undo.RegisterCreatedObjectUndo(events, "添加 UI 事件系统");
            }
            foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 5;
            AddButtonBackgrounds();
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Selection.activeGameObject = root;
        }

        public static void AddBackgroundsBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            AddButtonBackgrounds();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void AddBackgroundsAndCheckBatch()
        {
            AddBackgroundsBatch();
            SenseHudChecks.RunBatch();
        }

        [MenuItem("Perception/UI/为感官按钮添加开场同色背景")]
        public static void AddButtonBackgrounds()
        {
            if (Application.isPlaying) return;
            var opening = Object.FindObjectOfType<Perception.World.OpeningSuspendedDiamond>(true);
            if (opening == null) throw new InvalidOperationException("缺少开场背景引用。");
            var material = new SerializedObject(opening).FindProperty("_backgroundMaterial").objectReferenceValue as Material;
            if (material == null) throw new InvalidOperationException("开场未配置背景材质。");
            Color color = material.GetColor("_Color");
            color.a = 1f;
            var disc = GetBackgroundDisc();
            foreach (var view in Object.FindObjectsOfType<SenseToggleButton>(true))
            {
                var button = new SerializedObject(view).FindProperty("_button").objectReferenceValue as Button;
                if (button == null || button.transform.Find("Icon") != null) continue;
                var background = button.GetComponent<Image>();
                if (background == null) continue;
                var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(iconObject, "添加感官按钮底色");
                iconObject.layer = button.gameObject.layer;
                iconObject.transform.SetParent(button.transform, false);
                var rect = (RectTransform)iconObject.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = Vector2.zero;
                var icon = iconObject.GetComponent<Image>();
                icon.sprite = background.sprite;
                icon.color = background.color;
                icon.preserveAspect = true;
                Undo.RecordObject(button, "设置按钮图标目标");
                Undo.RecordObject(background, "设置按钮底色");
                button.targetGraphic = icon;
                // Button 的原生图片切换只影响图标；父级 Image 持续遮挡后面的场景。
                background.overrideSprite = null;
                background.sprite = disc;
                background.preserveAspect = true;
                background.color = color;
                background.raycastTarget = false;
                EditorSceneManager.MarkSceneDirty(button.gameObject.scene);
            }
        }

        private static Sprite GetBackgroundDisc()
        {
            const string path = "Assets/Art/ui_symbol/SenseButtonDisc.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;
            // 与 512 像素状态图共用中心和外圈尺寸；只生成纯色圆盘，不修改原图。
            const int size = 512;
            const float radius = 240f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
                    byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radius + 0.5f - distance));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite Sprite(string id, string state)
        {
            string path = "Assets/Art/ui_symbol/states/" + id + "_" + state + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("缺少 Sprite：" + path);
            return sprite;
        }

        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
