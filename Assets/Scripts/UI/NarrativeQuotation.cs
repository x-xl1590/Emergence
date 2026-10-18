namespace Perception.UI
{
    /// <summary>剧情旁白、诗句及章节标题的中文双引号排版；保留作者显式标注的内心独白括号。</summary>
    public static class NarrativeQuotation
    {
        public static string Wrap(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            string content = text.Trim();
            if (content.Length >= 2 && content[0] == '"' && content[content.Length - 1] == '"')
                content = content.Substring(1, content.Length - 2);
            // 全角括号是作者显式标记的内心独白，不按说话人或 region 会话类型猜测。
            if (content.StartsWith("（") && content.EndsWith("）")) return content;
            return (content.StartsWith("“") ? string.Empty : "“") + content +
                (content.EndsWith("”") ? string.Empty : "”");
        }
    }
}
