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
        public float MoveSpeed => _moveSpeed;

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
            _moveIntent = isActiveAndEnabled ? Vector2.ClampMagnitude(direction, 1f) : Vector2.zero;
        }

        public void Stop()
        {
            _moveIntent = Vector2.zero;
            if (_body != null) _body.velocity = Vector2.zero;
        }

        /// <summary>演出交接时立即继承速度，之后继续由 FixedUpdate 驱动物理。</summary>
        public void BeginMoving(Vector2 direction)
        {
            SetMoveIntent(direction);
            if (_body != null) _body.velocity = _moveIntent * _moveSpeed;
        }

        private void FixedUpdate()
        {
            // velocity 已是每秒速度，不再乘 fixedDeltaTime；碰撞交由 Physics2D 解算。
            _body.velocity = _moveIntent * _moveSpeed;
        }

        private void OnDisable()
        {
            Stop();
        }
    }
}
