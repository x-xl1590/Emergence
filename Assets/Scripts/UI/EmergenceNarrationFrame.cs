using TMPro;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>仅跟随现有字幕的可见度，保留原打字、排队、死亡抢占和播放时机。</summary>
    public sealed class EmergenceNarrationFrame : MonoBehaviour
    {
        [SerializeField] private ScreenTextPresenter _presenter;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private CanvasGroup _frame;

        private void LateUpdate()
        {
            if (_frame == null) return;
            _frame.alpha = _presenter != null && _presenter.IsShowing && _label != null ? _label.alpha : 0f;
        }

        private void OnDisable() { if (_frame != null) _frame.alpha = 0f; }
    }
}
