using System;
using System.Collections.Generic;
using System.Reflection;
using Perception.Ending;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>临时 UGUI 控件检查导航和提交边界，不打开/保存场景，不访问存档文件。</summary>
    public static class GamepadMenuChecks
    {
        [MenuItem("Perception/检查/手柄菜单作用域与单次提交")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式执行独立手柄菜单检查。");
            var originalEvents = EventSystem.current;
            var originalSelection = originalEvents != null ? originalEvents.currentSelectedGameObject : null;
            bool originalNavigation = originalEvents != null && originalEvents.sendNavigationEvents;
            float originalTime = Time.timeScale;
            GameObject root = null;
            EventSystem events = null;
            try
            {
                root = new GameObject("Temporary Gamepad Menu Checks") { hideFlags = HideFlags.HideAndDontSave };
                events = Child("Temporary Events", root.transform).AddComponent<EventSystem>();
                // EventSystem 不在编辑模式自动执行 OnEnable，必须先登记才能切 current。
                if (!IsEventSystemRegistered(events)) events.SendMessage("OnEnable");
                EventSystem.current = events;
                Check(EventSystem.current == events, "临时 EventSystem 已注册并接管检查，不操作用户事件系统");
                var navigator = Child("Temporary Navigator", root.transform).AddComponent<GamepadUiNavigator>();
                Set(navigator, "_eventSystem", events);
                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, connected: false);
                events.sendNavigationEvents = true;
                Call(navigator, "Update");
                Check(!events.sendNavigationEvents, "桥关闭原生导航，鼠标模块不再重复 Submit");

                var panel = Child("Current Modal", root.transform, typeof(RectTransform));
                var first = Button("First", panel.transform, new Vector2(0f, 100f));
                var second = Button("Second", panel.transform, Vector2.zero);
                var right = Button("Right", panel.transform, new Vector2(100f, 0f));
                var underneath = Button("Underlying Button", root.transform, new Vector2(0f, 99f));
                SetScope(navigator, panel);
                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, confirm: true);
                bool createdFocus = (bool)Call(navigator, "EnsureFocus");
                Check(createdFocus && events.currentSelectedGameObject == first.gameObject, "初次手柄输入只选择面板顶部按钮");
                Set(navigator, "_suppressConfirmFrame", Time.frameCount);
                int submissions = 0;
                first.onClick.AddListener(() => { submissions++; first.interactable = false; });
                Call(navigator, "ConfirmCurrent");
                Check(submissions == 0, "建立焦点当帧 A 不提交");
                // 模拟下一按下帧：重置采样的消费位，并将保护帧设为上一帧。
                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, confirm: true);
                Set(navigator, "_suppressConfirmFrame", Time.frameCount - 1);
                Call(navigator, "ConfirmCurrent");
                Call(navigator, "ConfirmCurrent");
                Check(submissions == 1, "再次 A 只调用一次原 Button 事件");
                first.interactable = true;
                Call(navigator, "SetSelection", first);
                Call(navigator, "NavigateControls", Vector2Int.down);
                Check(events.currentSelectedGameObject == second.gameObject && events.currentSelectedGameObject != underneath.gameObject,
                    "空间方向只在当前弹层内寻找，不漏到底层最近按钮");
                Call(navigator, "NavigateControls", Vector2Int.right);
                Check(events.currentSelectedGameObject == right.gameObject, "面板内部左右导航");

                var group = panel.AddComponent<CanvasGroup>();
                group.interactable = false;
                first.SendMessage("OnCanvasGroupChanged");
                right.SendMessage("OnCanvasGroupChanged");
                var usable = typeof(GamepadUiNavigator).GetMethod("IsUsable", BindingFlags.Static | BindingFlags.NonPublic);
                Check(!(bool)usable.Invoke(null, new object[] { first, panel }), "CanvasGroup 禁用的按钮不可获得手柄焦点或确认");
                group.interactable = true;
                first.SendMessage("OnCanvasGroupChanged");
                right.SendMessage("OnCanvasGroupChanged");

                var sliderHost = Child("Volume Slider", panel.transform, typeof(RectTransform), typeof(Image), typeof(Slider));
                var slider = sliderHost.GetComponent<Slider>();
                slider.minValue = 0f; slider.maxValue = 1f; slider.value = .5f;
                SetScope(navigator, panel);
                Call(navigator, "SetSelection", slider);
                Call(navigator, "NavigateControls", Vector2Int.right);
                Check(Mathf.Abs(slider.value - .55f) < .001f, "滑条右方向调用原值变更路径增加5%");
                Call(navigator, "NavigateControls", Vector2Int.left);
                Check(Mathf.Abs(slider.value - .5f) < .001f, "滑条左方向调回原值");

                Time.timeScale = 0f;
                Set(navigator, "_waitForStickRelease", false);
                Set(navigator, "_heldDirection", Vector2Int.zero);
                Vector2Int firstMove = (Vector2Int)Call(navigator, "ReadNavigationPulse", Vector2.up);
                Vector2Int tooSoon = (Vector2Int)Call(navigator, "ReadNavigationPulse", Vector2.up);
                Set(navigator, "_nextMoveTime", Time.unscaledTime - .01f);
                Vector2Int repeat = (Vector2Int)Call(navigator, "ReadNavigationPulse", Vector2.up);
                Check(firstMove == Vector2Int.up && tooSoon == Vector2Int.zero && repeat == Vector2Int.up,
                    "暂停时导航使用真实时间，首次立即、延迟后重复");
                Set(navigator, "_waitForStickRelease", true);
                Check((Vector2Int)Call(navigator, "ReadNavigationPulse", Vector2.up) == Vector2Int.zero,
                    "换面板时仍按住方向不会立刻跳过默认焦点");
                Call(navigator, "ReadNavigationPulse", Vector2.zero);
                Check((Vector2Int)Call(navigator, "ReadNavigationPulse", Vector2.right) == Vector2Int.right,
                    "松开后新方向可正常导航");

                var passwordRoot = Child("Password Modal", root.transform, typeof(RectTransform));
                var password = Child("Password Owner", root.transform).AddComponent<PasswordPanel>();
                var terminal = Child("Temporary Terminal", root.transform).AddComponent<PasswordTerminal>();
                var slots = new PasswordDigitSlot[4];
                for (int i = 0; i < slots.Length; i++)
                {
                    var host = Child("Digit " + i, passwordRoot.transform, typeof(RectTransform));
                    ((RectTransform)host.transform).sizeDelta = new Vector2(80f, 100f);
                    slots[i] = host.AddComponent<PasswordDigitSlot>();
                    slots[i].Bind(password, i);
                }
                Set(password, "_slots", slots); Set(password, "_panelRoot", passwordRoot);
                Set(password, "_terminal", terminal); Set(password, "_ownsPause", true);
                SetScope(navigator, passwordRoot, password);
                Set(navigator, "_focusedDigit", 0);
                Call(navigator, "EnsureFocus");
                Check(events.currentSelectedGameObject == slots[0].gameObject, "密码面板初始第一槽且有独立高亮");
                Call(navigator, "NavigatePassword", Vector2Int.right);
                Call(navigator, "NavigatePassword", Vector2Int.up);
                Check(events.currentSelectedGameObject == slots[1].gameObject && terminal.EnteredCode == "0100",
                    "密码左右换槽、上下只改当前一位，复用原数字数据");
                Call(navigator, "NavigatePassword", Vector2Int.down);
                Check(terminal.EnteredCode == "0000", "密码减一恢复原值");
                Set(navigator, "_focusedDigit", 3);
                Call(navigator, "NavigatePassword", Vector2Int.right);
                Check(events.currentSelectedGameObject == slots[0].gameObject, "密码第四位右移循环到第一位");
                Call(navigator, "ClearOwnedFocus");
                bool hidden = true;
                foreach (var slot in slots)
                {
                    var focus = slot.transform.Find("Gamepad Focus");
                    hidden &= focus == null || !focus.gameObject.activeSelf;
                }
                Check(hidden && events.currentSelectedGameObject == null, "切回鼠标时清理数字高亮和桥持有焦点");

                var confirmation = Child("Save Confirmation", root.transform, typeof(RectTransform));
                var save = Child("Save Owner", root.transform).AddComponent<SaveMenuController>();
                Set(save, "_confirmationRoot", confirmation);
                var overwrite = Button("Overwrite", confirmation.transform, new Vector2(-50f, 0f));
                var cancel = Button("Cancel", confirmation.transform, new Vector2(50f, 0f));
                UnityEventTools.AddPersistentListener(cancel.onClick, save.CancelOverwrite);
                Check(save.PreferredNavigationTarget == cancel, "覆盖存档确认默认选择取消");

                var endingRoot = Child("Ending Menu", root.transform, typeof(RectTransform));
                var ending = Child("Ending Owner", root.transform).AddComponent<EndingView>();
                var confirm = Button("Confirm Abandon", endingRoot.transform, Vector2.zero);
                var back = Button("Back", endingRoot.transform, new Vector2(0f, -100f));
                Set(ending, "_menu", endingRoot); Set(ending, "_confirm", confirm); Set(ending, "_back", back);
                Check(ending.PreferredNavigationTarget == back, "不可逆放弃确认默认选择返回");
                Check(Object.FindObjectsOfType<GamepadUiNavigator>(true).Length >= 1,
                    "检查使用临时导航组件，不打开或保存用户场景");
                Debug.Log("GAMEPAD_MENU_CHECKS_PASS");
            }
            finally
            {
                GamepadInput.ClearEditorSample();
                if (events != null)
                {
                    // 先禁用；若 Unity 已退登记就不重复调用，否则补齐手动 OnEnable 的对应清理。
                    events.enabled = false;
                    if (IsEventSystemRegistered(events)) events.SendMessage("OnDisable");
                }
                if (root != null) Object.DestroyImmediate(root);
                if (originalEvents != null)
                {
                    EventSystem.current = originalEvents;
                    originalEvents.sendNavigationEvents = originalNavigation;
                    originalEvents.SetSelectedGameObject(originalSelection);
                }
                Time.timeScale = originalTime;
            }
        }

        private static bool IsEventSystemRegistered(EventSystem events)
        {
            var registry = (List<EventSystem>)typeof(EventSystem).GetField("m_EventSystems", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            return registry.Contains(events);
        }

        private static GameObject Child(string name, Transform parent, params Type[] components)
        {
            var child = new GameObject(name, components);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static Button Button(string name, Transform parent, Vector2 position)
        {
            var host = Child(name, parent, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)host.transform;
            rect.anchoredPosition = position; rect.sizeDelta = new Vector2(80f, 40f);
            var button = host.GetComponent<Button>(); button.targetGraphic = host.GetComponent<Image>();
            return button;
        }

        private static void SetScope(GamepadUiNavigator navigator, GameObject root, PasswordPanel password = null)
        {
            var scopeType = typeof(GamepadUiNavigator).GetNestedType("Scope", BindingFlags.NonPublic);
            object scope = Activator.CreateInstance(scopeType);
            scopeType.GetField("Root").SetValue(scope, root);
            scopeType.GetField("Password").SetValue(scope, password);
            Set(navigator, "_scope", scope);
            Set(navigator, "_ownedSelection", null);
            var controls = (List<Selectable>)Get(navigator, "_controls");
            controls.Clear(); root.GetComponentsInChildren(false, controls);
        }

        private static object Call(object target, string name, params object[] arguments) =>
            target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);
        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static object Get(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("手柄菜单检查失败：" + name);
            Debug.Log("GAMEPAD_MENU_PASS: " + name);
        }
    }
}
