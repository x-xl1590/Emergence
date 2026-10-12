using UnityEngine;

namespace Perception.Audio
{
    /// <summary>只处理素材片段，不读取感官、角色或关卡状态。</summary>
    internal static class AudioCuePlayback
    {
        public static void Begin(AudioSource source, AudioCue cue, bool loop, bool ignoreListenerPause)
        {
            source.Stop();
            source.clip = cue.Clip;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.pitch = 1f;
            source.dopplerLevel = 0f;
            source.priority = cue.Priority;
            source.ignoreListenerPause = ignoreListenerPause;
            // 完整音频交给 Unity 循环；可选片段边界由 Tick 恢复。
            source.loop = loop && cue.StartSeconds <= 0f && cue.EndSeconds >= cue.Clip.length;
            source.time = cue.StartSeconds;
            source.Play();
        }

        public static bool Tick(AudioSource source, AudioCue cue, bool loop)
        {
            if (AudioListener.pause && !source.ignoreListenerPause) return true;
            if (source.loop) return source.isPlaying;
            if (source.isPlaying && source.time < cue.EndSeconds) return true;
            if (!loop)
            {
                source.Stop();
                return false;
            }

            var elapsed = source.isPlaying ? source.time - cue.StartSeconds : 0f;
            source.time = cue.StartSeconds + Mathf.Repeat(elapsed, Mathf.Max(0.0001f, cue.EndSeconds - cue.StartSeconds));
            if (!source.isPlaying) source.Play();
            return true;
        }
    }
}
