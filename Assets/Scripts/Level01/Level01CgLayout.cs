using System.Collections.Generic;
using UnityEngine;

namespace Perception.Level01
{
    /// <summary>原图分格、等比取景和透明度的确定性计算，编辑器预览与实际 CG 共用。</summary>
    public static class Level01CgLayout
    {
        public struct Frame
        {
            public Texture2D Texture;
            public Rect Destination;
            public Rect Uv;
            public float Alpha;
        }
        private static readonly Rect[] LeftPanels = { new Rect(0, 0, 660f / 1079f, 500f / 1625f), new Rect(660f / 1079f, 0, 419f / 1079f, 500f / 1625f), new Rect(0, 500f / 1625f, 1, 671f / 1625f), new Rect(0, 1171f / 1625f, 1, 454f / 1625f) };
        private static readonly Rect[] RightPanels = { new Rect(0, 0, 1, 1068f / 1625f), new Rect(0, 1068f / 1625f, 1, 557f / 1625f) };
        public static IReadOnlyList<Rect> DefaultPanels(Level01CgTimeline.Effect effect) => effect == Level01CgTimeline.Effect.PanelsLeft ? LeftPanels : RightPanels;
        public static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        public static float Alpha(Level01CgTimeline.Shot shot, float time)
        {
            float a = shot.FadeIn <= 0f ? 1f : Ease(time / shot.FadeIn);
            return a * (shot.FadeOut <= 0f ? 1f : Ease((shot.Duration - time) / shot.FadeOut));
        }
        public static Rect CaptionRect(Rect screen) => new Rect(screen.x + screen.width * .12f, screen.y + screen.height * .915f, screen.width * .76f, screen.height * .08f);
        public static void Build(Level01CgTimeline timeline, int index, float time, Rect screen, List<Frame> frames)
        {
            frames.Clear();
            if (timeline == null || index < 0 || index >= timeline.Shots.Count) return;
            var shot = timeline.Shots[index]; if (shot == null || !shot.Enabled || shot.Image == null) return;
            // 在编辑器切换效果时保留原图片引用，方便再切回；黑场/揭幕始终只画背景和字幕。
            if (shot.Animation == Level01CgTimeline.Effect.Black || shot.Animation == Level01CgTimeline.Effect.RevealWorld) return;
            float alpha = Alpha(shot, time);
            // 左右页仍连续展开；仅右页转入庭院长图的末尾淡出画面。
            // 不改 Alpha/字幕时钟，也不叠加 Inspector 已配置的整段淡出。
            if (shot.Animation == Level01CgTimeline.Effect.PanelsRight && shot.FadeOut <= 0f)
            {
                int next = timeline.NextEnabled(index);
                if (next >= 0 && timeline.Shots[next].Animation == Level01CgTimeline.Effect.PanDown)
                    alpha *= Ease((shot.Duration - time) / Mathf.Min(.3f, shot.Duration));
            }
            Rect area = new Rect(screen.center - screen.size * timeline.ContentFraction * .5f, screen.size * timeline.ContentFraction);
            if (shot.Animation == Level01CgTimeline.Effect.PanelsLeft || shot.Animation == Level01CgTimeline.Effect.PanelsRight)
            {
                int partner = shot.Animation == Level01CgTimeline.Effect.PanelsLeft ? timeline.NextEnabled(index) : timeline.PreviousEnabled(index);
                var other = partner >= 0 ? timeline.Shots[partner] : null;
                bool pair = other != null && other.Image != null && other.Animation == (shot.Animation == Level01CgTimeline.Effect.PanelsLeft ? Level01CgTimeline.Effect.PanelsRight : Level01CgTimeline.Effect.PanelsLeft);
                Texture2D left = shot.Animation == Level01CgTimeline.Effect.PanelsLeft ? shot.Image : pair ? other.Image : null;
                Texture2D right = shot.Animation == Level01CgTimeline.Effect.PanelsRight ? shot.Image : pair ? other.Image : null;
                float gap = pair ? 36f : 0f;
                float spread = (left != null ? left.width : 0) + (right != null ? right.width : 0) + gap;
                float maxHeight = Mathf.Max(left != null ? left.height : 0, right != null ? right.height : 0);
                float scale = Mathf.Min(area.width / spread, area.height / Mathf.Max(1f, maxHeight));
                float x = area.center.x - spread * scale * .5f;
                if (left != null)
                {
                    Rect place = new Rect(x, area.center.y - left.height * scale * .5f, left.width * scale, left.height * scale);
                    if (shot.Animation == Level01CgTimeline.Effect.PanelsRight) Add(frames, left, place, new Rect(0, 0, 1, 1), alpha);
                    else Panels(frames, shot, place, time, alpha);
                    x += (left.width + gap) * scale;
                }
                if (shot.Animation == Level01CgTimeline.Effect.PanelsRight)
                    Panels(frames, shot, new Rect(x, area.center.y - right.height * scale * .5f, right.width * scale, right.height * scale), time, alpha);
                return;
            }
            if (shot.Animation == Level01CgTimeline.Effect.PanDown || shot.Animation == Level01CgTimeline.Effect.PanUp)
            {
                float w = Mathf.Min(area.width, area.height * 16f / 9f), h = w * 9f / 16f;
                Rect window = new Rect(area.center.x - w * .5f, area.center.y - h * .5f, w, h);
                float visible = Mathf.Min(1f, h / (shot.Image.height * w / shot.Image.width));
                float pan = Ease(time / shot.Duration);
                float y = shot.Animation == Level01CgTimeline.Effect.PanDown ? (1f - visible) * (1f - pan) : (1f - visible) * pan;
                Add(frames, shot.Image, window, new Rect(0f, y, 1f, visible), alpha); return;
            }
            Rect fit = Fit(shot.Image, screen);
            if (shot.Animation == Level01CgTimeline.Effect.Crossfade && shot.SecondaryImage != null)
            {
                float lightAlpha = alpha * Ease((time - shot.BlendStart) / shot.BlendSeconds);
                // 两张图经普通 alpha-over 合成；淡出已变亮的手时不能又漏出暗手。
                float darkAlpha = lightAlpha >= .9999f ? 0f : Mathf.Clamp01((alpha - lightAlpha) / (1f - lightAlpha));
                Add(frames, shot.Image, fit, new Rect(0, 0, 1, 1), darkAlpha);
                Add(frames, shot.SecondaryImage, Fit(shot.SecondaryImage, screen), new Rect(0, 0, 1, 1), lightAlpha);
            }
            else Add(frames, shot.Image, fit, new Rect(0, 0, 1, 1), alpha);
        }
        private static Rect Fit(Texture2D texture, Rect screen)
        {
            float fit = Mathf.Min(screen.width / texture.width, screen.height / texture.height);
            Vector2 size = new Vector2(texture.width, texture.height) * fit;
            return new Rect(screen.center - size * .5f, size);
        }
        private static void Panels(List<Frame> frames, Level01CgTimeline.Shot shot, Rect page, float time, float alpha)
        {
            IReadOnlyList<Rect> panels = shot.Panels != null && shot.Panels.Count > 0 ? shot.Panels : DefaultPanels(shot.Animation);
            for (int i = 0; i < panels.Count; i++)
            {
                Rect r = panels[i];
                Rect position = new Rect(page.x + r.x * page.width, page.y + r.y * page.height, r.width * page.width, r.height * page.height);
                Add(frames, shot.Image, position, new Rect(r.x, 1f - r.yMax, r.width, r.height), alpha * Ease((time - i * shot.PanelInterval) / shot.PanelFade));
            }
        }
        private static void Add(List<Frame> frames, Texture2D texture, Rect destination, Rect uv, float alpha)
            => frames.Add(new Frame { Texture = texture, Destination = destination, Uv = uv, Alpha = Mathf.Clamp01(alpha) });
    }
}
