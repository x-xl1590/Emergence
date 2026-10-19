using Perception.Senses;
using Perception.UI;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>把正向获得演出的实际符号阶段翻译为声音；不控制暂停、解锁、字幕或 CG。</summary>
    [DisallowMultipleComponent]
    public sealed class SenseUnlockAudioFeedback : MonoBehaviour
    {
        [SerializeField] private SenseUnlockPresentation _presentation;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _musicDirector;
        [Tooltip("复用第一关原视觉觉醒主题；只在正向符号阶段申请，不改解锁或暂停流程。")]
        [SerializeField] private string _musicCue = "L01_VISION_ON_loop_file";
        private GameplayAudioDirector _requestedMusicDirector;
        [Tooltip("符号开始绘制时播放；完整时停止尾音，不修改素材或演出时长。")]
        [SerializeField] private string _chargeCue = "SENSE_ACQUIRE_CHARGE";
        [Tooltip("符号第一次完整出现时播放，与充能声使用独立音效编号。")]
        [SerializeField] private string _completeCue = "SENSE_ACQUIRE_COMPLETE";

        private int _senseIndex = -1;
        private bool _awaitingLegacyAcquire;

        public bool ChargeRequestSucceeded { get; private set; }
        public bool CompletionRequestSucceeded { get; private set; }
        public int CurrentSenseIndex => _senseIndex;
        public float CurrentDrawDuration { get; private set; }
        public bool HandledCurrentAcquisition => ChargeRequestSucceeded || CompletionRequestSucceeded;

        private void OnEnable()
        {
            ResetPresentation();
            if (_presentation == null) return;
            _presentation.Started.AddListener(ResetPresentation);
            _presentation.SymbolDrawingStarted += OnSymbolStarted;
            _presentation.SymbolDrawingCompleted += OnSymbolCompleted;
            _presentation.Completed.AddListener(OnPresentationCompleted);
        }

        private void OnSymbolStarted(int index, float duration)
        {
            StopAudio();
            // 充能和完成短音属于 SFX owner；停止短音不释放持续到演出结束的配乐 owner。
            if (_requestedMusicDirector == null && _musicDirector != null &&
                _musicDirector.RequestMusic(this, _musicCue, 90, false, true))
                _requestedMusicDirector = _musicDirector;
            _senseIndex = index;
            CurrentDrawDuration = duration;
            ChargeRequestSucceeded = false;
            CompletionRequestSucceeded = false;
            _awaitingLegacyAcquire = true;
            // 这是非空间的获得反馈：首次视觉尚未获得听觉，且原 Flow 此时正暂停 Listener。
            // 仍由 SfxManager 统一应用音效音量和静音，不改变世界声源的门控。
            if (_sfx != null) ChargeRequestSucceeded = _sfx.PlayOneShot(_chargeCue, this, true, true);
        }

        private void OnSymbolCompleted(int index)
        {
            if (index != _senseIndex) return;
            StopAudio();
            if (_sfx != null) CompletionRequestSucceeded = _sfx.PlayOneShot(_completeCue, this, true, true);
        }

        /// <summary>只消费匹配本次演出且确实成功请求声音的获得事件；配置失败保留原音效回退。</summary>
        internal bool TryConsumeLegacyAcquisition(SenseKind kind)
        {
            if (!isActiveAndEnabled || !_awaitingLegacyAcquire || !HandledCurrentAcquisition ||
                _presentation == null || (!_presentation.IsPlaying && !_presentation.FinishedNormally) ||
                KindForIndex(_senseIndex) != kind) return false;
            _awaitingLegacyAcquire = false;
            return true;
        }

        private static SenseKind KindForIndex(int index)
        {
            switch (index)
            {
                case 0: return SenseKind.Vision;
                case 1: return SenseKind.Hearing;
                case 2: return SenseKind.Smell;
                case 3: return SenseKind.Touch;
                default: return SenseKind.None;
            }
        }

        private void OnPresentationCompleted()
        {
            StopAudio();
            ReleaseMusic();
            // 正常结束的最终提交可能在另一个 Completed 监听器中；消费锁只释放一次。
            if (_presentation == null || !_presentation.FinishedNormally) _awaitingLegacyAcquire = false;
        }

        private void ResetPresentation()
        {
            StopAudio();
            ReleaseMusic();
            _senseIndex = -1;
            CurrentDrawDuration = 0f;
            ChargeRequestSucceeded = false;
            CompletionRequestSucceeded = false;
            _awaitingLegacyAcquire = false;
        }

        private void StopAudio()
        {
            if (_sfx != null) _sfx.StopOwner(this);
        }

        private void ReleaseMusic()
        {
            // 释放真正接受请求的 Director，即使 Inspector 引用中途被替换也不泄漏旧 owner。
            if (_requestedMusicDirector != null) _requestedMusicDirector.ReleaseMusic(this);
            _requestedMusicDirector = null;
        }

        private void OnDestroy() => ReleaseMusic();

        private void OnDisable()
        {
            if (_presentation != null)
            {
                _presentation.Started.RemoveListener(ResetPresentation);
                _presentation.SymbolDrawingStarted -= OnSymbolStarted;
                _presentation.SymbolDrawingCompleted -= OnSymbolCompleted;
                _presentation.Completed.RemoveListener(OnPresentationCompleted);
            }
            ResetPresentation();
        }
    }
}
