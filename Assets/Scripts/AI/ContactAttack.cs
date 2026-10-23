using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>接触伤害及可选的视觉实体许可；只忽略玩家碰撞对，伤害仍由 Health 决定。</summary>
    [DefaultExecutionOrder(-150)]
    [DisallowMultipleComponent]
    public sealed class ContactAttack : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _damage = 1;
        [Tooltip("保持现有怪物接触即死规则，不随玩家最大生命改为三点而改变。仍尊重受伤与复活保护。")]
        [SerializeField] private bool _instantKill = true;
        [Tooltip("普通视觉怪物勾选：无视觉时玩家可穿过且不受伤。固定陷阱不勾选；石天使使用独立攻击逻辑。需要同对象的 VisionLink 指向玩家。")]
        [SerializeField] private bool _requiresVision;
        [Tooltip("只选择死亡文案；不改变本地视觉碰撞许可。雪鸮为 SnowGuard，迷路陷阱为 SnowLost。")]
        [SerializeField] private Health.DamageSource _damageSource = Health.DamageSource.Other;
        private VisionLink _vision;
        private VisionSensor _observer;
        private PlayerController _player;
        private Health _health;
        private Collider2D[] _colliders;
        private Collider2D[] _playerColliders;
        private readonly HashSet<(Collider2D enemy, Collider2D player)> _ignored = new HashSet<(Collider2D, Collider2D)>();

        private void Awake()
        {
            _vision = GetComponent<VisionLink>();
            _colliders = GetComponentsInChildren<Collider2D>(true);
        }

        private void OnEnable() => RefreshCollision();
        private void FixedUpdate() => RefreshCollision();
        private void OnDisable() => RestoreCollision();

        private void RefreshCollision()
        {
            if (!_requiresVision) { if (_ignored.Count > 0) RestoreCollision(); return; }
            var observer = _vision != null ? _vision.Observer : null;
            if (observer != _observer)
            {
                RestoreCollision();
                _observer = observer;
                _player = observer != null ? observer.GetComponent<PlayerController>() : null;
                _health = observer != null ? observer.GetComponent<Health>() : null;
                _playerColliders = observer != null ? observer.GetComponentsInChildren<Collider2D>(true) : null;
            }
            if (_observer == null || _playerColliders == null || _colliders == null) return;
            bool tangible = _observer.HasVision;
            bool overlap = false;
            foreach (var enemy in _colliders)
            foreach (var player in _playerColliders)
            {
                if (!Usable(enemy) || !Usable(player)) continue;
                var pair = (enemy, player);
                if (!tangible)
                {
                    if (!Physics2D.GetIgnoreCollision(enemy, player))
                    {
                        Physics2D.IgnoreCollision(enemy, player, true);
                        _ignored.Add(pair);
                    }
                }
                else if (_ignored.Contains(pair))
                {
                    // 重叠时开眼立即结算接触伤害，但分离前不恢复解算，避免把玩家弹飞。
                    if (enemy.Distance(player).isOverlapped)
                    {
                        if (!Physics2D.GetIgnoreCollision(enemy, player)) Physics2D.IgnoreCollision(enemy, player, true);
                        overlap = true;
                    }
                    else
                    {
                        Physics2D.IgnoreCollision(enemy, player, false);
                        _ignored.Remove(pair);
                    }
                }
            }
            // 放到循环外：死亡事件可能禁用组件或传送玩家，不能在遍历中重入清理。
            if (overlap && _player != null && _player.isActiveAndEnabled) ApplyDamage(_health);
        }

        private void RestoreCollision()
        {
            foreach (var pair in _ignored)
                if (pair.enemy != null && pair.player != null)
                    Physics2D.IgnoreCollision(pair.enemy, pair.player, false);
            _ignored.Clear();
        }

        private static bool Usable(Collider2D collider) => collider != null && collider.enabled && !collider.isTrigger &&
            collider.gameObject.activeInHierarchy && (collider.attachedRigidbody == null || collider.attachedRigidbody.simulated);

        private void OnCollisionEnter2D(Collision2D collision) => TryHit(collision);
        private void OnCollisionStay2D(Collision2D collision) => TryHit(collision);

        private void TryHit(Collision2D collision)
        {
            // Unity 可能向禁用的脚本发送物理消息，因此显式检查组件状态。
            if (!isActiveAndEnabled || collision.rigidbody == null) return;
            var target = collision.rigidbody;
            if (!target.TryGetComponent(out PlayerController player) || !player.isActiveAndEnabled) return;
            if (_requiresVision && (_vision == null || _vision.Observer == null || !_vision.Observer.HasVision)) return;
            if (target.TryGetComponent(out Health health)) ApplyDamage(health);
        }

        private void ApplyDamage(Health health)
        {
            if (health != null) health.TryApplyDamage(_instantKill ? health.CurrentHealth : _damage, source: _damageSource);
        }
    }
}
