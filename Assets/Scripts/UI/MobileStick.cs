using Perception.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Perception.UI
{
    public sealed class MobileStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Knob { get; set; }
        private int _pointer = int.MinValue;
        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer != int.MinValue) return;
            _pointer = e.pointerId;
            OnDrag(e);
        }
        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var position)) return;
            MobileInput.Move = Vector2.ClampMagnitude(position / (rect.rect.width * .35f), 1f);
            if (Knob != null) Knob.anchoredPosition = MobileInput.Move * rect.rect.width * .35f;
        }
        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == _pointer) ResetInput();
        }
        public void ResetInput()
        {
            _pointer = int.MinValue;
            MobileInput.Clear();
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
        }
        private void OnDisable() => ResetInput();
        private void OnApplicationFocus(bool focused) { if (!focused) ResetInput(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetInput(); }
    }
}
