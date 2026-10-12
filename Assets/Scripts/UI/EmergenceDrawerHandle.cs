using UnityEngine;
using UnityEngine.EventSystems;

namespace Perception.UI
{
    /// <summary>侧拉手的点击/横向拖拽适配；视觉预览不改状态，结束时只向 HUD 提交一次。</summary>
    [DisallowMultipleComponent]
    public sealed class EmergenceDrawerHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private EmergenceHudView _hud;
        [SerializeField] private EmergenceUILayout _layout;
        [SerializeField] private bool _isLeft;
        [SerializeField] private float _dragThresholdPixels = 24f;
        private Canvas _canvas;
        private Vector2 _dragStart;
        private float _startProgress;
        private bool _dragging;
        private bool _cancelled;
        private bool _suppressClick;
        private int _suppressThroughFrame;

        private void Awake() => _canvas = GetComponentInParent<Canvas>();

        public void Click()
        {
            // UGUI 的 pointerClick 可能先于 endDrag；同对象的 Button 不能把拖拽当作点击。
            if (_dragging) return;
            if (_suppressClick)
            {
                _suppressClick = false;
                if (Time.frameCount <= _suppressThroughFrame) return;
            }
            if (!CanOperate()) return;
            Toggle();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !CanOperate()) return;
            eventData.eligibleForClick = false;
            _dragging = true;
            _cancelled = false;
            _dragStart = eventData.position;
            _startProgress = _layout.GetTrayVisualProgress(_isLeft);
            _layout.PreviewTrayDrag(_isLeft, _startProgress);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || _cancelled) return;
            if (!CanOperate())
            {
                _cancelled = true;
                _layout.EndTrayDragPreview(_isLeft);
                return;
            }
            float inward = (eventData.position.x - _dragStart.x) * (_isLeft ? 1f : -1f);
            float scale = _canvas != null ? Mathf.Max(0.001f, _canvas.scaleFactor) : 1f;
            float travel = Mathf.Max(1f, _layout.TraySlidePixels * scale);
            _layout.PreviewTrayDrag(_isLeft, _startProgress + inward / travel);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            _suppressClick = true;
            _suppressThroughFrame = Time.frameCount + 1;
            float horizontal = eventData.position.x - _dragStart.x;
            if (!_cancelled && CanOperate() && Mathf.Abs(horizontal) >= _dragThresholdPixels)
            {
                bool expand = horizontal * (_isLeft ? 1f : -1f) > 0f;
                bool wasExpanded = _isLeft ? _hud.IsLeftExpanded : _hud.IsRightExpanded;
                if (expand != wasExpanded) Toggle();
            }
            if (_layout != null) _layout.EndTrayDragPreview(_isLeft);
            _cancelled = false;
        }

        private void OnDisable()
        {
            if (_dragging && _layout != null) _layout.EndTrayDragPreview(_isLeft);
            _dragging = _cancelled = _suppressClick = false;
        }

        private bool CanOperate() => isActiveAndEnabled && _hud != null && _layout != null && _layout.IsDesktop && _hud.CanOperateTray;
        private void Toggle()
        {
            if (_isLeft) _hud.ToggleLeftTray();
            else _hud.ToggleRightTray();
        }
    }
}
