using System;
using UnityEngine;

namespace Perception.World
{
    public enum DialogueSpeaker
    {
        Player,
        Npc
    }

    /// <summary>一句对话的内容与说话人；立绘为空时使用该角色的默认图片。</summary>
    [Serializable]
    public sealed class DialogueLine
    {
        [Tooltip("本句的说话人；区域独白统一使用主角。")]
        [SerializeField] private DialogueSpeaker _speaker;
        [Tooltip("逐字显示的台词。")]
        [TextArea(2, 6)]
        [SerializeField] private string _text;
        [Tooltip("可选的本句立绘；留空沿用主角或 NPC 的默认立绘。")]
        [SerializeField] private Sprite _portrait;

        public DialogueSpeaker Speaker => _speaker;
        public string Text => _text ?? "";
        public Sprite Portrait => _portrait;

        public DialogueLine(DialogueSpeaker speaker, string text, Sprite portrait = null)
        {
            _speaker = speaker;
            _text = text;
            _portrait = portrait;
        }
    }
}
