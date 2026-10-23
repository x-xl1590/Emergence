using Perception.Audio;
using Perception.World;
using UnityEngine;

namespace Perception.Level02
{
    /// <summary>雪鸮介绍原句真正显示时播放两声叫声；不控制对话、听觉状态或雪鸮行为。</summary>
    [DisallowMultipleComponent]
    public sealed class Level02SnowOwlDialogueAudioFeedback : MonoBehaviour
    {
        [SerializeField] private DialogueFlow _flow;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private SfxManager _sfx;
        [TextArea, SerializeField] private string _line = "（那个就是守卫吗，好吵，这里的噪声就是他发出来的。得想办法绕开他才行）";
        [SerializeField] private string _firstCue = "SNOW_OWL_DISTORTED_CALL";
        [SerializeField] private string _secondCue = "SNOW_OWL_DISTORTED_CALL_B";
        [SerializeField, Min(0f)] private float _callSpacingSeconds = 3.4f;
        private int _observedRevision = -1;
        private bool _secondPending;
        private float _secondAt;
        private SfxManager _playbackSfx;

        private void LateUpdate()
        {
            if (_playbackSfx != _sfx) { StopCalls(); _playbackSfx = _sfx; }
            bool reading = _flow != null && _flow.isActiveAndEnabled && _flow.IsReading;
            int revision = reading ? _flow.LineRevision : -1;
            bool changed = revision != _observedRevision;
            _observedRevision = revision;
            bool allowed = reading && _flow.CurrentLineText == _line &&
                _director != null && _director.isActiveAndEnabled && _director.CanPlayUi && _director.CanHear &&
                _sfx != null && _sfx.isActiveAndEnabled;
            if (!allowed) { StopCalls(); return; }
            if (changed)
            {
                StopCalls();
                // DialogueFlow 暂停了 AudioListener；仅此对白内声部继续，章节静音和听觉开关仍生效。
                if (_sfx.PlayOneShot(_firstCue, this, _director.CanHear, ignoreListenerPause: true))
                {
                    _secondPending = true;
                    _secondAt = Time.unscaledTime + _callSpacingSeconds;
                }
            }
            if (_secondPending && Time.unscaledTime >= _secondAt)
            {
                _secondPending = false;
                _sfx.PlayOneShot(_secondCue, this, _director.CanHear, ignoreListenerPause: true);
            }
        }

        private void StopCalls()
        {
            _secondPending = false;
            if (_playbackSfx != null) _playbackSfx.StopOwner(this);
            if (_sfx != null && _sfx != _playbackSfx) _sfx.StopOwner(this);
        }

        private void OnDisable()
        {
            StopCalls();
            _playbackSfx = null;
            _observedRevision = -1;
        }
    }
}
