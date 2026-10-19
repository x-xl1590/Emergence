using Perception.Audio;
using Perception.Senses;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEngine;

namespace Perception.Level03
{
    /// <summary>第三关地表的循环吟唱与原诗；只持有音乐请求、字幕和局部去重，不接管世界规则。</summary>
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    public sealed class Level03FoxChant : MonoBehaviour
    {
        [SerializeField] private Level03FoxStory _story;
        [SerializeField] private SingingNpc _fox;
        [SerializeField] private Transform _player;
        [SerializeField] private SenseController _senses;
        [SerializeField] private SoundEmitter _song;
        [SerializeField] private DialogueFlow _flow;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private LevelFlow _worldFlow;
        [Tooltip("普通剧情优先；暂停或被让位时保留当前句序号，恢复后从这一句重新淡入。")]
        [SerializeField] private ScreenTextPresenter _ordinaryText;
        [Tooltip("独立无框金字实例，不使用 NPC 对话框或立绘。")]
        [SerializeField] private ScreenTextPresenter _lyrics;
        [Tooltip("原第三关地表检查点；读档可播放音乐，但不会补播远处入场诗。")]
        [SerializeField] private Transform _entryCheckpoint;
        // 只保留原场景序列化兼容；吟唱不再使用 SFX 补声或距离交接。
        [SerializeField, HideInInspector] private SfxManager _sfx;
        [SerializeField, HideInInspector] private string _entryChantCue = "L03_FOX_CHANT";
        [SerializeField] private GameplayAudioDirector _musicDirector;
        [SerializeField] private string _musicCue = "L03_FOX_CHANT_BGM";
        [Tooltip("只抑制狐狸声源的重复音频，原真实方向提示和声音事件保持。")]
        [SerializeField] private HearingPresenter _hearingPresenter;
        [SerializeField, Min(0f)] private float _musicLeadSeconds = 1f;
        [Tooltip("没有真实入场请求时，仅靠近狐狸显示诗；不限制背景吟唱的播放距离。")]
        [SerializeField, Min(.1f)] private float _hearingDistance = 8f;
        [SerializeField, Min(0f)] private float _fadeInSeconds = .65f;
        [SerializeField, Min(0f)] private float _holdSeconds = 4f;
        [SerializeField, Min(0f)] private float _fadeSeconds = .7f;
        [SerializeField, Min(0f)] private float _gapSeconds = .4f;
        private Health _health;
        private bool _entryPending, _entryTriggered, _waitingForLine, _ownsMusicRequest;
        private int _verseIndex, _suppressedSourceId;
        private float _leadElapsed = -1f;
        private GameplayAudioDirector _requestedDirector;
        private HearingPresenter _suppressionPresenter;
        private string _requestedCue;
        [SerializeField, TextArea(2, 6)] private string[] _verses =
        {
            "它落在凶手的手上，和孩子金色的头上",
            "它落在爱人的床上，和孤独的面包上。",
            "而那雪，那白色、那沉默、那柔软、那致命的雪",
            "用遗忘与睡眠的裹尸布覆盖了整个世界。"
        };

        private bool AtSurfaceCheckpoint => _respawn != null && _entryCheckpoint != null &&
            _respawn.CurrentRespawnPoint == _entryCheckpoint;

        private void Awake() => _health = _player != null ? _player.GetComponent<Health>() : null;
        private void OnEnable()
        {
            if (_fox != null) _fox.ConversationStarted += Suspend;
            if (_respawn != null) _respawn.CheckpointChanged += OnCheckpointChanged;
            if (_health != null) _health.Died += Cancel;
            if (_lyrics != null)
            {
                _lyrics.ConfigureWholeLineFade(_fadeInSeconds, _holdSeconds, _fadeSeconds, _gapSeconds);
                _lyrics.MessageEnded += OnLineEnded;
            }
            Suspend();
        }
        private void OnDisable()
        {
            if (_fox != null) _fox.ConversationStarted -= Suspend;
            if (_respawn != null) _respawn.CheckpointChanged -= OnCheckpointChanged;
            if (_health != null) _health.Died -= Cancel;
            if (_lyrics != null) _lyrics.MessageEnded -= OnLineEnded;
            Cancel();
        }
        private void OnDestroy() => Cancel();

        private void OnCheckpointChanged()
        {
            if (!AtSurfaceCheckpoint) { Cancel(); return; }
            // 黑幕中的真实提交只登记诗；读档发出的检查点事件不补播远处入场诗。
            if (_entryTriggered || !_respawn.IsTransitioning || _story == null || _story.DepartureMusicStarted) return;
            Suspend();
            _entryTriggered = _entryPending = true;
            _verseIndex = 0;
        }
        private void Update()
        {
            if (!AtSurfaceCheckpoint || _story == null || _story.DepartureMusicStarted ||
                (_health != null && _health.IsDead)) { Cancel(); return; }
            if (!MaintainMusicRequest()) { Suspend(); return; }

            bool ready = _fox != null && _fox.isActiveAndEnabled && !_fox.IsTalking &&
                _player != null && _player.gameObject.activeInHierarchy &&
                _senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing) &&
                _lyrics != null && _lyrics.isActiveAndEnabled && Time.timeScale > 0f && !AudioListener.pause &&
                (_flow == null || !_flow.IsPlaying) && (_ordinaryText == null || !_ordinaryText.HasPendingMessages) &&
                !_respawn.IsTransitioning && !_respawn.IsRespawning &&
                _worldFlow != null && _worldFlow.CurrentPhase == LevelFlow.Phase.Playing;
            if (!ready || _verses == null || _verses.Length == 0) { Suspend(); return; }
            bool nearFox = Vector2.Distance(_player.position, _fox.transform.position) <= _hearingDistance;
            if (!_entryPending && !nearFox) { Suspend(); return; }
            if (_leadElapsed < 0f) { _leadElapsed = 0f; return; }
            _leadElapsed += Time.deltaTime;
            if (_leadElapsed < _musicLeadSeconds || _waitingForLine) return;
            _verseIndex = Mathf.Clamp(_verseIndex, 0, _verses.Length - 1);
            _waitingForLine = _lyrics.Show(NarrativeQuotation.Wrap(_verses[_verseIndex]));
        }

        private bool MaintainMusicRequest()
        {
            if (_musicDirector == null || !_musicDirector.isActiveAndEnabled ||
                _hearingPresenter == null || _song == null)
            { ReleaseMusicRequest(); return false; }
            if (_ownsMusicRequest && (_requestedDirector != _musicDirector || _requestedCue != _musicCue))
                ReleaseMusicRequest();
            if (!_ownsMusicRequest)
            {
                // 初次请求等真实揭幕；已有请求在暂停、对白和关听觉时保持，由原 Director 负责门控。
                if (_worldFlow == null || _worldFlow.CurrentPhase != LevelFlow.Phase.Playing ||
                    _respawn.IsTransitioning || _respawn.IsRespawning || Time.timeScale <= 0f || AudioListener.pause ||
                    _player == null || !_player.gameObject.activeInHierarchy ||
                    _senses == null || !_senses.isActiveAndEnabled || !_senses.IsEnabled(SenseKind.Hearing)) return false;
                if (!_musicDirector.RequestMusic(this, _musicCue, 20, true, false)) return false;
                _requestedDirector = _musicDirector;
                _requestedCue = _musicCue;
                _ownsMusicRequest = true;
            }
            if (_suppressionPresenter != _hearingPresenter)
            {
                if (_suppressionPresenter != null)
                    _suppressionPresenter.SetSourceAudioSuppressed(this, _suppressedSourceId, false);
                _suppressionPresenter = _hearingPresenter;
            }
            _suppressedSourceId = _song.SourceId;
            _suppressionPresenter.SetSourceAudioSuppressed(this, _suppressedSourceId, true);
            return true;
        }

        private void OnLineEnded(int messageId, bool completed)
        {
            if (!_waitingForLine || !completed) return;
            _waitingForLine = false;
            _verseIndex = _verses == null || _verses.Length == 0 ? 0 : (_verseIndex + 1) % _verses.Length;
            // 一轮结束只回到第一句；不撤销入场许可、不重新申请音乐。
        }
        private void ReleaseMusicRequest()
        {
            if (_requestedDirector != null) _requestedDirector.ReleaseMusic(this);
            if (_suppressionPresenter != null)
                _suppressionPresenter.SetSourceAudioSuppressed(this, _suppressedSourceId, false);
            _ownsMusicRequest = false;
            _requestedDirector = null;
            _requestedCue = null;
            _suppressionPresenter = null;
            _suppressedSourceId = 0;
        }
        private void Suspend()
        {
            // 临时让位只停字幕；原音乐声部保留进度，原暂停、对白压低与听觉门控仍有效。
            _waitingForLine = false;
            _leadElapsed = -1f;
            if (_lyrics != null) _lyrics.Clear();
        }
        private void Cancel()
        {
            _entryPending = false;
            _verseIndex = 0;
            Suspend();
            ReleaseMusicRequest();
        }
    }
}
