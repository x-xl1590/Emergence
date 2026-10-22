using Perception.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Perception.UI
{
    /// <summary>固定触屏摇杆；独占首根手指，仅向原输入读取器提交移动方向。</summary>
    [DisallowMultipleComponent]
    public sealed class MobileJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private MobileControlsView _controls;
        [SerializeField] private RectTransform _baseRect;
        [SerializeField] private RectTransform _knob;
        [Tooltip("摇杆中心死区占可拖动半径的比例。")]
        [SerializeField, Range(0f, 0.4f)] private float _deadZone = 0.08f;

        private const int NoPointer = int.MinValue;
        private int _pointerId = NoPointer;
        public bool IsHolding => _pointerId != NoPointer;
        private bool CanUse => isActiveAndEnabled && _controls != null && _controls.CanReceiveInput &&
            _input != null && _input.isActiveAndEnabled && _baseRect != null;

        private void Reset()
        {
            _baseRect = transform as RectTransform;
            _controls = GetComponentInParent<MobileControlsView>();
        }

        private void Awake()
        {
            if (_baseRect == null) _baseRect = transform as RectTransform;
            if (_controls == null) _controls = GetComponentInParent<MobileControlsView>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left || IsHolding || !CanUse) return;
            _pointerId = eventData.pointerId;
            ApplyPointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerId != _pointerId || !IsHolding) return;
            if (!CanUse) { CancelInput(); return; }
            ApplyPointer(eventData);
        }

        private void ApplyPointer(PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_baseRect, eventData.position,
                eventData.pressEventCamera, out Vector2 localPoint)) return;
            float baseRadius = Mathf.Min(_baseRect.rect.width, _baseRect.rect.height) * 0.5f;
            float knobRadius = _knob != null ? Mathf.Max(_knob.rect.width, _knob.rect.height) * 0.5f : 0f;
            float radius = Mathf.Max(1f, baseRadius - knobRadius);
            Vector2 direction = Vector2.ClampMagnitude((localPoint - _baseRect.rect.center) / radius, 1f);
            if (_knob != null) _knob.anchoredPosition = direction * radius;
            _input.SetVirtualMove(direction.sqrMagnitude >= _deadZone * _deadZone ? direction : Vector2.zero);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerId != _pointerId || !IsHolding) return;
            CancelInput();
        }

        /// <summary>只清移动；另一根手指按着的疾跑由动作按钮负责。</summary>
        public void CancelInput()
        {
            _pointerId = NoPointer;
            if (_input != null) _input.SetVirtualMove(Vector2.zero);
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
        }

        private void Update()
        {
            if (IsHolding && !CanUse) CancelInput();
        }

        private void OnDisable() => CancelInput();
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelInput();
        }
        private void OnApplicationPause(bool paused)
        {
            if (paused) CancelInput();
        }
    }
}
