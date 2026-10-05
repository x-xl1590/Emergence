using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>首版注视者决策：有效视觉联系时直线追逐，失去联系即停止，不记忆隐藏位置。</summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorMotor2D), typeof(VisionLink))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        public enum State { Idle, Chase }
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private VisionLink _vision;
        [Tooltip("与目标保持的中心距离。使用接触攻击时应小于双方碰撞半径之和，才能真正接触玩家。")]
        [SerializeField, Min(0f)] private float _stopDistance = 0.65f;
        public State CurrentState { get; private set; }

        private void Awake()
        {
            if (_motor == null) _motor = GetComponent<ActorMotor2D>();
            if (_vision == null) _vision = GetComponent<VisionLink>();
        }

        private void OnEnable()
        {
            if (_vision != null) _vision.Broken += StopChasing;
            StopChasing();
        }

        private void OnDisable()
        {
            if (_vision != null) _vision.Broken -= StopChasing;
            StopChasing();
        }

        private void FixedUpdate()
        {
            // 先于 ActorMotor2D 生成本次物理步进的移动意图，避免旧意图多走一步。
            if (_motor == null || _vision == null || !_vision.TryGetTarget(out Vector2 target))
            {
                StopChasing();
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
