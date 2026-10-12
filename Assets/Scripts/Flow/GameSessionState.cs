using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Flow
{
    /// <summary>
    /// 只保存跨关所需的玩家状态。关卡机关、敌人和箱子仍属于各自场景，切场景后自然重置。
    /// 这是内存会话，不写磁盘存档，停止游戏后自动清空。
    /// </summary>
    public static class GameSessionState
    {
        private static readonly SenseKind[] IndividualSenses =
        {
            SenseKind.Vision,
            SenseKind.Hearing,
            SenseKind.Touch,
            SenseKind.Smell
        };

        public static bool HasSnapshot { get; private set; }
        public static SenseKind UnlockedSenses { get; private set; }
        public static SenseKind EnabledSenses { get; private set; }
        public static int CurrentHealth { get; private set; }

        public static void Reset()
        {
            HasSnapshot = false;
            UnlockedSenses = SenseKind.None;
            EnabledSenses = SenseKind.None;
            CurrentHealth = 0;
        }

        public static void Capture(SenseController senses, Health health)
        {
            if (senses == null && health == null) return;

            if (senses != null)
            {
                UnlockedSenses = senses.Unlocked & SenseKind.All;
                EnabledSenses = senses.Enabled & UnlockedSenses;
            }

            if (health != null) CurrentHealth = Mathf.Clamp(health.CurrentHealth, 1, health.MaxHealth);
            HasSnapshot = true;
        }

        public static void Apply(SenseController senses, Health health)
        {
            if (!HasSnapshot) return;

            if (senses != null)
            {
                foreach (SenseKind kind in IndividualSenses)
                    if ((UnlockedSenses & kind) != 0) senses.Unlock(kind);

                // 新关卡的初始状态应为未开启；这里仍显式对所有已解锁感官应用会话快照。
                foreach (SenseKind kind in IndividualSenses)
                    if (senses.IsUnlocked(kind)) senses.TrySetEnabled(kind, (EnabledSenses & kind) != 0);
            }

            if (health != null && CurrentHealth > 0)
            {
                int targetHealth = Mathf.Clamp(CurrentHealth, 1, health.MaxHealth);
                health.Revive(0f);
                int damage = health.CurrentHealth - targetHealth;
                if (damage > 0) health.TryApplyDamage(damage);
            }
        }
    }
}
