using UnityEngine;

namespace Perception.World
{
    /// <summary>统一控制弹幕是否被环境实体挡住；不改变玩家触觉判定或箱子遮挡。</summary>
    [DisallowMultipleComponent]
    public sealed class ProjectileEnvironmentCollision : MonoBehaviour
    {
        [Tooltip("勾选：所有弹幕被墙、关闭的门、机关等非 Trigger 实体挡住；取消：穿过这些实体。箱子始终挡弹，玩家仍由触觉决定。运行时修改立即影响已有和新弹丸。")]
        [SerializeField] private bool _environmentBlocksProjectiles = true;

        public bool EnvironmentBlocksProjectiles
        {
            get => isActiveAndEnabled && _environmentBlocksProjectiles;
            set => _environmentBlocksProjectiles = value;
        }
    }
}
