using UnityEngine;

namespace Perception.World
{
    /// <summary>世界声音快照；空音频也代表真实发生的声音，供听觉与后续 AI 查询。</summary>
    public readonly struct SoundEvent
    {
        public readonly int SourceId;
        public readonly long Sequence;
        public readonly Vector2 Position;
        public readonly float Radius, Loudness, StartedAt, Duration;
        public readonly bool Loop;
        public readonly AudioClip Clip;
        public readonly Color? IndicatorColor;
        public readonly float PlaybackGain;

        public SoundEvent(int sourceId, long sequence, Vector2 position, float radius, float loudness,
            float startedAt, float duration, bool loop, AudioClip clip, Color? indicatorColor = null,
            float playbackGain = 1f)
        {
            SourceId = sourceId; Sequence = sequence; Position = position;
            Radius = radius; Loudness = loudness; StartedAt = startedAt; Duration = duration;
            Loop = loop; Clip = clip;
            IndicatorColor = indicatorColor;
            PlaybackGain = Mathf.Clamp01(playbackGain);
        }

        public bool IsAlive(float now) => Loop || now - StartedAt < Duration;
        public SoundEvent At(Vector2 position) => new SoundEvent(SourceId, Sequence, position,
            Radius, Loudness, StartedAt, Duration, Loop, Clip, IndicatorColor, PlaybackGain);
    }
}
