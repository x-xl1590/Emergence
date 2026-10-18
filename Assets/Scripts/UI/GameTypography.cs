using TMPro;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>仅配置 NPC 对话正文与人名，不统一其它菜单、旁白或即时提示的样式。</summary>
    public static class GameTypography
    {
        private static TMP_FontAsset _font;
        private static Material _material;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() { _font = null; _material = null; }
        public static void Apply(TMP_Text target)
        {
            if (target == null) return;
            if (_font == null) _font = Resources.Load<TMP_FontAsset>("UI/SmileySans-Oblique SDF");
            if (_material == null) _material = Resources.Load<Material>("UI/SmileySans-PlainBlack");
            if (_font == null || _material == null) { Debug.LogError("NPC 得意体或纯黑无描边材质缺失，保留原文字。", target); return; }
            Color previous = target.color;
            target.font = _font; target.fontSharedMaterial = _material;
            target.color = new Color(0, 0, 0, previous.a);
            target.fontStyle = FontStyles.Normal;
            target.enableVertexGradient = false; target.overrideColorTags = true;
            target.extraPadding = true; target.UpdateMeshPadding();
        }
    }
}
