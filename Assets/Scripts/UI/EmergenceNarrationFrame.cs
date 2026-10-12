using TMPro;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>开场/普通字幕沿用原淡金无框排版，死亡提示临时居中；只调整样式，不改变字幕播放。</summary>
    public sealed class EmergenceNarrationFrame : MonoBehaviour
    {
        [SerializeField] private ScreenTextPresenter _presenter;
        [SerializeField] private TMP_Text _label;
        // 保留旧场景引用以兼容已接入版本，旁白不再显示对话花框。
        [SerializeField] private CanvasGroup _frame;
        private const int DeathPriority = 100;
        private bool _hasNormalStyle;
        private bool _deathStyle;
        private Vector2 _normalAnchorMin, _normalAnchorMax, _normalPivot, _normalPosition, _normalSize;
        private Color _normalColor;
        private TextAlignmentOptions _normalAlignment;

        private void OnEnable()
        {
            CacheNormalStyle();
            if (_frame != null) _frame.alpha = 0f;
        }

        private void CacheNormalStyle()
        {
            if (_hasNormalStyle || _label == null) return;
            var rect = _label.rectTransform;
            _normalAnchorMin = rect.anchorMin;
            _normalAnchorMax = rect.anchorMax;
            _normalPivot = rect.pivot;
            _normalPosition = rect.anchoredPosition;
            _normalSize = rect.sizeDelta;
            _normalColor = _label.color;
            _normalAlignment = _label.alignment;
            _hasNormalStyle = true;
        }

        private void LateUpdate()
        {
            // 编辑器接线可能晚于 AddComponent/OnEnable，首次取得引用时才缓存普通旁白样式。
            CacheNormalStyle();
            bool showing = _presenter != null && _presenter.IsShowing && _label != null;
            bool death = showing && _presenter.CurrentPriority == DeathPriority;
            if (_hasNormalStyle && death != _deathStyle)
            {
                if (death) ApplyDeathStyle();
                else RestoreNormalStyle();
            }
            if (_frame != null) _frame.alpha = 0f;
        }

        private void ApplyDeathStyle()
        {
            var rect = _label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1300f, 240f);
            _label.alignment = TextAlignmentOptions.Midline;
            // 播放器独占 alpha；换色不能重置正在发生的淡出或打字状态。
            _label.color = new Color(0.86f, 0.82f, 0.61f, _label.alpha);
            _deathStyle = true;
        }

        private void RestoreNormalStyle()
        {
            if (!_deathStyle || !_hasNormalStyle || _label == null) return;
            var rect = _label.rectTransform;
            rect.anchorMin = _normalAnchorMin;
            rect.anchorMax = _normalAnchorMax;
            rect.pivot = _normalPivot;
            rect.anchoredPosition = _normalPosition;
            rect.sizeDelta = _normalSize;
            _label.alignment = _normalAlignment;
            Color color = _normalColor;
            color.a = _label.alpha;
            _label.color = color;
            _deathStyle = false;
        }

        private void OnDisable()
        {
            RestoreNormalStyle();
            _deathStyle = false;
            _hasNormalStyle = false;
            if (_frame != null) _frame.alpha = 0f;
        }
    }
}
