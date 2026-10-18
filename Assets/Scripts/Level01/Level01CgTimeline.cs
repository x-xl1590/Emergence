using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perception.Level01
{
    /// <summary>第一关 CG 的唯一编排数据；编辑器与运行时共同读取，不持有玩家或场景对象。</summary>
    [CreateAssetMenu(menuName = "Perception/第一关 CG 编排", fileName = "Level01CgTimeline")]
    public sealed class Level01CgTimeline : ScriptableObject
    {
        public enum Effect { Still, PanelsLeft, PanelsRight, PanDown, PanUp, Crossfade, Black, RevealWorld }

        [Serializable]
        public sealed class Shot
        {
            [SerializeField] private bool _enabled = true;
            [SerializeField] private string _name = "新画面";
            [SerializeField] private Effect _effect = Effect.Still;
            [SerializeField] private Texture2D _image;
            [SerializeField] private Texture2D _secondaryImage;
            [SerializeField, TextArea(2, 5)] private string _subtitle = "";
            [SerializeField] private bool _quotes = true;
            [SerializeField, Min(.1f)] private float _duration = 6f;
            [SerializeField, Min(0f)] private float _fadeIn = .4f;
            [SerializeField, Min(0f)] private float _fadeOut = .3f;
            [SerializeField, Min(0f)] private float _panelInterval = 1.8f;
            [SerializeField, Min(.01f)] private float _panelFade = .3f;
            [SerializeField, Min(0f)] private float _blendStart = .7f;
            [SerializeField, Min(.01f)] private float _blendSeconds = 1.8f;
            [Tooltip("原图左上角为原点，宽高归一到 0~1。列表顺序就是逐格出现顺序。")]
            [SerializeField] private Rect[] _panels = Array.Empty<Rect>();
            [Tooltip("进入这一项时由原感官流程提交视觉；至少世界揭幕项会提交。")]
            [SerializeField] private bool _commitVision;
            public bool Enabled => _enabled;
            public string Name => _name;
            public Effect Animation => _effect;
            public Texture2D Image => _image;
            public Texture2D SecondaryImage => _secondaryImage;
            public string Subtitle => _subtitle;
            public bool Quotes => _quotes;
            public float Duration => Mathf.Max(.1f, _duration);
            public float FadeIn => Mathf.Clamp(_fadeIn, 0f, Duration);
            public float FadeOut => Mathf.Clamp(_fadeOut, 0f, Duration);
            public float PanelInterval => Mathf.Max(0f, _panelInterval);
            public float PanelFade => Mathf.Max(.01f, _panelFade);
            public float BlendStart => Mathf.Max(0f, _blendStart);
            public float BlendSeconds => Mathf.Max(.01f, _blendSeconds);
            public IReadOnlyList<Rect> Panels => _panels;
            public bool CommitVision => _commitVision || _effect == Effect.RevealWorld;
        }

        [SerializeField] private List<Shot> _shots = new List<Shot>();
        [SerializeField, Range(.5f, .9f)] private float _contentFraction = .8f;
        [SerializeField] private Color _subtitleColor = new Color(.86f, .82f, .61f, 1f);
        [SerializeField, Min(12f)] private float _subtitleSize = 32f;
        [Tooltip("第一关 CG 字幕在画面淡入完成后逐字出现；不改变其他关卡或诊断文本。")]
        [SerializeField] private bool _typewriterSubtitles = true;
        [SerializeField, Min(1f)] private float _charactersPerSecond = 12f;
        [Tooltip("默认关闭：直接使用列表中的字幕；打开时才额外播放视觉拾取物的旧黑场文字。")]
        [SerializeField] private bool _playPickupPrelude;
        [Tooltip("关闭后，拾取黑幕直接进入编排列表；不再额外绘制视觉菱形。")]
        [SerializeField] private bool _playVisionSymbol = true;
        public IReadOnlyList<Shot> Shots => _shots;
        public float ContentFraction => Mathf.Clamp(_contentFraction, .5f, .9f);
        public Color SubtitleColor => _subtitleColor;
        public float SubtitleSize => Mathf.Max(12f, _subtitleSize);
        public bool TypewriterSubtitles => _typewriterSubtitles;
        public float CharactersPerSecond => Mathf.Max(1f, _charactersPerSecond);
        public bool PlayPickupPrelude => _playPickupPrelude;
        public bool PlayVisionSymbol => _playVisionSymbol;
        public float TotalDuration
        {
            get { float result = 0f; foreach (var shot in _shots) if (shot != null && shot.Enabled) result += shot.Duration; return result; }
        }
        public int NextEnabled(int after)
        {
            for (int i = after + 1; i < _shots.Count; i++) if (_shots[i] != null && _shots[i].Enabled) return i;
            return -1;
        }
        public int PreviousEnabled(int before)
        {
            for (int i = before - 1; i >= 0; i--) if (_shots[i] != null && _shots[i].Enabled) return i;
            return -1;
        }
        public bool Validate(out string error)
        {
            if (NextEnabled(-1) < 0) { error = "至少启用一项画面。"; return false; }
            for (int i = 0; i < _shots.Count; i++)
            {
                var s = _shots[i]; if (s == null || !s.Enabled) continue;
                if (s.Animation != Effect.Black && s.Animation != Effect.RevealWorld && s.Image == null)
                { error = "第 " + (i + 1) + " 项缺少图片。"; return false; }
                if (s.Animation == Effect.Crossfade && s.SecondaryImage == null)
                { error = "第 " + (i + 1) + " 项缺少渐变后的图片。"; return false; }
                if (s.Panels == null) continue;
                foreach (Rect r in s.Panels)
                    if (r.width <= 0f || r.height <= 0f || r.xMin < 0f || r.yMin < 0f || r.xMax > 1.0001f || r.yMax > 1.0001f)
                    { error = "第 " + (i + 1) + " 项分格必须在原图 0~1 范围内且宽高大于零。"; return false; }
            }
            error = ""; return true;
        }
    }
}
