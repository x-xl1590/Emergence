using System;
using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>只将已发生的玩法状态翻译为声音请求，不修改生命、感官或关卡流程。</summary>
    [DefaultExecutionOrder(-90)]
    [DisallowMultipleComponent]
    public sealed class GameplayAudioDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class RoomMusicBinding
        {
            [SerializeField] private string _label;
            [SerializeField] private Transform _checkpoint;
            [Tooltip("同一关卡内的额外检查点，音乐归属通过明确引用确定。")]
            [SerializeField] private Transform[] _additionalCheckpoints = new Transform[0];
            [SerializeField] private string _normalCue;
            [SerializeField] private string _visionOffCue;
            [SerializeField] private string _smellCue;
            [SerializeField] private string _touchOffCue;
            [Tooltip("非定位的房间底噪；始终经过听觉门控，不作为机关或方向线索。")]
            [SerializeField] private string _ambientCue;
            [SerializeField] private string _secondaryAmbientCue;
            [Tooltip("非场景实体配乐默认独立于听觉；勾选后该房间配乐也随听觉开关。")]
            [SerializeField] private bool _gateWithHearing;
            [SerializeField] private bool _requireVisionUnlock = true;
            [Tooltip("第二关觉醒音乐在实际获得听觉后才出现；与是否开启听觉分别配置。")]
            [SerializeField] private bool _requireHearingUnlock;
            [Tooltip("该曲用途暂按前文推定，可在音乐库换挂后取消此标记。")]
            [SerializeField] private bool _provisional;
            public Transform Checkpoint => _checkpoint;
            public string Label => _label;
            public string AmbientCue => _ambientCue;
            public string SecondaryAmbientCue => _secondaryAmbientCue;
            public bool Matches(Transform checkpoint)
            {
                if (checkpoint == null) return false;
                if (_checkpoint != null && (checkpoint == _checkpoint || checkpoint.IsChildOf(_checkpoint))) return true;
                foreach (Transform anchor in _additionalCheckpoints)
                    if (anchor != null && (checkpoint == anchor || checkpoint.IsChildOf(anchor))) return true;
                return false;
            }
            public string Resolve(SenseController senses)
            {
                if (senses == null || (_requireVisionUnlock && !senses.IsUnlocked(SenseKind.Vision)) ||
                    (_requireHearingUnlock && !senses.IsUnlocked(SenseKind.Hearing)) ||
                    (_gateWithHearing && !senses.IsEnabled(SenseKind.Hearing))) return string.Empty;
                if (!string.IsNullOrEmpty(_touchOffCue) && !senses.IsEnabled(SenseKind.Touch)) return _touchOffCue;
                if (!string.IsNullOrEmpty(_smellCue) && !senses.IsEnabled(SenseKind.Vision) && senses.IsEnabled(SenseKind.Smell)) return _smellCue;
                if (!string.IsNullOrEmpty(_visionOffCue) && !senses.IsEnabled(SenseKind.Vision)) return _visionOffCue;
                return _normalCue;
            }
        }

        [SerializeField] private MusicManager _music;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private SenseController _senses;
        [SerializeField] private Health _health;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private LevelFlow _flow;
        [SerializeField] private OpeningSequenceController _opening;
        [Tooltip("正式独立开场场景使用；没有玩家和 LevelFlow 时仍维持静默及柔光事件。")]
        [SerializeField] private bool _openingScene;
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private DialogueFlow _dialogueFlow;
        [SerializeField] private TouchDamageReceiver _projectileReceiver;
        [SerializeField] private ScreenTextPresenter[] _textPresenters = new ScreenTextPresenter[0];
        [Tooltip("只观察标题面板的实际显隐，不接管开始、返回或重试流程。")]
        [SerializeField] private GameObject _titleOverlay;
        [SerializeField] private string _titleMusicId = "BGM01";
        [SerializeField] private RoomMusicBinding[] _rooms = new RoomMusicBinding[0];
        [Tooltip("默认只使用死亡曲自身入场，避免叠加独立碎裂和失败声。")]
        [SerializeField] private string _deathMusicId = "NEW_DEATH_BGM";
        [SerializeField] private string _goodEndingMusicId = "NEW_END_VOCAL";
        [SerializeField] private string _ordinaryEndingMusicId = "NEW_END_PARTIAL";
        [SerializeField] private string _silenceEndingMusicId = "NEW_END_SILENCE";
        [Tooltip("仅用于独立结局场景的占位演出；不判断、创建或改变结局分支。")]
        [SerializeField] private bool _autoPlayEnding;
        [SerializeField] private string _automaticEndingMusicId = "NEW_END_VOCAL";
        [Tooltip("自动候选的语义仍待结局脚本确认，当前只是能试听的占位。")]
        [SerializeField] private bool _automaticEndingIsProvisional = true;
        [Tooltip("死亡起始提示后，真实逐字显现的小字音。可以在库中换成独立低音量素材。")]
        [SerializeField] private string[] _deathTextCharacterCues = { "NPC_TEXT_ENTRANCE_A", "NPC_TEXT_ENTRANCE_B" };
        [Tooltip("默认只播死亡整句入场音，符合需求表去重；确实需要逐字时再手动开启。")]
        [SerializeField] private bool _enableDeathTextCharacterSounds;
        [SerializeField] private string _ordinaryTextCharacterCue = "NPC_TEXT_ENTRANCE_A";
        [SerializeField, Min(0.05f)] private float _textCharacterInterval = 0.16f;
        [SerializeField, Min(0f)] private float _deathTextStartGap = 0.22f;
        [SerializeField, Range(0f, 1f)] private float _dialogueMusicGain = 0.45f;
        private sealed class MusicRequest
        {
            public UnityEngine.Object Owner; public string Cue; public int Priority;
            public bool RequiresHearing, IgnorePause;
        }
        private readonly List<MusicRequest> _requests = new List<MusicRequest>();
        private bool _hadOverride;
        public bool RequestMusic(UnityEngine.Object owner, string cue, int priority = 20, bool requiresHearing = true, bool ignorePause = false)
        {
            if (owner == null || _music == null || _music.Library == null || _music.Library.Resolve(cue)?.Clip == null) return false;
            ReleaseMusic(owner);
            _requests.Add(new MusicRequest { Owner = owner, Cue = cue, Priority = priority, RequiresHearing = requiresHearing, IgnorePause = ignorePause });
            return true;
        }
        public void ReleaseMusic(UnityEngine.Object owner) => _requests.RemoveAll(r => r.Owner == owner);
        private MusicRequest ResolveMusicRequest()
        {
            MusicRequest best = null;
            for (int i = _requests.Count - 1; i >= 0; i--)
            {
                var request = _requests[i];
                if (request.Owner == null) { _requests.RemoveAt(i); continue; }
                if (request.RequiresHearing && !CanHear) continue;
                if (best == null || request.Priority > best.Priority) best = request;
            }
            return best;
        }
        [SerializeField] private string _deathFractureCue = "DEATH_FRACTURE_SHORT";
        [SerializeField] private string _openingHeartCue = "OPENING_CAGE_HEART_LOOP";
        private float _deathMusicAt;
        private bool _deathMusicStarted;
        private readonly HashSet<string> _playedShortMusic = new HashSet<string>();
        private SenseKind _pendingAcquire;
        private string _selectionKey;
        private string _endingCue;
        private double _nextTextCharacterTime;
        private int _deathTextCharacterIndex;
        private bool _titleWasVisible;
        private string _musicBeforeTitle;
        private bool _automaticEndingStarted;
        private int _openingAttempts;
        private int _positionRevision = -1;
        private bool _dead;
        private bool _deathAudioAllowed;
        private bool _openingSilenced;
        private string _ambientCue;
        private string _secondaryAmbientCue;
        public bool IsOpening => _openingScene || (_flow != null && _flow.isActiveAndEnabled && _flow.CurrentPhase != LevelFlow.Phase.Playing);
        public bool CanPlayUi => !IsOpening && !_dead;
        public bool CanHear => _senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing);

        private void OnEnable()
        {
            if (_health != null) { _health.Died += OnDied; _health.Revived += OnRevived; }
            if (_senses != null) _senses.Changed += OnSenseChanged;
            if (_projectileReceiver != null) _projectileReceiver.ProjectileDamageApplied += OnProjectileDamage;
            foreach (var presenter in _textPresenters)
            {
                if (presenter == null) continue;
                presenter.MessageBegan += OnMessage;
                presenter.CharacterRevealed += OnCharacterRevealed;
            }
            _selectionKey = null;
        }

        private void OnDisable()
        {
            if (_health != null) { _health.Died -= OnDied; _health.Revived -= OnRevived; }
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_projectileReceiver != null) _projectileReceiver.ProjectileDamageApplied -= OnProjectileDamage;
            foreach (var presenter in _textPresenters)
            {
                if (presenter == null) continue;
                presenter.MessageBegan -= OnMessage;
                presenter.CharacterRevealed -= OnCharacterRevealed;
            }
            if (_sfx != null) _sfx.StopOwner(this);
            if (_music != null) { _music.Stop(0f); _music.MixGain = 1f; }
            _titleWasVisible = false;
            _musicBeforeTitle = null;
            _automaticEndingStarted = false;
            _requests.Clear(); _hadOverride = false;
        }

        private void LateUpdate()
        {
            if (_music == null || _sfx == null) return;
            if (UpdateTitleMusic()) return;
            if (IsOpening)
            {
                if (!_openingSilenced)
                {
                    _music.Stop(0f);
                    _sfx.StopAll();
                    _openingSilenced = true;
                }
                // 这是实际柔光闪现的演出事件，不能在 Awake 自动播放。
                if (_opening != null && _opening.State != null && _opening.State.Attempts > _openingAttempts)
                {
                    _openingAttempts = _opening.State.Attempts;
                    _sfx.PlayOneShot("FAINT_FLICKER", this, true);
                }
                // 初始仍静默；第一次真实挣脱/闪光后才出现牢笼脉动。
                if (_opening != null && _opening.State != null && _opening.State.Attempts > 0 &&
                    _opening.State.CurrentPhase != OpeningSequenceState.Phase.Settled)
                    _sfx.PlayLoop(_openingHeartCue, this, true);
                else _sfx.StopLoop(_openingHeartCue, this);
                return;
            }
            if (_openingSilenced) _sfx.StopLoop(_openingHeartCue, this);
            _openingSilenced = false;
            if (_respawn != null && _respawn.PositionRevision != _positionRevision)
            {
                _positionRevision = _respawn.PositionRevision;
                _sfx.StopOwner(this);
            }
            _music.MixGain = ((_dialogueFlow != null && _dialogueFlow.IsPlaying) ||
                (_interaction != null && _interaction.IsTalking)) ? _dialogueMusicGain : 1f;
            if (_autoPlayEnding && !_automaticEndingStarted && !_dead)
            {
                _automaticEndingStarted = true;
                PlayEnding(_automaticEndingMusicId);
            }
            if (_dead)
            {
                if (_deathAudioAllowed && !_deathMusicStarted && Time.unscaledTime >= _deathMusicAt)
                { _deathMusicStarted = true; _music.Play(_deathMusicId, .15f); }
                return;
            }
            if (!string.IsNullOrEmpty(_endingCue)) return;
            UpdateRoomMusic();
        }

        private bool UpdateTitleMusic()
        {
            bool visible = !IsOpening && _titleOverlay != null && _titleOverlay.activeInHierarchy;
            if (visible)
            {
                if (!_titleWasVisible)
                {
                    _musicBeforeTitle = _music.CurrentCueId;
                    _music.MixGain = 1f;
                    // 标题可以显示在暂停层中，只有这个音乐请求忽略 ListenerPause。
                    _music.Play(_titleMusicId, 0f, true);
                    _titleWasVisible = true;
                }
                return true;
            }
            if (!_titleWasVisible) return false;
            _titleWasVisible = false;
            if (_dead)
            {
                if (_deathAudioAllowed) _music.Play(_deathMusicId, 0.15f);
                else _music.Stop(0f);
            }
            else if (!string.IsNullOrEmpty(_endingCue)) _music.Play(_endingCue);
            else if (IsOpening) _music.Stop(0f);
            else if (!string.IsNullOrEmpty(_musicBeforeTitle)) _music.Play(_musicBeforeTitle);
            else _music.Stop();
            _musicBeforeTitle = null;
            return false;
        }

        private void UpdateRoomMusic()
        {
            if (_rooms == null || _rooms.Length == 0) return;
            Transform checkpoint = _respawn != null ? _respawn.CurrentRespawnPoint : null;
            RoomMusicBinding room = _rooms[0];
            int index = 0;
            for (int i = 0; i < _rooms.Length; i++)
            {
                if (_rooms[i].Matches(checkpoint))
                { room = _rooms[i]; index = i; break; }
            }
            string id = room.Resolve(_senses);
            UpdateAmbient(room.AmbientCue, ref _ambientCue);
            UpdateAmbient(room.SecondaryAmbientCue, ref _secondaryAmbientCue);
            var request = ResolveMusicRequest();
            if (request != null)
            {
                string overrideKey = "override:" + request.Cue;
                if (_selectionKey == overrideKey && string.IsNullOrEmpty(_music.CurrentCueId))
                    _requests.RemoveAll(r => r.Cue == request.Cue);
                else
                {
                    if (_selectionKey != overrideKey) { _selectionKey = overrideKey; _music.Play(request.Cue, .4f, request.IgnorePause); }
                    _hadOverride = true;
                    return;
                }
            }
            string key = index + ":" + id;
            if (_hadOverride) { _hadOverride = false; _selectionKey = null; _playedShortMusic.Remove(key); }
            if (_selectionKey == key) return;
            _selectionKey = key;
            if (string.IsNullOrEmpty(id)) { _music.Stop(); return; }
            AudioCue cue = _music.Library != null ? _music.Library.Resolve(id) : null;
            if (cue == null || cue.Clip == null) { _music.Stop(); return; }
            // 事件短句每个房间/版本本局只出现一次，快速切感官不会把旋律反复从头刷起。
            if (!cue.Loop && !_playedShortMusic.Add(key)) { _music.Stop(); return; }
            _music.Play(id);
        }

        private void UpdateAmbient(string id, ref string previous)
        {
            if (previous != id && !string.IsNullOrEmpty(previous)) _sfx.StopLoop(previous, this);
            previous = id;
            if (!string.IsNullOrEmpty(id)) _sfx.PlayLoop(id, this, CanHear);
        }

        private void OnSenseChanged(SenseChange change)
        {
            if (!change.WasUnlocked && change.IsUnlocked) _pendingAcquire |= change.Kind;
            if (IsOpening || _dead || _sfx == null) return;
            if (change.IsEnabled && (_pendingAcquire & change.Kind) != 0)
            {
                _pendingAcquire &= ~change.Kind;
                _sfx.PlayOneShot("SENSE_UNLOCK_" + change.Kind.ToString().ToUpperInvariant(), this, CanHear);
                return;
            }
            if (change.IsEnabled != change.WasEnabled)
            {
                // 关闭听觉提交后不补一个 UI_SENSE_OFF 绕过门控。
                if (change.Kind == SenseKind.Hearing && !change.IsEnabled) _sfx.StopOwner(this);
                else _sfx.PlayOneShot(change.IsEnabled ? "UI_SENSE_ON" : "UI_SENSE_OFF", this, CanHear);
            }
        }

        private void OnDied()
        {
            if (_dead) return;
            // 本组件以 -90 顺序先订阅死亡事件，在重生流程关闭感官前记录听觉。
            // 该许可只供本次死亡表现使用，重试仍执行清理但不播放死亡声音。
            _deathAudioAllowed = CanHear && (_respawn == null || !_respawn.IsRetrying);
            _dead = true;
            _endingCue = null;
            _requests.Clear(); _hadOverride = false;
            _deathMusicStarted = false; _deathMusicAt = Time.unscaledTime + 1.05f;
            if (_sfx != null)
            {
                _sfx.StopAll();
                // 独立短碎裂先行；快速重生不截断它的尾音，下一次死亡 StopAll 统一清理。
                _sfx.PlayOneShot(_deathFractureCue, _sfx, _deathAudioAllowed);
            }
            if (_music != null) _music.Stop(0f);
        }

        private void OnRevived()
        {
            _dead = false;
            _deathAudioAllowed = false;
            _selectionKey = null;
            if (_sfx != null) _sfx.StopOwner(this);
            if (_music != null) _music.Stop(0.15f);
        }

        private void OnProjectileDamage(bool lethal)
        {
            if (!lethal && !_dead && _sfx != null) _sfx.PlayOneShot("BULLET_HIT", this, CanHear);
        }

        private void OnMessage(string text, int priority)
        {
            if (priority >= 100 && _sfx != null && !IsOpening && _deathAudioAllowed &&
                (_respawn == null || !_respawn.IsRetrying))
            {
                _sfx.PlayOneShot("DEATH_TEXT_APPEAR", this, _deathAudioAllowed);
                _nextTextCharacterTime = Time.realtimeSinceStartupAsDouble + _deathTextStartGap;
                _deathTextCharacterIndex = 0;
            }
        }

        private void OnCharacterRevealed(char character, int priority)
        {
            if (_sfx == null || IsOpening || AudioListener.pause) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextTextCharacterTime) return;
            string cue;
            if (priority >= 100)
            {
                if (!_deathAudioAllowed || (_respawn != null && _respawn.IsRetrying)) return;
                if (!_enableDeathTextCharacterSounds) return;
                if (_deathTextCharacterCues == null || _deathTextCharacterCues.Length == 0) return;
                cue = _deathTextCharacterCues[_deathTextCharacterIndex++ % _deathTextCharacterCues.Length];
            }
            else
            {
                if (!CanHear || _dead) return;
                cue = _ordinaryTextCharacterCue;
            }
            if (string.IsNullOrEmpty(cue)) return;
            if (_sfx.PlayOneShot(cue, this, priority >= 100 ? _deathAudioAllowed : CanHear))
                _nextTextCharacterTime = now + _textCharacterInterval;
        }


        public void PlayGoodEnding() => PlayEnding(_goodEndingMusicId);
        public void PlayOrdinaryEnding() => PlayEnding(_ordinaryEndingMusicId);
        public void PlaySilenceEnding() => PlayEnding(_silenceEndingMusicId);
        public void PlayEnding(string cueId)
        {
            if (IsOpening || _music == null || _music.Library == null || _music.Library.Resolve(cueId) == null) return;
            _endingCue = cueId;
            if (_sfx != null) _sfx.StopAll();
            _music.MixGain = 1f;
            _music.Play(cueId);
        }
        public void ResumeGameplayMusic()
        {
            _endingCue = null;
            _selectionKey = null;
        }
    }
}
