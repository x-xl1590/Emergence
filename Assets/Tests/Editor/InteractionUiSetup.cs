using System;
using Perception.Player;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>增量创建常驻 UGUI，复用用户的 Game HUD 和暂停布局，不重建关卡或修改终端数据。</summary>
    public static class InteractionUiSetup
    {
        private static readonly Color Ink = new Color(0.86f, 0.82f, 0.61f, 1f);
        private static readonly Color Backdrop = new Color(0.10f, 0.135f, 0.145f, 0.97f);

        [MenuItem("Perception/UI/接入对话密码与暂停 %&u")]
        public static void Install()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请先退出 Play Mode。");
            var player = Object.FindObjectOfType<PlayerController>(true);
            var hud = GameObject.Find("Game HUD");
            var text = Object.FindObjectOfType<ScreenTextPresenter>(true);
            if (player == null || hud == null || hud.GetComponent<Canvas>() == null || text == null)
                throw new InvalidOperationException("需要主场景 Player、Game HUD Canvas 和已配置字体的 Screen Text。");
            var label = new SerializedObject(text).FindProperty("_label").objectReferenceValue as TMP_Text;
            if (label == null || label.font == null) throw new InvalidOperationException("请先配置字幕字体。");
            var font = label.font;
            var interaction = player.GetComponent<InteractionController>();
            var password = player.GetComponent<PasswordPanel>();
            var pauseRoot = hud.transform.Find("Pause Panel");
            var pauseButton = hud.transform.Find("Pause Button")?.GetComponent<Button>();
            var resumeButton = pauseRoot?.Find("Continue Button")?.GetComponent<Button>();
            if (interaction == null || password == null || pauseRoot == null || pauseButton == null || resumeButton == null)
                throw new InvalidOperationException("缺少交互组件、密码控制器或已有 Pause Panel/Pause Button/Continue Button。");

            var pause = hud.GetComponent<PauseMenuController>();
            if (pause == null) pause = Undo.AddComponent<PauseMenuController>(hud);
            Set(pause, "_player", player);
            Set(pause, "_interaction", interaction);
            Set(pause, "_password", password);
            Set(pause, "_panelRoot", pauseRoot.gameObject);
            Set(pause, "_pauseButton", pauseButton);
            Set(pause, "_respawn", Object.FindObjectOfType<PlayerRespawn>(true));
            Set(password, "_pauseMenu", pause);
            // 只移除复制感官按钮遗留的错误监听，其余用户事件保留。
            Undo.RecordObject(pauseButton, "连接暂停按钮");
            for (int i = pauseButton.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                if (pauseButton.onClick.GetPersistentTarget(i) is SenseToggleButton)
                    UnityEventTools.RemovePersistentListener(pauseButton.onClick, i);
            Hook(pauseButton, pause.Open);
            Hook(resumeButton, pause.Resume);
            var retryButton = pauseRoot.Find("Retry Button")?.GetComponent<Button>();
            if (retryButton != null) Hook(retryButton, pause.Retry);
            Overlay(pauseRoot.gameObject, 200);

            var view = hud.GetComponent<NpcDialogueView>();
            if (view == null) view = Undo.AddComponent<NpcDialogueView>(hud);
            Set(view, "_interaction", interaction);
            var dialogue = hud.transform.Find("NPC Dialogue");
            if (dialogue == null)
            {
                dialogue = Rect("NPC Dialogue", hud.transform, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(880, 230));
                Image(dialogue.gameObject, Backdrop, false);
                Text("Speaker Name", dialogue, font, new Vector2(0, 74), new Vector2(816, 40), 28, TextAlignmentOptions.Left);
                Text("Dialogue Text", dialogue, font, new Vector2(0, 0), new Vector2(816, 110), 26, TextAlignmentOptions.TopLeft);
            }
            var prompt = hud.transform.Find("Interaction Prompt");
            if (prompt == null)
            {
                prompt = Text("Interaction Prompt", hud.transform, font, new Vector2(0, 48), new Vector2(900, 42), 24, TextAlignmentOptions.Center).transform;
                ((RectTransform)prompt).anchorMin = ((RectTransform)prompt).anchorMax = new Vector2(0.5f, 0);
            }
            Set(view, "_dialogueRoot", dialogue.gameObject);
            Set(view, "_speakerName", dialogue.Find("Speaker Name").GetComponent<TMP_Text>());
            Set(view, "_line", dialogue.Find("Dialogue Text").GetComponent<TMP_Text>());
            Set(view, "_prompt", prompt.GetComponent<TMP_Text>());

            var passwordRoot = hud.transform.Find("Password Panel");
            if (passwordRoot == null)
            {
                passwordRoot = Rect("Password Panel", hud.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                Stretch((RectTransform)passwordRoot);
                Image(passwordRoot.gameObject, new Color(0, 0, 0, 0.60f), true);
                var frame = Rect("Frame", passwordRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 380));
                Image(frame.gameObject, Backdrop, true);
                Text("Title", frame, font, new Vector2(0, 142), new Vector2(540, 48), 30, TextAlignmentOptions.Center).text = "输入四位密码";
                for (int i = 0; i < 4; i++)
                {
                    var slot = Rect("Digit " + (i + 1), frame, new Vector2(0.5f, 0.5f), new Vector2(-180 + 120 * i, 40), new Vector2(100, 110));
                    Image(slot.gameObject, new Color(0.22f, 0.26f, 0.25f, 1), true);
                    var digit = slot.gameObject.AddComponent<PasswordDigitSlot>();
                    var digitLabel = Text("Value", slot, font, Vector2.zero, new Vector2(100, 110), 54, TextAlignmentOptions.Center);
                    digitLabel.text = "0";
                    Set(digit, "_label", digitLabel);
                }
                Text("Instructions", frame, font, new Vector2(0, -40), new Vector2(550, 36), 22, TextAlignmentOptions.Center).text = "上下拖拽或滚轮调整数字";
                Text("Message", frame, font, new Vector2(0, -80), new Vector2(550, 40), 24, TextAlignmentOptions.Center);
                MakeButton("Confirm", frame, font, new Vector2(-135, -140), "确认 · Enter");
                MakeButton("Close", frame, font, new Vector2(135, -140), "关闭 · Esc");
            }
            Overlay(passwordRoot.gameObject, 150);
            var passwordFrame = passwordRoot.Find("Frame");
            Set(password, "_panelRoot", passwordRoot.gameObject);
            Set(password, "_messageLabel", passwordFrame.Find("Message").GetComponent<TMP_Text>());
            var serialized = new SerializedObject(password);
            var slots = serialized.FindProperty("_slots");
            slots.arraySize = 4;
            for (int i = 0; i < 4; i++) slots.GetArrayElementAtIndex(i).objectReferenceValue = passwordFrame.Find("Digit " + (i + 1)).GetComponent<PasswordDigitSlot>();
            serialized.ApplyModifiedProperties();
            Hook(passwordFrame.Find("Confirm").GetComponent<Button>(), password.ConfirmFromButton);
            Hook(passwordFrame.Find("Close").GetComponent<Button>(), password.Close);

            if (Object.FindObjectOfType<EventSystem>(true) == null)
                Undo.RegisterCreatedObjectUndo(new GameObject("UI EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)), "添加事件系统");
            // Enter/Esc 由面板控制器处理，避免选中按钮的 Submit 再次触发同一输入。
            foreach (var events in Object.FindObjectsOfType<EventSystem>(true))
                if (events.gameObject.scene == hud.scene) { Undo.RecordObject(events, "关闭重复导航输入"); events.sendNavigationEvents = false; }
            dialogue.gameObject.SetActive(false);
            prompt.gameObject.SetActive(false);
            passwordRoot.gameObject.SetActive(false);
            pauseRoot.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(hud.scene);
            Selection.activeGameObject = hud;
            Debug.Log("INTERACTION_UI_INSTALLED：Game HUD 对话、密码及暂停接线完成，返回标题未接入。请保存场景。");
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "创建交互 UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private static void Image(GameObject go, Color color, bool raycast)
        {
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
        }
        private static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
        {
            var rect = Rect(name, parent, new Vector2(0.5f, 0.5f), position, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.fontSize = fontSize; text.color = Ink;
            text.alignment = alignment; text.raycastTarget = false; text.richText = false;
            text.text = "";
            return text;
        }
        private static void MakeButton(string name, Transform parent, TMP_FontAsset font, Vector2 position, string caption)
        {
            var rect = Rect(name, parent, new Vector2(0.5f, 0.5f), position, new Vector2(230, 52));
            Image(rect.gameObject, new Color(0.24f, 0.29f, 0.28f, 1f), true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Text("Label", rect, font, Vector2.zero, new Vector2(230, 52), 24, TextAlignmentOptions.Center).text = caption;
        }
        private static void Overlay(GameObject go, int order)
        {
            var canvas = go.GetComponent<Canvas>();
            if (canvas == null) canvas = Undo.AddComponent<Canvas>(go);
            Undo.RecordObject(canvas, "设置面板层级");
            canvas.overrideSorting = true; canvas.sortingOrder = order;
            if (go.GetComponent<GraphicRaycaster>() == null) Undo.AddComponent<GraphicRaycaster>(go);
        }
        private static void Hook(Button button, UnityAction action)
        {
            Undo.RecordObject(button, "连接 UI 点击");
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == action.Target as Object && button.onClick.GetPersistentMethodName(i) == action.Method.Name) return;
            UnityEventTools.AddPersistentListener(button.onClick, action);
            EditorUtility.SetDirty(button);
        }
        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }
    }
}
