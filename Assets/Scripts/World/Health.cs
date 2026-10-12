using System;
using UnityEngine;

namespace Perception.World
{
    /// <summary>通用生命状态；只处理伤害、死亡与复活，不决定重生位置或场景流程。</summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _maxHealth = 1;
        private int _currentHealth;
        private bool _initialized;
        private float _protectedUntil;
        public event Action Died;
        public event Action Revived;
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

        public bool TryApplyDamage(int amount, float protectionSeconds = 0f)
        {
            // 同一物理步内暂停之后仍可能派发剩余碰撞回调；暂停期间不结算伤害。
            if (Time.timeScale <= 0f || !isActiveAndEnabled || amount <= 0 || IsDead || IsInvulnerable) return false;
            _currentHealth = Mathf.Max(0, _currentHealth - amount);
            if (_currentHealth > 0) _protectedUntil = Time.time + Mathf.Max(0f, protectionSeconds);
            // 先进入死亡状态再通知，重复碰撞不会重复触发死亡流程。
            if (_currentHealth == 0) Died?.Invoke();
            return true;
        }

        public void Revive(float protectionSeconds)
        {
            Initialize();
            _currentHealth = Mathf.Max(1, _maxHealth);
            _protectedUntil = Time.time + Mathf.Max(0f, protectionSeconds);
            Revived?.Invoke();
        }

        /// <summary>主动结束生命供流程重试使用；绕过受伤保护，普通危险仍只能通过 TryApplyDamage。</summary>
        public bool TryEndLife()
        {
            if (Time.timeScale <= 0f || !isActiveAndEnabled || IsDead) return false;
            _currentHealth = 0;
            Died?.Invoke();
            return true;
        }
    }
}
