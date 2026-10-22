using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInputReader), typeof(ActorMotor2D), typeof(SenseController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private SenseController _senses;
        [SerializeField] private InteractionController _interaction;
        [Tooltip("结局挑战关闭此项，只允许死亡选择放弃感官；不影响移动输入。")]
        [SerializeField] private bool _allowSenseSwitching = true;
        [Tooltip("按住 Shift 或手机疾跑键时的移动速度倍率；不影响怪物与开场自动移动。")]
        [SerializeField, Range(1f, 3f)] private float _sprintMultiplier = 1.6f;

        private bool CanReadMovementInput => isActiveAndEnabled && PlayerInputReader.HasApplicationFocus && Time.timeScale > 0f &&
            _input != null && _input.isActiveAndEnabled && _motor != null && _motor.isActiveAndEnabled;
        public bool CanReceiveMovementInput => CanReadMovementInput && (_interaction == null || !_interaction.IsTalking);
        public float SprintMultiplier => Mathf.Clamp(_sprintMultiplier, 1f, 3f);
        public bool IsSprinting => CanReceiveMovementInput && _motor.SpeedMultiplier > 1f &&
            _motor.MoveIntent.sqrMagnitude > 0.0001f;

        /// <summary>键盘与 UI 共用操作条件，避免 UI 绕过开场、重生或暂停限制。</summary>
        public bool CanToggleSenses => _allowSenseSwitching && isActiveAndEnabled && Time.timeScale > 0f &&
            _input != null && _input.isActiveAndEnabled && _senses != null && _senses.isActiveAndEnabled;

        public bool TryToggleSense(SenseKind kind) => CanToggleSenses && _senses.TryToggle(kind);

        private void Reset()
        {
            CacheReferences();
        }

        private void Awake()
        {
            CacheReferences();
        }

        private void CacheReferences()
        {
            if (_input == null) _input = GetComponent<PlayerInputReader>();
            if (_motor == null) _motor = GetComponent<ActorMotor2D>();
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_interaction == null) _interaction = GetComponent<InteractionController>();
        }

        private void Update()
        {
            if (!CanReadMovementInput)
            {
                StopAndClearInput();
                return;
            }

            PlayerInputFrame frame = _input.ReadFrame();
            // 同一帧改变方向并开启触觉时，挤箱使用本帧方向，不滞后一帧。
            _motor.Face(frame.Move);
            if (_senses.isActiveAndEnabled)
            {
                ApplyToggle(frame.ToggleSenses, SenseKind.Vision);
                ApplyToggle(frame.ToggleSenses, SenseKind.Hearing);
                ApplyToggle(frame.ToggleSenses, SenseKind.Touch);
                ApplyToggle(frame.ToggleSenses, SenseKind.Smell);
            }
            if (_interaction != null) _interaction.HandleInput(frame.InteractPressed, frame.CancelPressed);
            if (!CanReceiveMovementInput) { StopAndClearInput(); return; }
            bool sprinting = frame.SprintHeld && frame.Move.sqrMagnitude > 0.0001f;
            _motor.SetMoveIntent(frame.Move, sprinting ? SprintMultiplier : 1f);
        }

        private void ApplyToggle(SenseKind requested, SenseKind kind)
        {
            if ((requested & kind) != 0) TryToggleSense(kind);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) StopAndClearInput();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) StopAndClearInput();
        }

        private void OnDisable()
        {
            if (_interaction != null) _interaction.EndConversation();
            StopAndClearInput();
        }

        private void StopAndClearInput()
        {
            if (_motor != null) _motor.Stop();
            if (_input != null) _input.ClearVirtualInput();
        }
    }
}
