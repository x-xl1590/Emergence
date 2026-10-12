using System;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>在唯一正式场景中增量接入表现层，保留世界对象、感官与字幕文案。</summary>
    public static class EmergenceUISetup
    {
        private const string Art = "Assets/Art/UI/EmergenceV18/";
        private const string ScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        private static readonly Color Paper = new Color(0.894f, 0.890f, 0.910f, 1f);
        private static readonly Color Cyan = new Color(0.776f, 0.961f, 0.984f, 1f);
        private static Material _flow;
        private static TMP_FontAsset _font;
        private static readonly Vector2[] SenseCenters = { new Vector2(56, 132), new Vector2(76, 262), new Vector2(184, 338), new Vector2(316, 354) };

        public static void BuildBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("批处理入口仅用于隔离工程。");
            EditorSceneManager.OpenScene(ScenePath);
            Install();
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("EMERGENCE_UI_SETUP_PASS");
        }

        [MenuItem("Perception/UI/接入蟹爪兰圆形界面")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Object.FindObjectOfType<PlayerController>(true);
            var presenter = Object.FindObjectOfType<ScreenTextPresenter>(true);
            var views = Object.FindObjectsOfType<SenseToggleButton>(true);
            if (player == null || presenter == null || views.Length != 4)
                throw new InvalidOperationException("请在含四感官 HUD 与字幕组件的正式场景中执行。");
            Canvas canvas = views[0].GetComponentInParent<Canvas>();
            if (canvas.GetComponent<EmergenceHudView>() != null)
                throw new InvalidOperationException("场景已经接入此版 UI，请直接修改已接线的控件。");
            ImportArt();
            _font = new SerializedObject(presenter).FindProperty("_label").objectReferenceValue is TMP_Text existing ? existing.font : null;
            if (_font == null) throw new InvalidOperationException("保留原字幕字体失败，请先配置中文字体。");
            _flow = FlowMaterial();
            var interaction = player.GetComponent<InteractionController>();
            var health = player.GetComponent<Health>();
            var senses = player.GetComponent<SenseController>();
            var hud = canvas.gameObject.AddComponent<EmergenceHudView>();
            canvas.gameObject.AddComponent<EmergenceFlowClock>();
            var menu = canvas.gameObject.AddComponent<EmergencePauseMenu>();
            var dialogue = canvas.gameObject.AddComponent<EmergenceDialogueView>();
            var group = Rect("Game HUD", canvas.transform, Vector2.zero, Vector2.zero);
            Stretch(group);
            var gameGroup = group.gameObject.AddComponent<CanvasGroup>();

            Image frame = Picture("Game Frame", group, "GameFrame.png", Vector2.zero, Vector2.zero);
            Stretch(frame.rectTransform);
            frame.color = new Color(1f, 1f, 1f, 0.30f);
            frame.material = _flow;
            var senseRow = views[0].transform.parent as RectTransform;
            senseRow.SetParent(group, false);
            if (senseRow.TryGetComponent<HorizontalLayoutGroup>(out var layout)) Object.DestroyImmediate(layout);
            Anchor(senseRow, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48f, 48f), new Vector2(420f, 420f));
            var kinds = new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
            for (int i = 0; i < kinds.Length; i++)
            {
                var view = views.Single(v => new SerializedObject(v).FindProperty("_kind").intValue == (int)kinds[i]);
                var slot = (RectTransform)view.transform;
                Anchor(slot, Vector2.zero, new Vector2(0.5f, 0.5f), SenseCenters[i], new Vector2(112f, 112f));
                var data = new SerializedObject(view);
                var button = (Button)data.FindProperty("_button").objectReferenceValue;
                string id = kinds[i].ToString().ToLowerInvariant();
                Sprite off = SenseSprite(id, "off");
                Sprite on = SenseSprite(id, "on");
                Set(view, "_offSprite", off);
                Set(view, "_onSprite", on);
                Image background = button.GetComponent<Image>();
                background.sprite = Sprite("CircleBase.png");
                background.color = Color.white;
                background.raycastTarget = false;
                button.image.sprite = off;
                button.image.color = Color.white;
                button.image.raycastTarget = true;
                Stretch(button.image.rectTransform);
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { highlightedSprite = SenseSprite(id, "focused"),
                    pressedSprite = SenseSprite(id, "pressed"), selectedSprite = off };
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.gameObject.AddComponent<EmergenceCircleRaycast>();
                var motion = button.gameObject.AddComponent<EmergenceButtonMotion>();
                Set(motion, "_visual", button.image.rectTransform);
                Image ring = Picture("Flow Ring", button.transform, "CircleRing.png", Vector2.zero, Vector2.zero);
                Stretch(ring.rectTransform);
                ring.material = _flow;
                Picture("Key Badge", button.transform, "CircleBase.png", new Vector2(0f, -40f), new Vector2(28f, 22f));
                var key = Text("Key", button.transform, (i + 1).ToString(), new Vector2(0f, -40f), new Vector2(24f, 20f), 16f);
                key.color = Color.white;
            }

            Button interactButton = Circle("Interact", group, "InteractIcon.png", new Vector2(-182, 192), 112f, new Vector2(1, 0));
            UnityEventTools.AddPersistentListener(interactButton.onClick, player.TryInteract);
            Button handle = Circle("Cluster Toggle", group, null, new Vector2(-90, 486), 56f, new Vector2(1, 0));
            var handleImage = Picture("Handle Face", handle.transform, "Handle_Expanded.png", Vector2.zero, new Vector2(56, 56));
            UnityEventTools.AddPersistentListener(handle.onClick, hud.ToggleCluster);
            Button pause = Circle("Pause", group, "PauseIcon.png", new Vector2(-60, -60), 64f, new Vector2(1, 1));
            UnityEventTools.AddPersistentListener(pause.onClick, menu.Open);

            var life = Rect("Life", group, new Vector2(56, -54), new Vector2(210, 42));
            life.anchorMin = life.anchorMax = new Vector2(0, 1);
            life.pivot = new Vector2(0, 0.5f);
            var lifeLabel = Text("Label", life, "生命", new Vector2(26, 21), new Vector2(52, 36), 24f);
            lifeLabel.rectTransform.anchorMin = lifeLabel.rectTransform.anchorMax = Vector2.zero;
            Image rail = Plain("Rail", life, new Color(0.16f, 0.16f, 0.18f, 0.9f), new Vector2(110, 0), new Vector2(112, 7));
            rail.rectTransform.anchorMin = rail.rectTransform.anchorMax = Vector2.zero;
            rail.rectTransform.anchoredPosition = new Vector2(140, 20);
            Image fill = Plain("Fill", rail.transform, Cyan, Vector2.zero, Vector2.zero);
            Stretch(fill.rectTransform);
            // 原生白色矩形由锚点控制长度，不把深色圆盘拉伸成看不清的生命条。

            GameObject pausePanel = Overlay("Pause Overlay", canvas.transform, "暂停", out RectTransform pauseCard);
            UnityEventTools.AddPersistentListener(StandardButton("Resume", pauseCard, "继续", new Vector2(0, 72)).onClick, menu.Resume);
            UnityEventTools.AddPersistentListener(StandardButton("Retry", pauseCard, "重试", new Vector2(0, -44)).onClick, menu.Retry);
            UnityEventTools.AddPersistentListener(StandardButton("Return Title", pauseCard, "返回标题", new Vector2(0, -160)).onClick, menu.ReturnToTitle);
            GameObject titlePanel = Overlay("Title Overlay", canvas.transform, "涌现", out RectTransform titleCard);
            UnityEventTools.AddPersistentListener(StandardButton("Start", titleCard, "开始", new Vector2(0, -20)).onClick, menu.StartGame);
            pausePanel.SetActive(false);
            titlePanel.SetActive(false);

            var dialogueCanvas = Rect("Dialogue HUD", canvas.transform, Vector2.zero, Vector2.zero);
            Stretch(dialogueCanvas);
            Image dialoguePanel = Picture("NPC Dialogue", dialogueCanvas, "Panel_Dialogue.png", new Vector2(-140f, 202f), new Vector2(1200, 310));
            dialoguePanel.rectTransform.anchorMin = dialoguePanel.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            var speaker = Text("Speaker", dialoguePanel.transform, string.Empty, new Vector2(0, 40), new Vector2(910, 46), 30f);
            speaker.alignment = TextAlignmentOptions.MidlineLeft;
            speaker.color = Cyan;
            var viewport = Plain("Dialogue Viewport", dialoguePanel.transform, Color.clear, new Vector2(0, -60), new Vector2(910, 124));
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var body = Text("Dialogue", viewport.transform, string.Empty, Vector2.zero, new Vector2(910, 124), 28f);
            body.rectTransform.anchorMin = new Vector2(0, 1);
            body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.pivot = new Vector2(0.5f, 1);
            body.rectTransform.sizeDelta = Vector2.zero;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            body.alignment = TextAlignmentOptions.TopLeft;
            body.enableWordWrapping = true;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = body.rectTransform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            Button next = Circle("Continue Dialogue", dialoguePanel.transform, null, new Vector2(536, -94), 56, new Vector2(0.5f, 0.5f));
            Text("Arrow", next.transform, "›", Vector2.zero, new Vector2(48, 48), 36f);
            UnityEventTools.AddPersistentListener(next.onClick, player.TryInteract);
            OptionalOrnament(dialoguePanel.transform, "Panel_Dialogue_Ornament.png");
            dialoguePanel.gameObject.SetActive(false);
            var prompt = Text("Interaction Prompt", group, string.Empty, new Vector2(0, 48), new Vector2(320, 40), 24f);
            prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = new Vector2(0.5f, 0);

            Set(hud, "_player", player); Set(hud, "_senses", senses); Set(hud, "_interaction", interaction);
            Set(hud, "_health", health); Set(hud, "_gameHud", gameGroup); Set(hud, "_senseSlots", senseRow.gameObject);
            Set(hud, "_handle", handle.gameObject); Set(hud, "_handleImage", handleImage);
            Set(hud, "_interact", interactButton.gameObject);
            Set(hud, "_handleExpanded", Sprite("Handle_Expanded.png")); Set(hud, "_handleCollapsed", Sprite("Handle_Collapsed.png"));
            Set(hud, "_lifeFill", fill); Set(hud, "_lifeGlow", fill);
            Set(menu, "_player", player); Set(menu, "_interaction", interaction); Set(menu, "_password", player.GetComponent<PasswordPanel>());
            Set(menu, "_pausePanel", pausePanel); Set(menu, "_titlePanel", titlePanel);
            Set(dialogue, "_interaction", interaction); Set(dialogue, "_panel", dialoguePanel.gameObject);
            Set(dialogue, "_speaker", speaker); Set(dialogue, "_body", body); Set(dialogue, "_prompt", prompt); Set(dialogue, "_interactButton", interactButton);
            Set(dialogue, "_scroll", scroll);
            Bool(interaction, "_useCanvasView", true);
            var healthPresenter = player.GetComponent<PlayerHealthPresenter>();
            if (healthPresenter != null) Bool(healthPresenter, "_useCanvasView", true);
            StyleNarration(presenter);
            foreach (Transform item in canvas.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 5;
            // 主场景可被重试重新载入；不移除用户其他有效场景。
            var scenes = EditorBuildSettings.scenes.Where(s => File.Exists(s.path)).ToList();
            var main = scenes.Find(s => s.path == ScenePath);
            if (main != null) main.enabled = true;
            else scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        }

        private static void StyleNarration(ScreenTextPresenter presenter)
        {
            var label = (TMP_Text)new SerializedObject(presenter).FindProperty("_label").objectReferenceValue;
            // 恢复 ScreenText 原金色字幕；NPC 对话有独立面板，不能给开场共用播放器套框。
            Anchor(label.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 240));
            label.fontSize = 30f;
            label.color = new Color(0.86f, 0.82f, 0.61f, 1f);
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            var legacyFrame = presenter.transform.Find("Narration Frame");
            CanvasGroup group = legacyFrame != null ? legacyFrame.GetComponent<CanvasGroup>() : null;
            if (group != null)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
                group.interactable = false;
            }
            if (legacyFrame != null) legacyFrame.gameObject.SetActive(false);
            var style = presenter.GetComponent<EmergenceNarrationFrame>();
            if (style == null) style = presenter.gameObject.AddComponent<EmergenceNarrationFrame>();
            Set(style, "_presenter", presenter); Set(style, "_label", label); Set(style, "_frame", group);
        }

        [MenuItem("Perception/UI/恢复原金色字幕与对话框样式")]
        public static void RestoreNarrationStyle()
        {
            if (Application.isPlaying) return;
            var presenter = Object.FindObjectOfType<ScreenTextPresenter>(true);
            if (presenter == null) throw new InvalidOperationException("请打开含 Screen Text 的正式场景。");
            StyleNarration(presenter);
            EditorSceneManager.MarkSceneDirty(presenter.gameObject.scene);
        }

        private static GameObject Overlay(string name, Transform parent, string title, out RectTransform card)
        {
            Image dim = Plain(name, parent, new Color(0.025f, 0.025f, 0.035f, 0.86f), Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var overlayCanvas = dim.gameObject.AddComponent<Canvas>();
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = 150;
            dim.gameObject.AddComponent<GraphicRaycaster>();
            Image panel = Picture("Panel", dim.transform, "Panel_Pause.png", Vector2.zero, new Vector2(800, 680));
            card = panel.rectTransform;
            OptionalOrnament(card, "Panel_Pause_Ornament.png");
            var titleArt = Picture("Title", card, title == "暂停" ? "Title_Paused.png" : "Title_Game.png", new Vector2(0, 218),
                title == "暂停" ? new Vector2(116, 61) : new Vector2(177, 86));
            titleArt.preserveAspect = true;
            var motion = card.gameObject.AddComponent<EmergenceButtonMotion>();
            // 以自身作入场动画对象，不影响全屏遮罩的交互范围。
            Set(motion, "_visual", card);
            return dim.gameObject;
        }

        private static Button StandardButton(string name, Transform parent, string label, Vector2 position)
        {
            Image image = Picture(name, parent, "Button_Normal.png", position, new Vector2(520, 86));
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.spriteState = new SpriteState { highlightedSprite = Sprite("Button_Highlighted.png"), pressedSprite = Sprite("Button_Pressed.png") };
            RectTransform labelRect;
            string labelAsset = FixedLabelAsset(label);
            if (labelAsset != null && OptionalSprite(labelAsset) != null)
            {
                var art = Picture("Label", button.transform, labelAsset, Vector2.zero, OptionalSprite(labelAsset).rect.size * 0.9f);
                art.preserveAspect = true;
                labelRect = art.rectTransform;
            }
            else labelRect = Text("Label", button.transform, label, Vector2.zero, new Vector2(450, 60), 30f).rectTransform;
            var motion = image.gameObject.AddComponent<EmergenceButtonMotion>();
            Set(motion, "_visual", labelRect);
            if (name == "Resume" || name == "Start") ConfigurePrimaryButton(button);
            else ConfigureSecondaryButton(button);
            return button;
        }

        private static void ConfigurePrimaryButton(Button button)
        {
            Sprite light = Sprite("Button_Highlighted.png");
            button.image.sprite = light;
            button.image.overrideSprite = null;
            button.image.color = Color.white;
            var states = button.spriteState;
            states.highlightedSprite = states.pressedSprite = states.selectedSprite = light;
            button.spriteState = states;
            Set(button.GetComponent<EmergenceButtonMotion>(), "_pressedTintGraphic", button.image);
            Float(button.GetComponent<EmergenceButtonMotion>(), "_pressedBrightness", 0.90f);
            Float(button.GetComponent<EmergenceButtonMotion>(), "_hoverBrightness", 1f);
        }

        private static void ConfigureSecondaryButton(Button button)
        {
            Sprite dark = Sprite("Button_Normal.png");
            button.image.sprite = dark;
            button.image.overrideSprite = null;
            // UI 顶点色上限为 1，保留少量亮度余量才能让悬停真实变亮。
            button.image.color = new Color(0.85f, 0.85f, 0.85f, 1f);
            var states = button.spriteState;
            states.highlightedSprite = states.selectedSprite = dark;
            states.pressedSprite = Sprite("Button_Pressed.png");
            button.spriteState = states;
            var motion = button.GetComponent<EmergenceButtonMotion>();
            Set(motion, "_pressedTintGraphic", button.image);
            Float(motion, "_pressedBrightness", 1f);
            Float(motion, "_hoverBrightness", 1.18f);
        }

        private static string FixedLabelAsset(string label)
        {
            switch (label)
            {
                case "继续": return "Label_Resume.png";
                case "重试": return "Label_Retry.png";
                case "返回标题": return "Label_ReturnTitle.png";
                case "开始": return "Label_Start.png";
                default: return null;
            }
        }

        /// <summary>只更新已接入 UI 的几何和固定标签，不重建或删除世界对象。</summary>
        public static void RefineLayoutBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene(ScenePath);
            RefineLayout();
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("EMERGENCE_UI_LAYOUT_PASS");
        }

        [MenuItem("Perception/UI/更新圆形间距与文本留白")]
        public static void RefineLayout()
        {
            if (Application.isPlaying) return;
            var hud = Object.FindObjectOfType<EmergenceHudView>(true);
            if (hud == null) throw new InvalidOperationException("请先接入圆形界面。");
            ImportArt();
            var kinds = new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
            foreach (var view in Object.FindObjectsOfType<SenseToggleButton>(true))
            {
                var data = new SerializedObject(view);
                var kind = (SenseKind)data.FindProperty("_kind").intValue;
                int index = Array.IndexOf(kinds, kind);
                if (index < 0) continue;
                Anchor((RectTransform)view.transform, Vector2.zero, new Vector2(0.5f, 0.5f), SenseCenters[index], new Vector2(112, 112));
                var button = (Button)data.FindProperty("_button").objectReferenceValue;
                // 旧工程 Icon 留有正 SizeDelta，会让图案比圆形热区大一圈；归一到槽位。
                Stretch(button.image.rectTransform);
                var key = button.transform.Find("Key") as RectTransform;
                if (key != null)
                {
                    key.anchoredPosition = new Vector2(0, -40);
                    key.GetComponent<TMP_Text>().color = Color.white;
                    var badge = button.transform.Find("Key Badge");
                    if (badge == null) badge = Picture("Key Badge", button.transform, "CircleBase.png", new Vector2(0, -40), new Vector2(28, 22)).transform;
                    badge.gameObject.layer = button.gameObject.layer;
                    // 重复更新也必须保持底牌在前、数字在后；移动节点后原 siblingIndex 已不再可靠。
                    badge.SetAsLastSibling();
                    key.SetAsLastSibling();
                }
            }
            var dialogue = Object.FindObjectOfType<EmergenceDialogueView>(true);
            var dialogueData = new SerializedObject(dialogue);
            var speaker = (TMP_Text)dialogueData.FindProperty("_speaker").objectReferenceValue;
            speaker.rectTransform.anchoredPosition = new Vector2(0, 40);
            speaker.rectTransform.sizeDelta = new Vector2(910, 46);
            var scroll = (ScrollRect)dialogueData.FindProperty("_scroll").objectReferenceValue;
            scroll.viewport.anchoredPosition = new Vector2(0, -60);
            scroll.viewport.sizeDelta = new Vector2(910, 124);
            var presenter = Object.FindObjectOfType<ScreenTextPresenter>(true);
            StyleNarration(presenter);
            foreach (var button in hud.GetComponentsInChildren<Button>(true))
            {
                if (button.name == "Resume" || button.name == "Start") ConfigurePrimaryButton(button);
                else if (button.name == "Retry" || button.name == "Return Title") ConfigureSecondaryButton(button);
                var child = button.transform.Find("Label");
                if (child == null) continue;
                string assetName = "Label_" + button.name.Replace(" ", string.Empty) + ".png";
                Sprite sprite = OptionalSprite(assetName);
                if (sprite == null) continue;
                if (child.TryGetComponent<TMP_Text>(out var text)) Object.DestroyImmediate(text);
                Image art = child.GetComponent<Image>();
                if (art == null) art = child.gameObject.AddComponent<Image>();
                art.sprite = sprite;
                art.color = Color.white;
                art.preserveAspect = true;
                art.raycastTarget = false;
                art.rectTransform.sizeDelta = sprite.rect.size * 0.9f;
            }
            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        }

        private static Button Circle(string name, Transform parent, string iconName, Vector2 position, float size, Vector2 anchor)
        {
            Image face = Picture(name, parent, "CircleBase.png", position, new Vector2(size, size));
            face.rectTransform.anchorMin = face.rectTransform.anchorMax = anchor;
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.SpriteSwap;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // 所有圆形操作按钮同样由 UGUI 负责状态，原图标不参与改色。
            button.spriteState = new SpriteState { highlightedSprite = OptionalSprite("Circle_Highlighted.png") ?? Sprite("CircleBase.png"),
                pressedSprite = OptionalSprite("Circle_Pressed.png") ?? Sprite("CircleBase.png") };
            face.gameObject.AddComponent<EmergenceCircleRaycast>();
            RectTransform visual = Rect("Visual", face.transform, Vector2.zero, new Vector2(size, size));
            Image ring = Picture("Flow Ring", visual, "CircleRing.png", Vector2.zero, new Vector2(size, size));
            ring.material = _flow;
            if (iconName != null) Picture("Icon", visual, iconName, Vector2.zero, new Vector2(size, size));
            var motion = face.gameObject.AddComponent<EmergenceButtonMotion>();
            Set(motion, "_visual", visual);
            return button;
        }

        private static void OptionalOrnament(Transform parent, string name)
        {
            if (OptionalSprite(name) == null) return;
            var ornament = Picture("Floral Flow", parent, name, Vector2.zero, Vector2.zero);
            Stretch(ornament.rectTransform);
            ornament.material = _flow;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Picture(string name, Transform parent, string sprite, Vector2 position, Vector2 size)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = Sprite(sprite);
            image.raycastTarget = false;
            return image;
        }

        private static Image Plain(string name, Transform parent, Color color, Vector2 position, Vector2 size)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string content, Vector2 position, Vector2 size, float fontSize)
        {
            var text = Rect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = fontSize;
            text.color = Paper;
            text.alignment = TextAlignmentOptions.Center;
            text.richText = false;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot; rect.anchoredPosition = position; rect.sizeDelta = size;
        }

        private static Sprite Sprite(string name) => OptionalSprite(name) ?? throw new InvalidOperationException("缺少 UI 图形：" + Art + name);
        private static Sprite OptionalSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name);
        private static Sprite SenseSprite(string id, string state) => OptionalSprite("sense_" + id + "_" + state + ".png") ??
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/ui_symbol/states/" + id + "_" + state + ".png") ??
            throw new InvalidOperationException("缺少感官状态图：" + id + "_" + state);

        private static void ImportArt()
        {
            AssetDatabase.Refresh();
            ArtManifest manifest = JsonUtility.FromJson<ArtManifest>(File.ReadAllText(Art + "AssetLayout.json"));
            foreach (string file in Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.spritePixelsPerUnit = 100f;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 4096;
                var entry = manifest.assets.FirstOrDefault(a => a.name == Path.GetFileName(path));
                if (entry != null && entry.border != null && entry.border.Length == 4)
                {
                    float x = entry.border[0], y = entry.border[1], z = entry.border[2], w = entry.border[3];
                    // 个别原始裁切图的推荐边距相加略大于贴图，保持比例并留两像素中心。
                    float horizontal = Mathf.Min(1f, (entry.width - 2f) / Mathf.Max(1f, x + z));
                    float vertical = Mathf.Min(1f, (entry.height - 2f) / Mathf.Max(1f, y + w));
                    importer.spriteBorder = new Vector4(x * horizontal, y * vertical, z * horizontal, w * vertical);
                }
                importer.SaveAndReimport();
            }
        }

        [Serializable] private sealed class ArtManifest { public ArtEntry[] assets; }
        [Serializable] private sealed class ArtEntry { public string name; public int width; public int height; public float[] border; }

        private static Material FlowMaterial()
        {
            const string path = "Assets/Materials/UI/EmergenceV18Flow.mat";
            Directory.CreateDirectory("Assets/Materials/UI");
            AssetDatabase.Refresh();
            var shader = Shader.Find("Perception/UI/Floral Flow");
            if (shader == null) throw new InvalidOperationException("缺少花纹流光 Shader。");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private static void Set(Object target, string name, Object value)
        {
            if (target == null) throw new InvalidOperationException("接线对象为空：" + name);
            var data = new SerializedObject(target); data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Bool(Object target, string name, bool value)
        {
            var data = new SerializedObject(target); data.FindProperty(name).boolValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Float(Object target, string name, float value)
        {
            var data = new SerializedObject(target); data.FindProperty(name).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
