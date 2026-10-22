using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>封顶的噪声音频与无视觉时仍保留的危险声纹，不控制伤害。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HearingNoiseLoad))]
    public sealed class HearingNoisePresenter : MonoBehaviour
    {
        [SerializeField] private HearingNoiseLoad _load;
        [Tooltip("第一关仅抑制听到的声音，不改噪声负荷、伤害或红色声纹。")]
        [SerializeField] private Perception.Audio.GameplayAudioDirector _audioDirector;
        [SerializeField] private Material _lineMaterial;
        [SerializeField, Range(0f, 1f)] private float _maxVolume = 0.35f;
        [SerializeField, Min(0.1f)] private float _radius = 0.82f;
        [SerializeField] private Color _color = new Color(1f, 0.2f, 0.25f, 0.85f);
        private const int ArcCount = 16;
        private const int Points = 9;
        private LineRenderer[] _arcs;
        private AudioSource _audio;
        private HearingNoiseArea _audioArea;
        private bool _callPlaying;
        private float _callEndedAt = -1f;
        private SenseController _senses;
        private float _phase;
        private GUIStyle _warningStyle;

        private void Awake()
        {
            if (_load == null) _load = GetComponent<HearingNoiseLoad>();
            _senses = GetComponent<SenseController>();
            var sound = new GameObject("Hearing Noise Audio", typeof(AudioSource));
            sound.transform.SetParent(transform, false);
            _audio = sound.GetComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.loop = true;
            _audio.spatialBlend = 0f;
            _audio.dopplerLevel = 0f;
            _arcs = new LineRenderer[ArcCount];
            for (int i = 0; i < ArcCount; i++)
            {
                var child = new GameObject("Noise Arc " + (i + 1), typeof(LineRenderer));
                child.transform.SetParent(transform, false);
                var line = child.GetComponent<LineRenderer>();
                line.sharedMaterial = _lineMaterial;
                line.useWorldSpace = false;
                line.positionCount = Points;
                line.sortingOrder = 21;
                line.numCapVertices = 3;
                line.enabled = false;
                _arcs[i] = line;
            }
        }
        private void OnEnable() { if (_senses != null) _senses.Changed += OnSenseChanged; }
        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            StopAudio();
            if (_arcs != null) foreach (var arc in _arcs) arc.enabled = false;
        }
        private void OnSenseChanged(SenseChange change)
        {
            if (change.Kind == SenseKind.Hearing && !change.IsEnabled) StopAudio();
        }
        private void LateUpdate()
        {
            float amount = _load != null && _load.isActiveAndEnabled ? _load.Load : 0f;
            bool exposed = _load != null && _load.IsExposed;
            UpdateAudio(exposed ? _load.CurrentArea : null, amount);
            if (exposed) _phase += Time.deltaTime * Mathf.Lerp(2f, 12f, amount);
            int count = amount > 0f ? Mathf.CeilToInt(amount * ArcCount) : 0;
            for (int i = 0; i < ArcCount; i++)
            {
                var line = _arcs[i];
                line.enabled = i < count && _lineMaterial != null;
                if (!line.enabled) continue;
                // 打散初期短弧；高负荷逐渐覆盖整圈。停止接收后冻结抖动，只随恢复缩短和淡出。
                int slot = (i * 7) % ArcCount;
                float center = slot * Mathf.PI * 2f / ArcCount;
                float half = Mathf.PI / ArcCount * Mathf.Lerp(0.18f, 0.98f, amount);
                for (int p = 0; p < Points; p++)
                {
                    float angle = center + Mathf.Lerp(-half, half, p / (float)(Points - 1));
                    float radius = _radius + Mathf.Sin(_phase + slot * 1.7f + p * 0.8f) * amount * 0.035f;
                    line.SetPosition(p, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, -0.03f));
                }
                Color tint = _color;
                tint.a *= Mathf.Sqrt(amount);
                line.startColor = line.endColor = tint;
                line.widthMultiplier = Mathf.Lerp(0.008f, 0.032f, amount);
            }
        }
        private void UpdateAudio(HearingNoiseArea area, float amount)
        {
            if (_audioDirector != null && _audioDirector.IsChapterAudioSuppressed) { StopAudio(); return; }
            var clip = area != null && area.isActiveAndEnabled ? area.Clip : null;
            if (clip == null) { StopAudio(); return; }
            bool repeat = area.RepeatCalls;
            if (_audioArea != area || _audio.clip != clip || _audio.loop == repeat)
            {
                StopAudio();
                _audioArea = area;
                _audio.clip = clip;
                _audio.loop = !repeat;
                _audio.pitch = 1f;
            }
            _audio.volume = Perception.UI.AudioPreferences.EffectsVolume(_maxVolume, _maxVolume) * Mathf.Lerp(0.15f, 1f, amount);
            // Listener 暂停时 isPlaying 可能为 false，不能误当一声结束或补播新叫声。
            if (Time.timeScale <= 0f || AudioListener.pause) return;
            if (!repeat)
            {
                if (!_audio.isPlaying)
                {
                    // 持续噪声仍接入世界当前进度，不因重新聆听从头重播。
                    if (clip.length > 0f) _audio.time = Mathf.Repeat(Time.time, clip.length);
                    _audio.Play();
                }
                return;
            }
            if (_callPlaying)
            {
                if (_audio.isPlaying) return;
                _callPlaying = false;
                _callEndedAt = Time.time;
            }
            // 只缩短完整叫声之后的空隙；使用原声部，不叠音，也不改变音高。
            if (_callEndedAt >= 0f && Time.time - _callEndedAt < area.GetCallGap(amount)) return;
            _audio.time = 0f;
            _audio.Play();
            _callPlaying = true;
        }

        private void StopAudio()
        {
            if (_audio != null) { _audio.Stop(); _audio.clip = null; }
            _audioArea = null;
            _callPlaying = false;
            _callEndedAt = -1f;
        }

        private void OnGUI()
        {
            if (_load == null || !_load.isActiveAndEnabled || !_load.IsCritical) return;
            if (_warningStyle == null)
                _warningStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            GUI.Box(new Rect(Screen.width * 0.5f - 170f, 45f, 340f, 36f),
                _load.IsExposed ? "噪声过载 · 按 2 关闭听觉" : "噪声负荷正在恢复", _warningStyle);
        }
    }
}
