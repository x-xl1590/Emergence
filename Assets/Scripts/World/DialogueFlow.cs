using System;
using System.Collections.Generic;
using Perception.Audio;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>NPC 与区域独白共用的会话：负责暂停、逐句推进和镜头归还，不保存另一份感官状态。</summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class DialogueFlow : MonoBehaviour
    {
        [SerializeField] private PlayerController _player;
        [SerializeField] private SenseController _senses;
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private Health _health;
        [SerializeField] private NpcDialogueView _view;
        [SerializeField] private string _playerName = "我";
        [SerializeField] private Sprite _playerPortrait;
        [SerializeField] private MusicManager _music;
        [Tooltip("只隐藏这些 Canvas，不禁用其控制器；对话自己的 Canvas 不得放入。")]
        [SerializeField] private Canvas[] _hideDuringDialogue = new Canvas[0];
        private enum Phase { Idle, MovingIn, Reading, MovingOut, Finishing }
        private Phase _phase;
        private DialogueLine[] _lines;
        private int _lineIndex;
        private int _lastAdvanceFrame = -1;
        private int _startedFrame;
        private DialogueTrigger _region;
        private DialogueCameraSequence _camera;
        private SingingNpc _npc;
        private bool _requiresVision;
        private bool _regionDialogue;
        private float _previousTimeScale;
        private bool _previousAudioPause;
        private bool _previousMusicOverride;
        private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
        public bool IsPlaying => _phase != Phase.Idle;
        public bool IsReading => _phase == Phase.Reading;
        public SingingNpc ConversationNpc => _npc;
        public DialogueTrigger ConversationRegion => _region;
        public string CurrentLineText => IsReading ? _lines[_lineIndex].Text : "";
        public bool CurrentSpeakerIsPlayer => _npc == null || (IsReading && _lines[_lineIndex].Speaker == DialogueSpeaker.Player);
        public int LineRevision { get; private set; }

        private void OnEnable()
        {
            if (_health != null) _health.Died += Cancel;
            if (_senses != null) _senses.Changed += OnSenseChanged;
        }

        private bool CanBegin => isActiveAndEnabled && !IsPlaying && Time.timeScale > 0f &&
            _player != null && _player.CanToggleSenses && _health != null && !_health.IsDead &&
            _senses != null && _motor != null && _view != null && _view.isActiveAndEnabled;

        public bool TryBeginNpc(SingingNpc npc)
        {
            if (!CanBegin || npc == null) return false;
            DialogueLine[] lines = GetNpcLines(npc);
            if (lines.Length == 0 || !npc.BeginConversation(_senses)) return false;
            _npc = npc;
            _region = null;
            _camera = null;
            _requiresVision = false;
            _regionDialogue = false;
            _lines = lines;
            AcquirePause();
            BeginReading();
            return true;
        }

        private DialogueLine[] GetNpcLines(SingingNpc npc)
        {
            // 只替换本次会话，不覆盖 Inspector 中的原文，也不播放听不见的主角回应。
            if (!_senses.IsEnabled(SenseKind.Hearing))
                return new[] { new DialogueLine(DialogueSpeaker.Npc, SingingNpc.UnheardDialogue, npc.Portrait) };
            return npc.GetConversationLines(_senses);
        }

        public bool TryBeginRegion(DialogueTrigger region, DialogueLine[] lines,
            DialogueCameraSequence camera, bool requiresVision)
        {
            if (!CanBegin || region == null || region.IsCompleted ||
                (requiresVision && !_senses.IsEnabled(SenseKind.Vision))) return false;
            var monologue = new List<DialogueLine>();
            if (lines != null)
                foreach (DialogueLine line in lines)
                    if (line != null && !string.IsNullOrWhiteSpace(line.Text))
                        monologue.Add(new DialogueLine(DialogueSpeaker.Player, line.Text, line.Portrait));
            // 空文案不消耗区域，也不进入无法继续的空对话。
            if (monologue.Count == 0) return false;
            _npc = null;
            _region = region;
            _camera = camera;
            _requiresVision = requiresVision;
            _regionDialogue = true;
            _lines = monologue.ToArray();
            AcquirePause();
            if (_camera != null && _camera.Begin()) _phase = Phase.MovingIn;
            else { _camera = null; BeginReading(); }
            return true;
        }

        private void AcquirePause()
        {
            _phase = Phase.MovingIn;
            _lineIndex = 0;
            _startedFrame = Time.frameCount;
            _lastAdvanceFrame = -1;
            _previousTimeScale = Time.timeScale;
            _previousAudioPause = AudioListener.pause;
            _motor.Stop();
            if (_music != null)
            {
                _previousMusicOverride = _music.IgnoreListenerPauseForDialogue;
                if (!_previousAudioPause) _music.IgnoreListenerPauseForDialogue = true;
            }
            Time.timeScale = 0f;
            AudioListener.pause = true;
            _hiddenCanvases.Clear();
            foreach (Canvas canvas in _hideDuringDialogue)
                if (canvas != null && canvas.enabled) { _hiddenCanvases.Add(canvas); canvas.enabled = false; }
            _view.HideDialogue();
        }

        private void Update()
        {
            if (!IsPlaying) return;
            if (_player == null || !_player.isActiveAndEnabled || _view == null || !_view.isActiveAndEnabled ||
                (!_regionDialogue && (_npc == null || !_npc.isActiveAndEnabled || !_npc.IsTalking)) ||
                (_regionDialogue && (_region == null || !_region.isActiveAndEnabled))) { Cancel(); return; }
            if (_camera != null && (!_camera.isActiveAndEnabled || (!_camera.IsRunning && !_camera.IsComplete))) { Cancel(); return; }
            if (_phase == Phase.MovingIn)
            {
                if (_camera == null || !_camera.isActiveAndEnabled) { Cancel(); return; }
                if (_camera.IsComplete)
                {
                    // 双目标演出已完整返回；继续持有暂停读对白，不再请求第二次返程。
                    _camera = null;
                    BeginReading();
                }
                else if (_camera.IsHolding) BeginReading();
            }
            else if (_phase == Phase.MovingOut)
            {
                if (_camera == null || !_camera.isActiveAndEnabled) { Cancel(); return; }
                if (_camera.IsComplete) Finish(true);
            }
            else if (_phase == Phase.Finishing && !_view.IsVisible) Finish(true);
            // 此输入专门在暂停时工作，避免 PlayerController 的暂停保护挡住下一句。
            if (Application.isFocused && Input.GetKeyDown(KeyCode.E)) Advance();
        }

        private void BeginReading()
        {
            _phase = Phase.Reading;
            ShowCurrentLine();
        }

        private void ShowCurrentLine()
        {
            LineRevision++;
            _view.ShowLine(_lines[_lineIndex], _playerName, _playerPortrait,
                _npc != null ? _npc.DisplayName : "", _npc != null ? _npc.Portrait : null, _npc == null);
        }

        public void Advance()
        {
            // 起始 E 只负责开始；点击与键盘同帧也只推进一次。
            if (!IsReading || Time.frameCount <= _startedFrame || _lastAdvanceFrame == Time.frameCount) return;
            _lastAdvanceFrame = Time.frameCount;
            if (_view.IsTyping) { _view.CompleteLine(); return; }
            if (++_lineIndex < _lines.Length) { ShowCurrentLine(); return; }
            _view.FadeOutDialogue();
            if (_camera != null)
            {
                _phase = Phase.MovingOut;
                _camera.ReturnToPlayer();
            }
            else _phase = Phase.Finishing;
        }

        private void OnSenseChanged(SenseChange change)
        {
            if (!IsPlaying) return;
            // 普通输入在对话时锁定；若外部改变听觉，立即换成本次可理解的内容，不泄露旧台词。
            if (_npc != null && change.Kind == SenseKind.Hearing && IsReading)
            {
                _lines = GetNpcLines(_npc);
                _lineIndex = 0;
                if (_lines.Length == 0) Cancel();
                else ShowCurrentLine();
            }
            if (!change.IsEnabled && _requiresVision && change.Kind == SenseKind.Vision) Cancel();
        }

        public void Cancel() => Finish(false);

        private void Finish(bool completed)
        {
            if (!IsPlaying) return;
            var region = _region;
            var npc = _npc;
            _phase = Phase.Idle;
            _npc = null;
            _region = null;
            if (_camera != null) _camera.CancelAndRestore();
            _camera = null;
            if (_view != null) _view.HideDialogue();
            foreach (Canvas canvas in _hiddenCanvases) if (canvas != null) canvas.enabled = true;
            _hiddenCanvases.Clear();
            if (_music != null) _music.IgnoreListenerPauseForDialogue = _previousMusicOverride;
            Time.timeScale = _previousTimeScale;
            AudioListener.pause = _previousAudioPause;
            if (_motor != null) _motor.Stop();
            if (npc != null) npc.EndConversation(completed);
            // 镜头已归还且暂停已释放后再标记，保存的只有完整完成的结果。
            if (completed && region != null) region.MarkCompleted();
        }

        private void OnDisable()
        {
            if (_health != null) _health.Died -= Cancel;
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            Cancel();
        }
    }
}
