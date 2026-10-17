using System.Collections.Generic;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    /// <summary>NPC 的持续歌声与可编辑线性对话；玩家许可和距离由交互控制器判断。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SoundEmitter))]
    public sealed class SingingNpc : MonoBehaviour
    {
        public const string UnheardDialogue = "............";
        [SerializeField] private string _displayName = "歌者";
        [Tooltip("NPC 的默认立绘；本句可在 Lines 内单独覆盖。")]
        [SerializeField] private Sprite _portrait;
        [Tooltip("只持续吟唱，不出现交谈提示，也不暂停世界进入普通对话。")]
        [SerializeField] private bool _chantOnly;
        [Tooltip("支持主角与 NPC 轮流发言；留空时沿用原 Dialogue 文本，不丢失已有文案。")]
        [SerializeField] private DialogueLine[] _lines;
        [TextArea(2, 5)]
        [SerializeField] private string[] _dialogue =
        {
            "闭上眼睛，也可以循着歌声找到我。",
            "踩住压力板，门就会打开。留意机关和门传来的声音。"
        };
        private SoundEmitter _song;
        public bool IsTalking { get; private set; }
        public string DisplayName => _displayName;
        public Sprite Portrait => _portrait;
        public bool CanConverse => isActiveAndEnabled && !_chantOnly;
        public int LineCount => HasStructuredLines ? _lines.Length : (_dialogue != null ? _dialogue.Length : 0);
        private bool HasStructuredLines => _lines != null && _lines.Length > 0;

        private void Awake() => _song = GetComponent<SoundEmitter>();
        private void OnEnable()
        {
            IsTalking = false;
            if (_song != null) _song.StartLoop();
        }
        // 世界根在开场交接时整体启用，确保声源组件完成启用后再补上循环。
        private void LateUpdate()
        {
            if (!IsTalking && _song != null && _song.isActiveAndEnabled && !_song.IsLooping) _song.StartLoop();
        }
        private void OnDisable()
        {
            IsTalking = false;
            if (_song != null) _song.Stop();
        }
        public bool BeginConversation(SenseController senses = null)
        {
            if (!CanConverse || IsTalking || GetConversationLines(senses).Length == 0) return false;
            IsTalking = true;
            _song.Stop();
            return true;
        }
        public void EndConversation()
        {
            if (!IsTalking) return;
            IsTalking = false;
            if (isActiveAndEnabled && _song != null) _song.StartLoop();
        }
        public string GetLine(int index)
        {
            if (index < 0 || index >= LineCount) return "";
            return HasStructuredLines ? (_lines[index]?.Text ?? "") : (_dialogue[index] ?? "");
        }

        public DialogueLine GetDialogueLine(int index)
        {
            if (index < 0 || index >= LineCount) return new DialogueLine(DialogueSpeaker.Npc, "");
            if (HasStructuredLines) return _lines[index] ?? new DialogueLine(DialogueSpeaker.Npc, "");
            // 旧场景的字符串原文保持不变，读取时才适配为新行结构。
            return new DialogueLine(DialogueSpeaker.Npc, _dialogue[index], _portrait);
        }

        /// <summary>交谈开始时选择整段台词；只查询本 NPC，不覆盖原文，也不逐帧寻找组件。</summary>
        public DialogueLine[] GetConversationLines(SenseController senses)
        {
            if (TryGetComponent<NpcSmellDialogue>(out var smellDialogue) &&
                smellDialogue.TryGetDialogue(senses, out var replacement)) return replacement;
            var lines = new List<DialogueLine>();
            for (int i = 0; i < LineCount; i++)
            {
                var line = GetDialogueLine(i);
                if (!string.IsNullOrWhiteSpace(line.Text)) lines.Add(line);
            }
            return lines.ToArray();
        }
    }
}
