using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>将物理解算后的真实位移转换为四方向 Idle/Walk 动画，不参与移动或显隐。</summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class FourDirectionAnimator : MonoBehaviour
    {
        public const string IsMovingParameter = "IsMoving";
        public const string FacingXParameter = "FacingX";
        public const string FacingYParameter = "FacingY";
        private static readonly int MovingHash = Animator.StringToHash(IsMovingParameter);
        private static readonly int FacingXHash = Animator.StringToHash(FacingXParameter);
        private static readonly int FacingYHash = Animator.StringToHash(FacingYParameter);

        [Tooltip("角色图片子节点上的 Animator；Controller 需提供 IsMoving、FacingX、FacingY 参数。")]
        [SerializeField] private Animator _animator;
        [SerializeField] private Rigidbody2D _body;
        [Tooltip("可选，停用移动组件时停步；这里只读取组件状态与速度，不修改移动意图。")]
        [SerializeField] private ActorMotor2D _motor;
        [Tooltip("可选，死亡时停步；没有生命组件的怪物也可以使用。")]
        [SerializeField] private Health _health;
        [Tooltip("玩家可选引用，用位移修订号排除传送和重生；怪物不需要此组件。")]
        [SerializeField] private PlayerRespawn _respawn;
        [Tooltip("低于该真实速度视为停步，避免物理接触的微小抖动触发行走。")]
        [SerializeField, Min(0f)] private float _minimumMoveSpeed = 0.02f;
        [Tooltip("没有玩家位移修订号时，单物理步的大跳变按传送处理，不切换行走或朝向。")]
        [SerializeField, Min(0.01f)] private float _teleportDistance = 0.75f;

        private Vector2 _previousPosition;
        private Vector2 _facingDirection = Vector2.down;
        private int _positionRevision;
        private bool _hasSample;

        public bool IsMoving { get; private set; }
        public float ActualSpeed { get; private set; }
        public Vector2 FacingDirection => _facingDirection;
        public Animator VisualAnimator => _animator;

        private void Reset() => CacheReferences();
        private void Awake() => CacheReferences();

        private void CacheReferences()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            if (_motor == null) _motor = GetComponent<ActorMotor2D>();
            if (_health == null) _health = GetComponent<Health>();
            if (_respawn == null) _respawn = GetComponent<PlayerRespawn>();
            if (_animator == null)
            {
                Transform visual = transform.Find("Character Sprite");
                if (visual != null) _animator = visual.GetComponent<Animator>();
            }
        }

        /// <summary>供场景接线与独立角色复用，Animator 保持使用受暂停影响的普通时间。</summary>
        public void Configure(Animator animator)
        {
            _animator = animator;
            CacheReferences();
            PrepareAnimator();
            ResetMotion();
        }

        private void OnEnable()
        {
            CacheReferences();
            if (_body == null || _animator == null)
            {
                Debug.LogError("FourDirectionAnimator 缺少刚体或角色子节点 Animator 引用。", this);
                enabled = false;
                return;
            }
            PrepareAnimator();
            if (_health != null)
            {
                _health.Died += ResetMotion;
                _health.Revived += ResetMotion;
            }
            ResetMotion();
        }

        private void PrepareAnimator()
        {
            if (_animator == null) return;
            _animator.applyRootMotion = false;
            _animator.updateMode = AnimatorUpdateMode.Normal;
            // 闭眼只关闭 SpriteRenderer；动画继续记朝向，重新睁眼无需重置状态机。
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Died -= ResetMotion;
                _health.Revived -= ResetMotion;
            }
            ResetMotion();
        }

        /// <summary>传送或外部复位后断开采样；保留停步时的最后朝向。</summary>
        public void ResetMotion()
        {
            _hasSample = _body != null;
            if (_body != null) _previousPosition = _body.position;
            _positionRevision = _respawn != null ? _respawn.PositionRevision : 0;
            ActualSpeed = 0f;
            IsMoving = false;
            ApplyParameters();
        }

        private void FixedUpdate()
        {
            if (Time.timeScale <= 0f || _body == null) return;
            int revision = _respawn != null ? _respawn.PositionRevision : 0;
            if (!_hasSample || revision != _positionRevision || !_body.simulated ||
                (_motor != null && !_motor.isActiveAndEnabled) || (_health != null && _health.IsDead))
            {
                ResetMotion();
                return;
            }

            // FixedUpdate 读取的是上一物理步的已解算位置；不读按键或尚未解算的目标速度。
            // 因此顶墙会 Idle，渲染帧多于物理帧时也不会在 Walk/Idle 之间闪烁。
            Vector2 position = _body.position;
            Vector2 movement = position - _previousPosition;
            _previousPosition = position;
            float distance = movement.magnitude;
            float expectedStep = _motor != null ? _motor.MoveSpeed * Time.fixedDeltaTime : 0f;
            if (distance > Mathf.Max(_teleportDistance, expectedStep * 3f))
            {
                ResetMotion();
                return;
            }

            ActualSpeed = distance / Mathf.Max(0.0001f, Time.fixedDeltaTime);
            IsMoving = ActualSpeed > _minimumMoveSpeed;
            if (IsMoving)
            {
                // 斜向只选一个主方向；两轴相同时保留上一方向，减少对角输入造成的翻面。
                float horizontal = Mathf.Abs(movement.x);
                float vertical = Mathf.Abs(movement.y);
                bool useHorizontal = horizontal > vertical ||
                    (Mathf.Approximately(horizontal, vertical) && _facingDirection.x != 0f);
                _facingDirection = useHorizontal
                    ? new Vector2(Mathf.Sign(movement.x), 0f)
                    : new Vector2(0f, Mathf.Sign(movement.y));
            }
            ApplyParameters();
        }

        private void ApplyParameters()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.SetBool(MovingHash, IsMoving);
            _animator.SetFloat(FacingXHash, _facingDirection.x);
            _animator.SetFloat(FacingYHash, _facingDirection.y);
        }

        private void OnValidate()
        {
            _minimumMoveSpeed = Mathf.Max(0f, _minimumMoveSpeed);
            _teleportDistance = Mathf.Max(0.01f, _teleportDistance);
        }
    }
}
