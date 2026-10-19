using Perception.Senses;
using UnityEngine;

namespace Perception.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        [Tooltip("沿用项目已有的 Input Manager 轴，支持 WASD 和方向键。")]
        [SerializeField] private string _horizontalAxis = "Horizontal";
        [SerializeField] private string _verticalAxis = "Vertical";
        [SerializeField] private KeyCode _visionKey = KeyCode.Alpha1;
        [SerializeField] private KeyCode _hearingKey = KeyCode.Alpha2;
        [SerializeField] private KeyCode _touchKey = KeyCode.Alpha3;
        [SerializeField] private KeyCode _smellKey = KeyCode.Alpha4;
        [SerializeField] private KeyCode _interactKey = KeyCode.E;
        [SerializeField] private KeyCode _cancelKey = KeyCode.Escape;
        private Vector2 _virtualMove;
        private bool _virtualSprint;
        private bool _queuedInteract;

#if UNITY_EDITOR
        // 无窗口的隔离检查可临时模拟焦点；正式构建只读取 Unity 原生焦点状态。
        private static System.Func<bool> _editorFocusProbe;
        private static System.Func<KeyCode, bool> _editorKeyDownProbe;
#endif
        public static bool HasApplicationFocus
        {
            get
            {
#if UNITY_EDITOR
                if (_editorFocusProbe != null) return _editorFocusProbe();
#endif
                return Application.isFocused;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFocusProbe()
        {
#if UNITY_EDITOR
            _editorFocusProbe = null;
            _editorKeyDownProbe = null;
#endif
        }

        /// <summary>按实际配置的数字主键给出字母别名，供输入与 HUD 共用；其它主键不自动添加别名。</summary>
        public KeyCode GetAlternateSenseKey(SenseKind kind)
        {
            KeyCode primary;
            switch (kind)
            {
                case SenseKind.Vision: primary = _visionKey; break;
                case SenseKind.Hearing: primary = _hearingKey; break;
                case SenseKind.Touch: primary = _touchKey; break;
                case SenseKind.Smell: primary = _smellKey; break;
                default: return KeyCode.None;
            }
            switch (primary)
            {
                case KeyCode.Alpha1: return KeyCode.Z;
                case KeyCode.Alpha2: return KeyCode.X;
                case KeyCode.Alpha3: return KeyCode.C;
                case KeyCode.Alpha4: return KeyCode.V;
                default: return KeyCode.None;
            }
        }

        private static bool KeyDown(KeyCode key)
        {
            if (key == KeyCode.None) return false;
#if UNITY_EDITOR
            if (_editorKeyDownProbe != null) return _editorKeyDownProbe(key);
#endif
            return Input.GetKeyDown(key);
        }

        /// <summary>触屏只提交意图；实际移动仍由 PlayerController 和 ActorMotor2D 执行。</summary>
        public void SetVirtualMove(Vector2 move)
        {
            _virtualMove = CanReadInput ? Vector2.ClampMagnitude(move, 1f) : Vector2.zero;
        }

        public void SetVirtualSprint(bool held)
        {
            _virtualSprint = CanReadInput && held;
        }

        public void QueueInteract()
        {
            if (CanReadInput) _queuedInteract = true;
        }

        public void ClearVirtualInput()
        {
            _virtualMove = Vector2.zero;
            _virtualSprint = false;
            _queuedInteract = false;
        }

        private bool CanReadInput => isActiveAndEnabled && HasApplicationFocus && Time.timeScale > 0f;

        /// <summary>由 PlayerController.Update 调用一次，避免两个 Update 的执行顺序依赖。</summary>
        public PlayerInputFrame ReadFrame()
        {
            if (!CanReadInput)
            {
                ClearVirtualInput();
                return default;
            }

            var move = new Vector2(Input.GetAxisRaw(_horizontalAxis), Input.GetAxisRaw(_verticalAxis)) + _virtualMove;
            SenseKind toggles = SenseKind.None;
            // 数字键与字母别名写入同一感官位，同帧同时按下也只切换一次。
            if (KeyDown(_visionKey) || KeyDown(GetAlternateSenseKey(SenseKind.Vision))) toggles |= SenseKind.Vision;
            if (KeyDown(_hearingKey) || KeyDown(GetAlternateSenseKey(SenseKind.Hearing))) toggles |= SenseKind.Hearing;
            if (KeyDown(_touchKey) || KeyDown(GetAlternateSenseKey(SenseKind.Touch))) toggles |= SenseKind.Touch;
            if (KeyDown(_smellKey) || KeyDown(GetAlternateSenseKey(SenseKind.Smell))) toggles |= SenseKind.Smell;
            bool interactPressed = Input.GetKeyDown(_interactKey) || _queuedInteract;
            _queuedInteract = false;
            bool sprintHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || _virtualSprint;
            return new PlayerInputFrame(move, toggles, interactPressed, Input.GetKeyDown(_cancelKey), sprintHeld);
        }

        private void OnDisable() => ClearVirtualInput();
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ClearVirtualInput();
        }
        private void OnApplicationPause(bool paused)
        {
            if (paused) ClearVirtualInput();
        }
    }
}
