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
            public SingingNpc Npc => _npc;
            public string ConversationStartCue => _conversationStartCue;
            public string[] LineCues => _lineCues;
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

        private void LateUpdate()
        {
            if (_sfx == null || _director == null || _interaction == null) return;
            if (_dialogueFlow != null)
            {
                UpdateDialogueFlow();
                return;
            }
            if (Time.timeScale <= 0f) return;
            if (!_director.CanPlayUi) { _sfx.StopOwner(this); ResetConversation(); return; }
            // 关听觉立即终止正在播放的对话声；重新开启不重播已出现的同一句。
            if (!_director.CanHear) { _sfx.StopOwner(this); return; }
            SingingNpc speaker = _interaction.CurrentSpeaker;
            string line = _interaction.CurrentLine;
            if (speaker == _lastSpeaker && line == _lastLine) return;
            bool started = speaker != null && speaker != _lastSpeaker;
            if (speaker != _lastSpeaker) _sfx.StopOwner(this);
            if (started) _lineOrdinal = 0;
            _lastSpeaker = speaker;
            _lastLine = line;
            if (speaker == null || string.IsNullOrWhiteSpace(line)) return;
            NpcAudioBinding binding = Resolve(speaker);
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
            if (!_dialogueFlow.IsPlaying || !_dialogueFlow.IsReading || !_director.CanPlayUi || !_director.CanHear)
            {
                _sfx.StopOwner(this);
                // 未听见的句子不在中途补播；镜头阶段也不会发出 NPC 字音。
                _lastFlowRevision = _dialogueFlow.IsPlaying ? _dialogueFlow.LineRevision : -1;
                if (!_dialogueFlow.IsPlaying) ResetConversation();
                return;
            }
            if (_lastFlowRevision == _dialogueFlow.LineRevision) return;
            _lastFlowRevision = _dialogueFlow.LineRevision;
            _sfx.StopOwner(this);
            if (_dialogueFlow.CurrentSpeakerIsPlayer)
            {
                if (!string.IsNullOrEmpty(_playerLineCue)) _sfx.PlayOneShot(_playerLineCue, this, true, true);
                return;
            }
            SingingNpc npc = _dialogueFlow.ConversationNpc;
            bool started = npc != _lastSpeaker;
            if (started) _lineOrdinal = 0;
            _lastSpeaker = npc;
            var binding = Resolve(npc);
            string start = binding != null ? binding.ConversationStartCue : null;
            if (started && !string.IsNullOrEmpty(start)) { _sfx.PlayOneShot(start, this, true, true); return; }
            string[] cues = binding != null ? binding.LineCues : _defaultLineCues;
            if (cues != null && cues.Length > 0)
            {
                string cue = cues[_lineOrdinal++ % cues.Length];
                if (!string.IsNullOrEmpty(cue)) _sfx.PlayOneShot(cue, this, true, true);
            }
        }

        private void ResetConversation()
        {
            _lastSpeaker = null;
            _lastLine = null;
            _lineOrdinal = 0;
        }

        private void OnDisable()
        {
            if (_sfx != null) _sfx.StopOwner(this);
            ResetConversation();
        }
    }
}
