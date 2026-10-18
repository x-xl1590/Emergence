using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Level02
{
    /// <summary>只控制第一个雪人的三次提示；以原对话完成记录保存阶段，不另建存档系统。</summary>
    [DisallowMultipleComponent]
    public sealed class Level02SnowmanDialogue : NpcDialogueOverride
    {
        [SerializeField] private SingingNpc _npc;
        [SerializeField] private SenseController _senses;
        [Tooltip("按首次、第二次、第三次排列；记录对象的 Collider 禁用，DialogueTrigger 和 SaveIdentity 保持启用。")]
        [SerializeField] private DialogueTrigger[] _completedConversations = new DialogueTrigger[3];
        [SerializeField, TextArea(2, 6)] private string _firstHint = "寻着歌声的方向去。";
        [SerializeField, TextArea(2, 6)] private string _secondHint = "不要过于深入山林";
        [SerializeField, TextArea(2, 6)] private string _thirdHint = "不要相信门卫的谎言";
        private int _activeStage;
        private bool _heardWholeConversation;

        public int CompletedCount
        {
            get
            {
                int count = 0;
                if (_completedConversations == null) return count;
                foreach (var record in _completedConversations)
                {
                    if (record == null || !record.IsCompleted) break;
                    count++;
                }
                return count;
            }
        }
        private bool CanHear => _senses != null && _senses.IsEnabled(SenseKind.Hearing);

        private void OnEnable()
        {
            if (_npc != null)
            {
                _npc.ConversationStarted += OnStarted;
                _npc.ConversationEnded += OnEnded;
            }
            if (_senses != null) _senses.Changed += OnSenseChanged;
        }

        private void OnStarted()
        {
            _activeStage = CompletedCount;
            _heardWholeConversation = CanHear;
        }

        private void OnSenseChanged(SenseChange change)
        {
            // 中途关闭会被原 DialogueFlow 换成省略号；随后打开也不能算作完整听完。
            if (change.Kind == SenseKind.Hearing && !change.IsEnabled) _heardWholeConversation = false;
        }

        private void OnEnded(bool completed)
        {
            if (completed && _heardWholeConversation && CanHear && _completedConversations != null &&
                _activeStage < _completedConversations.Length && _activeStage == CompletedCount)
            {
                var record = _completedConversations[_activeStage];
                if (record != null) record.MarkCompleted();
            }
            _heardWholeConversation = false;
        }

        public override bool TryGetDialogue(SenseController senses, out DialogueLine[] lines)
        {
            lines = null;
            if (!isActiveAndEnabled || _npc == null) return false;
            // 未开启听觉仍由原 DialogueFlow 输出省略号，不消费本组件的完成记录。
            string text = CompletedCount == 0 ? _firstHint :
                CompletedCount == 1 ? _secondHint : _thirdHint;
            lines = new[] { new DialogueLine(DialogueSpeaker.Npc, text) };
            return true;
        }

        private void OnDisable()
        {
            if (_npc != null)
            {
                _npc.ConversationStarted -= OnStarted;
                _npc.ConversationEnded -= OnEnded;
            }
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            _heardWholeConversation = false;
        }
    }
}
