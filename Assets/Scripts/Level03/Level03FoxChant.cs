using Perception.Audio;
using Perception.Senses;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEngine;

namespace Perception.Level03
{
    /// <summary>到达雪地走廊拐角后的一次地图内吟唱；不接管移动、暂停、传送或感官状态。</summary>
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
        [Tooltip("普通剧情优先；暂停或被让位时保留句序号，恢复后从这一句重新淡入。")]
        [SerializeField] private ScreenTextPresenter _ordinaryText;
        [SerializeField] private ScreenTextPresenter _lyrics;
        [Tooltip("只允许第三关检查点激活的正常游玩触发，不因传送本身开始播放。")]
        [SerializeField] private Transform _entryCheckpoint;
        [Tooltip("世界 XY 坐标中的雪地走廊首次右转入口。玩家脚下进入此矩形后才启动一次。")]
        [SerializeField] private Rect _entryArea = new Rect(69.05f, 58.10f, 1.55f, .85f);
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private string _entryChantCue = "L03_FOX_CHANT";
        [SerializeField, Min(0f)] private float _musicLeadSeconds = 1f;
        [SerializeField, Min(.1f)] private float _hearingDistance = 8f;
        [SerializeField, Min(0f)] private float _fadeInSeconds = .65f;
        [SerializeField, Min(0f)] private float _holdSeconds = 4f;
        [SerializeField, Min(0f)] private float _fadeSeconds = .7f;
        [SerializeField, Min(0f)] private float _gapSeconds = .4f;
        private Health _health;
        private bool _entryPending, _entryTriggered, _waitingForLine, _ownsVoice;
        private int _verseIndex;
        private float _leadElapsed = -1f;
        private readonly string[] _verses =
        {
            "它落在凶手的手上，和孩子金色的头上",
            "它落在爱人的床上，和孤独的面包上。",
            "而那雪，那白色、那沉默、那柔软、那致命的雪",
            "用遗忘与睡眠的裹尸布覆盖了整个世界。"
        };

        private void Awake() => _health = _player != null ? _player.GetComponent<Health>() : null;
        private void OnEnable()
        {
            if (_fox != null) _fox.ConversationStarted += Cancel;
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
            if (_fox != null) _fox.ConversationStarted -= Cancel;
            if (_respawn != null) _respawn.CheckpointChanged -= OnCheckpointChanged;
            if (_health != null) _health.Died -= Cancel;
            if (_lyrics != null) _lyrics.MessageEnded -= OnLineEnded;
            Cancel();
        }
        private void OnCheckpointChanged()
        {
            if (_respawn == null || _respawn.CurrentRespawnPoint != _entryCheckpoint) Cancel();
        }
        private void Update()
        {
            if (_story == null || _story.HasMetFox || (_health != null && _health.IsDead)) { Cancel(); return; }
            bool ready = _fox != null && _fox.isActiveAndEnabled && !_fox.IsTalking &&
                _player != null && _player.gameObject.activeInHierarchy &&
                _senses != null && _senses.IsEnabled(SenseKind.Hearing) &&
                _director != null && _director.isActiveAndEnabled && _director.CanHear &&
                _song != null && _song.isActiveAndEnabled && _song.IsLooping &&
                _lyrics != null && _lyrics.isActiveAndEnabled && Time.timeScale > 0f && !AudioListener.pause &&
                (_flow == null || !_flow.IsPlaying) && (_ordinaryText == null || !_ordinaryText.HasPendingMessages) &&
                _respawn != null && _entryCheckpoint != null && _respawn.CurrentRespawnPoint == _entryCheckpoint &&
                !_respawn.IsTransitioning && !_respawn.IsRespawning &&
                (_worldFlow == null || _worldFlow.CurrentPhase == LevelFlow.Phase.Playing);
            if (!ready) { Suspend(); return; }
            if (!_entryTriggered && _entryArea.Contains((Vector2)_player.position))
            {
                _entryTriggered = _entryPending = true;
                _verseIndex = 0;
            }
            // 完整四句只在拐角激活一次；继续走近狐狸不会重新排诗或循环笑声。
            if (!_entryPending) { Suspend(); return; }
            bool nearFox = Vector2.Distance(_player.position, _fox.transform.position) <= _hearingDistance;
            if (!nearFox)
            {
                if (_sfx == null || !_sfx.PlayLoop(_entryChantCue, this, _director.CanHear, false)) { Suspend(); return; }
                _ownsVoice = true;
            }
            else StopEntryVoice();
            if (_leadElapsed < 0f) { _leadElapsed = 0f; return; }
            _leadElapsed += Time.deltaTime;
            if (_leadElapsed < _musicLeadSeconds || _waitingForLine) return;
            _waitingForLine = _lyrics.Show(NarrativeQuotation.Wrap(_verses[_verseIndex]));
        }
        private void OnLineEnded(int messageId, bool completed)
        {
            if (!_waitingForLine || !completed) return;
            _waitingForLine = false;
            if (++_verseIndex < _verses.Length) return;
            _verseIndex = 0;
            _entryPending = false;
            _leadElapsed = -1f;
            StopEntryVoice();
        }
        private void StopEntryVoice()
        {
            if (_ownsVoice && _sfx != null) _sfx.StopOwner(this);
            _ownsVoice = false;
        }
        private void Suspend()
        {
            _waitingForLine = false;
            _leadElapsed = -1f;
            if (_lyrics != null) _lyrics.Clear();
            StopEntryVoice();
        }
        private void Cancel()
        {
            _entryPending = false;
            _verseIndex = 0;
            Suspend();
        }
    }
}
