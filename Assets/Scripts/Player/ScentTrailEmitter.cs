using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>按实际移动距离留下气味；不读取嗅觉开关，不在原地持续堆积。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class ScentTrailEmitter : MonoBehaviour
    {
        [SerializeField] private ScentTrail _trail;
        [SerializeField, Min(0.03f)] private float _spacing = 0.18f;
        [Tooltip("单帧位移超过此值视为位置跳变，不跨过这段距离生成轨迹；正式传送另有显式断线。")]
        [SerializeField, Min(0.1f)] private float _maxSegmentDistance = 2f;
        private Rigidbody2D _body;
        private Health _health;
        private PlayerController _player;
        private Vector2 _previous;
        private float _remainingDistance;
        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            _player = GetComponent<PlayerController>();
        }
        private void OnEnable()
        {
            BreakTrail();
            if (_health != null) _health.Revived += BreakTrail;
        }
        private void OnDisable() { if (_health != null) _health.Revived -= BreakTrail; }

        public void BreakTrail()
        {
            _previous = _body != null ? _body.position : (Vector2)transform.position;
            _remainingDistance = 0f;
        }
        private void LateUpdate()
        {
            if (_body == null || !_body.simulated || (_health != null && _health.IsDead) ||
                (_player != null && !_player.isActiveAndEnabled) || _trail == null || !_trail.isActiveAndEnabled)
            { BreakTrail(); return; }
            Vector2 current = _body.position;
            Vector2 delta = current - _previous;
            float distance = delta.magnitude;
            if (distance > _maxSegmentDistance) { BreakTrail(); return; }
            if (distance < 0.00001f) return;
            Vector2 direction = delta / distance;
            float spacing = Mathf.Max(0.03f, _spacing);
            float next = Mathf.Max(0f, spacing - _remainingDistance);
            for (; next <= distance; next += spacing)
                _trail.Record(_previous + direction * next, direction);
            _remainingDistance = Mathf.Repeat(_remainingDistance + distance, spacing);
            _previous = current;
        }
    }
}
