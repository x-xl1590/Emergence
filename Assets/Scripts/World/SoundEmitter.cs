using Perception.Audio;
using UnityEngine;

namespace Perception.World
{
    /// <summary>物体只负责发布声音，不直接面向玩家播放音频。</summary>
    [DisallowMultipleComponent]
    public sealed class SoundEmitter : MonoBehaviour
    {
        [SerializeField] private SoundField _field;
        [Tooltip("直接挂载优先于音效库；留空时按 Cue Id 从集中库读取。缺少音频仍保留真实声音事件和方位提示。")]
        [SerializeField] private AudioClip _clip;
        [SerializeField] private SfxLibrary _library;
        [SerializeField] private string _cueId;
        [SerializeField, Min(0.1f)] private float _radius = 8f;
        [SerializeField, Range(0f, 1f)] private float _loudness = 1f;
        [Tooltip("无音频时短声音的持续时间；有音频时至少覆盖音频长度。")]
        [SerializeField, Min(0.05f)] private float _duration = 1.2f;
        [SerializeField] private Transform _origin;
        [SerializeField] private bool _overrideIndicatorColor;
        [SerializeField] private Color _indicatorColor = new Color(1f, 0.2f, 0.2f, 0.8f);
        private float _directClipGain = 1f;
        private Color? IndicatorColor => _overrideIndicatorColor ? _indicatorColor : (Color?)null;
        public bool IsLooping { get; private set; }
        public int SourceId => GetInstanceID();
        private Vector2 Position => _origin != null ? (Vector2)_origin.position : (Vector2)transform.position;

        public void EmitOnce()
        {
            if (!isActiveAndEnabled || _field == null) return;
            IsLooping = false;
            AudioClip clip = ResolveClip(out float gain);
            _field.Emit(SourceId, Position, _radius, _loudness,
                clip != null ? Mathf.Max(_duration, clip.length) : _duration, false, clip, IndicatorColor, gain);
        }

        public void StartLoop()
        {
            if (!isActiveAndEnabled || _field == null || IsLooping) return;
            IsLooping = true;
            EmitLoop();
        }

        public void Stop()
        {
            IsLooping = false;
            if (_field != null) _field.Stop(SourceId);
        }

        private void LateUpdate()
        {
            if (!IsLooping || _field == null || !_field.isActiveAndEnabled) return;
            // 声场可能晚于 NPC 启用或曾被清空；只补回丢失的循环，避免每帧重启音乐。
            if (!_field.MoveSource(SourceId, Position))
                EmitLoop();
        }

        private void EmitLoop()
        {
            AudioClip clip = ResolveClip(out float gain);
            _field.Emit(SourceId, Position, _radius, _loudness, _duration, true, clip, IndicatorColor, gain);
        }

        private AudioClip ResolveClip(out float gain)
        {
            // 保留用户原来的 Inspector 挂载；集中库只作为空引用的后备来源。
            gain = 1f;
            if (_clip != null) { gain = _directClipGain; return _clip; }
            AudioCue cue = _library != null ? _library.Resolve(_cueId) : null;
            if (cue == null) return null;
            gain = cue.Volume;
            return cue.Clip;
        }

        /// <summary>状态切换时替换循环音频；空引用仍提供声音方向信息。</summary>
        public void SetLoopClip(AudioClip clip, float playbackGain = 1f)
        {
            Stop();
            _clip = clip;
            _directClipGain = Mathf.Clamp01(playbackGain);
            StartLoop();
        }

        private void OnDisable() => Stop();
    }
}
