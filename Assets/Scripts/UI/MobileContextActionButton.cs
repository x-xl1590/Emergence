using Perception.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>手机复用同一动作键：可交互时点一下交互，否则按住疾跑；不接管对话推进。</summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class MobileContextActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private PlayerController _player;
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private MobileControlsView _controls;
        [SerializeField] private Button _button;
        [SerializeField] private TMP_Text _label;

        private enum Gesture { None, Interact, Sprint, Cancelled }
        private const int NoPointer = int.MinValue;
        private int _pointerId = NoPointer;
        private Gesture _gesture;
        private PointerEventData _pressEventData;

        public bool IsHolding => _pointerId != NoPointer;
        public bool IsSprintGesture => IsHolding && _gesture == Gesture.Sprint;
        private bool CanUse => isActiveAndEnabled && _controls != null && _controls.CanReceiveInput &&
            _player != null && _player.CanReceiveMovementInput && _input != null && _input.isActiveAndEnabled &&
            _button != null && _button.isActiveAndEnabled && _button.IsInteractable();

        private void Reset() => CacheReferences();
        private void Awake() => CacheReferences();

        private void CacheReferences()
        {
            if (_button == null) _button = GetComponent<Button>();
            if (_controls == null) _controls = GetComponentInParent<MobileControlsView>();
            if (_player == null) return;
            if (_input == null) _input = _player.GetComponent<PlayerInputReader>();
            if (_interaction == null) _interaction = _player.GetComponent<InteractionController>();
        }

        private void OnEnable()
        {
            CacheReferences();
            RefreshContext();
        }

        private void Update() => RefreshContext();

        /// <summary>与键盘 E 共用即时交互筛选；跑入范围只停跑，不自动开始对话或密码输入。</summary>
        public void RefreshContext()
        {
            bool canUse = CanUse;
            bool available = canUse && _interaction != null && _interaction.RefreshAvailableInteraction();
            if (_label != null)
            {
                string text = available ? "交互" : "疾跑";
                if (_label.text != text) _label.text = text;
            }
            if (!canUse)
            {
                if (IsHolding) CancelInput();
                return;
            }
            if (available && IsSprintGesture)
            {
                _input.SetVirtualSprint(false);
                _gesture = Gesture.Cancelled;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left || IsHolding ||
                !CanUse || !_button.IsInteractable()) return;
            _pointerId = eventData.pointerId;
            _pressEventData = eventData;
            bool available = _interaction != null && _interaction.RefreshAvailableInteraction();
            if (available)
            {
                _gesture = Gesture.Interact;
                _input.SetVirtualSprint(false);
                _input.QueueInteract();
            }
            else
            {
                _gesture = Gesture.Sprint;
                _input.SetVirtualSprint(true);
            }
            RefreshContext();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerId != _pointerId || !IsHolding) return;
            ReleaseGesture(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerId != _pointerId || !IsHolding) return;
            CancelInput();
        }

        /// <summary>只清疾跑，不清另一根手指的摇杆；强制取消同时清 Button 的悬停/按下反馈。</summary>
        public void CancelInput() => ReleaseGesture(true);

        private void ReleaseGesture(bool resetButtonFeedback)
        {
            PointerEventData pointer = _pressEventData;
            _pointerId = NoPointer;
            _gesture = Gesture.None;
            _pressEventData = null;
            if (_input != null) _input.SetVirtualSprint(false);
            if (!resetButtonFeedback || pointer == null || _button == null) return;
            _button.OnPointerUp(pointer);
            _button.OnPointerExit(pointer);
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _button.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void OnDisable() => CancelInput();
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelInput();
        }
        private void OnApplicationPause(bool paused)
        {
            if (paused) CancelInput();
        }
    }
}
