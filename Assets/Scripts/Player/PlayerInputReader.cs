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

        /// <summary>由 PlayerController.Update 调用一次，避免两个 Update 的执行顺序依赖。</summary>
        public PlayerInputFrame ReadFrame()
        {
            if (!isActiveAndEnabled || !Application.isFocused) return default;

            // 原 Horizontal/Vertical 混合了键盘与未经径向死区处理的摇杆；分开采样再择强。
            string horizontal = _horizontalAxis == "Horizontal" ? "Keyboard Move X" : _horizontalAxis;
            string vertical = _verticalAxis == "Vertical" ? "Keyboard Move Y" : _verticalAxis;
            var move = new Vector2(Input.GetAxisRaw(horizontal), Input.GetAxisRaw(vertical));
            if (GamepadInput.Move.sqrMagnitude > move.sqrMagnitude) move = GamepadInput.Move;
            if (MobileInput.Move.sqrMagnitude > move.sqrMagnitude) move = MobileInput.Move;
            SenseKind toggles = GamepadInput.ToggleSenses;
            if (Input.GetKeyDown(_visionKey)) toggles |= SenseKind.Vision;
            if (Input.GetKeyDown(_hearingKey)) toggles |= SenseKind.Hearing;
            if (Input.GetKeyDown(_touchKey)) toggles |= SenseKind.Touch;
            if (Input.GetKeyDown(_smellKey)) toggles |= SenseKind.Smell;
            return new PlayerInputFrame(move, toggles,
                MobileInput.ConsumeInteract() | Input.GetKeyDown(_interactKey) | GamepadInput.ConsumeConfirm(),
                Input.GetKeyDown(_cancelKey) | GamepadInput.ConsumeCancel());
        }
    }
}
