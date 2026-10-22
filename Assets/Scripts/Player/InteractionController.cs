using System.Collections.Generic;
using Perception.Senses;
using Perception.World;
using Perception.UI;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>统一 E 交互：就近选择 NPC 或密码终端；听觉决定能否理解对话，不阻挡交谈。</summary>
    [DisallowMultipleComponent]
    public sealed class InteractionController : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private PlayerController _player;
        [SerializeField, Min(0.1f)] private float _talkRange = 1.2f;
        [Tooltip("声音能穿墙，但交谈需走到 NPC 同侧；这里只阻挡交互，不衰减声音。")]
        [SerializeField] private LayerMask _interactionBlockers;
        [SerializeField] private DialogueFlow _dialogueFlow;
        private readonly List<Collider2D> _nearby = new List<Collider2D>(16);
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[1];
        private SingingNpc _candidate, _speaker;
        private PasswordTerminal _terminal;
        private PasswordPanel _passwordPanel;
        private int _lineIndex;
        private DialogueLine[] _conversationLines;
        // 提示只读取现有交互焦点，不改变候选筛选或交互许可。
        public SingingNpc InteractionNpc => !IsTalking && _terminal == null && CanInteract && Time.timeScale > 0f ? _candidate : null;
        public bool HasAvailableInteraction => CanInteract && Time.timeScale > 0f && !IsTalking &&
            _player.CanReceiveMovementInput && (_candidate != null || (_terminal != null && !_terminal.IsUnlocked));
        public bool IsTalking => (_dialogueFlow != null && _dialogueFlow.IsPlaying) || _speaker != null;
        public SingingNpc CurrentSpeaker => _dialogueFlow != null && _dialogueFlow.IsPlaying ? _dialogueFlow.ConversationNpc : _speaker;
        public string CurrentLine => _dialogueFlow != null && _dialogueFlow.IsPlaying ? _dialogueFlow.CurrentLineText :
            _speaker != null ? (CanHear ? _conversationLines[_lineIndex].Text : SingingNpc.UnheardDialogue) : "";
        public string Prompt => IsTalking ? (_dialogueFlow != null ? "E · 继续" : "E · 继续    Esc · 结束") :
            _terminal != null ? (_terminal.IsUnlocked ? "已解锁" : "按 E 输入密码") :
            _candidate != null ? "E · 与" + _candidate.DisplayName + "交流" : "";

        private void OnEnable()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_player == null) _player = GetComponent<PlayerController>();
            _passwordPanel = GetComponent<PasswordPanel>();
        }
        private void OnDisable()
        {
            EndConversation();
            if (_passwordPanel != null) _passwordPanel.Close();
            _candidate = null;
            _terminal = null;
        }
        private bool CanInteract => isActiveAndEnabled && _player != null && _player.isActiveAndEnabled;
        private bool CanHear => _senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing);

        private bool CanReach(SingingNpc npc)
        {
            if (!CanInteract || npc == null || !npc.isActiveAndEnabled ||
                ((Vector2)(npc.transform.position - transform.position)).sqrMagnitude > _talkRange * _talkRange) return false;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_interactionBlockers);
            return Physics2D.Linecast(transform.position, npc.transform.position, filter, _hits) == 0;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (_dialogueFlow != null && _dialogueFlow.IsPlaying) return;
            if (IsTalking && (!CanReach(_speaker) || !_speaker.IsTalking)) EndConversation();
            if (IsTalking) { _candidate = null; _terminal = null; return; }
            RefreshAvailableInteraction();
        }

        /// <summary>触屏按钮和 E 共用真实交互焦点；即时刷新，避免 Update 顺序造成一帧旧候选。</summary>
        public bool RefreshAvailableInteraction()
        {
            if (!CanInteract || Time.timeScale <= 0f || IsTalking || !_player.CanReceiveMovementInput)
            {
                _candidate = null;
                _terminal = null;
                return false;
            }
            FindCandidate();
            FindTerminal();
            return HasAvailableInteraction;
        }

        private void FindTerminal()
        {
            _terminal = null;
            if (_passwordPanel == null || _player == null || !_player.isActiveAndEnabled) return;
            float nearest = _candidate != null ? (_candidate.transform.position - transform.position).sqrMagnitude : float.PositiveInfinity;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_interactionBlockers);
            foreach (var terminal in PasswordTerminal.Active)
            {
                if (terminal == null || terminal.IsUnlocked || terminal.gameObject.scene != gameObject.scene ||
                    !terminal.IsInRange(transform.position)) continue;
                float distance = (terminal.transform.position - transform.position).sqrMagnitude;
                if (distance >= nearest || Physics2D.Linecast(transform.position, terminal.transform.position, filter, _hits) != 0) continue;
                nearest = distance;
                _terminal = terminal;
            }
            if (_terminal != null) _candidate = null;
        }

        private void FindCandidate()
        {
            _candidate = null;
            var filter = new ContactFilter2D { useTriggers = false };
            Physics2D.OverlapCircle(transform.position, _talkRange, filter, _nearby);
            float nearest = float.PositiveInfinity;
            foreach (var collider in _nearby)
            {
                var npc = collider.GetComponentInParent<SingingNpc>();
                if (npc == null || npc.IsTalking || !CanReach(npc)) continue;
                float distance = (npc.transform.position - transform.position).sqrMagnitude;
                if (distance < nearest) { nearest = distance; _candidate = npc; }
            }
        }

        public void HandleInput(bool interact, bool cancel)
        {
            if (!isActiveAndEnabled || Time.timeScale <= 0f) return;
            if (_dialogueFlow != null && _dialogueFlow.IsPlaying) return;
            if (cancel) { EndConversation(); return; }
            if (interact && !IsTalking)
            {
                if (!RefreshAvailableInteraction()) return;
                if (_terminal != null)
                {
                    if (!_terminal.IsUnlocked) _passwordPanel.Open(_terminal);
                    return;
                }
            }
            if (!CanInteract) { EndConversation(); return; }
            if (!interact) return;
            if (IsTalking)
            {
                if (!CanReach(_speaker) || !CanHear || ++_lineIndex >= _conversationLines.Length) EndConversation();
                return;
            }
            if (_dialogueFlow != null)
            {
                if (_candidate != null && _dialogueFlow.TryBeginNpc(_candidate)) _candidate = null;
                return;
            }
            if (_candidate != null && _candidate.BeginConversation(_senses))
            {
                _speaker = _candidate;
                _conversationLines = _speaker.GetConversationLines(_senses);
                _lineIndex = 0;
                _candidate = null;
            }
        }

        public void EndConversation()
        {
            // 此方法供死亡/禁用清理；新对话的 Esc 不会调用它。
            if (_dialogueFlow != null && _dialogueFlow.IsPlaying) _dialogueFlow.Cancel();
            if (_speaker != null) _speaker.EndConversation();
            _speaker = null;
            _conversationLines = null;
            _lineIndex = 0;
        }

    }
}
