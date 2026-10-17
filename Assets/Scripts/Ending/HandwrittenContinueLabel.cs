using UnityEngine;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>仅替换继续按钮的字图，原流彩、音效与按钮回弹仍由 EndingContinueAnimation 管理。</summary>
    [DisallowMultipleComponent]
    public sealed class HandwrittenContinueLabel : MonoBehaviour
    {
        [SerializeField] private RawImage _label;
        [SerializeField] private Texture2D _lettering;
        [SerializeField] private Rect _uvRect = new Rect(76f / 2172f, 110f / 724f, 2009f / 2172f, 542f / 724f);
        [SerializeField] private Vector2 _size = new Vector2(334f, 90f);

        private void OnEnable() => Apply();
        private void Start() => Apply();

        public void Apply()
        {
            if (_label == null || _lettering == null) return;
            _label.texture = _lettering;
            _label.uvRect = _uvRect;
            _label.rectTransform.sizeDelta = _size;
            _label.raycastTarget = false;
        }
    }
}
