using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>场景内有容量和寿命上限的声场，不依赖玩家是否正在听。</summary>
    public sealed class SoundField : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _capacity = 64;
        private readonly List<SoundEvent> _events = new List<SoundEvent>(64);
        private long _sequence;
        public IReadOnlyList<SoundEvent> Events => _events;

        public void Emit(int sourceId, Vector2 position, float radius, float loudness,
            float duration, bool loop, AudioClip clip, Color? indicatorColor = null, float playbackGain = 1f)
        {
            if (!isActiveAndEnabled) return;
            Stop(sourceId);
            if (_events.Count >= Mathf.Max(1, _capacity)) _events.RemoveAt(0);
            _events.Add(new SoundEvent(sourceId, ++_sequence, position, Mathf.Max(0.01f, radius),
                Mathf.Clamp01(loudness), Time.time, Mathf.Max(0.01f, duration), loop, clip, indicatorColor, playbackGain));
        }

        public bool MoveSource(int sourceId, Vector2 position)
        {
            for (int i = 0; i < _events.Count; i++)
                if (_events[i].SourceId == sourceId) { _events[i] = _events[i].At(position); return true; }
            return false;
        }

        public void Stop(int sourceId)
        {
            for (int i = _events.Count - 1; i >= 0; i--)
                if (_events[i].SourceId == sourceId) _events.RemoveAt(i);
        }

        private void Update()
        {
            for (int i = _events.Count - 1; i >= 0; i--)
                if (!_events[i].IsAlive(Time.time)) _events.RemoveAt(i);
        }

        private void OnDisable() => _events.Clear();
    }
}
