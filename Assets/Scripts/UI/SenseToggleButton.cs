using Perception.Player;
using Perception.Senses;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>感官状态到 UGUI Button 的薄适配；悬停、按下仍由 Button 的 Sprite Swap 负责。</summary>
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

        private UiPointerFeedback _pointerFeedback;
        private bool _hasEnteredGameplay;

        private void Awake()
        {
            if (_button == null) return;
            _pointerFeedback = _button.GetComponent<UiPointerFeedback>();
            if (_pointerFeedback == null) _pointerFeedback = _button.gameObject.AddComponent<UiPointerFeedback>();
        }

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
            if (!isActiveAndEnabled || _button == null || !_button.isActiveAndEnabled || !_button.IsInteractable() ||
                _player == null || _senses == null || !_senses.IsUnlocked(_kind)) return;
            _player.TryToggleSense(_kind);
            Refresh();
        }

        private void Refresh()
        {
            if (_button == null || _button.gameObject == gameObject) return;
            if (_player != null && _player.CanToggleSenses) _hasEnteredGameplay = true;

            // 已获得的状态在短暂停顿/重生时仍可读；开场、未获得和结局永久禁用按原规则隐藏。
            bool visible = _hasEnteredGameplay && _player != null && _player.AllowsSenseSwitching &&
                _senses != null && _senses.isActiveAndEnabled && _senses.IsUnlocked(_kind);
            if (!visible)
            {
                if (_button.gameObject.activeSelf) _button.gameObject.SetActive(false);
                return;
            }

            Sprite normal = _senses.IsEnabled(_kind) ? _onSprite : _offSprite;
            bool spriteChanged = _button.image != null && _button.image.sprite != normal;
            if (spriteChanged) _button.image.sprite = normal;

            var states = _button.spriteState;
            Sprite selected = GamepadInput.UsingGamepad && states.highlightedSprite != null
                ? states.highlightedSprite : normal;
            bool statesChanged = states.selectedSprite != selected || states.disabledSprite != normal;
            if (statesChanged)
            {
                states.selectedSprite = selected;
                // 暂停的按钮只禁止输入，不能用空图或灰锁覆盖真实感官状态。
                states.disabledSprite = normal;
                _button.spriteState = states;
            }

            bool interactable = _player.CanToggleSenses;
            if (_button.interactable != interactable) _button.interactable = interactable;
            if (!_button.gameObject.activeSelf) _button.gameObject.SetActive(true);
            // Image.sprite 不会自动清除上一次 overrideSprite；只在基图变化且原生配置未刷新时重算。
            if (spriteChanged && !statesChanged && _pointerFeedback != null)
                _pointerFeedback.RefreshNativeState();
        }
    }
}
