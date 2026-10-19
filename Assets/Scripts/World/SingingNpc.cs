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
        [Tooltip("支持主角与 NPC 轮流发言；留空时沿用原 Dialogue 文本，不丢失已有文案。")]
        [SerializeField] private DialogueLine[] _lines;
        [TextArea(2, 5)]
        [SerializeField] private string[] _dialogue =
        {
            "闭上眼睛，也可以循着歌声找到我。",
            "踩住压力板，门就会打开。留意机关和门传来的声音。"
        };
        [Tooltip("仅显式启用的雪人在对白期间保留原声场歌声；其他 NPC 沿用交谈时停唱。 ")]
        [SerializeField] private bool _keepSongDuringConversation;
        public bool KeepSongDuringConversation => _keepSongDuringConversation;
        private SoundEmitter _song;
        private bool _startSongOnNextUpdate;
        public bool IsTalking { get; private set; }
        public event System.Action ConversationStarted;
        public event System.Action<bool> ConversationEnded;
        public string DisplayName => _displayName;
        public Sprite Portrait => _portrait;
        public int LineCount => HasStructuredLines ? _lines.Length : (_dialogue != null ? _dialogue.Length : 0);
        private bool HasStructuredLines => _lines != null && _lines.Length > 0;

        private void Awake() => _song = GetComponent<SoundEmitter>();
        private void OnEnable()
        {
            // 同对象组件启用顺序及关闭域重载时也必须先取得原声源。
            if (_song == null) _song = GetComponent<SoundEmitter>();
            IsTalking = false;
            if (_song != null) _song.StartLoop();
            _startSongOnNextUpdate = _song != null && !_song.IsLooping;
        }
        private void Update()
        {
            if (!_startSongOnNextUpdate) return;
            _startSongOnNextUpdate = false;
            // 世界根切换启用时，同对象声源可能还未完成启用；下一帧仅补一次真实启动。
            // 不持续重启被别的系统主动停止的声音，也不越过组件禁用状态。
            if (!IsTalking && _song != null && _song.isActiveAndEnabled && !_song.IsLooping) _song.StartLoop();
        }
        private void OnDisable()
        {
            bool wasTalking = IsTalking;
            _startSongOnNextUpdate = false;
            IsTalking = false;
            if (_song != null) _song.Stop();
            if (wasTalking) ConversationEnded?.Invoke(false);
        }
        public bool BeginConversation(SenseController senses = null)
        {
            if (!isActiveAndEnabled || IsTalking || GetConversationLines(senses).Length == 0) return false;
            IsTalking = true;
            _startSongOnNextUpdate = false;
            if (_song == null) _song = GetComponent<SoundEmitter>();
            if (!_keepSongDuringConversation && _song != null) _song.Stop();
            ConversationStarted?.Invoke();
            return true;
        }
        public void EndConversation(bool completed = false)
        {
            if (!IsTalking) return;
            IsTalking = false;
            if (isActiveAndEnabled && _song != null) _song.StartLoop();
            ConversationEnded?.Invoke(completed);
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
            // 提供者只作用于本 NPC；禁用或空内容时继续使用原嗅觉/Inspector 台词。
            if (TryGetComponent<NpcDialogueOverride>(out var dialogueOverride) && dialogueOverride.isActiveAndEnabled &&
                dialogueOverride.TryGetDialogue(senses, out var overrideLines) && overrideLines != null)
            {
                var content = new List<DialogueLine>();
                foreach (var line in overrideLines)
                    if (line != null && !string.IsNullOrWhiteSpace(line.Text)) content.Add(line);
                if (content.Count > 0) return content.ToArray();
            }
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
