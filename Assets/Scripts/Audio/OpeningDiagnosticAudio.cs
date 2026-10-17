using Perception.UI;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>只把开场诊断文字的真实显字事件转换为机械短音，不控制字幕或游戏流程。</summary>
    [DisallowMultipleComponent]
    public sealed class OpeningDiagnosticAudio : MonoBehaviour
    {
        [SerializeField, Tooltip("只挂开场 Diagnostics 的打字机，不挂居中独白或死亡字幕。")]
        private ScreenTextPresenter _presenter;
        [SerializeField] private SfxManager _sfx;
        [SerializeField, Tooltip("在 SfxLibrary 中替换此编号的 Clip；不循环，最短间隔设为 0。")]
        private string _cueId = "OPENING_DIAGNOSTIC_TICK";

        private void OnEnable()
        {
            if (_presenter == null) return;
            _presenter.CharacterRevealed += OnCharacterRevealed;
            _presenter.MessageEnded += OnMessageEnded;
        }

        private void OnCharacterRevealed(char character, int priority)
        {
            if (_sfx == null || AudioListener.pause || !char.IsLetterOrDigit(character)) return;
            // 高速打字时切掉自己上一声的尾巴，避免叠响；不占用其他音效的 owner。
            _sfx.StopOwner(this);
            // 这是面向玩家的诊断界面声音，开场尚未获得听觉也能播放。
            _sfx.PlayOneShot(_cueId, this, true);
        }

        private void OnMessageEnded(int messageId, bool completed)
        {
            if (_sfx != null) _sfx.StopOwner(this);
        }

        private void OnDisable()
        {
            if (_presenter != null)
            {
                _presenter.CharacterRevealed -= OnCharacterRevealed;
                _presenter.MessageEnded -= OnMessageEnded;
            }
            if (_sfx != null) _sfx.StopOwner(this);
        }
    }
}
