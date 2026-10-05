using Perception.Senses;
using Perception.World;
using UnityEngine;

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
            _health.TryApplyDamage(damage, _hitProtection);
            // 无敌期间仍挡下弹丸，但不重复扣血；虚化才允许弹丸继续检查后方。
            return true;
        }
    }
}
