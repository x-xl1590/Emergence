using Perception.Senses;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>一次采样的不可变命令；切换位表示本帧按下，而非持续按住。</summary>
    public readonly struct PlayerInputFrame
    {
        public Vector2 Move { get; }
        public SenseKind ToggleSenses { get; }
        public bool InteractPressed { get; }
        public bool CancelPressed { get; }
        public bool SprintHeld { get; }

        public PlayerInputFrame(Vector2 move, SenseKind toggleSenses, bool interactPressed = false, bool cancelPressed = false,
            bool sprintHeld = false)
        {
            Move = Vector2.ClampMagnitude(move, 1f);
            ToggleSenses = toggleSenses & SenseKind.All;
            InteractPressed = interactPressed;
            CancelPressed = cancelPressed;
            SprintHeld = sprintHeld;
        }
    }
}
