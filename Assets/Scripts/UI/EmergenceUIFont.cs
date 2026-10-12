using UnityEngine;

namespace Perception.UI
{
    /// <summary>为旧 IMGUI 提示共用得意黑斜体；仅缓存字体，不接管任何界面或游戏状态。</summary>
    public static class EmergenceUIFont
    {
        private static Font _font;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.Load<Font>("UI/SmileySans-Oblique");
                return _font;
            }
        }
    }
}
