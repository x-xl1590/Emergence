using Perception.Player;
using Perception.Senses;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>感官状态到 UGUI Button 的薄适配；悬停、按下由 Button 的 Sprite Swap 负责。</summary>
    [DisallowMultipleComponent]
    public sealed class SenseToggleButton : MonoBehaviour
    {
        [SerializeField] private PlayerController _player;
        [SerializeField] private SenseController _senses;
        [SerializeField] private SenseKind _kind = SenseKind.Vision;
        [Tooltip("引用子对象 Button；本组件留在始终激活的槽位上，才能在重新可用时显示按钮。")]
        [SerializeField] private Button _button;
        [SerializeField] private Sprite _offSprite;
        [SerializeField] private Sprite _onSprite;

        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnSenseChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_button != null && _button.gameObject != gameObject) _button.gameObject.SetActive(false);
        }

        private void OnSenseChanged(SenseChange change)
        {
            if (change.Kind == _kind) Refresh();
        }

        // 暂停与 PlayerController.enabled 没有变化事件，只检查缓存引用，不逐帧查找场景。
        private void LateUpdate() => Refresh();

        public void Toggle()
        {
            if (!isActiveAndEnabled || _button == null || !_button.isActiveAndEnabled || !_button.interactable ||
                _player == null || _senses == null || !_senses.IsUnlocked(_kind)) return;
            _player.TryToggleSense(_kind);
            Refresh();
        }

        private void Refresh()
        {
            if (_button == null || _button.gameObject == gameObject) return;
            bool available = _player != null && _player.CanToggleSenses && _senses != null &&
                _senses.isActiveAndEnabled && _senses.IsUnlocked(_kind);
            if (available)
            {
                Sprite normal = _senses.IsEnabled(_kind) ? _onSprite : _offSprite;
                if (_button.image != null && _button.image.sprite != normal) _button.image.sprite = normal;
                // 鼠标离开后 Button 可能仍处于 Selected；选中不等于感官开启。
                var states = _button.spriteState;
                if (states.selectedSprite != normal)
                {
                    states.selectedSprite = normal;
                    _button.spriteState = states;
                }
            }
            if (_button.gameObject.activeSelf != available) _button.gameObject.SetActive(available);
        }
    }
}
