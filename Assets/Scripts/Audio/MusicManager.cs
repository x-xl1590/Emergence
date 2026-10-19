using UnityEngine;

namespace Perception.Audio
{
    /// <summary>两个明确接线的音乐声部。调用者决定场景与感官规则，本组件只负责播放。</summary>
    [DefaultExecutionOrder(-120)]
    [DisallowMultipleComponent]
    public sealed class MusicManager : MonoBehaviour
    {
        [SerializeField] private MusicLibrary _library;
        [SerializeField, Tooltip("音乐交叉淡化的第一个独立 AudioSource，关闭 Play On Awake。")] private AudioSource _primarySource;
        [SerializeField, Tooltip("音乐交叉淡化的第二个独立 AudioSource，不与音效共用。")] private AudioSource _secondarySource;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.65f;
        [SerializeField] private bool _muted;
        [SerializeField, Min(0f), Tooltip("换曲或停止时的默认淡化秒数，使用不受 timeScale 影响的时间；音频暂停时保留进度。")] private float _defaultFadeSeconds = 0.6f;

        private readonly AudioCue[] _cues = new AudioCue[2];
        private readonly float[] _gains = new float[2];
        private readonly float[] _fadeStarts = new float[2];
        private readonly float[] _fadeTargets = new float[2];
        private AudioSource[] _sources;
        private int _activeSlot;
        private float _fadeElapsed;
        private float _fadeDuration;
        private bool _fading;
        private string _requestedCueId;
        private float _mixGain = 1f;
        private float _presentationGain = 1f;
        private float _roomGain = 1f;
        private bool _dialoguePauseOverride;
        private readonly bool[] _requestedIgnorePause = new bool[2];

        public MusicLibrary Library => _library;
        public string CurrentCueId => _requestedCueId;
        /// <summary>当前曲目实际剩余秒数，供章节演出衔接同主题循环；不改变播放状态。</summary>
        public float CurrentSecondsRemaining => _sources == null || _cues[_activeSlot] == null ? 0f :
            Mathf.Max(0f, _cues[_activeSlot].EndSeconds - _sources[_activeSlot].time);
        public float Volume { get => _volume; set { _volume = Mathf.Clamp01(value); ApplyVolumes(); } }
        public bool Muted { get => _muted; set { _muted = value; ApplyVolumes(); } }
        /// <summary>对话等临时混音增益，不覆盖用户设定的音乐音量。</summary>
        public float MixGain { get => _mixGain; set { _mixGain = Mathf.Clamp01(value); ApplyVolumes(); } }
        /// <summary>演出/感官解锁前的独立音量层；默认1，不覆盖用户滑条、对话混音或采样位置。</summary>
        public float PresentationGain { get => _presentationGain; set { _presentationGain = Mathf.Clamp01(value); ApplyVolumes(); } }
        /// <summary>基础房间配乐的独立音量层；手机音量校正之后相乘，临时演出请求不继承房间增益。</summary>
        public float RoomGain { get => _roomGain; set { _roomGain = Mathf.Clamp(value, 0f, 2f); ApplyVolumes(); } }
        /// <summary>仅对话持有时保持配乐，世界音源仍由 AudioListener 暂停；结束恢复各声部原请求。</summary>
        public bool IgnoreListenerPauseForDialogue
        {
            get => _dialoguePauseOverride;
            set { _dialoguePauseOverride = value; ApplyPauseFlags(); }
        }

        private void ApplyPauseFlags()
        {
            if (_sources == null) return;
            for (int i = 0; i < _sources.Length; i++)
                if (_sources[i] != null) _sources[i].ignoreListenerPause = _requestedIgnorePause[i] || _dialoguePauseOverride;
        }

        private void Awake()
        {
            if (_library == null || _primarySource == null || _secondarySource == null || _primarySource == _secondarySource)
            {
                Debug.LogError("MusicManager 需要音乐库和两个不同的 AudioSource，请在 Inspector 接线。", this);
                enabled = false;
                return;
            }
            _sources = new[] { _primarySource, _secondarySource };
            for (var i = 0; i < _sources.Length; i++)
            {
                _sources[i].playOnAwake = false;
                _sources[i].Stop();
            }
            ApplyVolumes();
        }

        public bool Play(string id, float fadeSeconds = -1f, bool ignoreListenerPause = false)
        {
            if (!isActiveAndEnabled || _sources == null) return false;
            var cue = _library.Resolve(id);
            if (cue == null || cue.Clip == null) return false;
            if (_requestedCueId == id && _cues[_activeSlot] != null)
            {
                _requestedIgnorePause[_activeSlot] = ignoreListenerPause;
                ApplyPauseFlags();
                return true;
            }

            var next = _cues[_activeSlot] == null ? _activeSlot : 1 - _activeSlot;
            _sources[next].Stop();
            _cues[next] = cue;
            _gains[next] = 0f;
            _activeSlot = next;
            _requestedCueId = id;
            _requestedIgnorePause[next] = ignoreListenerPause;
            AudioCuePlayback.Begin(_sources[next], cue, cue.Loop, ignoreListenerPause || _dialoguePauseOverride);
            StartFade(next, fadeSeconds < 0f ? _defaultFadeSeconds : fadeSeconds);
            return true;
        }

        /// <summary>读取指定曲目的真实采样位置；仅由明确的场景交接请求使用，不持有跨场景对象。</summary>
        public bool TryGetPlaybackSample(string cueId, out int samplePosition, out int sampleRate)
        {
            samplePosition = sampleRate = 0;
            if (!isActiveAndEnabled || _sources == null || _requestedCueId != cueId ||
                _cues[_activeSlot] == null || _sources[_activeSlot].clip == null) return false;
            samplePosition = _sources[_activeSlot].timeSamples;
            sampleRate = _sources[_activeSlot].clip.frequency;
            return sampleRate > 0;
        }

        /// <summary>显式从原采样位置续播；普通 Play 行为不变，采样率变化时保持对应时间。</summary>
        public bool ResumeAtSample(string id, long samplePosition, int sampleRate,
            float fadeSeconds = -1f, bool ignoreListenerPause = false)
        {
            if (samplePosition < 0 || sampleRate <= 0 || _library == null) return false;
            AudioCue cue = _library.Resolve(id);
            if (cue == null || cue.Clip == null || cue.Clip.samples <= 0) return false;
            AudioClip clip = cue.Clip;
            long start = System.Math.Max(0L, (long)System.Math.Round(cue.StartSeconds * (double)clip.frequency));
            long end = System.Math.Min(clip.samples, (long)System.Math.Round(cue.EndSeconds * (double)clip.frequency));
            long span = System.Math.Max(1L, end - start);
            long position = (long)System.Math.Round(samplePosition * (double)clip.frequency / sampleRate);
            if (cue.Loop) position = start + ((position - start) % span + span) % span;
            else position = System.Math.Max(start, System.Math.Min(end - 1L, position));
            if (!Play(id, fadeSeconds, ignoreListenerPause)) return false;
            _sources[_activeSlot].timeSamples = (int)System.Math.Max(0L, System.Math.Min(clip.samples - 1L, position));
            return true;
        }

        public void Stop(float fadeSeconds = -1f)
        {
            _requestedCueId = null;
            if (_sources == null) return;
            StartFade(-1, fadeSeconds < 0f ? _defaultFadeSeconds : fadeSeconds);
        }

        private void StartFade(int targetSlot, float duration)
        {
            _fadeDuration = Mathf.Max(0f, duration);
            _fadeElapsed = 0f;
            _fading = _fadeDuration > 0f;
            for (var i = 0; i < 2; i++)
            {
                _fadeStarts[i] = _gains[i];
                _fadeTargets[i] = i == targetSlot ? 1f : 0f;
                if (!_fading) _gains[i] = _fadeTargets[i];
            }
            if (!_fading) FinishFade();
            ApplyVolumes();
        }

        private void Update()
        {
            if (_sources == null) return;
            bool canAdvanceFade = !AudioListener.pause;
            for (var i = 0; i < 2; i++)
                if (_cues[i] != null && _sources[i].ignoreListenerPause) canAdvanceFade = true;
            for (var i = 0; i < 2; i++)
            {
                if (AudioListener.pause && !_sources[i].ignoreListenerPause) continue;
                if (_cues[i] == null || AudioCuePlayback.Tick(_sources[i], _cues[i], _cues[i].Loop)) continue;
                _cues[i] = null;
                _gains[i] = 0f;
                if (i == _activeSlot) _requestedCueId = null;
            }
            if (_fading && canAdvanceFade)
            {
                _fadeElapsed += Time.unscaledDeltaTime;
                var fraction = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
                for (var i = 0; i < 2; i++) _gains[i] = Mathf.Lerp(_fadeStarts[i], _fadeTargets[i], fraction);
                if (fraction >= 1f) FinishFade();
            }
            ApplyVolumes();
        }

        private void FinishFade()
        {
            _fading = false;
            for (var i = 0; i < 2; i++)
            {
                if (_fadeTargets[i] > 0f) continue;
                _sources[i].Stop();
                _cues[i] = null;
                _gains[i] = 0f;
            }
        }

        private void ApplyVolumes()
        {
            // 编辑器域重载可能先触发 OnValidate；尚未 Awake 的缓存不能按双声部访问。
            if (_sources == null || _cues == null || _gains == null) return;
            int count = Mathf.Min(_sources.Length, Mathf.Min(_cues.Length, _gains.Length));
            for (var i = 0; i < count; i++)
            {
                if (_sources[i] == null) continue;
                _sources[i].volume = Perception.UI.AudioPreferences.MusicVolume(_volume * (_cues[i]?.Volume ?? 0f)) * _mixGain * _presentationGain * _roomGain * _gains[i];
                _sources[i].mute = _muted;
            }
        }

        private void OnDisable() => Stop(0f);
        private void OnValidate() { _volume = Mathf.Clamp01(_volume); ApplyVolumes(); }
    }
}
