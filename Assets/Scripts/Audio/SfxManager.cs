using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.Audio
{
    /// <summary>短音与 owner 循环的有界声部池，不掌管游戏规则或现有空间声场。</summary>
    [DefaultExecutionOrder(-120)]
    [DisallowMultipleComponent]
    public sealed class SfxManager : MonoBehaviour
    {
        [SerializeField] private SfxLibrary _library;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField] private bool _muted;
        [SerializeField, Range(1, 32), Tooltip("本管理器的声部上限；不包含 HearingPresenter 自己管理的空间声部。")] private int _maxVoices = 12;

        private sealed class Voice
        {
            public AudioSource Source;
            public AudioCue Cue;
            public Object Owner;
            public int OwnerId;
            public bool HasOwner;
            public bool Loop;
            public double Started;
            public float Gain = 1f;
        }

        private readonly struct PlaybackKey : IEquatable<PlaybackKey>
        {
            public readonly int OwnerId;
            public readonly string CueId;
            public PlaybackKey(int ownerId, string cueId) { OwnerId = ownerId; CueId = cueId; }
            public bool Equals(PlaybackKey other) => OwnerId == other.OwnerId && CueId == other.CueId;
            public override bool Equals(object obj) => obj is PlaybackKey other && Equals(other);
            public override int GetHashCode() => (OwnerId * 397) ^ (CueId?.GetHashCode() ?? 0);
        }

        private readonly List<Voice> _voices = new List<Voice>();
        private readonly Dictionary<PlaybackKey, double> _lastPlayed = new Dictionary<PlaybackKey, double>();
        private readonly List<PlaybackKey> _expiredKeys = new List<PlaybackKey>();
        private double _nextPrune;

        public SfxLibrary Library => _library;
        public float Volume { get => _volume; set { _volume = Mathf.Clamp01(value); ApplyVolumes(); } }
        public bool Muted { get => _muted; set { _muted = value; ApplyVolumes(); } }
        public int ActiveVoiceCount
        {
            get { var count = 0; for (var i = 0; i < _voices.Count; i++) if (_voices[i].Cue != null) count++; return count; }
        }

        private void Awake()
        {
            if (_library != null) return;
            Debug.LogError("SfxManager 需要在 Inspector 配置音效库。", this);
            enabled = false;
        }

        public bool PlayOneShot(string id, Object owner = null, bool hearingAllowed = true, bool ignoreListenerPause = false)
            => Play(id, owner, false, hearingAllowed, ignoreListenerPause);

        public bool PlayLoop(string id, Object owner, bool hearingAllowed = true, bool ignoreListenerPause = false)
        {
            if (owner == null) return false;
            if (!hearingAllowed) { StopLoop(id, owner); return false; }
            var existing = FindLoop(id, owner.GetInstanceID());
            if (existing != null) return true;
            return Play(id, owner, true, true, ignoreListenerPause);
        }

        /// <summary>只调已有 owner 循环声部的最终增益，不重启音频、不改共享 cue 或用户滑条。</summary>
        public bool SetLoopGain(string id, Object owner, float gain)
        {
            if (!isActiveAndEnabled || owner == null || float.IsNaN(gain) || float.IsInfinity(gain)) return false;
            Voice voice = FindLoop(id, owner.GetInstanceID());
            if (voice == null) return false;
            voice.Gain = Mathf.Clamp01(gain);
            ApplyVolumes();
            return true;
        }

        private bool Play(string id, Object owner, bool loop, bool hearingAllowed, bool ignoreListenerPause)
        {
            if (!isActiveAndEnabled || !hearingAllowed || _library == null) return false;
            var cue = _library.Resolve(id);
            if (cue == null || cue.Clip == null || (loop && !cue.Loop)) return false;
            var ownerId = owner == null ? 0 : owner.GetInstanceID();
            var key = new PlaybackKey(ownerId, id);
            var now = Time.realtimeSinceStartupAsDouble;
            if (_lastPlayed.TryGetValue(key, out var last) && now - last < cue.MinimumInterval) return false;
            var voice = Acquire(cue.Priority);
            if (voice == null) return false;
            voice.Cue = cue;
            voice.Owner = owner;
            voice.OwnerId = ownerId;
            voice.HasOwner = owner != null;
            voice.Loop = loop;
            voice.Started = now;
            voice.Gain = 1f;
            voice.Source.volume = Perception.UI.AudioPreferences.EffectsVolume(_volume * cue.Volume);
            voice.Source.mute = _muted;
            AudioCuePlayback.Begin(voice.Source, cue, loop, ignoreListenerPause);
            _lastPlayed[key] = now;
            return true;
        }

        private Voice Acquire(int incomingPriority)
        {
            for (var i = 0; i < _voices.Count; i++) if (_voices[i].Cue == null) return _voices[i];
            if (_voices.Count < Mathf.Clamp(_maxVoices, 1, 32))
            {
                var child = new GameObject("SFX Voice " + (_voices.Count + 1));
                child.transform.SetParent(transform, false);
                var voice = new Voice { Source = child.AddComponent<AudioSource>() };
                voice.Source.playOnAwake = false;
                _voices.Add(voice);
                return voice;
            }
            Voice victim = null;
            for (var i = 0; i < _voices.Count; i++)
            {
                var voice = _voices[i];
                if (victim == null || voice.Cue.Priority > victim.Cue.Priority ||
                    (voice.Cue.Priority == victim.Cue.Priority && voice.Started < victim.Started)) victim = voice;
            }
            if (victim == null || incomingPriority > victim.Cue.Priority) return null;
            Release(victim);
            return victim;
        }

        /// <summary>只读指定 owner 的原声采样位置；只供字幕/标题卡点，不重启或改变音量。</summary>
        public bool TryGetPlaybackTime(string id, Object owner, out float elapsed)
        {
            elapsed = 0f;
            if (owner == null) return false;
            foreach (var voice in _voices)
                if (voice.Cue != null && voice.Cue.Id == id && voice.OwnerId == owner.GetInstanceID() && voice.Source != null && voice.Source.clip != null)
                {
                    elapsed = Mathf.Max(0f, (float)voice.Source.timeSamples / voice.Source.clip.frequency - voice.Cue.StartSeconds);
                    return voice.Source.isPlaying || (AudioListener.pause && !voice.Source.ignoreListenerPause);
                }
            return false;
        }

        public bool IsLoopPlaying(string id, Object owner) => owner != null && FindLoop(id, owner.GetInstanceID()) != null;

        private Voice FindLoop(string id, int ownerId)
        {
            for (var i = 0; i < _voices.Count; i++)
                if (_voices[i].Cue != null && _voices[i].Loop && _voices[i].OwnerId == ownerId && _voices[i].Cue.Id == id) return _voices[i];
            return null;
        }

        public void StopLoop(string id, Object owner)
        {
            if (owner == null) return;
            var voice = FindLoop(id, owner.GetInstanceID());
            if (voice != null) Release(voice);
        }

        public void StopOwner(Object owner)
        {
            if (owner == null) return;
            var ownerId = owner.GetInstanceID();
            for (var i = 0; i < _voices.Count; i++) if (_voices[i].OwnerId == ownerId) Release(_voices[i]);
            _expiredKeys.Clear();
            foreach (var pair in _lastPlayed) if (pair.Key.OwnerId == ownerId) _expiredKeys.Add(pair.Key);
            for (var i = 0; i < _expiredKeys.Count; i++) _lastPlayed.Remove(_expiredKeys[i]);
        }

        public void StopAll()
        {
            for (var i = 0; i < _voices.Count; i++) Release(_voices[i]);
            _lastPlayed.Clear();
        }

        public void StopOneShots()
        {
            for (var i = 0; i < _voices.Count; i++) if (!_voices[i].Loop) Release(_voices[i]);
        }

        public void SetOwnerPosition(Object owner, Vector3 position)
        {
            if (owner == null) return;
            var ownerId = owner.GetInstanceID();
            for (var i = 0; i < _voices.Count; i++) if (_voices[i].Cue != null && _voices[i].OwnerId == ownerId) _voices[i].Source.transform.position = position;
        }

        private static void Release(Voice voice)
        {
            voice.Source.Stop();
            voice.Source.clip = null;
            voice.Cue = null;
            voice.Owner = null;
            voice.HasOwner = false;
            voice.OwnerId = 0;
            voice.Loop = false;
            voice.Gain = 1f;
        }

        private void Update()
        {
            ApplyVolumes();
            for (var i = 0; i < _voices.Count; i++)
            {
                var voice = _voices[i];
                if (voice.Cue == null) continue;
                if ((voice.HasOwner && voice.Owner == null) || !AudioCuePlayback.Tick(voice.Source, voice.Cue, voice.Loop)) Release(voice);
            }
            // 销毁的 owner 不会令节流字典无限增长；只保留仍可能影响下一次触发的记录。
            var now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextPrune) return;
            _nextPrune = now + 1d;
            _expiredKeys.Clear();
            foreach (var pair in _lastPlayed)
            {
                var cue = _library.Resolve(pair.Key.CueId);
                if (cue == null || now - pair.Value >= cue.MinimumInterval) _expiredKeys.Add(pair.Key);
            }
            for (var i = 0; i < _expiredKeys.Count; i++) _lastPlayed.Remove(_expiredKeys[i]);
        }

        private void ApplyVolumes()
        {
            for (var i = 0; i < _voices.Count; i++)
            {
                var voice = _voices[i];
                voice.Source.volume = Perception.UI.AudioPreferences.EffectsVolume(_volume * (voice.Cue?.Volume ?? 0f)) * voice.Gain;
                voice.Source.mute = _muted;
            }
        }

        private void OnDisable() => StopAll();
        private void OnValidate() { _volume = Mathf.Clamp01(_volume); ApplyVolumes(); }
    }
}
