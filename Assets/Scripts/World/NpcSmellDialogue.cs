using System.Collections.Generic;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    /// <summary>可选的嗅觉解锁台词；只提供内容，不管理交互、暂停、声音或存档。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SingingNpc))]
    [AddComponentMenu("Perception/对话/NPC 嗅觉解锁对话")]
    public sealed class NpcSmellDialogue : MonoBehaviour
    {
        [Header("嗅觉已解锁后的完整对话")]
        [Tooltip("玩家已解锁嗅觉时替换整段 NPC 对话，即使嗅觉关闭也生效。支持 NPC 和主角轮流发言；没有有效台词时沿用 SingingNpc 原文。无听觉时仍只显示省略号。")]
        [SerializeField] private DialogueLine[] _lines = new DialogueLine[0];

        public bool TryGetDialogue(SenseController senses, out DialogueLine[] lines)
        {
            lines = null;
            if (!isActiveAndEnabled || senses == null || !senses.IsUnlocked(SenseKind.Smell) || _lines == null)
                return false;
            var valid = new List<DialogueLine>();
            foreach (var line in _lines)
                if (line != null && !string.IsNullOrWhiteSpace(line.Text)) valid.Add(line);
            if (valid.Count == 0) return false;
            lines = valid.ToArray();
            return true;
        }
    }
}
