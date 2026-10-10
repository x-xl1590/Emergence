using UnityEngine;

namespace Perception.World
{
    /// <summary>挂在重生目标点上的死亡文案；随当前检查点切换，不管理重生过程。</summary>
    [DisallowMultipleComponent]
    public sealed class RespawnHint : MonoBehaviour
    {
        [Tooltip("此点成为当前重生点后，玩家死亡时显示。留空使用默认死亡提示。")]
        [SerializeField, TextArea(2, 6)] private string _deathText = string.Empty;
        public string DeathText => _deathText;
    }
}
