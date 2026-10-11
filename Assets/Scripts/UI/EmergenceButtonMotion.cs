using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>只提供轻微回弹；按钮图片状态继续由 UGUI Sprite Swap 管理。</summary>
    [DisallowMultipleComponent]
    public sealed class EmergenceButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private RectTransform _visual;
        [SerializeField, Range(0.85f, 1f)] private float _pressedScale = 0.95f;
        [SerializeField, Min(0.1f)] private float _enterSeconds = 0.32f;
        [Tooltip("仅浅底主按钮使用：按下时轻微压低底板亮度，保持深色艺术字的对比度。")]
        [SerializeField] private Graphic _pressedTintGraphic;
        [SerializeField, Range(0.8f, 1f)] private float _pressedBrightness = 0.90f;
        [SerializeField, Range(1f, 1.3f)] private float _hoverBrightness = 1f;
        private Vector3 _restScale = Vector3.one;
        private Color _restTint = Color.white;
        private float _elapsed;
        private bool _pressed;
        private bool _hovered;

        private void Awake()
        {
            if (_visual != null) _restScale = _visual.localScale;
            if (_pressedTintGraphic != null) _restTint = _pressedTintGraphic.color;
        }

        private void OnEnable()
        {
            _elapsed = 0f;
            _pressed = false;
            _hovered = false;
        }

        private void Update()
        {
            if (_visual == null) return;
            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / _enterSeconds);
            // 轻微一次过冲，避免循环抖动影响读图与点击。
            float u = t - 1f;
            float enter = 1f + 1.7f * u * u * u + 0.7f * u * u;
            float scale = _pressed ? _pressedScale : Mathf.Lerp(0.9f, 1f, enter);
            _visual.localScale = _restScale * scale;
            ApplyTint();
        }

        private void OnDisable()
        {
            if (_visual != null) _visual.localScale = _restScale;
            if (_pressedTintGraphic != null) _pressedTintGraphic.color = _restTint;
            _pressed = false;
            _hovered = false;
        }

        private void ApplyTint()
        {
            if (_pressedTintGraphic == null) return;
            Color tint = _restTint;
            float brightness = _pressed ? _pressedBrightness : _hovered ? _hoverBrightness : 1f;
            tint.r = Mathf.Clamp01(tint.r * brightness);
            tint.g = Mathf.Clamp01(tint.g * brightness);
            tint.b = Mathf.Clamp01(tint.b * brightness);
            _pressedTintGraphic.color = tint;
        }

        public void OnPointerEnter(PointerEventData eventData) { _hovered = true; ApplyTint(); }
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _pressed = true; ApplyTint();
        }
        public void OnPointerUp(PointerEventData eventData) { _pressed = false; ApplyTint(); }
        public void OnPointerExit(PointerEventData eventData) { _pressed = false; _hovered = false; ApplyTint(); }
    }
}
