using System;

namespace Perception.Senses
{
    [Flags]
    public enum SenseKind
    {
        None = 0,
        Vision = 1 << 0,
        Hearing = 1 << 1,
        Touch = 1 << 2,
        Smell = 1 << 3,
        All = Vision | Hearing | Touch | Smell
    }
}
