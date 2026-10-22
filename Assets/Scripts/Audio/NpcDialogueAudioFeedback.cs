using System;
using Perception.Player;
using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>只观察交流者和真实整句文本；音色归属由显式 NPC 引用配置，不推断台词真假。</summary>
    [DisallowMultipleComponent]
    public sealed class NpcDialogueAudioFeedback : MonoBehaviour
    {
        [Serializable]
        public sealed class NpcAudioBinding
        {
            [SerializeField] private SingingNpc _npc;
            [SerializeField] private string _roleNote = "占位音色，入口/走廊角色用途待确认";
            [SerializeField] private string _conversationStartCue;
            [SerializeField] private string[] _lineCues = { "NPC_TEXT_ENTRANCE_A", "NPC_TEXT_ENTRANCE_B" };
            [Tooltip("可选 NPC 发言循环音；仅在 DialogueFlow 明确当前为 NPC 台词时播放，替代引子和单句音。音效库中须启用 Loop。")]
            [SerializeField] private string _speakingLoopCue = "";
            public SingingNpc Npc => _npc;
            public string ConversationStartCue => _conversationStartCue;
            public string[] LineCues => _lineCues;
            public string SpeakingLoopCue => _speakingLoopCue;
        }

        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private DialogueFlow _dialogueFlow;
        [Tooltip("主角独白/回应的可选字音；留空不借用 NPC 音色。仍遵循听觉开关。")]
        [SerializeField] private string _playerLineCue;
        [Tooltip("逐个拖入入口/走廊 NPC，选择各自音色；未配置 NPC 保留原来的入口字音。")]
        [SerializeField] private NpcAudioBinding[] _bindings = new NpcAudioBinding[0];
        [SerializeField] private string[] _defaultLineCues = { "NPC_TEXT_ENTRANCE_A" };
        private SingingNpc _lastSpeaker;
        private string _lastLine;
        private int _lineOrdinal;
        private int _lastFlowRevision = -1;
        private SfxManager _playbackSfx;
        private SingingNpc _loopSpeaker;
        private string _activeLoopCue;

        private void LateUpdate()
        {
            // Inspector 引用被替换时也要释放原管理器里的 owner 声部。
            if (_playbackSfx != _sfx) { StopPlayback(); _playbackSfx = _sfx; }
            if (_sfx == null || !_sfx.isActiveAndEnabled || _director == null || !_director.isActiveAndEnabled ||
                _interaction == null || !_interaction.isActiveAndEnabled)
            {
                StopPlayback();
                ResetConversation();
                return;
            }
            if (_dialogueFlow != null)
            {
                UpdateDialogueFlow();
                return;
            }
            if (!string.IsNullOrEmpty(_activeLoopCue)) StopPlayback();
            if (Time.timeScale <= 0f) return;
            if (!_director.CanPlayUi) { StopPlayback(); ResetConversation(); return; }
            // 关听觉立即终止正在播放的对话声；重新开启不重播已出现的同一句。
            if (!_director.CanHear) { StopPlayback(); return; }
            SingingNpc speaker = _interaction.CurrentSpeaker;
            string line = _interaction.CurrentLine;
            if (speaker == _lastSpeaker && line == _lastLine) return;
            bool started = speaker != null && speaker != _lastSpeaker;
            if (speaker != _lastSpeaker) StopPlayback();
            if (started) _lineOrdinal = 0;
            _lastSpeaker = speaker;
            _lastLine = line;
            if (speaker == null || string.IsNullOrWhiteSpace(line)) return;
            NpcAudioBinding binding = Resolve(speaker);
            // 旧交互入口不提供本句角色，不将循环音误套在主角回应上。
            if (binding != null && !string.IsNullOrWhiteSpace(binding.SpeakingLoopCue)) return;
            string startCue = binding != null ? binding.ConversationStartCue : null;
            // 引子本身就是首句反馈，不在同帧叠一层小字音。后续整句每句只请求一次。
            if (started && !string.IsNullOrEmpty(startCue))
            {
                _sfx.PlayOneShot(startCue, this, _director.CanHear);
                return;
            }
            string[] cues = binding != null ? binding.LineCues : _defaultLineCues;
            if (cues == null || cues.Length == 0) return;
            string cue = cues[_lineOrdinal++ % cues.Length];
            if (!string.IsNullOrEmpty(cue)) _sfx.PlayOneShot(cue, this, _director.CanHear);
        }

        private NpcAudioBinding Resolve(SingingNpc speaker)
        {
            if (_bindings == null) return null;
            foreach (NpcAudioBinding binding in _bindings)
                if (binding != null && binding.Npc == speaker) return binding;
            return null;
        }

        private void UpdateDialogueFlow()
        {
            if (!_dialogueFlow.isActiveAndEnabled || !_dialogueFlow.IsPlaying || !_dialogueFlow.IsReading ||
                !_director.CanPlayUi || !_director.CanHear)
            {
                StopPlayback();
                // 未听见的句子不在中途补播；镜头阶段也不会发出 NPC 字音。
                _lastFlowRevision = _dialogueFlow.IsPlaying ? _dialogueFlow.LineRevision : -1;
                if (!_dialogueFlow.IsPlaying) ResetConversation();
                return;
            }
            SingingNpc npc = _dialogueFlow.ConversationNpc;
            bool playerSpeaking = _dialogueFlow.CurrentSpeakerIsPlayer;
            if (!playerSpeaking && (npc == null || !npc.isActiveAndEnabled || !npc.IsTalking))
            {
                StopPlayback();
                _lastFlowRevision = _dialogueFlow.LineRevision;
                return;
            }
            if (_lastFlowRevision == _dialogueFlow.LineRevision)
            {
                // PlayLoop 按 owner 和 cue 去重；声部被抢占时可恢复，同一句不会叠加。
                if (!playerSpeaking && _loopSpeaker == npc && !string.IsNullOrEmpty(_activeLoopCue))
                    _sfx.PlayLoop(_activeLoopCue, this, true, ignoreListenerPause: true);
                else if (!string.IsNullOrEmpty(_activeLoopCue)) StopPlayback();
                return;
            }
            _lastFlowRevision = _dialogueFlow.LineRevision;
            if (playerSpeaking)
            {
                StopPlayback();
                if (!string.IsNullOrEmpty(_playerLineCue)) _sfx.PlayOneShot(_playerLineCue, this, true, true);
                return;
            }
            bool started = npc != _lastSpeaker;
            if (started) _lineOrdinal = 0;
            _lastSpeaker = npc;
            var binding = Resolve(npc);
            string loopCue = binding != null ? binding.SpeakingLoopCue : null;
            if (!string.IsNullOrWhiteSpace(loopCue))
            {
                // 连续同一 NPC 台词沿用声部；换人或换音色才重启，主角句已在上方终止。
                if (_loopSpeaker != npc || _activeLoopCue != loopCue) StopPlayback();
                _loopSpeaker = npc;
                _activeLoopCue = loopCue;
                _sfx.PlayLoop(loopCue, this, true, ignoreListenerPause: true);
                return;
            }
            StopPlayback();
            string start = binding != null ? binding.ConversationStartCue : null;
            if (started && !string.IsNullOrEmpty(start)) { _sfx.PlayOneShot(start, this, true, true); return; }
            string[] cues = binding != null ? binding.LineCues : _defaultLineCues;
            if (cues != null && cues.Length > 0)
            {
                string cue = cues[_lineOrdinal++ % cues.Length];
                if (!string.IsNullOrEmpty(cue)) _sfx.PlayOneShot(cue, this, true, true);
            }
        }

        private void StopPlayback()
        {
            if (_playbackSfx != null) _playbackSfx.StopOwner(this);
            if (_sfx != null && _sfx != _playbackSfx) _sfx.StopOwner(this);
            _loopSpeaker = null;
            _activeLoopCue = null;
        }

        private void ResetConversation()
        {
            _lastSpeaker = null;
            _lastLine = null;
            _lineOrdinal = 0;
            _lastFlowRevision = -1;
        }

        private void OnDisable()
        {
            StopPlayback();
            ResetConversation();
            _playbackSfx = null;
        }
    }
}
