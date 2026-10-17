using Perception.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>归还原生 Button 鼠标状态；以独立细角标显示手柄焦点，不改用户图片和颜色。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UiPointerFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private Button _button;
        private bool _pointerInside;
        private PointerEventData _pointerData;
        private EventSystem _events;
        private RectTransform _focusRoot;
        private bool _selected;

        private void Awake() => _button = GetComponent<Button>();

        private void OnEnable()
        {
            if (_button == null) _button = GetComponent<Button>();
            _pointerInside = false;
            _selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            RefreshFocus();
        }

        public void OnSelect(BaseEventData eventData)
        {
            _selected = true;
            RefreshFocus();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _selected = false;
            SetFocusVisible(false);
        }

        private void LateUpdate()
        {
            // 输入设备切换不一定产生 Select/Deselect；只查当前 EventSystem，不查找场景。
            _selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            RefreshFocus();
        }

        private void RefreshFocus() => SetFocusVisible(_selected && GamepadInput.UsingGamepad &&
            _button != null && _button.isActiveAndEnabled && _button.IsInteractable());

        private void SetFocusVisible(bool visible)
        {
            if (visible && _focusRoot == null) CreateFocus();
            if (_focusRoot != null && _focusRoot.gameObject.activeSelf != visible)
                _focusRoot.gameObject.SetActive(visible);
        }

        private void CreateFocus()
        {
            var parent = transform as RectTransform;
            if (parent == null) return;
            var host = new GameObject("Gamepad Focus", typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            _focusRoot = host.GetComponent<RectTransform>();
            _focusRoot.SetParent(parent, false);
            _focusRoot.anchorMin = Vector2.zero;
            _focusRoot.anchorMax = Vector2.one;
            _focusRoot.offsetMin = _focusRoot.offsetMax = Vector2.zero;
            // 八条 2px 细线只占角落，不盖住图标或文字，也不拦截鼠标。
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                {
                    var anchor = new Vector2(x, y);
                    var inset = new Vector2(x == 0 ? 4f : -4f, y == 0 ? 4f : -4f);
                    CreateFocusLine("Corner " + x + y + " Horizontal", anchor, inset, new Vector2(14f, 2f));
                    CreateFocusLine("Corner " + x + y + " Vertical", anchor, inset, new Vector2(2f, 14f));
                }
        }

        private void CreateFocusLine(string name, Vector2 anchor, Vector2 inset, Vector2 size)
        {
            var line = new GameObject(name, typeof(RectTransform), typeof(Image)) { hideFlags = HideFlags.DontSave };
            var rect = line.GetComponent<RectTransform>();
            rect.SetParent(_focusRoot, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = inset;
            rect.sizeDelta = size;
            var graphic = line.GetComponent<Image>();
            graphic.color = new Color(.80f, .98f, 1f, .95f);
            graphic.raycastTarget = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _pointerInside = true;
            ClearMouseSelection();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _pointerInside = false;
            ClearMouseSelection();
            RefreshNativeState();
        }

        public void OnPointerDown(PointerEventData eventData) => ClearMouseSelection();

        public void OnPointerUp(PointerEventData eventData) => ClearMouseSelection();

        private void ClearMouseSelection()
        {
            if (GamepadInput.UsingGamepad) return;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == gameObject)
                events.SetSelectedGameObject(null);
        }

        /// <summary>仅在实际状态图变化时重算原生过渡，不在逐帧循环中写 overrideSprite。</summary>
        public void RefreshNativeState()
        {
            if (_button == null || !_button.isActiveAndEnabled) return;
            if (_pointerData == null || _events != EventSystem.current)
            {
                _events = EventSystem.current;
                _pointerData = new PointerEventData(_events);
            }
            // 重算当前指针状态仍走 Selectable：按住优先 Pressed，手柄焦点优先 Selected。
            if (_pointerInside) _button.OnPointerEnter(_pointerData);
            else _button.OnPointerExit(_pointerData);
        }

        private void OnDisable()
        {
            _pointerInside = false;
            _selected = false;
            SetFocusVisible(false);
            _pointerData = null;
            _events = null;
            var events = EventSystem.current;
            // 已隐藏的对象不能保留手柄焦点；有效的手柄焦点只在对象可见时保留。
            if (events != null && events.currentSelectedGameObject == gameObject)
                events.SetSelectedGameObject(null);
            if (_button != null && _button.image != null)
                _button.image.overrideSprite = null;
        }
    }
}
