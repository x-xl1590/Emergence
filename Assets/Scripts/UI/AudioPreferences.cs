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
        private static float _music = 1f, _effects = 1f;
        public static event Action Changed;
        public static float Music { get { Load(); return _music; } }
        public static float Effects { get { Load(); return _effects; } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { _loaded = false; Changed = null; }
        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1));
            _effects = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1));
        }
        public static void SetMusic(float value) { Load(); _music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, _music); Changed?.Invoke(); }
        public static void SetEffects(float value) { Load(); _effects = Mathf.Clamp01(value); PlayerPrefs.SetFloat(EffectsKey, _effects); Changed?.Invoke(); }
        public static void Flush() => PlayerPrefs.Save();
    }
}
