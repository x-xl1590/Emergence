using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>只处理玩家无伤恢复；死亡、重生与场景流程仍由原组件负责。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Health))]
    public sealed class PlayerHealthRecovery : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private PlayerController _player;
        [SerializeField] private Rigidbody2D _body;
        [SerializeField, Min(0f), Tooltip("连续未受实际伤害多少秒后回复第一滴血；暂停和剧情不累计。")]
        private float _recoveryDelay = 5f;
        [SerializeField, Min(.05f), Tooltip("开始恢复后，每回复一滴血的间隔。再次受伤会重新等待。")]
        private float _secondsPerHealth = 1f;
        private float _nextHealIn;
        private bool _applicationPaused;

        private void Awake()
        {
            if (_health == null) _health = GetComponent<Health>();
            if (_player == null) _player = GetComponent<PlayerController>();
            if (_body == null) _body = GetComponent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            if (_health == null) _health = GetComponent<Health>();
            _health.Damaged += OnDamaged;
            _health.Died += ResetDelay;
            _health.Revived += ResetDelay;
            ResetDelay();
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= ResetDelay;
                _health.Revived -= ResetDelay;
            }
            ResetDelay();
        }

        private void OnApplicationPause(bool paused) => _applicationPaused = paused;
        private void OnDamaged(int amount, Health.DamageSource source) => ResetDelay();
        private void ResetDelay() => _nextHealIn = Mathf.Max(0f, _recoveryDelay);

        private void Update()
        {
            if (_health == null || !_health.isActiveAndEnabled || _health.IsDead || _applicationPaused ||
                Time.timeScale <= 0f || (_player != null && !_player.isActiveAndEnabled) ||
                (_body != null && !_body.simulated)) return;
            if (_health.CurrentHealth >= _health.MaxHealth) { ResetDelay(); return; }
            _nextHealIn -= Time.deltaTime;
            // 每次只结算一滴，低帧率也不会把多滴恢复挤到同一帧。
            if (_nextHealIn > 0f) return;
            if (_health.TryHeal(1)) _nextHealIn = Mathf.Max(.05f, _secondsPerHealth);
        }
    }
}
