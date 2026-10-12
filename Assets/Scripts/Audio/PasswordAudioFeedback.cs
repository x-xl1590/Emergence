using Perception.UI;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>原 IMGUI 密码面板的音频适配；所有规则和暂停仍由原面板持有。</summary>
    [DisallowMultipleComponent]
    public sealed class PasswordAudioFeedback : MonoBehaviour
    {
        [SerializeField] private PasswordPanel _panel;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private string _openCue = "UI_DOCK_OPEN";
        [SerializeField] private string _confirmCue = "UI_CONFIRM";
        [SerializeField] private string _invalidCue = "UI_UNAVAILABLE";
        [SerializeField] private string _closeCue = "UI_BACK";
        private bool _closingAfterConfirmation;

        private void OnEnable()
        {
            if (_panel == null) return;
            _panel.Opened += OnOpened;
            _panel.ConfirmationAttempted += OnConfirmation;
            _panel.Closed += OnClosed;
        }
        private void OnDisable()
        {
            if (_panel != null)
            {
                _panel.Opened -= OnOpened;
                _panel.ConfirmationAttempted -= OnConfirmation;
                _panel.Closed -= OnClosed;
            }
            if (_sfx != null) _sfx.StopOwner(this);
            _closingAfterConfirmation = false;
        }
        private void Play(string cue)
        {
            if (_sfx != null && _director != null && _director.CanPlayUi)
                _sfx.PlayOneShot(cue, this, _director.CanHear, true);
        }
        private void OnOpened() { _closingAfterConfirmation = false; Play(_openCue); }
        private void OnConfirmation(bool accepted)
        {
            _closingAfterConfirmation = accepted;
            Play(accepted ? _confirmCue : _invalidCue);
        }
        private void OnClosed()
        {
            // 确认成功后自动关闭只保留确认声；Esc/按钮关闭才发返回声。
            if (!_closingAfterConfirmation) Play(_closeCue);
            _closingAfterConfirmation = false;
        }
    }
}
