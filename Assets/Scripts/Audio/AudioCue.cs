using System;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>资产身份与播放参数；音乐和音效分别由自己的库持有。</summary>
    [Serializable]
    public sealed class AudioCue
    {
        [SerializeField, Tooltip("供玩法脚本引用的稳定编号。替换 Clip 时保留编号即可。")] private string _id;
        [SerializeField, Tooltip("可直接在 Inspector 中换挂音乐或音效。")] private AudioClip _clip;
        [SerializeField, Tooltip("可选手机响度版本；空时沿用原素材，不改变声音事件或播放时长。")] private AudioClip _mobileClip;
        [SerializeField, Range(0f, 1f), Tooltip("该素材的局部音量，再乘以对应管理器音量。")] private float _volume = 1f;
        [SerializeField, Tooltip("仅勾选的素材允许循环；死亡文字等短提示不要勾选。")] private bool _loop;
        [SerializeField, Min(0f), Tooltip("可选播放片段起点，单位秒；0 表示音频开头。")] private float _startSeconds;
        [SerializeField, Min(0f), Tooltip("可选播放片段终点，单位秒；0 表示音频末尾。严格无缝循环建议另行裁好素材。")] private float _endSeconds;
        [SerializeField, Min(0f), Tooltip("同一 owner、同一编号的短音最短间隔；例如打字声可设 0.12 秒。")] private float _minimumInterval;
        [SerializeField, Range(0, 256), Tooltip("与 Unity 一致：0 最重要、256 最低。音效声部满时只替换同等或更低优先级的旧声音。")] private int _priority = 128;

        public string Id => _id;
        public AudioClip Clip => Perception.UI.AudioPreferences.UsesMobileMix && _mobileClip != null ? _mobileClip : _clip;
        public float Volume => Mathf.Clamp01(_volume);
        public bool Loop => _loop;
        public float StartSeconds => Clip == null ? 0f : Mathf.Clamp(_startSeconds, 0f, Mathf.Max(0f, Clip.length - 1f / Clip.frequency));
        public float EndSeconds => Clip == null ? 0f : (_endSeconds <= StartSeconds ? Clip.length : Mathf.Min(_endSeconds, Clip.length));
        public float MinimumInterval => Mathf.Max(0f, _minimumInterval);
        public int Priority => Mathf.Clamp(_priority, 0, 256);

        public AudioCue(string id, AudioClip clip, bool loop = false, float volume = 1f,
            float startSeconds = 0f, float endSeconds = 0f, float minimumInterval = 0f, int priority = 128)
        {
            _id = id;
            _clip = clip;
            _loop = loop;
            _volume = volume;
            _startSeconds = startSeconds;
            _endSeconds = endSeconds;
            _minimumInterval = minimumInterval;
            _priority = priority;
        }
    }
}
