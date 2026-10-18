using System;
using UnityEngine;

namespace Perception.World
{
    /// <summary>通用生命状态；只处理伤害、死亡与复活，不决定重生位置或场景流程。</summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour
    {
        public enum DamageSource { Other, Projectile, StoneAngel, SnowGuard, SnowLost }
        [SerializeField, Min(1)] private int _maxHealth = 1;
        private int _currentHealth;
        private bool _initialized;
        private float _protectedUntil;
        public event Action Died;
        public event Action Revived;
        /// <summary>仅实际扣血后通知，先于死亡流程关闭感官；不报告无敌挡弹或主动重试。</summary>
        public event Action<int, DamageSource> Damaged;
        public DamageSource LastDamageSource { get; private set; }
        public int CurrentHealth { get { Initialize(); return _currentHealth; } }
        public int MaxHealth => Mathf.Max(1, _maxHealth);
        public bool IsDead => CurrentHealth <= 0;
        public bool IsInvulnerable => Time.time < _protectedUntil;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_initialized) return;
            _currentHealth = Mathf.Max(1, _maxHealth);
            _initialized = true;
        }

        public bool TryApplyDamage(int amount, float protectionSeconds = 0f, DamageSource source = DamageSource.Other)
        {
            // 同一物理步内暂停之后仍可能派发剩余碰撞回调；暂停期间不结算伤害。
            if (Time.timeScale <= 0f || !isActiveAndEnabled || amount <= 0 || IsDead || IsInvulnerable) return false;
            int applied = Mathf.Min(_currentHealth, amount);
            _currentHealth -= applied;
            LastDamageSource = source;
            if (_currentHealth > 0) _protectedUntil = Time.time + Mathf.Max(0f, protectionSeconds);
            Damaged?.Invoke(applied, source);
            // 先进入死亡状态再通知，重复碰撞不会重复触发死亡流程。
            if (_currentHealth == 0) Died?.Invoke();
            return true;
        }

        /// <summary>恢复生命但绝不复活；不会伪造受伤/复活事件或改变伤害保护。</summary>
        public bool TryHeal(int amount)
        {
            if (Time.timeScale <= 0f || !isActiveAndEnabled || amount <= 0 || IsDead || CurrentHealth >= MaxHealth) return false;
            _currentHealth += Mathf.Min(amount, MaxHealth - _currentHealth);
            return true;
        }

        public void Revive(float protectionSeconds)
        {
            Initialize();
            _currentHealth = Mathf.Max(1, _maxHealth);
            _protectedUntil = Time.time + Mathf.Max(0f, protectionSeconds);
            LastDamageSource = DamageSource.Other;
            Revived?.Invoke();
        }

        /// <summary>主动结束生命供流程重试使用；绕过受伤保护，普通危险仍只能通过 TryApplyDamage。</summary>
        public bool TryEndLife()
        {
            if (Time.timeScale <= 0f || !isActiveAndEnabled || IsDead) return false;
            _currentHealth = 0;
            LastDamageSource = DamageSource.Other;
            Died?.Invoke();
            return true;
        }
    }
}
