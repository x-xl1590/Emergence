using UnityEngine;

namespace Perception.UI
{
    /// <summary>一个 Canvas 共用非缩放时间，暂停菜单的花纹流光仍能继续。</summary>
    public sealed class EmergenceFlowClock : MonoBehaviour
    {
        private static readonly int Clock = Shader.PropertyToID("_EmergenceUITime");
        private void Update() => Shader.SetGlobalFloat(Clock, Time.unscaledTime);
    }
}
