using System;

namespace Perception.Senses
{
    /// <summary>纯状态模型；运行中的角色仅通过 SenseController 修改它。</summary>
    public sealed class SenseState
    {
        public SenseKind Unlocked { get; private set; }
        public SenseKind Enabled { get; private set; }

        public SenseState(SenseKind unlocked = SenseKind.None, SenseKind enabled = SenseKind.None)
        {
            Unlocked = unlocked & SenseKind.All;
            Enabled = enabled & Unlocked;
        }

        public bool IsUnlocked(SenseKind kind)
        {
            ValidateSingle(kind);
            return (Unlocked & kind) != 0;
        }

        public bool IsEnabled(SenseKind kind)
        {
            ValidateSingle(kind);
            return (Enabled & kind) != 0;
        }

        internal bool Unlock(SenseKind kind)
        {
            if (IsUnlocked(kind)) return false;
            Unlocked |= kind;
            return true;
        }

        // 返回请求是否有效；重复设置有效，但不会被控制器当作状态变化。
        internal bool TrySetEnabled(SenseKind kind, bool enabled)
        {
            if (!IsUnlocked(kind)) return false;
            if (enabled) Enabled |= kind;
            else Enabled &= ~kind;
            return true;
        }

        private static void ValidateSingle(SenseKind kind)
        {
            if (kind != SenseKind.Vision && kind != SenseKind.Hearing &&
                kind != SenseKind.Touch && kind != SenseKind.Smell)
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "此操作只接受一种有效感官。");
            }
        }
    }
}
