using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>把历史样本重建为淡烟；粒子仅是表现，不修改气味位置和寿命。</summary>
    [DisallowMultipleComponent]
    public sealed class SmellPresenter : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private ScentTrail _trail;
        [SerializeField] private Material _smokeMaterial;
        [SerializeField] private Color _color = new Color(0.68f, 0.82f, 0.58f, 0.22f);
        [SerializeField, Min(0.03f)] private float _width = 0.32f;
        [Tooltip("每秒沿当时行进方向的轻微流动速度，循环位移不超过 Drift Distance。")]
        [SerializeField, Min(0f)] private float _flowSpeed = 0.1f;
        [SerializeField, Min(0f)] private float _driftDistance = 0.18f;
        private ParticleSystem _system;
        private ParticleSystemRenderer _renderer;
        private ParticleSystem.Particle[] _particles;
        private const int PuffsPerSample = 3;
        private bool CanSmell => isActiveAndEnabled && _senses != null && _senses.isActiveAndEnabled &&
            _senses.IsEnabled(SenseKind.Smell) && _trail != null && _trail.isActiveAndEnabled;

        private void Awake()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            var child = new GameObject("Scent Smoke", typeof(ParticleSystem));
            child.transform.SetParent(transform, false);
            _system = child.GetComponent<ParticleSystem>();
            _system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = 2048 * PuffsPerSample;
            var emission = _system.emission;
            emission.enabled = false;
            var shape = _system.shape;
            shape.enabled = false;
            _renderer = _system.GetComponent<ParticleSystemRenderer>();
            _renderer.sharedMaterial = _smokeMaterial;
            _renderer.sortingOrder = 19;
            _renderer.enabled = false;
            _particles = new ParticleSystem.Particle[main.maxParticles];
        }
        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnChanged;
        }
        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnChanged;
            Hide();
        }
        private void OnChanged(SenseChange change)
        {
            if (change.Kind == SenseKind.Smell && !change.IsEnabled) Hide();
        }
        private void Hide()
        {
            if (_renderer != null) _renderer.enabled = false;
            if (_system != null) _system.Clear();
        }
        private void LateUpdate()
        {
            if (!CanSmell || _smokeMaterial == null) { Hide(); return; }
            int count = 0;
            foreach (var sample in _trail.Samples)
            {
                float age = Mathf.Max(0f, Time.time - sample.CreatedAt);
                if (age >= _trail.Lifetime) continue;
                float fade = Mathf.Pow(1f - age / _trail.Lifetime, 1.5f);
                Vector2 side = new Vector2(-sample.Direction.y, sample.Direction.x);
                for (int puff = 0; puff < PuffsPerSample && count < _particles.Length; puff++)
                {
                    float seed = sample.Id * 2.39996f + puff * 2.0944f;
                    float phase = Mathf.Repeat(age * _flowSpeed / Mathf.Max(0.01f, _driftDistance) + puff / 3f, 1f);
                    Vector2 position = sample.Position + sample.Direction * (phase * _driftDistance) +
                        side * (Mathf.Sin(age * 0.7f + seed) * _width * 0.16f);
                    Color tint = _color;
                    // 每个烟团在循环两端淡入淡出，避免回到原位时突然跳动。
                    tint.a *= fade * Mathf.Sin(phase * Mathf.PI);
                    _particles[count++] = new ParticleSystem.Particle
                    {
                        position = new Vector3(position.x, position.y, -0.025f),
                        startColor = tint,
                        startSize = _width * (0.8f + phase * 0.4f),
                        rotation = seed * Mathf.Rad2Deg + age * 8f,
                        startLifetime = 1f,
                        remainingLifetime = 1f,
                        randomSeed = (uint)(sample.Id * PuffsPerSample + puff + 1)
                    };
                }
            }
            _system.SetParticles(_particles, count);
            _renderer.enabled = count > 0;
        }
    }
}
