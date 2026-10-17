using System;
using UnityEngine;

namespace Perception.World
{
    /// <summary>通用生命状态；只处理伤害、死亡与复活，不决定重生位置或场景流程。</summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour
    {
        public enum DamageSource { Other = 0, Projectile = 1, Shadow = 2, HearingOverload = 3, StoneAngel = 4, Fall = 5 }
        [SerializeField, Min(1)] private int _maxHealth = 1;
        [SerializeField] private bool _regenerationEnabled;
        [SerializeField, Min(0f)] private float _regenerationDelay = 8f;
        [SerializeField, Min(.05f)] private float _regenerationInterval = 2f;
        private float _nextHealIn;
        private int _currentHealth;
        private bool _initialized;
        private float _protectedUntil;
        public event Action Died;
        public event Action Revived;
        public event Action<int, int> Changed;
        /// <summary>仅实际扣血后通知，先于死亡流程关闭感官；不报告无敌挡弹或主动重试。</summary>
        public event Action<int, DamageSource> Damaged;
        public DamageSource LastDamageSource { get; private set; }
        /// <summary>本生命组件的死亡序号；复活不清零，供叙事去重，不参与伤害规则。</summary>
        public int DeathSequence { get; private set; }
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
            ResetRegeneration();
        }

        public bool TryApplyDamage(int amount, float protectionSeconds = 0f, DamageSource source = DamageSource.Other)
        {
            // 同一物理步内暂停之后仍可能派发剩余碰撞回调；暂停期间不结算伤害。
            if (Time.timeScale <= 0f || !isActiveAndEnabled || amount <= 0 || IsDead || IsInvulnerable) return false;
            int applied = Mathf.Min(_currentHealth, amount);
            _currentHealth -= applied;
            LastDamageSource = source;
            ResetRegeneration();
            if (_currentHealth > 0) _protectedUntil = Time.time + Mathf.Max(0f, protectionSeconds);
            Changed?.Invoke(_currentHealth, MaxHealth);
            Damaged?.Invoke(applied, source);
            // 先进入死亡状态再通知，重复碰撞不会重复触发死亡流程。
            if (_currentHealth == 0) { DeathSequence++; Died?.Invoke(); }
            return true;
        }

        /// <summary>追加短暂无敌，不恢复生命或发出复活事件。</summary>
        public void ProtectFor(float seconds) => _protectedUntil = Mathf.Max(_protectedUntil, Time.time + Mathf.Max(0f, seconds));
        public void Revive(float protectionSeconds)
        {
            Initialize();
            _currentHealth = Mathf.Max(1, _maxHealth);
            _protectedUntil = Time.time + Mathf.Max(0f, protectionSeconds);
            LastDamageSource = DamageSource.Other;
            ResetRegeneration();
            Changed?.Invoke(_currentHealth, MaxHealth);
            Revived?.Invoke();
        }

        /// <summary>主动结束生命供流程重试使用；绕过受伤保护，普通危险仍只能通过 TryApplyDamage。</summary>
        public bool TryEndLife(DamageSource source = DamageSource.Other)
        {
            if (Time.timeScale <= 0f || !isActiveAndEnabled || IsDead) return false;
            _currentHealth = 0;
            ResetRegeneration();
            LastDamageSource = source;
            DeathSequence++;
            Changed?.Invoke(_currentHealth, MaxHealth);
            Died?.Invoke();
            return true;
        }
        /// <summary>普通治疗不触发复活、无敌或死亡事件；死亡对象不能被自动治疗救活。</summary>
        public bool TryHeal(int amount)
        {
            if (!isActiveAndEnabled || amount <= 0 || IsDead || CurrentHealth >= MaxHealth) return false;
            _currentHealth += Mathf.Min(amount, MaxHealth - _currentHealth);
            Changed?.Invoke(_currentHealth, MaxHealth);
            return true;
        }
        private void ResetRegeneration() => _nextHealIn = Mathf.Max(0f, _regenerationDelay);
        private void Update() => TickRegeneration(Time.deltaTime);
        private void TickRegeneration(float deltaTime)
        {
            if (!_regenerationEnabled || Time.timeScale <= 0f || !isActiveAndEnabled || IsDead || CurrentHealth >= MaxHealth ||
                deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            _nextHealIn -= deltaTime;
            // 首次在无伤8秒时回复，随后每2秒1点；用缩放时间，暂停与CG不偷跑计时。
            while (_nextHealIn <= 0f && CurrentHealth < MaxHealth)
            {
                TryHeal(1);
                _nextHealIn += Mathf.Max(.05f, _regenerationInterval);
            }
        }
        private void OnDisable() => ResetRegeneration();
    }
}
