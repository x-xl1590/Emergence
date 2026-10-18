using Perception.Player;
using Perception.World;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>实体接触攻击；暂不依赖触觉或追逐状态，是否接受伤害由 Health 决定。</summary>
    [DisallowMultipleComponent]
    public sealed class ContactAttack : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _damage = 1;
        [Tooltip("保持现有怪物接触即死规则，不随玩家最大生命改为三点而改变。仍尊重受伤与复活保护。")]
        [SerializeField] private bool _instantKill = true;

        [Tooltip("仅选择死亡表现；不改变接触伤害或即死规则。雪鸮为 SnowGuard，原迷路陷阱为 SnowLost。")]
        [SerializeField] private Health.DamageSource _damageSource = Health.DamageSource.Other;

        private void OnCollisionEnter2D(Collision2D collision) => TryHit(collision);
        private void OnCollisionStay2D(Collision2D collision) => TryHit(collision);

        private void TryHit(Collision2D collision)
        {
            // Unity 可能向禁用的脚本发送物理消息，因此显式检查组件状态。
            if (!isActiveAndEnabled || collision.rigidbody == null) return;
            var target = collision.rigidbody;
            if (!target.TryGetComponent(out PlayerController player) || !player.isActiveAndEnabled) return;
            if (target.TryGetComponent(out Health health)) health.TryApplyDamage(_instantKill ? health.CurrentHealth : _damage, source: _damageSource);
        }
    }
}
