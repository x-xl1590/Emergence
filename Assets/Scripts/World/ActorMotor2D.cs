using UnityEngine;

namespace Perception.World
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class ActorMotor2D : MonoBehaviour
    {
        [Tooltip("最大移动速度，单位为世界单位每秒。移动意图长度限制为 1，避免斜向加速。")]
        [SerializeField, Min(0f)] private float _moveSpeed = 4f;

        private Rigidbody2D _body;
        private Vector2 _moveIntent;
        private float _speedMultiplier = 1f;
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
        }
    }
}
