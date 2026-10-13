using UnityEngine;

namespace Perception.World
{
    /// <summary>把独立美术附在原机关图片上，沿用原显隐和状态；不修改碰撞、开门或存档。</summary>
    [DefaultExecutionOrder(610)]
    public sealed class PropAppearance : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _original;
        [SerializeField] private SpriteRenderer _image;
        [SerializeField] private WorldVisualGroup _world;
        [SerializeField] private PressurePlate _plate;
        [SerializeField] private Sprite _released;
        [SerializeField] private Sprite _pressed;
        private bool _previousHidden;
        private void OnEnable()
        {
            if (_original != null) _previousHidden = _original.forceRenderingOff;
            if (_world != null) _world.Register(_image);
            Refresh();
        }
        private void LateUpdate() => Refresh();
        private void Refresh()
        {
            if (_original == null || _image == null) return;
            _original.forceRenderingOff = true;
            // Door 与 VisionLink 仍写原 Renderer.enabled，新图片只跟随结果。
            _image.enabled = _original.enabled;
            _image.forceRenderingOff = _world != null && !_world.IsVisible;
            if (_plate != null && _released != null)
            {
                _image.sprite = _plate.IsPressed && _pressed != null ? _pressed : _released;
                // 素材没有按下帧时，复用原压板配置的状态色提供反馈。
                _image.color = _plate.IsPressed && _pressed == null ? Color.Lerp(Color.white, _original.color, 0.5f) : Color.white;
            }
        }
        private void OnDisable()
        {
            if (_world != null) _world.Unregister(_image);
            if (_image != null) _image.enabled = false;
            if (_original != null) _original.forceRenderingOff = _previousHidden;
        }
    }
}
