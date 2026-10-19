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
            [Tooltip("仅本房间基础配乐的独立混音增益；不改变 NPC/天气音效或临时演出 owner。")]
            [SerializeField, Range(0f, 2f)] private float _musicGain = 1f;
            [SerializeField] private string _visionOffCue;
            [SerializeField] private string _smellCue;
            [SerializeField] private string _touchOffCue;
            [Tooltip("可选：已有剧情记录完成后，本房间改用对应配乐；读档恢复同一记录，不另存音乐状态。")]
            [SerializeField] private DialogueTrigger _storyMusicStarted;
            [SerializeField] private string _storyMusicCue;
            [Tooltip("只有这一首曲子可在原检查点过渡期间继续；普通用户暂停仍暂停。留空保持原行为。")]
            [SerializeField] private string _transferContinuousCue;
            [Tooltip("可选：成功完成的入场漫画。在检查点已经提交、揭幕仍进行时延续入场曲；普通读档/内部检查点不使用。")]
            [SerializeField] private CheckpointTransferSequence _arrivalSequence;
            [SerializeField] private string _arrivalTransferCue;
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
            public float MusicGain => _musicGain;
            public string AmbientCue => _ambientCue;
            public string SecondaryAmbientCue => _secondaryAmbientCue;
            public bool ContinueDuringTransfer(string cue) => !string.IsNullOrEmpty(_transferContinuousCue) && cue == _transferContinuousCue;
            public bool Matches(Transform checkpoint)
            {
                if (checkpoint == null) return false;
                if (_checkpoint != null && (checkpoint == _checkpoint || checkpoint.IsChildOf(_checkpoint))) return true;
                foreach (Transform anchor in _additionalCheckpoints)
                    if (anchor != null && (checkpoint == anchor || checkpoint.IsChildOf(anchor))) return true;
                return false;
            }
            public string Resolve(SenseController senses, bool isTransitioning = false)
            {
                if (senses == null || (_requireVisionUnlock && !senses.IsUnlocked(SenseKind.Vision)) ||
                    (_requireHearingUnlock && !senses.IsUnlocked(SenseKind.Hearing)) ||
                    (_gateWithHearing && !senses.IsEnabled(SenseKind.Hearing))) return string.Empty;
                // 检查点在黑幕内提交。仅成功的入场漫画继续原曲，等原流程揭幕结束才切房间曲。
                if (isTransitioning && _arrivalSequence != null && _arrivalSequence.isActiveAndEnabled &&
                    _arrivalSequence.FinishedNormally && !string.IsNullOrEmpty(_arrivalTransferCue)) return _arrivalTransferCue;
                if (_storyMusicStarted != null && _storyMusicStarted.IsCompleted && !string.IsNullOrEmpty(_storyMusicCue)) return _storyMusicCue;
                if (!string.IsNullOrEmpty(_touchOffCue) && !senses.IsEnabled(SenseKind.Touch)) return _touchOffCue;
                if (!string.IsNullOrEmpty(_smellCue) && !senses.IsEnabled(SenseKind.Vision) && senses.IsEnabled(SenseKind.Smell)) return _smellCue;
                if (!string.IsNullOrEmpty(_visionOffCue) && !senses.IsEnabled(SenseKind.Vision)) return _visionOffCue;
                return _normalCue;
            }
        }

        [SerializeField] private MusicManager _music;
        [SerializeField] private SfxManager _sfx;
        [Tooltip("可选：仅本次正向符号演出成功请求声音时，消费旧获得音效，避免结束后再次响起。")]
        [SerializeField] private SenseUnlockAudioFeedback _senseUnlockAudio;
        [SerializeField] private SenseController _senses;
        [SerializeField] private Health _health;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private LevelFlow _flow;
        [SerializeField] private OpeningSequenceController _opening;
        [SerializeField] private OpeningSymbolSequence _openingSymbols;
        [SerializeField] private string _openingSymbolsMusicCue = "L01_VISION_ON_loop_file";
        [Tooltip("可选的挣脱成功飞行曲；仅真实第四次断绳完成后起播。留空沿用旧四符号配乐。") ]
        [SerializeField] private string _openingFlightMusicCue;
        [Tooltip("只在此检查点及其子节点、尚未获得视觉时保留低心跳；空引用不启用探索心跳。")]
        [SerializeField] private Transform _firstRoomCheckpoint;
        [Tooltip("仅主游戏启用：尚未解锁听觉时原配乐小声播放，不改变音色或听觉开关门控。")]
        [SerializeField] private bool _reduceMusicBeforeHearing;
        [SerializeField, Range(0f, 1f)] private float _preHearingMusicGain = .25f;
        [SerializeField, Min(.01f)] private float _hearingGainFadeSeconds = .8f;
        private bool _openingSymbolsRequested;
        private MusicManager _presentationGainMusic;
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
        [SerializeField] private string _goodEndingMusicId = "NEW_END_VOCAL";
        [SerializeField] private string _ordinaryEndingMusicId = "NEW_END_PARTIAL";
        [SerializeField] private string _silenceEndingMusicId = "NEW_END_SILENCE";
        [Tooltip("仅用于独立结局场景的占位演出；不判断、创建或改变结局分支。")]
        [SerializeField] private bool _autoPlayEnding;
        [SerializeField] private string _automaticEndingMusicId = "NEW_END_VOCAL";
        [Tooltip("自动候选的语义仍待结局脚本确认，当前只是能试听的占位。")]
        [SerializeField] private bool _automaticEndingIsProvisional = true;
        [SerializeField] private string _ordinaryTextCharacterCue = "NPC_TEXT_ENTRANCE_A";
        [SerializeField, Min(0.05f)] private float _textCharacterInterval = 0.16f;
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
        [SerializeField] private string _snowBuryCue = "SNOW_BURY";
        [SerializeField] private string _openingHeartCue = "OPENING_CAGE_HEART_LOOP";
        [SerializeField] private string _openingStruggleHeartCue = "OPENING_CAGE_HEART_ONESHOT";
        private readonly HashSet<string> _playedShortMusic = new HashSet<string>();
        private SenseKind _pendingAcquire;
        private SenseKind _presentedAcquire;
        private string _selectionKey;
        private bool _roomMusicIgnoresPause;
        private string _endingCue;
        private double _nextTextCharacterTime;
        private bool _titleWasVisible;
        private string _musicBeforeTitle;
        private bool _automaticEndingStarted;
        [Tooltip("保留旧场景静音开关；主游戏关闭时，仅前置文字揭幕后/第一关无视觉探索启用心跳。 ")]
        [SerializeField] private bool _muteOpeningSfx = true;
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
                presenter.CharacterRevealed += OnCharacterRevealed;
            }
            _selectionKey = null;
            UpdatePresentationGain(true);
        }

        private void OnDisable()
        {
            if (_health != null) { _health.Died -= OnDied; _health.Revived -= OnRevived; }
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_projectileReceiver != null) _projectileReceiver.ProjectileDamageApplied -= OnProjectileDamage;
            foreach (var presenter in _textPresenters)
            {
                if (presenter == null) continue;
                presenter.CharacterRevealed -= OnCharacterRevealed;
            }
            if (_sfx != null) _sfx.StopOwner(this);
            if (_music != null) { _music.Stop(0f); _music.MixGain = 1f; _music.RoomGain = 1f; }
            _titleWasVisible = false;
            _musicBeforeTitle = null;
            _automaticEndingStarted = false;
            _requests.Clear(); _hadOverride = false;
            _openingSymbolsRequested = false;
            _openingSilenced = false;
            if (_presentationGainMusic != null) _presentationGainMusic.PresentationGain = 1f;
            _presentationGainMusic = null;
        }

        private void LateUpdate()
        {
            if (_music == null || _sfx == null) return;
            UpdatePresentationGain(false);
            if (UpdateTitleMusic())
            {
                _sfx.StopLoop(_openingHeartCue, this);
                return;
            }
            if (IsOpening)
            {
                if (!_openingSilenced)
                {
                    _music.Stop(0f);
                    _sfx.StopOwner(this);
                    _selectionKey = null;
                    _hadOverride = false;
                    _openingSilenced = true;
                }
                UpdateOpeningMusic();
                UpdateOpeningHeart();
                return;
            }
            ReleaseOpeningMusic();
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
            UpdateExplorationHeart();
            if (_dead)
            {
                // 死亡只保留一次短碎裂，停留多久都不接背景音乐。
                return;
            }
            if (!string.IsNullOrEmpty(_endingCue)) return;
            UpdateRoomMusic();
        }

        private void UpdatePresentationGain(bool immediate)
        {
            if (_presentationGainMusic != _music)
            {
                if (_presentationGainMusic != null) _presentationGainMusic.PresentationGain = 1f;
                _presentationGainMusic = _music;
                immediate = true;
            }
            if (_music == null) return;
            bool titleVisible = !IsOpening && _titleOverlay != null && _titleOverlay.activeInHierarchy;
            float target = _reduceMusicBeforeHearing && !titleVisible && _senses != null &&
                !_senses.IsUnlocked(SenseKind.Hearing) ? _preHearingMusicGain : 1f;
            float step = (1f - _preHearingMusicGain) * Time.unscaledDeltaTime / Mathf.Max(.01f, _hearingGainFadeSeconds);
            _music.PresentationGain = immediate || titleVisible ? target : Mathf.MoveTowards(_music.PresentationGain, target, step);
        }

        private void UpdateOpeningMusic()
        {
            _music.RoomGain = 1f;
            bool flightConfigured = !string.IsNullOrEmpty(_openingFlightMusicCue);
            bool ready = IsOpening && !_dead && _opening != null && _opening.isActiveAndEnabled && !_opening.PreludeBlocked;
            var state = _opening != null ? _opening.State : null;
            // 第四次尝试先进入 Breaking；只有断绳结束后的真实飞行状态才接受音乐请求。
            bool released = state != null && state.Attempts >= 4 &&
                (state.CurrentPhase == OpeningSequenceState.Phase.Ascending ||
                 state.CurrentPhase == OpeningSequenceState.Phase.Returning ||
                 state.CurrentPhase == OpeningSequenceState.Phase.Settled);
            bool showing = ready && (flightConfigured ? released :
                _opening.UsesReferenceFlight && _openingSymbols != null && _openingSymbols.IsShowingAt(_opening.ReferenceTime));
            if (showing && !_openingSymbolsRequested)
                _openingSymbolsRequested = RequestMusic(this,
                    flightConfigured ? _openingFlightMusicCue : _openingSymbolsMusicCue, 80, false, !flightConfigured);
            else if (!showing) ReleaseOpeningMusic();
            _music.MixGain = 1f;
            // 开场没有房间配乐；只响应明确申请的演出 owner，不逐帧全局 StopAll。
            if (ApplyMusicRequest()) return;
            if (_hadOverride)
            {
                _hadOverride = false;
                _selectionKey = null;
                _music.Stop();
            }
        }

        private void ReleaseOpeningMusic()
        {
            if (!_openingSymbolsRequested) return;
            ReleaseMusic(this);
            _openingSymbolsRequested = false;
        }

        private void UpdateOpeningHeart()
        {
            bool ready = !_muteOpeningSfx && !_dead && _opening != null && _opening.isActiveAndEnabled &&
                _opening.State != null && !_opening.PreludeBlocked && !AudioListener.pause;
            if (_opening != null && _opening.State != null)
            {
                int attempts = _opening.State.Attempts;
                if (ready && attempts > _openingAttempts)
                    _sfx.PlayOneShot(_openingStruggleHeartCue, this, true);
                _openingAttempts = attempts;
            }
            var request = ResolveMusicRequest();
            bool ownFlightMusic = request != null && request.Owner == this &&
                !string.IsNullOrEmpty(_openingFlightMusicCue) && request.Cue == _openingFlightMusicCue;
            // 自身飞行背景与轻心跳并播；其它高优先演出仍让心跳让位。
            if (ready && (request == null || ownFlightMusic)) _sfx.PlayLoop(_openingHeartCue, this, true);
            else _sfx.StopLoop(_openingHeartCue, this);
        }

        private void UpdateExplorationHeart()
        {
            Transform checkpoint = _respawn != null ? _respawn.CurrentRespawnPoint : null;
            bool firstRoom = checkpoint != null && _firstRoomCheckpoint != null &&
                (checkpoint == _firstRoomCheckpoint || checkpoint.IsChildOf(_firstRoomCheckpoint));
            bool allowed = !_muteOpeningSfx && !_dead && !AudioListener.pause && firstRoom &&
                _flow != null && _flow.CurrentPhase == LevelFlow.Phase.Playing &&
                !_respawn.IsTransitioning && _senses != null && !_senses.IsUnlocked(SenseKind.Vision) &&
                string.IsNullOrEmpty(_endingCue) && ResolveMusicRequest() == null;
            if (allowed) _sfx.PlayLoop(_openingHeartCue, this, true);
            else _sfx.StopLoop(_openingHeartCue, this);
        }

        private bool ApplyMusicRequest()
        {
            var request = ResolveMusicRequest();
            if (request == null) return false;
            _music.RoomGain = 1f;
            string overrideKey = "override:" + request.Cue;
            if (_selectionKey == overrideKey && string.IsNullOrEmpty(_music.CurrentCueId))
            {
                _requests.RemoveAll(r => r.Cue == request.Cue);
                return false;
            }
            if (_selectionKey != overrideKey)
            {
                _selectionKey = overrideKey;
                _music.Play(request.Cue, .4f, request.IgnorePause);
            }
            _hadOverride = true;
            return true;
        }

        private bool UpdateTitleMusic()
        {
            bool visible = !IsOpening && _titleOverlay != null && _titleOverlay.activeInHierarchy;
            if (visible)
            {
                _music.RoomGain = 1f;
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
                _music.Stop(0f);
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
            if (_rooms == null || _rooms.Length == 0) { _music.RoomGain = 1f; return; }
            Transform checkpoint = _respawn != null ? _respawn.CurrentRespawnPoint : null;
            RoomMusicBinding room = _rooms[0];
            int index = 0;
            for (int i = 0; i < _rooms.Length; i++)
            {
                if (_rooms[i].Matches(checkpoint))
                { room = _rooms[i]; index = i; break; }
            }
            bool transitioning = _respawn != null && _respawn.IsTransitioning;
            string id = room.Resolve(_senses, transitioning);
            UpdateAmbient(room.AmbientCue, ref _ambientCue);
            UpdateAmbient(room.SecondaryAmbientCue, ref _secondaryAmbientCue);
            if (ApplyMusicRequest()) return;
            _music.RoomGain = room.MusicGain;
            string key = index + ":" + id;
            bool continueDuringTransfer = transitioning && room.ContinueDuringTransfer(id);
            if (_hadOverride) { _hadOverride = false; _selectionKey = null; _playedShortMusic.Remove(key); }
            if (_selectionKey == key)
            {
                // 同曲不重头；只在进入/离开原传送遮幕时更新该声部的暂停许可。
                if (_roomMusicIgnoresPause != continueDuringTransfer && _music.CurrentCueId == id)
                    _music.Play(id, -1f, continueDuringTransfer);
                _roomMusicIgnoresPause = continueDuringTransfer;
                return;
            }
            _selectionKey = key;
            _roomMusicIgnoresPause = continueDuringTransfer;
            if (string.IsNullOrEmpty(id)) { _music.Stop(); return; }
            AudioCue cue = _music.Library != null ? _music.Library.Resolve(id) : null;
            if (cue == null || cue.Clip == null) { _music.Stop(); return; }
            // 事件短句每个房间/版本本局只出现一次，快速切感官不会把旋律反复从头刷起。
            if (!cue.Loop && !_playedShortMusic.Add(key)) { _music.Stop(); return; }
            _music.Play(id, -1f, continueDuringTransfer);
        }

        private void UpdateAmbient(string id, ref string previous)
        {
            if (previous != id && !string.IsNullOrEmpty(previous)) _sfx.StopLoop(previous, this);
            previous = id;
            if (!string.IsNullOrEmpty(id)) _sfx.PlayLoop(id, this, CanHear);
        }

        private void OnSenseChanged(SenseChange change)
        {
            if (!change.WasUnlocked && change.IsUnlocked)
            {
                _pendingAcquire |= change.Kind;
                _presentedAcquire &= ~change.Kind;
                if (_senseUnlockAudio != null && _senseUnlockAudio.TryConsumeLegacyAcquisition(change.Kind))
                    _presentedAcquire |= change.Kind;
            }
            if (!change.IsUnlocked) _presentedAcquire &= ~change.Kind;
            if (IsOpening || _dead || _sfx == null) return;
            if (change.IsEnabled && (_pendingAcquire & change.Kind) != 0)
            {
                _pendingAcquire &= ~change.Kind;
                if ((_presentedAcquire & change.Kind) != 0)
                {
                    _presentedAcquire &= ~change.Kind;
                    return;
                }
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
            _openingSymbolsRequested = false;
            if (_sfx != null)
            {
                _sfx.StopAll();
                // 雪鸮使用明确的雪埋短音，替代普通碎裂；原死亡前听觉许可和重试过滤保持。
                bool snowGuard = _health.LastDamageSource == Health.DamageSource.SnowGuard;
                _sfx.PlayOneShot(snowGuard ? _snowBuryCue : _deathFractureCue, _sfx, _deathAudioAllowed, ignoreListenerPause: snowGuard);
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
            if (lethal || _dead || _sfx == null) return;
            // 雨滴使用同一命中声的清晰短音版本，单次请求，保留听觉与音量门控。
            bool rain = _projectileReceiver != null && _projectileReceiver.LastProjectileWasRain;
            string cue = rain && _sfx.Library != null && _sfx.Library.Resolve("RAIN_PLAYER_HIT") != null
                ? "RAIN_PLAYER_HIT" : "BULLET_HIT";
            _sfx.PlayOneShot(cue, this, CanHear);
        }

        private void OnCharacterRevealed(char character, int priority)
        {
            if (_sfx == null || IsOpening || AudioListener.pause) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextTextCharacterTime) return;
            // 死亡提示保持无声，避免与唯一的碎裂反馈叠加。
            if (priority >= 100 || !CanHear || _dead) return;
            if (string.IsNullOrEmpty(_ordinaryTextCharacterCue)) return;
            if (_sfx.PlayOneShot(_ordinaryTextCharacterCue, this, CanHear))
                _nextTextCharacterTime = now + _textCharacterInterval;
        }


        public void PlayGoodEnding() => PlayEnding(_goodEndingMusicId);
        public void PlayOrdinaryEnding() => PlayEnding(_ordinaryEndingMusicId);
        public void PlaySilenceEnding() => PlayEnding(_silenceEndingMusicId);
        public void PlayEnding(string cueId)
        {
            if (IsOpening || _music == null || _music.Library == null || _music.Library.Resolve(cueId) == null) return;
            _endingCue = cueId;
            _music.RoomGain = 1f;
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
