using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>矩形内无视觉时唤醒，离区才失活；提供目标和伤害规则，不执行移动或播放声音。</summary>
    [DefaultExecutionOrder(-110)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorMotor2D), typeof(VisionLink))]
    public sealed class DarknessWatcher : MonoBehaviour, IChaseTarget
    {
        [Tooltip("固定在场景中的矩形 Trigger，不要放在移动怪物下。以玩家中心是否在矩形内判定。")]
        [SerializeField] private BoxCollider2D _activityArea;
        [Tooltip("拖入玩家的 VisionSensor，致死范围沿用其 Range，忽略墙体遮挡。")]
        [SerializeField] private VisionSensor _observer;
        private PlayerController _player;
        private Health _health;
        private ActorMotor2D _motor;
        private Rigidbody2D _body;
        private Vector3 _initialPosition;
        private Quaternion _initialRotation;
        public bool IsActivated { get; private set; }
        public event Action<bool> ActivationChanged;

        private void Awake()
        {
            _motor = GetComponent<ActorMotor2D>();
            _body = GetComponent<Rigidbody2D>();
            _initialPosition = transform.position;
            _initialRotation = transform.rotation;
        }

        private void OnEnable()
        {
            if (_observer == null || _activityArea == null)
            {
                Debug.LogError("DarknessWatcher 需要玩家 Observer 和独立的矩形 Activity Area。", this);
                enabled = false;
                return;
            }
            _player = _observer.GetComponent<PlayerController>();
            _health = _observer.GetComponent<Health>();
            GetComponent<VisionLink>().Bind(_observer);
            _observer.VisionStateChanged += OnVisionChanged;
            if (_health != null) _health.Died += ResetAfterDeath;
        }

        private void OnDisable()
        {
            if (_observer != null) _observer.VisionStateChanged -= OnVisionChanged;
            if (_health != null) _health.Died -= ResetAfterDeath;
            SetActivated(false);
            if (_motor != null) _motor.Stop();
        }

        private void Update() => Evaluate();
        private void OnVisionChanged(bool visible) => Evaluate();

        private void Evaluate()
        {
            if (!isActiveAndEnabled || Time.timeScale <= 0f) return;
            if (_observer == null || !_observer.isActiveAndEnabled || _player == null || !_player.isActiveAndEnabled ||
                _health == null || _health.IsDead || _activityArea == null || !_activityArea.isActiveAndEnabled ||
                !_activityArea.OverlapPoint(_observer.transform.position))
            {
                SetActivated(false);
                return;
            }
            if (!_observer.HasVision) SetActivated(true);
            // 开启视觉不会清除激活状态；只有进入玩家视觉距离才致死，墙体不遮挡。
            if (IsActivated && _observer.CanSee(transform, true))
                _health.TryApplyDamage(_health.CurrentHealth, source: Health.DamageSource.StoneAngel);
        }

        private void SetActivated(bool value)
        {
            if (IsActivated == value) return;
            IsActivated = value;
            if (!value && _motor != null) _motor.Stop();
            ActivationChanged?.Invoke(value);
        }

        public bool TryGetTarget(out Vector2 position)
        {
            Evaluate();
            position = _observer != null ? (Vector2)_observer.transform.position : Vector2.zero;
            return isActiveAndEnabled && IsActivated;
        }

        private void OnCollisionEnter2D(Collision2D collision) => TryContactDamage(collision);
        private void OnCollisionStay2D(Collision2D collision) => TryContactDamage(collision);

        private void TryContactDamage(Collision2D collision)
        {
            if (!isActiveAndEnabled || _observer == null || collision.rigidbody == null ||
                collision.rigidbody.transform != _observer.transform) return;
            // 每次接触重新检查区域与感官，避免离区后收到旧物理消息仍然致死。
            Evaluate();
            if (IsActivated && !_observer.HasVision && _health != null && !_health.IsDead)
                _health.TryApplyDamage(_health.CurrentHealth, source: Health.DamageSource.StoneAngel);
        }

        private void ResetAfterDeath()
        {
            SetActivated(false);
            _motor.Stop();
            _body.velocity = Vector2.zero;
            _body.angularVelocity = 0f;
            _body.position = _initialPosition;
            _body.rotation = _initialRotation.eulerAngles.z;
            transform.SetPositionAndRotation(_initialPosition, _initialRotation);
        }
    }
}
