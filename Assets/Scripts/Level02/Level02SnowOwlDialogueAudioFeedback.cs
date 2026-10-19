using Perception.Audio;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Level02
{
    /// <summary>只在所属守卫引导的实际阅读阶段持续叫声；不修改对白、暂停、怪物或噪声负荷。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DialogueTrigger))]
    public sealed class Level02SnowOwlDialogueAudioFeedback : MonoBehaviour
    {
        [SerializeField] private DialogueFlow _flow;
        [SerializeField] private SenseController _senses;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private string _callCue = "L02_OWL_GUIDE_CALL";
        [SerializeField, Min(0f), Tooltip("完整叫声结束到下一声开始的空隙，使用未缩放时间。")]
        private float _callGapSeconds = .2f;

        private DialogueTrigger _ownerTrigger;
        private SenseController _subscribedSenses;
        private SfxManager _playbackSfx;
        private string _playingCue;
        private float _nextCallAt;
        private bool _ownsPlayback;

        private void Awake() => _ownerTrigger = GetComponent<DialogueTrigger>();

        private void OnEnable() => RefreshSenseSubscription();

        private void LateUpdate()
        {
            RefreshSenseSubscription();
            if (_playbackSfx != _sfx)
            {
                StopCalls();
                _playbackSfx = _sfx;
            }
            if (_playingCue != null && _playingCue != _callCue) StopCalls();

            bool allowed = _ownerTrigger != null && _ownerTrigger.isActiveAndEnabled &&
                _flow != null && _flow.isActiveAndEnabled && _flow.IsReading &&
                _flow.ConversationRegion == _ownerTrigger &&
                _senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing) &&
                _sfx != null && _sfx.isActiveAndEnabled && _sfx.Library != null;
            AudioCue cue = allowed && !string.IsNullOrWhiteSpace(_callCue) ? _sfx.Library.Resolve(_callCue) : null;
            if (cue == null || cue.Clip == null || cue.Loop || cue.EndSeconds <= cue.StartSeconds)
            {
                StopCalls();
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextCallAt) return;
            // 仍在实际播放就继续等，不因帧延迟或声部更新顺序叠加第二声。
            if (_ownsPlayback && _sfx.TryGetPlaybackTime(_playingCue, this, out _)) return;

            // 仅本组件的声部忽略原对白暂停；仍经过原听觉与音效滑条门控。
            if (_sfx.PlayOneShot(_callCue, this, true, ignoreListenerPause: true))
            {
                _ownsPlayback = true;
                _playingCue = _callCue;
                _nextCallAt = now + (cue.EndSeconds - cue.StartSeconds) + Mathf.Max(0f, _callGapSeconds);
            }
            else _nextCallAt = now + .1f; // 声部暂满或最短间隔拒绝时稍后重试，不逐帧抢声部。
        }

        private void RefreshSenseSubscription()
        {
            if (_subscribedSenses == _senses) return;
            if (_subscribedSenses != null) _subscribedSenses.Changed -= OnSenseChanged;
            StopCalls();
            _subscribedSenses = _senses;
            if (_subscribedSenses != null) _subscribedSenses.Changed += OnSenseChanged;
        }

        private void OnSenseChanged(SenseChange change)
        {
            if (change.Kind == SenseKind.Hearing && !change.IsEnabled) StopCalls();
        }

        private void StopCalls()
        {
            if (_ownsPlayback)
            {
                if (_playbackSfx != null) _playbackSfx.StopOwner(this);
                if (_sfx != null && _sfx != _playbackSfx) _sfx.StopOwner(this);
            }
            _ownsPlayback = false;
            _playingCue = null;
            _nextCallAt = 0f;
        }

        private void OnDisable()
        {
            if (_subscribedSenses != null) _subscribedSenses.Changed -= OnSenseChanged;
            _subscribedSenses = null;
            StopCalls();
            _playbackSfx = null;
        }

        private void OnDestroy() => StopCalls();
    }
}
