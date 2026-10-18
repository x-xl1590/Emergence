using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>读取物理步之间的实际位移，只更新动画，不驱动物理或管理感官显隐。</summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class PlayerWalkAnimator : MonoBehaviour
    {
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private Animator _animator;
        [Tooltip("场景 Level Flow 上的重生组件，用于排除同场景传送和重生的位移。")]
        [SerializeField] private PlayerRespawn _respawn;
        [Tooltip("相对素材 5 FPS 的播放倍率，不改变玩家移动速度。")]
        [SerializeField, Min(0.01f)] private float _playbackSpeed = 1f;
        private static readonly int DirectionId = Animator.StringToHash("Direction");
        private static readonly int WalkingId = Animator.StringToHash("Walking");
        private int _direction; // 0 正面/下，1 背面/上，2 左，3 右。
        private Rigidbody2D _body;
        private Health _health;
        private Vector2 _previousPosition;
        private Vector2 _displacement;
        private int _positionRevision;

        private void Awake()
        {
            if (_motor == null) _motor = GetComponent<ActorMotor2D>();
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            if (_motor == null || _body == null || _animator == null || _animator.runtimeAnimatorController == null)
            {
                Debug.LogError("PlayerWalkAnimator 需要移动组件和已配置 Controller 的 Animator。", this);
                enabled = false;
            }
        }
        private void OnEnable()
        {
            _previousPosition = _body != null ? _body.position : (Vector2)transform.position;
            _positionRevision = _respawn != null ? _respawn.PositionRevision : 0;
            _displacement = Vector2.zero;
        }

        private void FixedUpdate()
        {
            if (_body == null) return;
            // 本次物理模拟前读取上一步已解算的位置，避免把顶墙时仍存在的输入速度误判为行走。
            int revision = _respawn != null ? _respawn.PositionRevision : 0;
            Vector2 delta = _body.position - _previousPosition;
            float teleportDistance = Mathf.Max(1f, _motor.MoveSpeed * Time.fixedDeltaTime * 4f);
            _displacement = revision == _positionRevision && delta.sqrMagnitude < teleportDistance * teleportDistance
                ? delta : Vector2.zero;
            _previousPosition = _body.position;
            _positionRevision = revision;
        }
        private void Update()
        {
            // 使用缩放时间的 Animator 随世界暂停，保持当前帧，不在暂停时跳回站立帧。
            if (Time.timeScale <= 0f) return;
            Vector2 intent = _motor.isActiveAndEnabled && _body.simulated &&
                (_health == null || !_health.IsDead) &&
                (_respawn == null || _positionRevision == _respawn.PositionRevision) ? _displacement : Vector2.zero;
            float minimumStep = 0.02f * Time.fixedDeltaTime;
            bool walking = intent.sqrMagnitude > minimumStep * minimumStep;
            if (walking)
            {
                float x = Mathf.Abs(intent.x), y = Mathf.Abs(intent.y);
                if (!Mathf.Approximately(x, y)) _direction = x > y ? (intent.x > 0 ? 3 : 2) : (intent.y > 0 ? 1 : 0);
            }
            // 沿用现有四方向素材，疾跑时加快步频；站立/顶墙仍由真实位移判定。
            _animator.speed = Mathf.Max(0.01f, _playbackSpeed) * (walking ? _motor.SpeedMultiplier : 1f);
            _animator.SetInteger(DirectionId, _direction);
            _animator.SetBool(WalkingId, walking);
        }
    }
}
