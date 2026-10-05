using System.Collections.Generic;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>NPC 对话入口：检查听觉、距离与近距离可达性，不暂停整个世界。</summary>
    [DisallowMultipleComponent]
    public sealed class InteractionController : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private PlayerController _player;
        [SerializeField, Min(0.1f)] private float _talkRange = 1.2f;
        [Tooltip("声音能穿墙，但交谈需走到 NPC 同侧；这里只阻挡交互，不衰减声音。")]
        [SerializeField] private LayerMask _interactionBlockers;
        private readonly List<Collider2D> _nearby = new List<Collider2D>(16);
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[1];
        private SingingNpc _candidate, _speaker;
        private int _lineIndex;
        private GUIStyle _textStyle, _promptStyle;
        public bool IsTalking => _speaker != null;
        public SingingNpc CurrentSpeaker => _speaker;

        private void OnEnable()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_player == null) _player = GetComponent<PlayerController>();
            if (_senses != null) _senses.Changed += OnChanged;
        }
        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnChanged;
            EndConversation();
            _candidate = null;
        }
        private void OnChanged(SenseChange change)
        {
            if (change.Kind == SenseKind.Hearing && !change.IsEnabled)
            {
                EndConversation();
                _candidate = null;
            }
        }

        private bool CanListen => isActiveAndEnabled && _player != null && _player.isActiveAndEnabled &&
            _senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing);

        private bool CanReach(SingingNpc npc)
        {
            if (!CanListen || npc == null || !npc.isActiveAndEnabled ||
                ((Vector2)(npc.transform.position - transform.position)).sqrMagnitude > _talkRange * _talkRange) return false;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_interactionBlockers);
            return Physics2D.Linecast(transform.position, npc.transform.position, filter, _hits) == 0;
        }

        private void Update()
        {
            if (IsTalking && (!CanReach(_speaker) || !_speaker.IsTalking)) EndConversation();
            if (IsTalking || !CanListen) { _candidate = null; return; }
            FindCandidate();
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
            if (!isActiveAndEnabled) return;
            if (cancel) { EndConversation(); return; }
            if (!CanListen) { EndConversation(); return; }
            if (!interact) return;
            if (IsTalking)
            {
                if (!CanReach(_speaker) || ++_lineIndex >= _speaker.LineCount) EndConversation();
                return;
            }
            FindCandidate();
            if (_candidate != null && _candidate.BeginConversation())
            {
                _speaker = _candidate;
                _lineIndex = 0;
                _candidate = null;
            }
        }

        public void EndConversation()
        {
            if (_speaker != null) _speaker.EndConversation();
            _speaker = null;
            _lineIndex = 0;
        }

        private void OnGUI()
        {
            if (!CanListen) return;
            if (_textStyle == null)
            {
                _textStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true };
                _promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            }
            if (IsTalking)
            {
                float width = Mathf.Min(640, Screen.width - 32);
                var panel = new Rect((Screen.width - width) * 0.5f, Screen.height - 180, width, 155);
                GUI.Box(panel, "");
                GUI.Label(new Rect(panel.x + 18, panel.y + 12, width - 36, 100),
                    _speaker.DisplayName + "\n" + _speaker.GetLine(_lineIndex), _textStyle);
                GUI.Label(new Rect(panel.x, panel.y + 115, width, 30), "E · 继续    Esc · 结束", _promptStyle);
            }
            else if (_candidate != null)
                GUI.Label(new Rect(Screen.width * 0.5f - 140, Screen.height - 85, 280, 32), "E · 与" + _candidate.DisplayName + "交流", _promptStyle);
        }
    }
}
