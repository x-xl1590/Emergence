using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>单个数字槽的指针输入；密码数据仍保存在当前 PasswordTerminal 中。</summary>
    [DisallowMultipleComponent]
    public sealed class PasswordDigitSlot : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        [SerializeField] private TMP_Text _label;
        private PasswordPanel _panel;
        private int _index;
        private float _remainder;
        private Canvas _canvas;
        private Image _gamepadFocus;

        /// <summary>独立薄高亮只标记当前数字槽，不覆盖原数字的字体与颜色。</summary>
        public void SetGamepadFocused(bool focused)
        {
            if (focused && _gamepadFocus == null)
            {
                var root = new GameObject("Gamepad Focus", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                root.transform.SetParent(transform, false);
                root.transform.SetAsFirstSibling();
                var rect = (RectTransform)root.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(4f, 4f);
                rect.offsetMax = new Vector2(-4f, -4f);
                _gamepadFocus = root.GetComponent<Image>();
                _gamepadFocus.color = new Color(.45f, .9f, 1f, .25f);
                _gamepadFocus.raycastTarget = false;
                var outline = root.AddComponent<Outline>();
                outline.effectColor = new Color(.55f, .95f, 1f, .85f);
                outline.effectDistance = new Vector2(2f, -2f);
            }
            if (_gamepadFocus != null) _gamepadFocus.gameObject.SetActive(focused);
        }

        public void Bind(PasswordPanel panel, int index)
        {
            _panel = panel;
            _index = index;
            _canvas = GetComponentInParent<Canvas>();
            _remainder = 0f;
        }

        public void ShowDigit(int value)
        {
            if (_label != null) _label.text = value.ToString();
        }

        public void OnBeginDrag(PointerEventData eventData) => _remainder = 0f;
        public void OnEndDrag(PointerEventData eventData) => _remainder = 0f;
        private void OnDisable() { _remainder = 0f; SetGamepadFocused(false); }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || _panel == null || !_panel.IsOpen) return;
            // 将屏幕像素还原为 Canvas 参考尺寸，分辨率变化不改变拖动手感。
            float scale = _canvas != null ? Mathf.Max(0.01f, _canvas.scaleFactor) : 1f;
            _remainder += eventData.delta.y / scale;
            float stepSize = _panel.DragPixelsPerStep;
            int steps = (int)(_remainder / stepSize);
            if (steps == 0) return;
            _remainder -= steps * stepSize;
            _panel.StepDigit(_index, steps);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_panel == null || !_panel.IsOpen || eventData.scrollDelta.y == 0f) return;
            _panel.StepDigit(_index, eventData.scrollDelta.y > 0f ? 1 : -1);
        }
    }
}
