using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只创建 DontSave 临时对象，不打开、保存或改写用户场景。</summary>
    public static class SenseUiRecoveryChecks
    {
        [MenuItem("Perception/检查/感官 UI 显隐与悬停恢复")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式运行独立 UI 检查。");

            float previousTimeScale = Time.timeScale;
            GameObject originalSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            EventSystem originalEvents = EventSystem.current;
            EventSystem temporaryEvents = null;
            bool registeredTemporaryEvents = false;
            GameObject root = null;
            Texture2D texture = null;
            Sprite off = null, on = null, focused = null, pressed = null;
            try
            {
                Time.timeScale = 1f;
                // 决定性鼠标阶段，不让实际接入的手柄或编辑器焦点影响合成指针检查。
                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, connected: false);
                root = new GameObject("Temporary Sense UI Checks") { hideFlags = HideFlags.HideAndDontSave };
                var eventHost = Child("Temporary EventSystem", root.transform);
                EventSystem events = eventHost.AddComponent<EventSystem>();
                temporaryEvents = events;
                // EventSystem 没有 ExecuteAlways；EditMode 新增后未必执行 OnEnable 注册。
                var systems = (IList)typeof(EventSystem).GetField("m_EventSystems",
                    BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                if (!systems.Contains(events))
                {
                    Call(events, "OnEnable");
                    registeredTemporaryEvents = true;
                }
                EventSystem.current = events;
                Check(EventSystem.current == events, "独立检查使用已注册的临时 EventSystem");

                var playerHost = Child("Temporary Player", root.transform);
                playerHost.SetActive(false);
                var player = playerHost.AddComponent<PlayerController>();
                var input = playerHost.GetComponent<PlayerInputReader>();
                var senses = playerHost.GetComponent<SenseController>();
                Set(player, "_input", input);
                Set(player, "_senses", senses);
                player.enabled = false;
                playerHost.SetActive(true);

                var slot = Child("Temporary Sense Slot", root.transform, typeof(RectTransform));
                var buttonHost = Child("Temporary Sense Button", slot.transform, typeof(RectTransform), typeof(Image), typeof(Button));
                var button = buttonHost.GetComponent<Button>();
                button.targetGraphic = buttonHost.GetComponent<Image>();
                button.transition = Selectable.Transition.SpriteSwap;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var feedback = buttonHost.AddComponent<UiPointerFeedback>();
                Call(feedback, "Awake");
                Call(feedback, "OnEnable");
                texture = new Texture2D(8, 8);
                off = MakeSprite(texture, 0); on = MakeSprite(texture, 1);
                focused = MakeSprite(texture, 2); pressed = MakeSprite(texture, 3);
                button.image.sprite = off;
                button.spriteState = new SpriteState { highlightedSprite = focused, pressedSprite = pressed, selectedSprite = off };

                var view = slot.AddComponent<SenseToggleButton>();
                Set(view, "_player", player); Set(view, "_senses", senses); Set(view, "_kind", SenseKind.Vision);
                Set(view, "_button", button); Set(view, "_offSprite", off); Set(view, "_onSprite", on);
                Call(view, "Awake");
                Call(view, "OnEnable");
                senses.Unlock(SenseKind.Vision);
                Refresh(view);
                Check(!buttonHost.activeSelf, "开场未交还控制时仍隐藏");

                player.enabled = true;
                Refresh(view);
                Check(buttonHost.activeSelf && button.interactable && button.image.sprite == off, "已解锁且交还控制后显示");

                var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left, pointerId = -1 };
                ExecuteEvents.Execute(buttonHost, pointer, ExecuteEvents.pointerEnterHandler);
                Check(button.image.overrideSprite == focused, "悬停显示 focused");
                player.TryToggleSense(SenseKind.Vision);
                Refresh(view);
                Check(button.image.sprite == on && button.image.overrideSprite == focused, "悬停中键盘切换不破坏反馈");
                ExecuteEvents.Execute(buttonHost, pointer, ExecuteEvents.pointerDownHandler);
                player.TryToggleSense(SenseKind.Vision);
                Refresh(view);
                Check(button.image.sprite == off && button.image.overrideSprite == pressed, "按住时状态变化保留 pressed");
                ExecuteEvents.Execute(buttonHost, pointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(buttonHost, pointer, ExecuteEvents.pointerExitHandler);
                Check(button.image.overrideSprite == off, "离开后恢复实际关闭图");
                player.TryToggleSense(SenseKind.Vision);
                Refresh(view);
                Check(button.image.overrideSprite == on, "无悬停时切换恢复实际开启图");

                Time.timeScale = 0f;
                Refresh(view);
                Check(buttonHost.activeSelf && !button.interactable && button.image.overrideSprite == on, "暂停仍显示真实状态且禁止操作");
                view.Toggle();
                Check(senses.IsEnabled(SenseKind.Vision), "暂停不能绕过原切换入口");
                Time.timeScale = 1f;
                Refresh(view);
                Check(buttonHost.activeSelf && button.interactable, "恢复后可操作");
                player.enabled = false;
                Refresh(view);
                Check(buttonHost.activeSelf && !button.interactable, "临时禁用玩家不再抹去状态");
                player.enabled = true;
                Refresh(view);
                Check(button.interactable, "玩家恢复后重新可操作");

                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, connected: false);
                Refresh(view);
                button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                events.SetSelectedGameObject(buttonHost);
                ExecuteEvents.Execute(buttonHost, pointer, ExecuteEvents.pointerExitHandler);
                WriteHoverDiagnostic(events, button, on);
                Check(events.currentSelectedGameObject == null && button.image.overrideSprite == on,
                    "鼠标移出清理粘住选择，保留实际开关图");
                events.SetSelectedGameObject(buttonHost);
                WriteHoverDiagnostic(events, button, on, "before-hide");
                Call(view, "OnDisable");
                // EditMode 不执行普通 MonoBehaviour 生命周期；SendMessage 又不派发到 inactive 对象。
                // 直接调用同一私有生命周期入口，验证真实运行时已经禁用对象的清理。
                Call(feedback, "OnDisable");
                WriteHoverDiagnostic(events, button, on, "after-hide");
                Check(!buttonHost.activeSelf && events.currentSelectedGameObject != buttonHost,
                    "隐藏清除旧悬停与失效焦点");
                Call(view, "OnEnable");
                Refresh(view);
                Check(buttonHost.activeSelf && button.image.overrideSprite == on, "重新显示无旧 override 残留");

                Color originalButtonColor = button.image.color;
                button.transition = Selectable.Transition.None;
                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, connected: true);
                events.SetSelectedGameObject(buttonHost);
                Call(feedback, "LateUpdate");
                var focusMark = buttonHost.transform.Find("Gamepad Focus");
                Check(focusMark != null && focusMark.gameObject.activeSelf, "手柄选中显示独立浅青白角标");
                Image[] focusLines = focusMark.GetComponentsInChildren<Image>(true);
                Check(focusLines.Length == 8 && button.image.sprite == on && button.image.color == originalButtonColor,
                    "无原生过渡仍显示焦点，且不更改原按钮图片/颜色");
                foreach (Image line in focusLines)
                    Check(!line.raycastTarget && Mathf.Min(line.rectTransform.rect.width,
                        line.rectTransform.rect.height) == 2f, "焦点角标不拦截鼠标且线宽 2px");
                ExecuteEvents.Execute(buttonHost, pointer, ExecuteEvents.pointerExitHandler);
                Check(events.currentSelectedGameObject == buttonHost && focusMark.gameObject.activeSelf,
                    "鼠标移出不清除有效手柄焦点");
                events.SetSelectedGameObject(null);
                Check(!focusMark.gameObject.activeSelf, "手柄取消选中立即隐藏角标");
                events.SetSelectedGameObject(buttonHost);
                Call(feedback, "OnDisable");
                Check(!focusMark.gameObject.activeSelf && events.currentSelectedGameObject != buttonHost,
                    "组件禁用清除手柄角标与失效选择");
                Call(feedback, "OnEnable");
                GamepadInput.ClearEditorSample();
                button.transition = Selectable.Transition.SpriteSwap;

                senses.RestoreUnlocked(SenseKind.None);
                Refresh(view);
                Check(!buttonHost.activeSelf && slot.activeSelf, "失去解锁隐藏按钮而保留常驻槽位");
                senses.Unlock(SenseKind.Vision);
                Refresh(view);
                Check(buttonHost.activeSelf && button.image.sprite == off, "解锁再次恢复不需要重新挂组件");
                Call(view, "OnDisable");
                Debug.Log("SENSE_UI_RECOVERY_CHECKS_PASS");
            }
            finally
            {
                GamepadInput.ClearEditorSample();
                Time.timeScale = previousTimeScale;
                if (registeredTemporaryEvents && temporaryEvents != null)
                    Call(temporaryEvents, "OnDisable");
                if (root != null) Object.DestroyImmediate(root);
                if (originalEvents != null)
                {
                    EventSystem.current = originalEvents;
                    if (originalSelected != null) originalEvents.SetSelectedGameObject(originalSelected);
                }
                foreach (var sprite in new[] { off, on, focused, pressed }) if (sprite != null) Object.DestroyImmediate(sprite);
                if (texture != null) Object.DestroyImmediate(texture);
            }
        }

        private static Sprite MakeSprite(Texture2D texture, int x) =>
            Sprite.Create(texture, new Rect(x, 0, 1, 1), new Vector2(.5f, .5f));

        private static GameObject Child(string name, Transform parent, params Type[] types)
        {
            var go = new GameObject(name, types) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static void Refresh(SenseToggleButton view) => Call(view, "LateUpdate");

        private static void Call(object target, string method) => target.GetType().GetMethod(method,
            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

        private static void WriteHoverDiagnostic(EventSystem expectedEvents, Button button, Sprite expectedOn,
            string phase = "mouse-exit")
        {
            EventSystem currentEvents = EventSystem.current;
            Sprite rawOverride = (Sprite)typeof(Image).GetField("m_OverrideSprite",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(button.image);
            string report = DateTime.UtcNow.ToString("O") + "\n" +
                "phase=" + phase + "\n" +
                "expectedEventSystem=" + Id(expectedEvents) + "\n" +
                "currentEventSystem=" + Id(currentEvents) + "\n" +
                "sameEventSystem=" + (currentEvents == expectedEvents) + "\n" +
                "selectedRef=" + Id(expectedEvents.currentSelectedGameObject) + "\n" +
                "currentSelected=" + Id(currentEvents != null ? currentEvents.currentSelectedGameObject : null) + "\n" +
                "buttonRef=" + Id(button.gameObject) + "\n" +
                "on=" + Id(expectedOn) + "\n" +
                "actualSprite=" + Id(button.image.sprite) + "\n" +
                "overrideSprite=" + Id(button.image.overrideSprite) + "\n" +
                "rawOverrideSprite=" + Id(rawOverride) + "\n" +
                "selectedSprite=" + Id(button.spriteState.selectedSprite) + "\n" +
                "UsingGamepad=" + GamepadInput.UsingGamepad + "\n" +
                "activeSelf=" + button.gameObject.activeSelf + "\n" +
                "activeInHierarchy=" + button.gameObject.activeInHierarchy + "\n" +
                "alreadySelecting=" + expectedEvents.alreadySelecting + "\n" +
                "interactable=" + button.interactable + "\n" +
                "IsInteractable=" + button.IsInteractable() + "\n" +
                "isActiveAndEnabled=" + button.isActiveAndEnabled + "\n";
            Debug.Log("SENSE_UI_HOVER_DIAGNOSTIC:\n" + report);
            const string path = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261017_UI可见性与手柄/Validation/Sense-ui-hover-diagnostic.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.AppendAllText(path, report + "\n");
        }

        private static string Id(Object item) => item != null ? item.GetInstanceID().ToString() : "null";

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("感官 UI 检查失败：" + message);
            Debug.Log("SENSE_UI_RECOVERY_PASS: " + message);
        }
    }
}
