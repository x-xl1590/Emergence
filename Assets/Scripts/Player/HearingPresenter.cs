using System.Collections.Generic;
using Perception.Senses;
using Perception.World;
using Perception.UI;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>把听觉结果表现为立体声与玩家周围的淡色弧线，最多同时呈现六个声源。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HearingSensor))]
    public sealed class HearingPresenter : MonoBehaviour
    {
        [SerializeField] private HearingSensor _sensor;
        [SerializeField] private HearingNoiseLoad _noiseLoad;
        [Tooltip("仅放行当前真实会话中、明确保留吟唱的 NPC 原声部；不放行整个声场。 ")]
        [SerializeField] private DialogueFlow _dialogueFlow;
        [SerializeField] private PauseMenuController _pause;
        private SingingNpc _dialogueNpc;
        private SoundEmitter _dialogueSong;
        private int _dialogueSourceId;
        [Tooltip("满噪声负荷时保留的普通声音音量比例；不改变声源位置或方向提示。")]
        [SerializeField, Range(0.1f, 1f)] private float _minimumNoiseGain = 0.3f;
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private Material _lineMaterial;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField] private bool _showDirections = true;
        [SerializeField, Min(0.1f)] private float _indicatorRadius = 0.65f;
        [SerializeField] private Color _color = new Color(0.48f, 0.78f, 0.76f, 0.75f);
        private readonly List<HeardSound> _heard = new List<HeardSound>(64);
        private sealed class AudioSuppression
        {
            public Object Owner;
            public int SourceId;
        }
        private readonly List<AudioSuppression> _audioSuppressions = new List<AudioSuppression>();

        /// <summary>按 owner 暂时去除一个声源的重复音频；不改变声场、方向提示或其他声源。</summary>
        public void SetSourceAudioSuppressed(Object owner, int sourceId, bool suppressed)
        {
            PruneAudioSuppressions();
            if (owner == null) return;
            for (int i = 0; i < _audioSuppressions.Count; i++)
            {
                var entry = _audioSuppressions[i];
                if (entry.Owner != owner) continue;
                if (!suppressed || sourceId == 0) _audioSuppressions.RemoveAt(i);
                else entry.SourceId = sourceId;
                return;
            }
            if (suppressed && sourceId != 0)
                _audioSuppressions.Add(new AudioSuppression { Owner = owner, SourceId = sourceId });
        }

        /// <summary>只读实际去重状态；已销毁 owner 不继续占用声音。</summary>
        public bool IsSourceAudioSuppressed(int sourceId)
        {
            PruneAudioSuppressions();
            for (int i = 0; i < _audioSuppressions.Count; i++)
                if (_audioSuppressions[i].SourceId == sourceId) return true;
            return false;
        }

        private void PruneAudioSuppressions()
        {
            for (int i = _audioSuppressions.Count - 1; i >= 0; i--)
                if (_audioSuppressions[i].Owner == null) _audioSuppressions.RemoveAt(i);
        }

        private Voice[] _voices;
        private const int VoiceCount = 6;
        private const int ArcPoints = 9;
        private float _unlockProgress = -1f;
        private float _unlockClock;

        /// <summary>只在听觉觉醒收尾允许真实声源在暂停中淡入；负数结束临时表现。</summary>
        public void SetUnlockProgress(float progress)
        {
            if (progress < 0f || _unlockProgress < 0f) _unlockClock = 0f;
            _unlockProgress = progress < 0f ? -1f : Mathf.Clamp01(progress);
            _dialogueSourceId = isActiveAndEnabled ? ResolveDialogueSource() : 0;
            if (_voices != null)
                foreach (var voice in _voices) ApplyPausePermission(voice, voice.SourceId);
        }

        private sealed class Voice
        {
            public int SourceId;
            public long Sequence = -1;
            public AudioSource Audio;
            public LineRenderer Line;
        }

        private void OnEnable()
        {
            if (_sensor == null) _sensor = GetComponent<HearingSensor>();
            if (_noiseLoad == null) _noiseLoad = GetComponent<HearingNoiseLoad>();
            if (_viewCamera == null) _viewCamera = Camera.main;
            if (_voices == null)
            {
                _voices = new Voice[VoiceCount];
                for (int i = 0; i < VoiceCount; i++)
                {
                    var child = new GameObject("Hearing Cue " + (i + 1), typeof(AudioSource), typeof(LineRenderer));
                    child.transform.SetParent(transform, false);
                    var source = child.GetComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                    source.dopplerLevel = 0f;
                    var line = child.GetComponent<LineRenderer>();
                    line.sharedMaterial = _lineMaterial;
                    line.useWorldSpace = true;
                    line.positionCount = ArcPoints;
                    line.sortingOrder = 20;
                    line.numCapVertices = 3;
                    line.enabled = false;
                    _voices[i] = new Voice { Audio = source, Line = line };
                }
            }
            if (_sensor != null) _sensor.Invalidated += Clear;
        }

        private void OnDisable()
        {
            SetUnlockProgress(-1f);
            if (_sensor != null) _sensor.Invalidated -= Clear;
            Clear();
            _audioSuppressions.Clear();
        }

        private void LateUpdate()
        {
            PruneAudioSuppressions();
            _dialogueSourceId = ResolveDialogueSource();
            if (_unlockProgress >= 0f) _unlockClock += Time.unscaledDeltaTime;
            if (_sensor == null) { Clear(); return; }
            _sensor.Collect(_heard);
            int count = Mathf.Min(VoiceCount, _heard.Count);
            foreach (var voice in _voices)
            {
                bool retained = false;
                for (int i = 0; i < count; i++) if (_heard[i].Sound.SourceId == voice.SourceId) retained = true;
                if (!retained) Release(voice);
            }
            for (int i = 0; i < count; i++)
            {
                Voice selected = null;
                foreach (var voice in _voices) if (voice.SourceId == _heard[i].Sound.SourceId) { selected = voice; break; }
                if (selected == null)
                    foreach (var voice in _voices) if (voice.SourceId == 0) { selected = voice; break; }
                if (selected != null) Present(selected, _heard[i]);
            }
        }

        private int ResolveDialogueSource()
        {
            SingingNpc npc = _dialogueFlow != null && _dialogueFlow.isActiveAndEnabled && _dialogueFlow.IsPlaying
                ? _dialogueFlow.ConversationNpc : null;
            if ((_pause != null && _pause.IsOpen) || npc == null || !npc.isActiveAndEnabled ||
                !npc.IsTalking || !npc.KeepSongDuringConversation)
            {
                _dialogueNpc = null; _dialogueSong = null;
                return 0;
            }
            // 只在交流者变化或原组件被销毁时取引用，不逐帧 GetComponent。
            if (_dialogueNpc != npc || _dialogueSong == null)
            {
                _dialogueNpc = npc;
                _dialogueSong = npc.GetComponent<SoundEmitter>();
            }
            return _dialogueSong != null && _dialogueSong.isActiveAndEnabled && _dialogueSong.IsLooping
                ? _dialogueSong.SourceId : 0;
        }

        private void ApplyPausePermission(Voice voice, int sourceId)
        {
            // 听觉觉醒沿用原许可；对白只对同一真实声源生效，普通用户暂停不豁免。
            voice.Audio.ignoreListenerPause = _unlockProgress >= 0f ||
                (sourceId != 0 && sourceId == _dialogueSourceId && (_pause == null || !_pause.IsOpen));
        }

        private void Present(Voice voice, HeardSound heard)
        {
            var sound = heard.Sound;
            ApplyPausePermission(voice, sound.SourceId);
            float age = Mathf.Max(0f, Time.time - sound.StartedAt);
            float envelope = sound.Loop ? 1f : Mathf.Clamp01(1f - age / sound.Duration);
            Vector2 screenRight = _viewCamera != null ? (Vector2)_viewCamera.transform.right : Vector2.right;
            voice.Audio.panStereo = Mathf.Clamp(Vector2.Dot(heard.Direction, screenRight.normalized), -1f, 1f);
            float noiseGain = _noiseLoad != null && _noiseLoad.IsExposed ?
                Mathf.Lerp(1f, _minimumNoiseGain, _noiseLoad.Load) : 1f;
            float reveal = _unlockProgress < 0f ? 1f : Mathf.SmoothStep(0f, 1f, _unlockProgress);
            voice.Audio.volume = Perception.UI.AudioPreferences.EffectsVolume(_volume * sound.PlaybackGain) * heard.Strength * envelope * noiseGain * reveal;
            if (IsSourceAudioSuppressed(sound.SourceId)) voice.Audio.volume = 0f;
            if (voice.SourceId != sound.SourceId || voice.Sequence != sound.Sequence)
            {
                voice.Audio.Stop();
                voice.SourceId = sound.SourceId;
                voice.Sequence = sound.Sequence;
                voice.Audio.clip = sound.Clip;
                voice.Audio.loop = sound.Loop;
                if (sound.Clip != null && sound.Clip.length > 0f && (sound.Loop || age < sound.Clip.length))
                {
                    // 重新开启听觉从当前进度开始，不把已经发生过的声音从头重放。
                    voice.Audio.time = sound.Loop ? Mathf.Repeat(age, sound.Clip.length) : age;
                    voice.Audio.Play();
                }
            }
            voice.Line.enabled = _showDirections && _lineMaterial != null;
            if (!voice.Line.enabled) return;
            float phase = Mathf.Repeat(age + _unlockClock, 1.1f) / 1.1f;
            float radius = _indicatorRadius + phase * 0.08f;
            float angle = heard.Direction.sqrMagnitude > 0f ? Mathf.Atan2(heard.Direction.y, heard.Direction.x) : 0f;
            // 近处弧线更宽更亮；同位置声源使用小圆环，避免虚构一个方向。
            float halfAngle = heard.Distance < 0.03f ? Mathf.PI : Mathf.Lerp(0.10f, 0.28f, Mathf.Sqrt(heard.Strength));
            Vector3 center = transform.position;
            for (int i = 0; i < ArcPoints; i++)
            {
                float a = angle + Mathf.Lerp(-halfAngle, halfAngle, i / (float)(ArcPoints - 1));
                voice.Line.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, -0.02f));
            }
            Color tint = sound.IndicatorColor ?? _color;
            tint.a *= reveal;
            tint.a *= Mathf.Sqrt(heard.Strength) * envelope * (0.72f + 0.28f * Mathf.Sin(phase * Mathf.PI));
            voice.Line.startColor = tint;
            voice.Line.endColor = tint;
            voice.Line.widthMultiplier = Mathf.Lerp(0.008f, 0.028f, Mathf.Sqrt(heard.Strength));
        }

        public void Clear()
        {
            _heard.Clear();
            _dialogueNpc = null; _dialogueSong = null; _dialogueSourceId = 0;
            if (_voices != null) foreach (var voice in _voices) Release(voice);
        }

        private static void Release(Voice voice)
        {
            if (voice.Audio != null) { voice.Audio.Stop(); voice.Audio.clip = null; voice.Audio.ignoreListenerPause = false; }
            if (voice.Line != null) voice.Line.enabled = false;
            voice.SourceId = 0;
            voice.Sequence = -1;
        }
    }
}
