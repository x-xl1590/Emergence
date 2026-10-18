using Perception.Audio;
using Perception.Senses;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEngine;

namespace Perception.Level03
{
    /// <summary>狐狸吟唱的地图内字幕；真实入场后先响乐，再整句浮现，不接管移动、暂停或传送。</summary>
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
        [Tooltip("第二关出口原来指向的第三关检查点。只响应真实转场，不由读档补播。")]
        [SerializeField] private Transform _entryCheckpoint;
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
        [SerializeField, TextArea(2, 6)] private string[] _verses =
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
            if (_respawn == null) return;
            if (_respawn.CurrentRespawnPoint != _entryCheckpoint) { Cancel(); return; }
            // CommitTransfer 在黑幕内通知，这里只登记；读档也会发事件，不能据此重播入场。
            if (_entryTriggered || !_respawn.IsTransitioning || _story == null || _story.HasMetFox) return;
            Suspend();
            _entryTriggered = _entryPending = true;
            _verseIndex = 0;
        }
        private void Update()
        {
            if (_story == null || _story.HasMetFox || (_health != null && _health.IsDead)) { Cancel(); return; }
            bool ready = _fox != null && _fox.isActiveAndEnabled && !_fox.IsTalking &&
                _player != null && _player.gameObject.activeInHierarchy &&
                _senses != null && _senses.IsEnabled(SenseKind.Hearing) &&
                _song != null && _song.isActiveAndEnabled && _song.IsLooping &&
                _lyrics != null && _lyrics.isActiveAndEnabled && Time.timeScale > 0f && !AudioListener.pause &&
                (_flow == null || !_flow.IsPlaying) && (_ordinaryText == null || !_ordinaryText.HasPendingMessages) &&
                (_respawn == null || (!_respawn.IsTransitioning && !_respawn.IsRespawning)) &&
                (_worldFlow == null || _worldFlow.CurrentPhase == LevelFlow.Phase.Playing);
            if (!ready) { Suspend(); return; }
            bool nearFox = Vector2.Distance(_player.position, _fox.transform.position) <= _hearingDistance;
            if (!_entryPending && !nearFox) { Suspend(); _verseIndex = 0; return; }

            // 入场点距狐狸超过空间声场半径，用原音效池补吟唱。走近后归还给原空间声源，避免双重叠声。
            // 不停用 SoundEmitter 或 NPC，不修改世界声音事件、方向指示及听觉规则。
            if (_entryPending && !nearFox)
            {
                if (_sfx == null || !_sfx.PlayLoop(_entryChantCue, this, true, false)) { Suspend(); return; }
                _ownsVoice = true;
            }
            else StopEntryVoice();
            if (_leadElapsed < 0f) { _leadElapsed = 0f; return; }
            _leadElapsed += Time.deltaTime;
            if (_leadElapsed < _musicLeadSeconds || _waitingForLine) return;
            // 每次只交一整句，暂停清当前时不会丢失尚未显示的后续句。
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
