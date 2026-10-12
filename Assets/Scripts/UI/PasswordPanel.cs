using Perception.Player;
using Perception.World;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>四位滚轮面板；持有本次暂停，关闭/死亡/禁用时恢复进入前的时间和音频状态。</summary>
    [DisallowMultipleComponent]
    public sealed class PasswordPanel : MonoBehaviour
    {
        [SerializeField, Min(4f)] private float _dragPixelsPerStep = 24f;
        private PasswordTerminal _terminal;
        private Health _health;
        private float _previousTimeScale;
        private bool _previousAudioPause;
        private bool _ownsPause;
        private int _dragIndex = -1;
        private float _dragRemainder;
        private string _message = "";
        private GUIStyle _digitStyle, _labelStyle, _buttonStyle;
        public bool IsOpen => _ownsPause;
        public string Message => _message;
        /// <summary>仅通知声音呈现，不参与密码和暂停判定。</summary>
        public event System.Action Opened;
        public event System.Action<bool> ConfirmationAttempted;
        public event System.Action Closed;

        private void Awake() => _health = GetComponent<Health>();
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
            if (TryGetComponent<ActorMotor2D>(out var motor)) motor.Stop();
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Opened?.Invoke();
            return true;
        }

        public bool Confirm()
        {
            if (!IsOpen || _terminal == null) return false;
            bool accepted = _terminal.TryUnlock();
            ConfirmationAttempted?.Invoke(accepted);
            if (!accepted) { _message = "密码错误，请重试"; return false; }
            Close();
            return true;
        }

        public void Close()
        {
            if (!_ownsPause) return;
            _ownsPause = false;
            _terminal = null;
            _dragIndex = -1;
            GUIUtility.hotControl = 0;
            Time.timeScale = _previousTimeScale;
            AudioListener.pause = _previousAudioPause;
            Closed?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_terminal == null || !_terminal.IsInRange(transform.position) ||
                (_health != null && _health.IsDead)) { Close(); return; }
            // 暂停期间 Update 仍执行，输入不使用 deltaTime。
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Confirm();
        }

        private void OnGUI()
        {
            if (!IsOpen || _terminal == null) return;
            if (_digitStyle == null)
            {
                _digitStyle = new GUIStyle(GUI.skin.box) { font = EmergenceUIFont.Font, fontSize = 38, alignment = TextAnchor.MiddleCenter };
                _labelStyle = new GUIStyle(GUI.skin.label) { font = EmergenceUIFont.Font, fontSize = 17, alignment = TextAnchor.MiddleCenter };
                _buttonStyle = new GUIStyle(GUI.skin.button) { font = EmergenceUIFont.Font };
            }
            float width = Mathf.Min(420f, Screen.width - 24f);
            var panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - 260f) * 0.5f, width, 260f);
            GUI.Box(panel, "");
            GUI.Label(new Rect(panel.x, panel.y + 12, width, 26), "输入四位密码", _labelStyle);
            float slotWidth = (width - 60f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                var slot = new Rect(panel.x + 18 + i * (slotWidth + 8), panel.y + 50, slotWidth, 86);
                GUI.Box(slot, _terminal.GetDigit(i).ToString(), _digitStyle);
                HandleSlot(slot, i);
            }
            GUI.Label(new Rect(panel.x, panel.y + 145, width, 25), "上下拖拽或滚轮调整数字", _labelStyle);
            GUI.Label(new Rect(panel.x, panel.y + 173, width, 25), _message, _labelStyle);
            if (GUI.Button(new Rect(panel.x + 24, panel.y + 211, (width - 60) / 2, 32), "确认 · Enter", _buttonStyle)) Confirm();
            if (GUI.Button(new Rect(panel.x + width / 2 + 6, panel.y + 211, (width - 60) / 2, 32), "关闭 · Esc", _buttonStyle)) Close();
        }

        private void HandleSlot(Rect rect, int index)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive, rect);
            if (e.type == EventType.ScrollWheel && rect.Contains(e.mousePosition))
            {
                if (e.delta.y != 0f) _terminal.StepDigit(index, e.delta.y < 0 ? 1 : -1);
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
            {
                _dragIndex = index;
                _dragRemainder = 0f;
                GUIUtility.hotControl = id;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _dragIndex == index && GUIUtility.hotControl == id)
            {
                _dragRemainder -= e.delta.y;
                int steps = (int)(_dragRemainder / Mathf.Max(4f, _dragPixelsPerStep));
                if (steps != 0) { _terminal.StepDigit(index, steps); _dragRemainder -= steps * Mathf.Max(4f, _dragPixelsPerStep); }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _dragIndex == index && GUIUtility.hotControl == id)
            {
                _dragIndex = -1;
                GUIUtility.hotControl = 0;
                e.Use();
            }
        }
    }
}
