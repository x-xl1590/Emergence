using Perception.Senses;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>旧 Input Manager 的 Xbox/XInput 采样；同帧确认/返回只交给一个输入入口。</summary>
    public static class GamepadInput
    {
        private const float DeadZone = .22f;
        private static int _sampleFrame = -1;
        private static float _nextDeviceCheck;
        private static bool _available, _usingGamepad, _confirm, _cancel, _pause, _openingHeld;
        private static bool _confirmUsed, _cancelUsed, _pauseUsed;
        private static Vector2 _move, _navigation, _pointerPosition;
        private static SenseKind _toggles;
#if UNITY_EDITOR
        private static bool _editorSample;
#endif

        public static bool Available { get { Sample(); return _available; } }
        public static bool UsingGamepad { get { Sample(); return _usingGamepad; } }
        public static Vector2 Move { get { Sample(); return _move; } }
        public static Vector2 Navigation { get { Sample(); return _navigation; } }
        public static bool ConfirmDown { get { Sample(); return _confirm && !_confirmUsed; } }
        public static bool CancelDown { get { Sample(); return _cancel && !_cancelUsed; } }
        public static bool PauseDown { get { Sample(); return _pause && !_pauseUsed; } }
        public static bool OpeningHeld { get { Sample(); return _openingHeld; } }
        public static SenseKind ToggleSenses { get { Sample(); return _toggles; } }

        public static bool ConsumeConfirm() { Sample(); if (!_confirm || _confirmUsed) return false; _confirmUsed = true; return true; }
        public static bool ConsumeCancel() { Sample(); if (!_cancel || _cancelUsed) return false; _cancelUsed = true; return true; }
        public static bool ConsumePause() { Sample(); if (!_pause || _pauseUsed) return false; _pauseUsed = true; return true; }

        /// <summary>指针进入/点击时立即归还鼠标表现；不会清除任何游戏感官状态。</summary>
        public static void NotifyPointer() { Sample(); _usingGamepad = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _sampleFrame = -1; _nextDeviceCheck = 0;
            _available = _usingGamepad = false;
            _move = _navigation = Vector2.zero;
            _pointerPosition = Input.mousePosition;
            _confirm = _cancel = _pause = _openingHeld = false;
            _confirmUsed = _cancelUsed = _pauseUsed = false;
            _toggles = SenseKind.None;
#if UNITY_EDITOR
            _editorSample = false;
#endif
        }

        private static bool Down(int index) => Input.GetKeyDown(KeyCode.JoystickButton0 + index);

        private static void Sample()
        {
#if UNITY_EDITOR
            if (_editorSample) return;
#endif
            if (_sampleFrame == Time.frameCount) return;
            _sampleFrame = Time.frameCount;
            _confirmUsed = _cancelUsed = _pauseUsed = false;
            _confirm = _cancel = _pause = _openingHeld = false;
            _move = _navigation = Vector2.zero;
            _toggles = SenseKind.None;
            if (!Application.isFocused) { _usingGamepad = false; return; }
            // GetJoystickNames 会分配数组；半秒检查一次，同时允许运行中插拔。
            if (Time.unscaledTime >= _nextDeviceCheck)
            {
                _nextDeviceCheck = Time.unscaledTime + .5f;
                _available = false;
                foreach (string device in Input.GetJoystickNames())
                    if (!string.IsNullOrEmpty(device)) { _available = true; break; }
            }
            bool padPressed = false;
            if (_available)
            {
                _move = FilterStick(new Vector2(Input.GetAxisRaw("Gamepad Move X"), Input.GetAxisRaw("Gamepad Move Y")));
                Vector2 dpad = new Vector2(Input.GetAxisRaw("Gamepad DPad X"), Input.GetAxisRaw("Gamepad DPad Y"));
                _navigation = dpad.sqrMagnitude > .1f ? Vector2.ClampMagnitude(dpad, 1f) : _move;
                _confirm = Down(0); _cancel = Down(1); _pause = Down(7);
                if (Down(4)) _toggles |= SenseKind.Vision;
                if (Down(5)) _toggles |= SenseKind.Hearing;
                if (Down(2)) _toggles |= SenseKind.Touch;
                if (Down(3)) _toggles |= SenseKind.Smell;
                _openingHeld = _move.y > .35f;
                for (int i = 0; i < 10; i++) padPressed |= Down(i);
                if (padPressed || _navigation.sqrMagnitude > .1f) _usingGamepad = true;
            }
            else _usingGamepad = false;
            Vector2 pointer = Input.mousePosition;
            if ((pointer - _pointerPosition).sqrMagnitude > 1f || Input.GetMouseButtonDown(0) ||
                Input.GetMouseButtonDown(1) || (!padPressed && Input.anyKeyDown)) _usingGamepad = false;
            _pointerPosition = pointer;
        }

        /// <summary>径向死区，防摇杆漂移，也不把斜向移动放大。</summary>
        public static Vector2 FilterStick(Vector2 value)
        {
            float magnitude = value.magnitude;
            if (magnitude <= DeadZone) return Vector2.zero;
            return value / magnitude * Mathf.Clamp01((magnitude - DeadZone) / (1f - DeadZone));
        }

#if UNITY_EDITOR
        // 仅供编辑器回归检查；构建中没有模拟输入或可触发的测试入口。
        public static void SetEditorSample(Vector2 move, Vector2 navigation, bool confirm = false,
            bool cancel = false, bool pause = false, SenseKind toggles = SenseKind.None, bool connected = true)
        {
            _editorSample = true; _available = connected; _usingGamepad = connected;
            _move = connected ? FilterStick(move) : Vector2.zero;
            _navigation = connected ? navigation : Vector2.zero;
            _confirm = connected && confirm; _cancel = connected && cancel; _pause = connected && pause;
            _toggles = connected ? toggles : SenseKind.None; _openingHeld = _move.y > .35f;
            _confirmUsed = _cancelUsed = _pauseUsed = false;
        }
        public static void ClearEditorSample() => Reset();
#endif
    }
}
