using Perception.Player;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>仅管理触屏控件显隐、安全区和失效时的输入释放，不执行玩家移动。</summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MobileControlsView : MonoBehaviour
    {
        [SerializeField] private PlayerController _player;
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _safeAreaRoot;
        [SerializeField] private MobileJoystick _joystick;
        [SerializeField] private MobileContextActionButton _actionButton;
        [Tooltip("仅供编辑器/桌面触屏预览。默认按实际 Android/iOS 平台显示，不改变电脑 HUD。")]
        [SerializeField] private bool _forceMobilePreview;

        private bool _applicationPaused;
        private bool _hasFocus = true;
        private Rect _lastSafeArea;
        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;

        public bool ForceMobilePreview
        {
            get => _forceMobilePreview;
            set
            {
                if (_forceMobilePreview == value) return;
                _forceMobilePreview = value;
                Refresh();
            }
        }

        public bool IsVisible { get; private set; }
        public bool CanReceiveInput => IsVisible && isActiveAndEnabled && !_applicationPaused &&
            _hasFocus && PlayerInputReader.HasApplicationFocus && Time.timeScale > 0f && _player != null &&
            _player.CanReceiveMovementInput && _input != null && _input.isActiveAndEnabled;

        private void Reset() => CacheReferences();

        private void Awake() => CacheReferences();

        private void OnEnable()
        {
            CacheReferences();
            _hasFocus = PlayerInputReader.HasApplicationFocus;
            _applicationPaused = false;
            Refresh();
            ApplySafeArea();
        }

        private void CacheReferences()
        {
            if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
            if (_player == null) return;
            if (_input == null) _input = _player.GetComponent<PlayerInputReader>();
            if (_interaction == null) _interaction = _player.GetComponent<InteractionController>();
        }

        private void Update()
        {
            Refresh();
            ApplySafeArea();
        }

        /// <summary>门控变化立即结束两根手指的手势；恢复时必须重新触摸，不恢复旧疾跑。</summary>
        public void Refresh()
        {
            bool visible = isActiveAndEnabled && (_forceMobilePreview || Application.isMobilePlatform) &&
                !_applicationPaused && _hasFocus && PlayerInputReader.HasApplicationFocus && Time.timeScale > 0f &&
                _player != null && _player.CanReceiveMovementInput && _input != null && _input.isActiveAndEnabled;
            if (IsVisible && !visible) ReleaseAllInput();
            IsVisible = visible;
            if (_canvasGroup == null) return;
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }

        private void ApplySafeArea()
        {
            if (_safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safeArea = Screen.safeArea;
            if (safeArea.width <= 0f || safeArea.height <= 0f)
                safeArea = new Rect(0f, 0f, Screen.width, Screen.height);
            if (_lastScreenWidth == Screen.width && _lastScreenHeight == Screen.height &&
                _lastSafeArea == safeArea) return;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            _lastSafeArea = safeArea;
            _safeAreaRoot.anchorMin = new Vector2(safeArea.xMin / Screen.width, safeArea.yMin / Screen.height);
            _safeAreaRoot.anchorMax = new Vector2(safeArea.xMax / Screen.width, safeArea.yMax / Screen.height);
            _safeAreaRoot.offsetMin = Vector2.zero;
            _safeAreaRoot.offsetMax = Vector2.zero;
        }

        private void ReleaseAllInput()
        {
            if (_joystick != null) _joystick.CancelInput();
            if (_actionButton != null) _actionButton.CancelInput();
            if (_input != null) _input.ClearVirtualInput();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            _hasFocus = hasFocus;
            if (!hasFocus) ReleaseAllInput();
            Refresh();
        }

        private void OnApplicationPause(bool paused)
        {
            _applicationPaused = paused;
            if (paused) ReleaseAllInput();
            Refresh();
        }

        private void OnDisable()
        {
            ReleaseAllInput();
            IsVisible = false;
            if (_canvasGroup == null) return;
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
        }
    }
}
