using Perception.Player;
using Perception.Senses;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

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

        private PlayerController _hintPlayer;
        private PlayerInputReader _hintInput;
        private RectTransform _desktopKeyHint;
        private TextMeshProUGUI _desktopKeyLabel;
        private KeyCode _desktopHintKey = KeyCode.None;

        private static bool ShowDesktopKeyHints
        {
            get
            {
#if UNITY_ANDROID || UNITY_IOS
                return false;
#else
                return !Application.isMobilePlatform;
#endif
            }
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
            if (!isActiveAndEnabled || _button == null || !_button.isActiveAndEnabled || !_button.interactable ||
                _player == null || _senses == null || !_senses.IsUnlocked(_kind)) return;
            _player.TryToggleSense(_kind);
            Refresh();
        }

        // 标记只是显示输入映射，点击仍全部交给原 Button；不添加第二套按键逻辑。
        private void RefreshDesktopKeyHint()
        {
            if (_hintPlayer != _player)
            {
                _hintPlayer = _player;
                _hintInput = _player != null ? _player.GetComponent<PlayerInputReader>() : null;
            }
            KeyCode key = _hintInput != null ? _hintInput.GetAlternateSenseKey(_kind) : KeyCode.None;
            bool visible = ShowDesktopKeyHints && key != KeyCode.None;
            if (!visible)
            {
                if (_desktopKeyHint != null && _desktopKeyHint.gameObject.activeSelf)
                    _desktopKeyHint.gameObject.SetActive(false);
                return;
            }
            EnsureDesktopKeyHint();
            if (key != _desktopHintKey)
            {
                _desktopHintKey = key;
                _desktopKeyLabel.SetText(key.ToString());
            }
            if (!_desktopKeyHint.gameObject.activeSelf) _desktopKeyHint.gameObject.SetActive(true);
        }

        private void EnsureDesktopKeyHint()
        {
            if (_desktopKeyHint != null) return;
            var frame = new GameObject("Desktop Key Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _desktopKeyHint = (RectTransform)frame.transform;
            _desktopKeyHint.SetParent(_button.transform, false);
            _desktopKeyHint.anchorMin = _desktopKeyHint.anchorMax = new Vector2(1f, 0f);
            _desktopKeyHint.pivot = new Vector2(1f, 0f);
            _desktopKeyHint.anchoredPosition = new Vector2(-2f, 2f);
            _desktopKeyHint.sizeDelta = new Vector2(24f, 24f);
            var border = frame.GetComponent<Image>();
            border.color = new Color32(224, 218, 184, 255);
            border.raycastTarget = false;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var fillRect = (RectTransform)fill.transform;
            fillRect.SetParent(_desktopKeyHint, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.one;
            fillRect.offsetMax = -Vector2.one;
            var background = fill.GetComponent<Image>();
            background.color = new Color32(26, 34, 37, 245);
            background.raycastTarget = false;

            var label = new GameObject("Key", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var labelRect = (RectTransform)label.transform;
            labelRect.SetParent(_desktopKeyHint, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            _desktopKeyLabel = label.GetComponent<TextMeshProUGUI>();
            _desktopKeyLabel.font = TMP_Settings.defaultFontAsset;
            _desktopKeyLabel.fontSize = 18f;
            _desktopKeyLabel.fontStyle = FontStyles.Bold;
            _desktopKeyLabel.alignment = TextAlignmentOptions.Center;
            _desktopKeyLabel.color = new Color32(244, 238, 210, 255);
            _desktopKeyLabel.enableWordWrapping = false;
            _desktopKeyLabel.overflowMode = TextOverflowModes.Overflow;
            _desktopKeyLabel.raycastTarget = false;
        }

        private void OnDestroy()
        {
            if (_desktopKeyHint != null) Destroy(_desktopKeyHint.gameObject);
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
            if (available) RefreshDesktopKeyHint();
            if (_button.gameObject.activeSelf != available) _button.gameObject.SetActive(available);
        }
    }
}
