using UnityEngine;

namespace Perception.World
{
    /// <summary>场景存档标识；编辑器生成并序列化，改名、移动对象不改变身份。</summary>
    [DisallowMultipleComponent]
    public sealed class SaveIdentity : MonoBehaviour
    {
        [SerializeField, Tooltip("由存档接线工具生成；复制存档对象后再次运行工具消除重复 ID。")]
        private string _id;
        public string Id => _id;
    }
}
