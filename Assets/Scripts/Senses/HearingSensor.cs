using System;
using System.Collections.Generic;
using Perception.World;
using UnityEngine;

namespace Perception.Senses
{
    /// <summary>听觉只按距离衰减，不查询墙体，不改变声场本身。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SenseController))]
    public sealed class HearingSensor : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private SoundField _field;
        public event Action Invalidated;
        public bool IsListening => isActiveAndEnabled && _senses != null &&
            _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing);

        private void OnEnable()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_senses != null) _senses.Changed += OnChanged;
        }
        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnChanged;
            Invalidated?.Invoke();
        }
        private void OnChanged(SenseChange change)
        {
            if (change.Kind == SenseKind.Hearing && !change.IsEnabled) Invalidated?.Invoke();
        }

        public void Collect(List<HeardSound> results)
        {
            results.Clear();
            if (!IsListening || _field == null || !_field.isActiveAndEnabled) return;
            for (int i = 0; i < _field.Events.Count; i++)
            {
                var sound = _field.Events[i];
                if (!sound.IsAlive(Time.time)) continue;
                Vector2 offset = sound.Position - (Vector2)transform.position;
                float distance = offset.magnitude;
                float strength = sound.Loudness * Mathf.Pow(Mathf.Clamp01(1f - distance / sound.Radius), 2f);
                if (strength <= 0f) continue;
                results.Add(new HeardSound(sound, distance > 0.001f ? offset / distance : Vector2.zero, distance, strength));
            }
            results.Sort(CompareStrength);
        }

        private static int CompareStrength(HeardSound a, HeardSound b)
        {
            int strength = b.Strength.CompareTo(a.Strength);
            return strength != 0 ? strength : a.Sound.SourceId.CompareTo(b.Sound.SourceId);
        }
    }
}
