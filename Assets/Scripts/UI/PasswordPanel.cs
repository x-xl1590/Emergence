using Perception.Player;
using Perception.World;
using TMPro;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>常驻四位密码面板的控制器；数字数据仍由终端持有，UI 子对象只负责显示。</summary>
    [DisallowMultipleComponent]
    public sealed class PasswordPanel : MonoBehaviour
    {
        [SerializeField, Min(4f)] private float _dragPixelsPerStep = 24f;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private PasswordDigitSlot[] _slots = new PasswordDigitSlot[4];
        [SerializeField] private TMP_Text _messageLabel;
        [SerializeField] private PauseMenuController _pauseMenu;
        private PasswordTerminal _terminal;
        private Health _health;
        private float _previousTimeScale;
        private bool _previousAudioPause;
        private bool _ownsPause;
        private string _message = "";
        public bool IsOpen => _ownsPause;
        public GameObject NavigationRoot => IsOpen ? _panelRoot : null;
        public int OpenedFrame { get; private set; } = -1;
        public int SlotCount => _slots != null ? Mathf.Min(4, _slots.Length) : 0;
        public PasswordDigitSlot GetSlot(int index) => index >= 0 && index < SlotCount ? _slots[index] : null;
        public event System.Action Opened;
        public event System.Action<bool> ConfirmationAttempted;
        public event System.Action Closed;
        public string Message => _message;
        public float DragPixelsPerStep => Mathf.Max(4f, _dragPixelsPerStep);

        private void Awake()
        {
            _health = GetComponent<Health>();
            BindSlots();
            SetVisible(false);
        }

        private void BindSlots()
        {
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i] != null) _slots[i].Bind(this, i);
        }

        private void OnEnable()
        {
            if (_health == null) _health = GetComponent<Health>();
            if (_health != null) _health.Died += Close;
        }
        private void OnDisable()
        {
            if (_health != null) _health.Died -= Close;
            Close();
        }

        public bool Open(PasswordTerminal terminal)
        {
            if (!isActiveAndEnabled || IsOpen || Time.timeScale <= 0f || terminal == null ||
                !terminal.IsReady || terminal.IsUnlocked || !terminal.IsInRange(transform.position) ||
                (_health != null && _health.IsDead)) return false;
            _terminal = terminal;
            _message = "";
            _previousTimeScale = Time.timeScale;
            _previousAudioPause = AudioListener.pause;
            _ownsPause = true;
            OpenedFrame = Time.frameCount;
            if (TryGetComponent<ActorMotor2D>(out var motor)) motor.Stop();
            Time.timeScale = 0f;
            AudioListener.pause = true;
            BindSlots();
            Refresh();
            SetVisible(true);
            Opened?.Invoke();
            return true;
        }

        public void StepDigit(int index, int steps)
        {
            if (!IsOpen || _terminal == null) return;
            _terminal.StepDigit(index, steps);
            Refresh();
        }

        // UGUI Button 的 UnityEvent 需要 void 方法；保留 Confirm 返回值供规则检查使用。
        public void ConfirmFromButton() => Confirm();

        public bool Confirm()
        {
            if (!IsOpen || _terminal == null) return false;
            bool accepted = _terminal.TryUnlock();
            ConfirmationAttempted?.Invoke(accepted);
            if (!accepted)
            {
                _message = "密码错误，请重试";
                Refresh();
                return false;
            }
            Close();
            return true;
        }

        public void Close()
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) _slots[i].SetGamepadFocused(false);
            SetVisible(false);
            if (!_ownsPause) return;
            _ownsPause = false;
            _terminal = null;
            Time.timeScale = _previousTimeScale;
            AudioListener.pause = _previousAudioPause;
            Closed?.Invoke();
        }

        private void SetVisible(bool visible)
        {
            if (_panelRoot != null && _panelRoot != gameObject) _panelRoot.SetActive(visible);
        }

        private void Refresh()
        {
            if (_messageLabel != null) _messageLabel.text = _message;
            if (_terminal == null) return;
            for (int i = 0; i < _slots.Length && i < 4; i++)
                if (_slots[i] != null) _slots[i].ShowDigit(_terminal.GetDigit(i));
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_terminal == null || !_terminal.IsInRange(transform.position) ||
                (_health != null && _health.IsDead)) { Close(); return; }
            // 已接菜单时 Esc 由一个入口分配，避免同一帧先关密码再开暂停。
            if ((_pauseMenu == null || !_pauseMenu.isActiveAndEnabled) && Input.GetKeyDown(KeyCode.Escape)) Close();
            else if (Time.frameCount > OpenedFrame &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Confirm();
        }
    }
}
