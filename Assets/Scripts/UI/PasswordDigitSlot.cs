using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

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
        private void OnDisable() => _remainder = 0f;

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
