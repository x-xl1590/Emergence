using System;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>音量独立于进度槽保存；只控制播放增益，不改变声音感知和机关逻辑。</summary>
    public static class AudioPreferences
    {
        private const string MusicKey = "Perception.Audio.Music";
        private const string EffectsKey = "Perception.Audio.Effects";
        private static bool _loaded;
        public const float DefaultVolume = 0.5f;
        private static float _music = DefaultVolume, _effects = DefaultVolume;

        /// <summary>手机采用独立播放校准；编辑器切到 Android/iOS 目标时也可预览。</summary>
        public static bool UsesMobileMix
        {
            get
            {
#if UNITY_ANDROID || UNITY_IOS
                return true;
#else
                return Application.isMobilePlatform;
#endif
            }
        }

        /// <summary>先校准素材/管理器基准，再乘用户滑条；淡化和对白压低应在返回值外相乘。</summary>
        public static float MusicVolume(float authoredGain) =>
            PlaybackVolume(authoredGain, Music, UsesMobileMix, 3.5f, 1f);

        /// <summary>距离、声源包络和觉醒淡入应在返回值外相乘；噪声可保留独立音量上限。</summary>
        public static float EffectsVolume(float authoredGain, float mobileCeiling = 1f) =>
            PlaybackVolume(authoredGain, Effects, UsesMobileMix, 2.5f, mobileCeiling);

        private static float PlaybackVolume(float authoredGain, float userVolume,
            bool mobile, float boost, float mobileCeiling)
        {
            float gain = Mathf.Clamp01(authoredGain);
            if (mobile) gain = Mathf.Min(gain * boost, Mathf.Clamp01(mobileCeiling));
            return gain * Mathf.Clamp01(userVolume);
        }
        public static event Action Changed;
        public static float Music { get { Load(); return _music; } }
        public static float Effects { get { Load(); return _effects; } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { _loaded = false; Changed = null; }
        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultVolume));
            _effects = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, DefaultVolume));
        }
        public static void SetMusic(float value) { Load(); _music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, _music); Changed?.Invoke(); }
        public static void SetEffects(float value) { Load(); _effects = Mathf.Clamp01(value); PlayerPrefs.SetFloat(EffectsKey, _effects); Changed?.Invoke(); }
        public static void Flush() => PlayerPrefs.Save();
    }
}
