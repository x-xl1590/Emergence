using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>有时间戳和数量上限的世界气味记录；显示开关不会删除记录。</summary>
    [DisallowMultipleComponent]
    public sealed class ScentTrail : MonoBehaviour
    {
        public readonly struct Sample
        {
            public readonly Vector2 Position;
            public readonly Vector2 Direction;
            public readonly float CreatedAt;
            public readonly int Id;
            public Sample(Vector2 position, Vector2 direction, float createdAt, int id)
            { Position = position; Direction = direction; CreatedAt = createdAt; Id = id; }
        }
        [SerializeField, Min(0.1f)] private float _lifetime = 15f;
        [SerializeField, Range(16, 2048)] private int _capacity = 512;
        private readonly List<Sample> _samples = new List<Sample>(512);
        private int _sequence;
        public IReadOnlyList<Sample> Samples => _samples;
        public float Lifetime => Mathf.Max(0.1f, _lifetime);
        public int Capacity => Mathf.Clamp(_capacity, 16, 2048);

        public void Record(Vector2 position, Vector2 direction)
        {
            if (!isActiveAndEnabled) return;
            if (_samples.Count >= Capacity) _samples.RemoveRange(0, _samples.Count - Capacity + 1);
            _samples.Add(new Sample(position, direction.normalized, Time.time, ++_sequence));
        }
        private void Update()
        {
            int expired = 0;
            while (expired < _samples.Count && Time.time - _samples[expired].CreatedAt >= Lifetime) expired++;
            if (expired > 0) _samples.RemoveRange(0, expired);
        }
    }
}
