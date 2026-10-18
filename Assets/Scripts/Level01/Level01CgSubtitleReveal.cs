using System.Text;
using UnityEngine;

namespace Perception.Level01
{
    /// <summary>CG 字幕共享时序：游戏限制 TMP 可见字符，编辑器保留隐藏尾字布局。</summary>
    public static class Level01CgSubtitleReveal
    {
        public static int VisibleCharacters(Level01CgTimeline timeline, Level01CgTimeline.Shot shot, float elapsed, int total)
        {
            if (!timeline.TypewriterSubtitles) return int.MaxValue;
            float time = Mathf.Max(0f, elapsed - shot.FadeIn);
            // 消除累计浮点误差，避免半秒的第六字被 5.999999 舍掉。
            return Mathf.Clamp(Mathf.FloorToInt(time * timeline.CharactersPerSecond + .0001f), 0, total);
        }

        /// <summary>按 Unicode 字符计数；富文本标签不占打字时间，换行保留。</summary>
        public static int CharacterCount(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int count = 0;
            for (int i = 0; i < text.Length;)
            {
                int tagEnd = RichTextTagEnd(text, i);
                if (tagEnd >= 0) { i = tagEnd + 1; continue; }
                i += CharacterLength(text, i);
                count++;
            }
            return count;
        }

        /// <summary>保留全文度量；未显现字符透明，避免居中字幕随打字左右跳动或重新折行。</summary>
        public static string PreviewText(string text, int visibleCharacters)
        {
            if (string.IsNullOrEmpty(text) || visibleCharacters == int.MaxValue) return text;
            var result = new StringBuilder(text.Length + 64);
            int count = 0;
            for (int i = 0; i < text.Length;)
            {
                int tagEnd = RichTextTagEnd(text, i);
                if (tagEnd >= 0)
                {
                    result.Append(text, i, tagEnd - i + 1);
                    i = tagEnd + 1;
                    continue;
                }
                int length = CharacterLength(text, i);
                bool hidden = count++ >= visibleCharacters;
                if (hidden) result.Append("<color=#00000000>");
                result.Append(text, i, length);
                if (hidden) result.Append("</color>");
                i += length;
            }
            return result.ToString();
        }

        private static int CharacterLength(string text, int index) => char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? 2 : 1;

        private static int RichTextTagEnd(string text, int index)
        {
            if (text[index] != '<') return -1;
            int end = text.IndexOf('>', index + 1);
            if (end < 0) return -1;
            int first = index + 1;
            if (first < end && text[first] == '/') first++;
            return first < end && (char.IsLetter(text[first]) || text[first] == '#') ? end : -1;
        }
    }
}
