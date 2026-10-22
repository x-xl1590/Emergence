using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    /// <summary>单个 NPC 的可选会话内容提供者；不接管输入、暂停、感官或对话 UI。</summary>
    public abstract class NpcDialogueOverride : MonoBehaviour
    {
        public abstract bool TryGetDialogue(SenseController senses, out DialogueLine[] lines);
    }
}
