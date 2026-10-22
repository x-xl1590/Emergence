using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>持续存在的区域噪声；不读取玩家感官，也不管理玩家负荷。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class HearingNoiseArea : MonoBehaviour
    {
        private static readonly List<HearingNoiseArea> Areas = new List<HearingNoiseArea>();
        public static IReadOnlyList<HearingNoiseArea> Active => Areas;
        [Tooltip("从零持续接收该区域噪声，达到满负荷需要的秒数。")]
        [SerializeField, Min(0.1f)] private float _overloadSeconds = 8f;
        [Tooltip("可留空，仍有负荷、红色声纹和死亡规则。")]
        [SerializeField] private AudioClip _clip;
        [Tooltip("开启后每次完整播放一次叫声，负荷越高，两声之间的空隙越短；关闭沿用持续循环。")]
        [SerializeField] private bool _repeatCalls;
        [SerializeField, Min(0f), Tooltip("低负荷时，一声播完到下一声开始的空隙秒数。")]
        private float _calmCallGap = 2.4f;
        [SerializeField, Min(0f), Tooltip("满负荷时的最短空隙秒数；不截断叫声，不提高音高。")]
        private float _criticalCallGap = 0.12f;
        private BoxCollider2D _area;
        public float LoadPerSecond => 1f / Mathf.Max(0.1f, _overloadSeconds);
        public AudioClip Clip => _clip;
        public bool RepeatCalls => _repeatCalls;
        [Tooltip("仅决定过载死亡后的剧情表现，不改变负荷与伤害规则。")]
        [SerializeField] private Health.DamageSource _deathSource = Health.DamageSource.Other;
        public Health.DamageSource DeathSource => _deathSource;

        public float GetCallGap(float load)
        {
            float calm = Mathf.Max(0f, _calmCallGap);
            float critical = Mathf.Clamp(_criticalCallGap, 0f, calm);
            return Mathf.Lerp(calm, critical, Mathf.Clamp01(load));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => Areas.Clear();
        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
        private void Awake() => _area = GetComponent<BoxCollider2D>();
        private void OnEnable() { if (!Areas.Contains(this)) Areas.Add(this); }
        private void OnDisable() => Areas.Remove(this);

        public bool Overlaps(Collider2D[] playerColliders)
        {
            if (!isActiveAndEnabled || _area == null || !_area.enabled || !_area.isTrigger) return false;
            foreach (var item in playerColliders)
                if (item != null && item.enabled && !item.isTrigger && item.gameObject.activeInHierarchy &&
                    item.Distance(_area).isOverlapped) return true;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            var area = GetComponent<BoxCollider2D>();
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.2f, 0.25f, 0.2f);
            Gizmos.DrawCube(area.offset, area.size);
            Gizmos.color = new Color(1f, 0.2f, 0.25f, 0.8f);
            Gizmos.DrawWireCube(area.offset, area.size);
        }
    }
}
