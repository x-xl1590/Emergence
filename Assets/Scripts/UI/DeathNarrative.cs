using Perception.World;

namespace Perception.UI
{
    /// <summary>正式剧本的死亡文案及影兽递进；每个展示器持有一个实例，不管理伤害、重生或存档。</summary>
    public sealed class DeathNarrative
    {
        public const string ShadowFirst = "与怪物战斗的人，应当小心自己不要成为怪物。当你凝视深渊，深渊也在凝视你。";
        public const string ShadowSecond = "深渊不是被动的...";
        public const string ShadowThird = "“凝视”这个词的关键在于——深渊不是死的、不会回应的客体。当你试图看清它、理解它，它同时也在侵入你、改变你。你以为你在审视恶，其实恶也在审视你，并在你身上留下痕迹。";
        public const string Projectile = "精神自诞生起，就是为了永世接受折磨。";
        public const string Hearing = "风雪吞没一切，灰色的雪覆盖了霁的整个身躯。";
        private Health _health;
        private int _lastDeath = -1, _shadowDeaths;
        private string _text = string.Empty;

        /// <summary>同一次死亡反复打开选择菜单不重复计数；其他死因和主动重试不推进影兽台词。</summary>
        public string GetText(Health health)
        {
            if (health == null) return string.Empty;
            if (_health != health) { _health = health; _lastDeath = -1; _shadowDeaths = 0; _text = string.Empty; }
            if (_lastDeath == health.DeathSequence) return _text;
            _lastDeath = health.DeathSequence;
            if (!health.IsDead) return _text = string.Empty;
            if (health.LastDamageSource == Health.DamageSource.Shadow) _shadowDeaths++;
            return _text = Resolve(health.LastDamageSource, _shadowDeaths);
        }

        public static string Resolve(Health.DamageSource source, int shadowDeaths)
        {
            switch (source)
            {
                case Health.DamageSource.Shadow:
                    return shadowDeaths <= 1 ? ShadowFirst : shadowDeaths == 2 ? ShadowSecond : ShadowThird;
                case Health.DamageSource.Projectile: return Projectile;
                case Health.DamageSource.HearingOverload: return Hearing;
                // 剧本未写石天使、坠落的专属死亡旁白，留空，不能串用其他敌人的台词。
                default: return string.Empty;
            }
        }
    }
}
