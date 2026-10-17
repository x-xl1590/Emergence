using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>玩家唯一的噪声负荷；区域重叠只取最强，不把风险写进声场或 NPC。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SenseController), typeof(Health))]
    public sealed class HearingNoiseLoad : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private Health _health;
        [Tooltip("满负荷恢复到零的时间。离开区域或关闭听觉时恢复，不瞬间清零。")]
        [SerializeField, Min(0.1f)] private float _recoverySeconds = 6f;
        [Tooltip("默认 0.75：8 秒满负荷时，最后 2 秒进入临界预警。")]
        [SerializeField, Range(0.1f, 0.95f)] private float _warningThreshold = 0.75f;
        private Collider2D[] _colliders;
        public float Load { get; private set; }
        public HearingNoiseArea CurrentArea { get; private set; }
        public bool IsExposed => isActiveAndEnabled && CurrentArea != null && _health != null && !_health.IsDead &&
            _senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing);
        public bool IsCritical => Load >= _warningThreshold;

        private void Awake()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_health == null) _health = GetComponent<Health>();
            _colliders = GetComponentsInChildren<Collider2D>(true);
        }
        private void OnEnable() { if (_health != null) _health.Revived += ResetLoad; }
        private void OnDisable()
        {
            if (_health != null) _health.Revived -= ResetLoad;
            CurrentArea = null;
        }
        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            CurrentArea = null;
            if (_health == null || _health.IsDead) return;
            foreach (var area in HearingNoiseArea.Active)
                if (area != null && area.gameObject.scene == gameObject.scene && area.Overlaps(_colliders) &&
                    (CurrentArea == null || area.LoadPerSecond > CurrentArea.LoadPerSecond)) CurrentArea = area;

            if (IsExposed)
            {
                Load = Mathf.Clamp01(Load + CurrentArea.LoadPerSecond * Time.deltaTime);
                // 复用既有保护与死亡事件；触觉关闭不阻止听觉风险。
                if (Load >= 1f) _health.TryApplyDamage(_health.CurrentHealth, source: Health.DamageSource.HearingOverload);
            }
            else Load = Mathf.Max(0f, Load - Time.deltaTime / Mathf.Max(0.1f, _recoverySeconds));
        }
        private void ResetLoad() { Load = 0f; CurrentArea = null; }
    }
}
