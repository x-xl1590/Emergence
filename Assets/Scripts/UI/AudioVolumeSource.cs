using UnityEngine;

namespace Perception.UI
{
    /// <summary>场景普通 AudioSource 的音量分类；动态听觉音频在自己的表现组件中应用增益。</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioVolumeSource : MonoBehaviour
    {
        public enum Channel { Music, Effects }
        [SerializeField] private Channel _channel = Channel.Music;
        [SerializeField, Range(0f, 1f)] private float _baseVolume = 1f;
        private AudioSource _source;
        private void Awake() => _source = GetComponent<AudioSource>();
        private void OnEnable() { AudioPreferences.Changed += Apply; Apply(); }
        private void OnDisable() => AudioPreferences.Changed -= Apply;
        private void Apply()
        {
            if (_source != null) _source.volume = (_channel == Channel.Music ? AudioPreferences.MusicVolume(_baseVolume) : AudioPreferences.EffectsVolume(_baseVolume));
        }
    }
}
