using TMPro;
using UnityEngine;

namespace Perception.Ending
{
    /// <summary>保留原序列化组件与预览入口，继续感受恢复固定金字，不再循环变色。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class EndingContinueTextFlow : MonoBehaviour
    {
        private TMP_Text _label;
        public static Color Gold => new Color(.86f, .82f, .61f, 1f);
        private void Awake() => _label = GetComponent<TMP_Text>();
        private void OnEnable() => ApplyAtTime(0f);
        public void ApplyAtTime(float seconds)
        {
            if (_label == null) _label = GetComponent<TMP_Text>();
            Color color = Gold;
            color.a = _label.color.a;
            _label.color = color;
        }
    }
}
