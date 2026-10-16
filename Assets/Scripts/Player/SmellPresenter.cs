using System.Collections.Generic;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>统一呈现玩家历史轨迹与永久线索；薄雾流动不改变世界气味数据。</summary>
    [DisallowMultipleComponent]
    public sealed class SmellPresenter : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private ScentTrail _trail;
        [SerializeField] private Material _smokeMaterial;
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private Color _color = new Color(0.68f, 0.82f, 0.58f, 0.22f);
        [SerializeField, Min(0.03f)] private float _width = 0.32f;
        [SerializeField, Min(0f)] private float _flowSpeed = 0.1f;
        [SerializeField, Min(0f)] private float _driftDistance = 0.18f;
        [Tooltip("保留原轨迹宽度配置，在显示层扩散柔化烟团。")]
        [SerializeField, Min(1f)] private float _mistSpread = 1.8f;
        [SerializeField, Range(0f, 1f)] private float _trailOpacity = 0.55f;
        [SerializeField, Min(0.05f)] private float _fadeSeconds = 0.3f;
        [Tooltip("同一格只画最新的轨迹，防止长寿命轨迹反复叠浓；不删除真实记录。")]
        [SerializeField, Min(0.03f)] private float _overlapCellSize = 0.14f;
        public event System.Action BecameVisible;
        private bool _wasVisible;
        private ParticleSystem _system;
        private ParticleSystemRenderer _renderer;
        private ParticleSystem.Particle[] _particles;
        private readonly HashSet<Vector2Int> _cells = new HashSet<Vector2Int>();
        private float _fade;
        private int _count;
        private float _unlockRadius = -1f;
        private float _unlockClock;

        /// <summary>演出只限制真实气味的可见半径，不创建、移动或删除气味记录。负数恢复正常。</summary>
        public void SetUnlockRadius(float radius)
        {
            _unlockRadius = radius;
            if (radius < 0f) _unlockClock = 0f;
        }
        private const int MaxParticles = 8192;
        private bool CanSmell => isActiveAndEnabled && _senses != null && _senses.isActiveAndEnabled &&
            _senses.IsEnabled(SenseKind.Smell);

        private void Awake()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_viewCamera == null) _viewCamera = Camera.main;
            var child = new GameObject("Scent Smoke", typeof(ParticleSystem));
            child.transform.SetParent(transform, false);
            _system = child.GetComponent<ParticleSystem>();
            _system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.maxParticles = MaxParticles;
            var emission = _system.emission;
            emission.enabled = false;
            var shape = _system.shape;
            shape.enabled = false;
            _renderer = _system.GetComponent<ParticleSystemRenderer>();
            _renderer.sharedMaterial = _smokeMaterial;
            _renderer.sortingOrder = 19;
            _renderer.enabled = false;
            _particles = new ParticleSystem.Particle[MaxParticles];
        }
        private void OnDisable() { SetUnlockRadius(-1f); _fade = 0f; Hide(); }
        private void Hide()
        {
            _wasVisible = false;
            if (_renderer != null) _renderer.enabled = false;
            if (_system != null) _system.Clear();
        }
        private void LateUpdate()
        {
            float delta = _unlockRadius >= 0f ? Time.unscaledDeltaTime : Time.deltaTime;
            if (_unlockRadius >= 0f) _unlockClock += delta;
            _fade = Mathf.MoveTowards(_fade, CanSmell ? 1f : 0f, delta / Mathf.Max(0.05f, _fadeSeconds));
            if (_fade <= 0f || _smokeMaterial == null) { Hide(); return; }
            _count = 0;
            // 固定线索先呈现，避免长时间累积的玩家轨迹挤占它们的显示预算。
            foreach (var marker in ScentMarker.Active)
                if (marker != null && marker.gameObject.scene == gameObject.scene) DrawMarker(marker);
            if (_trail != null && _trail.isActiveAndEnabled)
            {
                _cells.Clear();
                float cellSize = Mathf.Max(0.03f, _overlapCellSize);
                for (int i = _trail.Samples.Count - 1; i >= 0 && _count < MaxParticles; i--)
                {
                    var sample = _trail.Samples[i];
                    float age = Mathf.Max(0f, Time.time - sample.CreatedAt);
                    if (age >= _trail.Lifetime || !ScentMarker.InView(_viewCamera, sample.Position, _width * _mistSpread)) continue;
                    var cell = new Vector2Int(Mathf.FloorToInt(sample.Position.x / cellSize), Mathf.FloorToInt(sample.Position.y / cellSize));
                    if (!_cells.Add(cell)) continue;
                    Color tint = _color;
                    tint.a *= Mathf.Pow(1f - age / _trail.Lifetime, 1.5f) * _trailOpacity;
                    AddMist(sample.Position, sample.Direction, _width * _mistSpread, tint, age, sample.Id, _flowSpeed * 0.45f, _driftDistance, true);
                }
            }
            _system.SetParticles(_particles, _count);
            _renderer.enabled = _count > 0;
            bool visible = CanSmell && _count > 0;
            if (visible && !_wasVisible) BecameVisible?.Invoke();
            _wasVisible = visible;
        }
        private void DrawMarker(ScentMarker marker)
        {
            Color tint = marker.Color;
            tint.a *= marker.Density;
            int seed = marker.GetInstanceID();
            if (marker.PointCount == 1)
            {
                Vector2 center = marker.GetPoint(0);
                if (!ScentMarker.InView(_viewCamera, center, marker.Radius + marker.Width)) return;
                for (int i = 0; i < 7; i++)
                {
                    float angle = i * 2.39996f;
                    float radius = i == 0 ? 0f : marker.Radius * Mathf.Sqrt(i / 7f) * 0.7f;
                    Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    AddMist(center + offset, marker.transform.right, marker.Width * 1.8f, tint, Time.time, seed + i, marker.FlowSpeed, 0.1f);
                }
                return;
            }
            _cells.Clear();
            int budget = 512;
            float spacing = Mathf.Max(0.08f, marker.Width * 0.55f);
            for (int segment = 1; segment < marker.PointCount && budget > 0; segment++)
            {
                Vector2 a = marker.GetPoint(segment - 1), delta = marker.GetPoint(segment) - a;
                int steps = Mathf.Clamp(Mathf.CeilToInt(delta.magnitude / spacing), 1, 512);
                for (int i = 0; i <= steps && budget > 0; i++)
                {
                    Vector2 position = a + delta * (i / (float)steps);
                    if (!ScentMarker.InView(_viewCamera, position, marker.Width * 2f)) continue;
                    var cell = new Vector2Int(Mathf.FloorToInt(position.x / spacing), Mathf.FloorToInt(position.y / spacing));
                    if (!_cells.Add(cell)) continue;
                    AddMist(position, delta.normalized, marker.Width * 1.8f, tint, Time.time, seed + segment * 521 + i, marker.FlowSpeed, 0.14f);
                    budget--;
                }
            }
        }
        private void AddMist(Vector2 origin, Vector2 direction, float width, Color tint, float age, int seed, float speed, float drift, bool rounded = false)
        {
            if (_unlockRadius >= 0f)
            {
                float distance = Vector2.Distance(origin, transform.position);
                tint.a *= Mathf.SmoothStep(0f, 1f, (_unlockRadius - distance) / Mathf.Max(.3f, width));
                if (tint.a <= 0f) return;
                age += _unlockClock;
            }
            // 玩家拐角不能沿旧方向伸出长烟片。用紧凑烟团，并将漂移限制在烟团内部。
            // 材质的 Y 向衰减更快，适当增加高度使可见轮廓接近圆形；方向由流动表达。
            if (rounded) drift = Mathf.Min(drift, width * 0.2f);
            Vector3 size = rounded ? new Vector3(width * 1.15f, width * 1.5f, 1f) : new Vector3(width * 1.7f, width * 0.8f, 1f);
            Vector2 side = new Vector2(-direction.y, direction.x);
            for (int puff = 0; puff < 2 && _count < MaxParticles; puff++)
            {
                float phase = Mathf.Repeat(age * speed / Mathf.Max(0.01f, drift) + puff * 0.5f + Mathf.Repeat(seed * 0.618034f, 1f), 1f);
                Vector2 position = origin + direction * ((phase - 0.5f) * drift) + side * (Mathf.Sin(seed + age * 0.25f) * width * 0.06f);
                Color color = tint;
                color.a *= _fade * Mathf.Sin(phase * Mathf.PI) * 0.65f;
                _particles[_count++] = new ParticleSystem.Particle
                {
                    position = new Vector3(position.x, position.y, -0.025f),
                    startColor = color,
                    startSize3D = size,
                    rotation = rounded ? 0f : -Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg,
                    startLifetime = 1f,
                    remainingLifetime = 1f,
                    randomSeed = (uint)(seed + puff + 1)
                };
            }
        }
    }
}
