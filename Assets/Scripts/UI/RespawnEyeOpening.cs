using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>死亡提示结束后，该次复活首次开启视觉时播放用户的眼睑动画；不接管行动或世界时间。</summary>
    [DisallowMultipleComponent]
    public sealed class RespawnEyeOpening : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private SenseController _senses;
        [SerializeField] private DeathTextRelay _deathText;
        [SerializeField] private ScreenTextPresenter _presenter;
        [SerializeField] private Image _eyeImage;
        [Tooltip("用户提供的 Eye_Open 动画，保持原始帧顺序和时长；本组件只播放一遍。")]
        [SerializeField] private AnimationClip _eyeOpenClip;
        [Tooltip("安装器直接从原动画的 Sprite 引用曲线读取；保留原始资源和关键帧时间。")]
        [SerializeField] private Sprite[] _frameSprites = new Sprite[0];
        [SerializeField] private float[] _frameTimes = new float[0];
        private int _deathMessageId;
        private bool _hintFinished;
        private bool _openRequested;
        private float _animationElapsed;

        public bool Pending { get; private set; }
        public bool IsPlaying { get; private set; }
        public int PlayCount { get; private set; }
        public int DeathGeneration { get; private set; }
        public bool WaitingForDeathHint => Pending && !_hintFinished;
        public bool HasQueuedOpening => Pending && _openRequested;
        public float AnimationElapsed => _animationElapsed;
        public float AnimationDuration => _eyeOpenClip != null ? _eyeOpenClip.length : 0f;
        public Sprite CurrentSprite => _eyeImage != null ? _eyeImage.sprite : null;
        public int FrameCount => _frameSprites.Length;

        private void Awake()
        {
            if (_eyeImage != null)
            {
                _eyeImage.raycastTarget = false;
                _eyeImage.enabled = false;
            }
            if (_health == null || _respawn == null || _senses == null || _deathText == null ||
                _presenter == null || _eyeImage == null || _eyeOpenClip == null || !HasValidFrames())
            {
                Debug.LogError("RespawnEyeOpening 缺少玩家、死亡字幕或原始睁眼帧引用，请重新执行安装器。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_deathText != null) _deathText.DeathHintRequested += OnDeathHintRequested;
            if (_presenter != null) _presenter.MessageEnded += OnMessageEnded;
            if (_senses != null)
            {
                _senses.EnableRequested += OnEnableRequested;
                _senses.Changed += OnSenseChanged;
            }
        }

        private void OnDisable()
        {
            if (_deathText != null) _deathText.DeathHintRequested -= OnDeathHintRequested;
            if (_presenter != null) _presenter.MessageEnded -= OnMessageEnded;
            if (_senses != null)
            {
                _senses.EnableRequested -= OnEnableRequested;
                _senses.Changed -= OnSenseChanged;
            }
            StopAnimation();
            Pending = false;
            _openRequested = false;
        }

        private void OnDeathHintRequested(int messageId)
        {
            // 新死亡作废上一次尚未触发的请求和正在播放的眼睑，不依赖 Health 订阅顺序。
            StopAnimation();
            DeathGeneration++;
            Pending = true;
            _openRequested = false;
            _deathMessageId = messageId;
            _hintFinished = messageId == 0;
        }

        private void OnMessageEnded(int messageId, bool completed)
        {
            if (Pending && messageId == _deathMessageId) _hintFinished = true;
            // 自然结束在完整淡出后通知；显式清除也应解除等待，不能留下永久闭眼。
            // 此处只记状态，下一帧再开启，避免死亡提示替换期间回调重入。
        }

        private bool OnEnableRequested(SenseKind kind)
        {
            if (kind != SenseKind.Vision || !Pending) return true;
            _openRequested = true;
            if (!_hintFinished || _health.IsDead || _respawn.IsRespawning || Time.timeScale <= 0f) return false;
            Pending = false;
            _openRequested = false;
            BeginAnimation();
            return true;
        }

        private void OnSenseChanged(SenseChange change)
        {
            // 玩家仍可主动闭眼；当前复活的首次睁眼已消费，普通开关不会重播。
            if (change.Kind == SenseKind.Vision && !change.IsEnabled && IsPlaying) StopAnimation();
        }

        private void Update()
        {
            if (!Pending || !_openRequested || !_hintFinished || _health.IsDead ||
                _respawn.IsRespawning || Time.timeScale <= 0f) return;
            // 沿用唯一的感官状态入口，不解锁视觉，也不绕过其它开启条件。
            _senses.TrySetEnabled(SenseKind.Vision, true);
        }

        private void LateUpdate()
        {
            if (!IsPlaying) return;
            // 暂停时收起覆盖层让出菜单，但保留帧时间；只改显示，不接管世界暂停。
            if (Time.timeScale <= 0f)
            {
                _eyeImage.enabled = false;
                return;
            }
            _eyeImage.enabled = true;
            _animationElapsed += Time.unscaledDeltaTime;
            if (_animationElapsed >= _eyeOpenClip.length)
            {
                StopAnimation();
                return;
            }
            SampleFrame(_animationElapsed);
        }

        private void BeginAnimation()
        {
            _animationElapsed = 0f;
            IsPlaying = true;
            PlayCount++;
            // 先显示原动画第一帧，再允许世界视觉开启，避免闪出一帧完整地图。
            SampleFrame(0f);
            _eyeImage.enabled = true;
        }

        private void SampleFrame(float time)
        {
            // 编辑器已读取原 clip 的引用曲线；直接沿原关键帧时间换图，避免运行时 SampleAnimation 丢失 Sprite 引用。
            int frame = 0;
            while (frame + 1 < _frameTimes.Length && time >= _frameTimes[frame + 1]) frame++;
            _eyeImage.sprite = _frameSprites[frame];
        }

        private bool HasValidFrames()
        {
            if (_frameSprites == null || _frameTimes == null || _frameSprites.Length == 0 ||
                _frameSprites.Length != _frameTimes.Length) return false;
            for (int i = 0; i < _frameSprites.Length; i++)
                if (_frameSprites[i] == null || (i > 0 && _frameTimes[i] < _frameTimes[i - 1])) return false;
            return true;
        }

        private void StopAnimation()
        {
            IsPlaying = false;
            if (_eyeImage != null)
            {
                _eyeImage.enabled = false;
                _eyeImage.sprite = null;
            }
        }
    }
}
