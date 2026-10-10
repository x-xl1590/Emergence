using UnityEngine;

namespace Perception.World
{
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorOverlapArea))]
    public sealed class PressurePlate : MonoBehaviour
    {
        [SerializeField] private ActorOverlapArea _area;
        [Tooltip("可选。直接控制门时任一个按下即可开门；作为双压力板装置的输入时留空，避免绕过蓄力。")]
        [SerializeField] private Door _door;
        [SerializeField] private SpriteRenderer _visual;
        [SerializeField] private Color _releasedColor = new Color(0.45f, 0.34f, 0.16f);
        [SerializeField] private Color _pressedColor = new Color(1f, 0.75f, 0.2f);
        public bool IsPressed { get; private set; }
        public event System.Action<bool> PressedChanged;

        private void Awake()
        {
            if (_area == null) _area = GetComponent<ActorOverlapArea>();
        }

        private void FixedUpdate()
        {
            bool pressed = _area != null && _area.HasActor();
            bool changed = IsPressed != pressed;
            IsPressed = pressed;
            if (_door != null) _door.SetSignal(this, IsPressed);
            if (_visual != null) _visual.color = IsPressed ? _pressedColor : _releasedColor;
            if (changed) PressedChanged?.Invoke(IsPressed);
        }

        private void OnDisable()
        {
            bool wasPressed = IsPressed;
            IsPressed = false;
            if (_door != null) _door.SetSignal(this, false);
            if (_visual != null) _visual.color = _releasedColor;
            if (wasPressed) PressedChanged?.Invoke(false);
        }
    }
}
