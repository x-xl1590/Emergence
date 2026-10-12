using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>实体箱子及受控短推；不读取玩家感官，短推之外仍由普通物理解算推动。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class PushableBox : MonoBehaviour
    {
        private static readonly List<PushableBox> Boxes = new List<PushableBox>();
        public static IReadOnlyList<PushableBox> Active => Boxes;
        public static event Action RegistryChanged;
        public Collider2D[] Colliders { get; private set; }
        [SerializeField] private WorldVisualGroup _worldVisuals;
        private Renderer[] _renderers;
        [Tooltip("主动短推时与实体障碍保留的安全间隙，避免挤入墙体。")]
        [SerializeField, Min(0.001f)] private float _pushSkin = 0.01f;
        [Tooltip("箱内挤出时，从箱子边缘探测周围墙、门和其他实体的距离。")]
        [SerializeField, Min(0.01f)] private float _escapeProbeDistance = 0.75f;
        private const int EscapeDirections = 16;
        private readonly float[] _escapeClearances = new float[EscapeDirections];
        private Rigidbody2D _body;
        private readonly List<RaycastHit2D> _pushHits = new List<RaycastHit2D>(16);
        private Vector2 _pushDirection, _lastPushPosition;
        private float _pushSpeed, _pushRemaining;
        public bool IsPushing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { Boxes.Clear(); RegistryChanged = null; }

        private void Reset()
        {
            var body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.mass = 2f;
            body.drag = 8f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void Awake()
        {
            var body = GetComponent<Rigidbody2D>();
            _body = body;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            Colliders = GetComponentsInChildren<Collider2D>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (_worldVisuals == null) _worldVisuals = GetComponentInParent<WorldVisualGroup>();
        }
        private void OnEnable()
        {
            Boxes.Add(this);
            foreach (var item in _renderers)
                if (_worldVisuals != null) _worldVisuals.Register(item);
                else item.forceRenderingOff = true;
            RegistryChanged?.Invoke();
        }
        private void OnDisable()
        {
            StopPush();
            Boxes.Remove(this);
            if (_worldVisuals != null) foreach (var item in _renderers) _worldVisuals.Unregister(item);
            RegistryChanged?.Invoke();
        }

        /// <summary>发起一次不累加的短推；调用方负责先处理与发起者的重叠碰撞配对。</summary>
        public bool TryPush(Vector2 direction, float speed, float distance)
        {
            if (!isActiveAndEnabled || IsPushing || _body == null || !_body.simulated ||
                _body.bodyType != RigidbodyType2D.Dynamic || direction.sqrMagnitude < 0.0001f || speed <= 0f || distance <= 0f) return false;
            _pushDirection = direction.normalized;
            _pushSpeed = speed;
            _pushRemaining = distance;
            _lastPushPosition = _body.position;
            IsPushing = true;
            return true;
        }

        /// <summary>先识别周围实体，向远离障碍且有空间的方向短推；空地沿调用方朝向。</summary>
        public bool TryPushAwayFromObstacles(Vector2 fallbackDirection, float speed, float distance)
        {
            if (!isActiveAndEnabled || IsPushing || _body == null || !_body.simulated ||
                _body.bodyType != RigidbodyType2D.Dynamic || speed <= 0f || distance <= 0f) return false;
            Vector2 fallback = fallbackDirection.sqrMagnitude > 0.0001f ? fallbackDirection.normalized : Vector2.up;
            float probe = Mathf.Max(_escapeProbeDistance, _pushSkin * 2f);
            Vector2 away = Vector2.zero;
            // 只在触发时扫描，按障碍远近累加逃离方向，不依赖墙体名称或指定 Layer。
            for (int i = 0; i < EscapeDirections; i++)
            {
                Vector2 direction = EscapeDirection(i);
                float clearance = GetPushClearance(direction, probe);
                _escapeClearances[i] = clearance;
                away -= direction * (1f - clearance / probe);
            }
            Vector2 preferred = away.sqrMagnitude > 0.0001f ? away.normalized : fallback;
            Vector2 bestDirection = preferred;
            float bestScore = EscapeScore(preferred, preferred, fallback, GetPushClearance(preferred, probe), probe, distance);
            for (int i = 0; i < EscapeDirections; i++)
            {
                Vector2 direction = EscapeDirection(i);
                float score = EscapeScore(direction, preferred, fallback, _escapeClearances[i], probe, distance);
                if (score <= bestScore) continue;
                bestScore = score;
                bestDirection = direction;
            }
            // 没有任何可移动空间时不强行解算穿透，玩家仍可从箱内走出。
            return !float.IsNegativeInfinity(bestScore) && TryPush(bestDirection, speed, distance);
        }

        private static Vector2 EscapeDirection(int index)
        {
            float angle = index * (Mathf.PI * 2f / EscapeDirections);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static float EscapeScore(Vector2 direction, Vector2 preferred, Vector2 fallback,
            float clearance, float probe, float distance)
        {
            if (clearance <= 0.001f) return float.NegativeInfinity;
            return 2f * Mathf.Clamp01(clearance / Mathf.Min(probe, distance)) +
                Vector2.Dot(direction, preferred) + 0.01f * Vector2.Dot(direction, fallback);
        }

        private void FixedUpdate()
        {
            if (!IsPushing) return;
            if (!_body.simulated || _body.bodyType != RigidbodyType2D.Dynamic) { StopPush(); return; }
            // 根据物理实际位移扣除距离，暂停不消耗，碰撞或阻尼不会积攒额外冲量。
            _pushRemaining -= Vector2.Distance(_body.position, _lastPushPosition);
            _lastPushPosition = _body.position;
            float step = Mathf.Min(_pushRemaining, _pushSpeed * Time.fixedDeltaTime);
            if (step <= 0.001f) { StopPush(); return; }
            float allowed = GetPushClearance(_pushDirection, step);
            if (allowed <= 0.001f) { StopPush(); return; }
            // 用 Dynamic 刚体速度交给物理步执行，不瞬移，也不恢复仍与玩家重叠的碰撞。
            _body.velocity = _pushDirection * (allowed / Time.fixedDeltaTime);
            _body.angularVelocity = 0f;
        }

        private float GetPushClearance(Vector2 direction, float distance)
        {
            float allowed = distance;
            foreach (var collider in Colliders)
            {
                if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy ||
                    collider.attachedRigidbody != _body) continue;
                var filter = new ContactFilter2D { useTriggers = false };
                filter.SetLayerMask(Physics2D.GetLayerCollisionMask(collider.gameObject.layer));
                collider.Cast(direction, filter, _pushHits, distance + _pushSkin);
                foreach (var hit in _pushHits)
                {
                    if (hit.collider == null || hit.rigidbody == _body || Physics2D.GetIgnoreCollision(collider, hit.collider)) continue;
                    // 靠墙向外或沿墙移动不应被反方向接触阻止。
                    if (Vector2.Dot(hit.normal, direction) >= -0.001f) continue;
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - _pushSkin));
                }
            }
            return allowed;
        }

        private void StopPush()
        {
            if (IsPushing && _body != null) _body.velocity = Vector2.zero;
            IsPushing = false;
            _pushRemaining = 0f;
        }
    }
}
