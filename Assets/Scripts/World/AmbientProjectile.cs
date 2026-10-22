using System.Collections.Generic;
using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>直线移动并扫掠整段路径；自身不带碰撞体，避免给场景施加物理推力。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AmbientProjectileVisual))]
    public sealed class AmbientProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.005f)] private float _hitRadius = 0.05f;
        [SerializeField, Min(1)] private int _damage = 1;
        [SerializeField] private LayerMask _hitLayers = ~0;
        [Tooltip("没有统一环境碰撞组件时的备用规则：只检测玩家与 PushableBox。场景统一开关存在时以统一开关为准。")]
        [SerializeField] private bool _onlyPlayerAndBoxes;
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(16);
        private readonly List<Collider2D> _overlaps = new List<Collider2D>(8);
        private AmbientProjectileVisual _visual;
        private ProjectileEnvironmentCollision _environmentCollision;
        private Vector2 _velocity;
        private float _remaining;
        private bool _initialized;
        private bool _isRain;
        public bool IsRain => _isRain;
        private bool _hasFlightBounds;
        private Rect _flightBounds;
        public bool IsFlying { get; private set; }
        public Vector2 Velocity => _velocity;

        public void SetFlightBounds(Rect bounds) { _flightBounds = bounds; _hasFlightBounds = true; }

        public void Launch(Vector2 velocity, float lifetime, WorldVisualGroup group, Sprite sprite,
            Color tint, float scale, float spin, bool isRain = false)
        {
            _visual = GetComponent<AmbientProjectileVisual>();
            // 生成时只取一次引用；碰撞时读取开关当前值，因此在场弹丸也能立即响应。
            _environmentCollision = group != null ? group.GetComponent<ProjectileEnvironmentCollision>() : null;
            _velocity = velocity;
            _isRain = isRain;
            _remaining = Mathf.Max(0.02f, lifetime);
            _initialized = true;
            IsFlying = true;
            _visual.Begin(group, sprite, tint, scale, spin);
        }

        private void FixedUpdate()
        {
            if (!_initialized || !IsFlying) return;
            float step = Mathf.Min(Time.fixedDeltaTime, _remaining);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_hitLayers);
            Vector2 origin = transform.position;
            // 单独处理生成在物体内部或物体移动到弹丸上的情况，不依赖全局 queriesStartInColliders。
            Physics2D.OverlapCircle(origin, _hitRadius, filter, _overlaps);
            foreach (var collider in _overlaps)
                if (TryImpact(collider, origin)) return;
            float distance = _velocity.magnitude * step;
            if (distance > 0f)
            {
                Physics2D.CircleCast(origin, _hitRadius, _velocity.normalized, filter, _hits, distance);
                _hits.Sort(CompareDistance);
                foreach (var hit in _hits)
                {
                    if (hit.collider == null) continue;
                    Vector2 center = origin + _velocity.normalized * Mathf.Clamp(hit.distance, 0f, distance);
                    if (TryImpact(hit.collider, center)) return;
                }
            }
            Vector2 next = origin + _velocity * step;
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            _remaining -= step;
            if (_remaining <= 0f || (_hasFlightBounds && !_flightBounds.Contains(next)))
            { IsFlying = false; _visual.Finish(false); Destroy(gameObject); }
        }

        private bool TryImpact(Collider2D collider, Vector2 center)
        {
            var player = collider.GetComponentInParent<PlayerController>();
            if (player == null && collider.GetComponentInParent<PushableBox>() == null)
            {
                bool blocks = _environmentCollision != null
                    ? _environmentCollision.EnvironmentBlocksProjectiles : !_onlyPlayerAndBoxes;
                if (!blocks) return false;
            }
            bool scatter = player == null;
            if (player != null)
            {
                var receiver = player.GetComponent<TouchDamageReceiver>();
                if (receiver == null || !receiver.ReceiveProjectile(_damage, _isRain)) return false;
            }
            // 跳过玩家后仍继续查询同一段路径，箱子、墙和关闭的门依旧能挡住。
            transform.position = new Vector3(center.x, center.y, transform.position.z);
            IsFlying = false;
            if (scatter) Destroy(gameObject, _visual.BreakApart());
            else { _visual.Finish(true); Destroy(gameObject); }
            return true;
        }
        private static int CompareDistance(RaycastHit2D a, RaycastHit2D b) => a.distance.CompareTo(b.distance);
    }
}
