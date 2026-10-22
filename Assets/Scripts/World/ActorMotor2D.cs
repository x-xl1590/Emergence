using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class ActorMotor2D : MonoBehaviour
    {
        [Tooltip("最大移动速度，单位为世界单位每秒。移动意图长度限制为 1，避免斜向加速。")]
        [SerializeField, Min(0f)] private float _moveSpeed = 4f;
        [Tooltip("启用后仅为此角色创建零摩擦运行时材质，避免向墙挤压时抵消沿墙移动；不改变速度、弹性、碰撞或正面推箱。")]
        [SerializeField] private bool _preventWallSticking = true;

        private Rigidbody2D _body;
        private Vector2 _moveIntent;
        private float _speedMultiplier = 1f;
        private PhysicsMaterial2D _originalBodyMaterial;
        private PhysicsMaterial2D _movementMaterial;
        private readonly List<ColliderMaterialOverride> _colliderMaterials = new List<ColliderMaterialOverride>();

        private struct ColliderMaterialOverride
        {
            public Collider2D Collider;
            public PhysicsMaterial2D Original;
            public PhysicsMaterial2D Runtime;
        }
        public float MoveSpeed => _moveSpeed;
        public float SpeedMultiplier => _speedMultiplier;
        public float EffectiveMoveSpeed => _moveSpeed * _speedMultiplier;
        public Vector2 MoveIntent => _moveIntent;
        public Vector2 FacingDirection { get; private set; } = Vector2.up;

        private void Reset()
        {
            var body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            if (_body.bodyType != RigidbodyType2D.Dynamic)
            {
                Debug.LogError("ActorMotor2D 需要 Dynamic Rigidbody2D，才能参与实体碰撞与推箱。", this);
                enabled = false;
                return;
            }
            _body.gravityScale = 0f;
            _body.freezeRotation = true;
        }

        private void OnEnable()
        {
            if (_body == null || _body.bodyType != RigidbodyType2D.Dynamic || !_preventWallSticking) return;
            // 默认材质也有摩擦。速度驱动持续顶墙会产生法向冲量，摩擦会吃掉沿墙速度。
            // 只覆盖角色端；不投影/归一化速度，保留摇杆小幅输入、疾跑和推箱的法向作用力。
            _originalBodyMaterial = _body.sharedMaterial;
            _movementMaterial = CreateMovementMaterial(_originalBodyMaterial);
            _body.sharedMaterial = _movementMaterial;

            // Collider 自己的材质优先于 Rigidbody；子刚体、Trigger 和共用资产不作修改。
            foreach (var collider in GetComponentsInChildren<Collider2D>(true))
            {
                if (collider.attachedRigidbody != _body || collider.isTrigger || collider.sharedMaterial == null) continue;
                var entry = new ColliderMaterialOverride
                {
                    Collider = collider,
                    Original = collider.sharedMaterial,
                    Runtime = CreateMovementMaterial(collider.sharedMaterial)
                };
                _colliderMaterials.Add(entry);
                collider.sharedMaterial = entry.Runtime;
            }
        }

        private static PhysicsMaterial2D CreateMovementMaterial(PhysicsMaterial2D original)
        {
            // 当前项目未指定全局物理材质，空引用沿用 Unity 默认零弹性。
            var material = original != null ? Instantiate(original) : new PhysicsMaterial2D();
            material.name = "Actor Movement (Runtime)";
            material.hideFlags = HideFlags.HideAndDontSave;
            material.friction = 0f;
            return material;
        }

        private void RestoreMaterials()
        {
            foreach (var entry in _colliderMaterials)
            {
                if (entry.Collider != null && entry.Collider.sharedMaterial == entry.Runtime)
                    entry.Collider.sharedMaterial = entry.Original;
                Destroy(entry.Runtime);
            }
            _colliderMaterials.Clear();
            if (_movementMaterial == null) return;
            if (_body != null && _body.sharedMaterial == _movementMaterial)
                _body.sharedMaterial = _originalBodyMaterial;
            Destroy(_movementMaterial);
            _movementMaterial = null;
            _originalBodyMaterial = null;
        }

        public void SetMoveIntent(Vector2 direction)
        {
            SetMoveIntent(direction, 1f);
        }

        /// <summary>倍率属于本次移动命令；旧调用始终使用原速度，不改变怪物或自动演出。</summary>
        public void SetMoveIntent(Vector2 direction, float speedMultiplier)
        {
            _moveIntent = isActiveAndEnabled ? Vector2.ClampMagnitude(direction, 1f) : Vector2.zero;
            _speedMultiplier = isActiveAndEnabled ? Mathf.Max(0f, speedMultiplier) : 1f;
            Face(_moveIntent);
        }

        /// <summary>保留最后一次非零朝向；停止、碰墙或暂停不改变朝向。</summary>
        public void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f) FacingDirection = direction.normalized;
        }

        public void Stop()
        {
            _moveIntent = Vector2.zero;
            _speedMultiplier = 1f;
            if (_body != null) _body.velocity = Vector2.zero;
        }

        /// <summary>演出交接时立即继承速度，之后继续由 FixedUpdate 驱动物理。</summary>
        public void BeginMoving(Vector2 direction)
        {
            SetMoveIntent(direction);
            if (_body != null) _body.velocity = _moveIntent * EffectiveMoveSpeed;
        }

        private void FixedUpdate()
        {
            // velocity 已是每秒速度，不再乘 fixedDeltaTime；碰撞交由 Physics2D 解算。
            _body.velocity = _moveIntent * EffectiveMoveSpeed;
        }

        private void OnDisable()
        {
            Stop();
            RestoreMaterials();
        }
    }
}
