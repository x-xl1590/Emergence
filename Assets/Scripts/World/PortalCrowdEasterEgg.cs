using System.Collections.Generic;
using Perception.AI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>只观察出口拥挤情况并绘制金色涟漪，不参与传送、AI、碰撞或存档。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LevelEnd))]
    public sealed class PortalCrowdEasterEgg : MonoBehaviour
    {
        [SerializeField, Min(2)] private int _minimumEnemies = 5;
        [SerializeField, Min(0.1f)] private float _holdSeconds = 0.8f;
        [SerializeField, Min(0.1f)] private float _duration = 2f;
        private readonly List<Collider2D> _overlaps = new List<Collider2D>(32);
        private readonly HashSet<EnemyBrain> _enemies = new HashSet<EnemyBrain>();
        private LevelEnd _exit;
        private LineRenderer _ring;
        private Material _material;
        private WorldVisualGroup _world;
        private float _held, _elapsed;
        private bool _played;
        public bool HasPlayed => _played;

        private void Awake()
        {
            _exit = GetComponent<LevelEnd>();
            _world = FindObjectOfType<WorldVisualGroup>(true);
            var visual = new GameObject("Crowd Easter Egg Ripple");
            visual.transform.SetParent(transform, false);
            _ring = visual.AddComponent<LineRenderer>();
            _ring.enabled = false;
            _ring.useWorldSpace = true;
            _ring.loop = true;
            _ring.positionCount = 64;
            _ring.sortingOrder = 25;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) { enabled = false; return; }
            _material = new Material(shader);
            _ring.sharedMaterial = _material;
            if (_world != null) _world.Register(_ring);
            else _ring.forceRenderingOff = true;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || _exit == null || !_exit.isActiveAndEnabled || !_exit.Trigger.enabled) return;
            if (!_played)
            {
                _enemies.Clear();
                _exit.Trigger.OverlapCollider(new ContactFilter2D { useTriggers = false }, _overlaps);
                foreach (var overlap in _overlaps)
                {
                    var enemy = overlap.GetComponentInParent<EnemyBrain>();
                    if (enemy != null && enemy.isActiveAndEnabled && overlap.attachedRigidbody != null &&
                        overlap.attachedRigidbody.simulated) _enemies.Add(enemy);
                }
                // 持续聚集才触发，同一怪物多个碰撞体只计一次。
                _held = _enemies.Count >= _minimumEnemies ? _held + Time.deltaTime : 0f;
                if (_held < _holdSeconds) return;
                _played = true;
                _elapsed = 0f;
            }
            if (_elapsed >= _duration) { _ring.enabled = false; return; }
            _elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(_elapsed / _duration);
            float pulse = Mathf.Repeat(progress * 3f, 1f);
            var bounds = _exit.Trigger.bounds;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.y) * (1f + pulse * 1.2f);
            var color = new Color(1f, 0.82f, 0.3f, (1f - pulse) * (1f - progress));
            _ring.startColor = _ring.endColor = color;
            _ring.startWidth = _ring.endWidth = Mathf.Max(0.025f, radius * 0.035f);
            for (int i = 0; i < _ring.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / _ring.positionCount;
                _ring.SetPosition(i, bounds.center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
            _ring.enabled = true;
        }

        private void OnDisable()
        {
            _held = 0f;
            if (_ring != null) _ring.enabled = false;
        }

        private void OnDestroy()
        {
            if (_world != null) _world.Unregister(_ring);
            if (_material != null) Destroy(_material);
        }
    }
}
