using Perception.Player;
using Perception.World;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>Game HUD 的暂停入口与 Esc 分配；面板和控制器分离，隐藏面板仍能恢复。</summary>
    [DefaultExecutionOrder(-300)]
    [DisallowMultipleComponent]
    public sealed class PauseMenuController : MonoBehaviour
    {
        [SerializeField] private PlayerController _player;
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private PasswordPanel _password;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private SaveMenuController _saveMenu;
        private Health _health;
        private ActorMotor2D _motor;
        private float _previousTimeScale;
        private bool _previousAudioPause;
        private bool _hasEnteredGameplay;
        public bool IsOpen { get; private set; }
        public GameObject NavigationRoot => _panelRoot;

        private void Awake()
        {
            if (_player != null)
            {
                _health = _player.GetComponent<Health>();
                _motor = _player.GetComponent<ActorMotor2D>();
            }
            SetVisible(false);
            if (_pauseButton != null) _pauseButton.gameObject.SetActive(false);
        }

        private bool CanOpen => isActiveAndEnabled && _panelRoot != null && _player != null &&
            _player.CanToggleSenses && (_health == null || !_health.IsDead) &&
            (_password == null || !_password.IsOpen) && (_interaction == null || !_interaction.IsTalking);

        private void Update()
        {
            if (!Application.isFocused) return;
            // B 仅在已有弹层中返回；Menu 才打开暂停，避免游戏中的取消键意外开菜单。
            bool padBack = (IsOpen || (_password != null && _password.IsOpen)) && GamepadInput.ConsumeCancel();
            if (Input.GetKeyDown(KeyCode.Escape) || GamepadInput.ConsumePause() || padBack) HandleEscape();
        }

        // 统一优先级，也便于不依赖真实键盘的行为检查。
        public void HandleEscape()
        {
            if (!isActiveAndEnabled) return;
            if (IsOpen && _saveMenu != null && _saveMenu.HandleBack()) return;
            if (IsOpen) Resume();
            else if (_password != null && _password.IsOpen) _password.Close();
            else if (Time.timeScale > 0f && _interaction != null && _interaction.IsTalking) _interaction.EndConversation();
            else Open();
        }

        public void Open()
        {
            if (IsOpen || !CanOpen) return;
            _previousTimeScale = Time.timeScale;
            _previousAudioPause = AudioListener.pause;
            IsOpen = true;
            if (_motor != null) _motor.Stop();
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SetVisible(true);
        }

        public void Resume()
        {
            if (_saveMenu != null) _saveMenu.ClosePanels();
            SetVisible(false);
            if (!IsOpen) return;
            IsOpen = false;
            Time.timeScale = _previousTimeScale;
            AudioListener.pause = _previousAudioPause;
        }

        public void Retry()
        {
            if (!isActiveAndEnabled || !IsOpen || _respawn == null || !_respawn.isActiveAndEnabled) return;
            Resume();
            _respawn.TryRetry();
        }

        private void LateUpdate()
        {
            if (IsOpen && (_player == null || !_player.isActiveAndEnabled || (_health != null && _health.IsDead))) Resume();
            // 开场和自动撞墙阶段 PlayerController 尚未启用；首次交还控制后才显示入口。
            // 只记录首次接管，后续暂停或死亡不会让按钮反复消失。
            if (!_hasEnteredGameplay && _player != null && _player.isActiveAndEnabled) _hasEnteredGameplay = true;
            if (_pauseButton != null)
            {
                if (_pauseButton.gameObject.activeSelf != _hasEnteredGameplay)
                    _pauseButton.gameObject.SetActive(_hasEnteredGameplay);
                _pauseButton.interactable = !IsOpen && CanOpen;
            }
        }

        private void OnDisable() => Resume();
        private void SetVisible(bool visible)
        {
            if (_panelRoot != null && _panelRoot != gameObject) _panelRoot.SetActive(visible);
        }
    }
}
