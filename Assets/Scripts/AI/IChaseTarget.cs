using UnityEngine;

namespace Perception.AI
{
    /// <summary>只提供当前追逐目标，移动与停止距离由 EnemyBrain 统一处理。</summary>
    public interface IChaseTarget
    {
        bool TryGetTarget(out Vector2 position);
    }
}
