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
#endif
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
            if (Input.GetKeyDown(_visionKey)) toggles |= SenseKind.Vision;
            if (Input.GetKeyDown(_hearingKey)) toggles |= SenseKind.Hearing;
            if (Input.GetKeyDown(_touchKey)) toggles |= SenseKind.Touch;
            if (Input.GetKeyDown(_smellKey)) toggles |= SenseKind.Smell;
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
