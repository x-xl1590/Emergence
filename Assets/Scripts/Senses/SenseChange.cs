namespace Perception.Senses
{
    /// <summary>状态变化的只读快照，订阅者不需要猜测布尔参数的含义。</summary>
    public readonly struct SenseChange
    {
        public SenseKind Kind { get; }
        public bool WasUnlocked { get; }
        public bool WasEnabled { get; }
        public bool IsUnlocked { get; }
        public bool IsEnabled { get; }

        public SenseChange(SenseKind kind, bool wasUnlocked, bool wasEnabled, bool isUnlocked, bool isEnabled)
        {
            Kind = kind;
            WasUnlocked = wasUnlocked;
            WasEnabled = wasEnabled;
            IsUnlocked = isUnlocked;
            IsEnabled = isEnabled;
        }
    }
}
