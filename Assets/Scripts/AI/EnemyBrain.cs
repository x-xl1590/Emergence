using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>视觉联系优先追逐；失联后执行可选巡逻，否则待机，不记忆隐藏的玩家位置。</summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorMotor2D), typeof(VisionLink))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        public enum State { Idle, Chase, Patrol }
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private VisionLink _vision;
        [Tooltip("可选：实现 IChaseTarget 的组件。留空沿用视觉联系；只替换目标来源，复用移动规则。")]
        [SerializeField] private MonoBehaviour _targetSource;
        private IChaseTarget _target;
        [Tooltip("可选。不配置则沿用原注视者失联待机的行为。")]
        [SerializeField] private PatrolRoute _patrol;
        [Tooltip("与目标保持的中心距离。使用接触攻击时应小于双方碰撞半径之和，才能真正接触玩家。")]
        [SerializeField, Min(0f)] private float _stopDistance = 0.65f;
        public State CurrentState { get; private set; }

        private void Awake()
        {
            if (_motor == null) _motor = GetComponent<ActorMotor2D>();
            if (_vision == null) _vision = GetComponent<VisionLink>();
            if (_patrol == null) _patrol = GetComponent<PatrolRoute>();
            _target = _targetSource != null ? _targetSource as IChaseTarget : _vision;
        }

        private void OnEnable()
        {
            if (_targetSource == null && _vision != null) _vision.Broken += StopChasing;
            if (_patrol != null) _patrol.ResetProgress();
            StopChasing();
        }

        private void OnDisable()
        {
            if (_targetSource == null && _vision != null) _vision.Broken -= StopChasing;
            StopChasing();
        }

        private void FixedUpdate()
        {
            // 先于 ActorMotor2D 生成本次物理步进的移动意图，避免旧意图多走一步。
            if (_motor == null || (_targetSource != null && !_targetSource.isActiveAndEnabled) ||
                _target == null || !_target.TryGetTarget(out Vector2 target))
            {
                StopChasing();
                if (_motor != null && _patrol != null && _patrol.TryGetOffset(transform.position, out Vector2 offset))
                {
                    CurrentState = State.Patrol;
                    // 接近点位时缩短本步位移，避免速度较高时反复越过目标。
                    float stepDistance = Mathf.Max(0.001f, _motor.MoveSpeed * Time.fixedDeltaTime);
                    _motor.SetMoveIntent(Vector2.ClampMagnitude(offset / stepDistance, 1f));
                }
                return;
            }
            CurrentState = State.Chase;
            Vector2 direction = target - (Vector2)transform.position;
            if (direction.sqrMagnitude <= _stopDistance * _stopDistance) _motor.Stop();
            else _motor.SetMoveIntent(direction.normalized);
        }

        private void StopChasing()
        {
            CurrentState = State.Idle;
            if (_motor != null) _motor.Stop();
        }
    }
}
