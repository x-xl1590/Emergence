using Perception.Senses;
using Perception.World;
using UnityEngine;
using System;

namespace Perception.Player
{
    /// <summary>触觉危险的受击许可。怪物接触攻击沿用独立规则，不经过本组件。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(SenseController), typeof(PlayerController))]
    public sealed class TouchDamageReceiver : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _hitProtection = 0.5f;
        private Health _health;
        private SenseController _senses;
        private PlayerController _player;
        /// <summary>只报告实际扣血的弹幕命中；无敌挡弹和触觉虚化不报告。</summary>
        public event Action<bool> ProjectileDamageApplied;
        public bool IsTangible => isActiveAndEnabled && _player.isActiveAndEnabled && !_health.IsDead &&
            _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Touch);

        private void Awake()
        {
            _health = GetComponent<Health>();
            _senses = GetComponent<SenseController>();
            _player = GetComponent<PlayerController>();
        }
        public bool ReceiveProjectile(int damage)
        {
            if (!IsTangible) return false;
            if (_health.TryApplyDamage(damage, _hitProtection, Health.DamageSource.Projectile))
                ProjectileDamageApplied?.Invoke(_health.IsDead);
            // 无敌期间仍挡下弹丸，但不重复扣血；虚化才允许弹丸继续检查后方。
            return true;
        }
    }
}
