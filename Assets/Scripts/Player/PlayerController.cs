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

        /// <summary>键盘与 UI 共用操作条件，避免 UI 绕过开场、重生或暂停限制。</summary>
        public bool CanUseInput => isActiveAndEnabled && Time.timeScale > 0f &&
            _input != null && _input.isActiveAndEnabled;
        public bool CanToggleSenses => CanUseInput && _senses != null && _senses.isActiveAndEnabled;

        public bool TryToggleSense(SenseKind kind) => CanToggleSenses && _senses.TryToggle(kind);

        /// <summary>屏幕交互键共用玩家控制许可，NPC 与终端规则仍由原控制器决定。</summary>
        public void TryInteract()
        {
            if (!CanUseInput || _interaction == null) return;
            _interaction.HandleInput(true, false);
            // EventSystem 的点击可能晚于本帧 Update；当帧停止，和键盘 E 的路径保持一致。
            if (_interaction.IsTalking && _motor != null) _motor.Stop();
        }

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
            if (Time.timeScale <= 0f)
            {
                _motor.Stop();
                return;
            }

            PlayerInputFrame frame = _input.ReadFrame();
            if (_senses.isActiveAndEnabled)
            {
                ApplyToggle(frame.ToggleSenses, SenseKind.Vision);
                ApplyToggle(frame.ToggleSenses, SenseKind.Hearing);
                ApplyToggle(frame.ToggleSenses, SenseKind.Touch);
                ApplyToggle(frame.ToggleSenses, SenseKind.Smell);
            }
            if (_interaction != null) _interaction.HandleInput(frame.InteractPressed, frame.CancelPressed);
            if (Time.timeScale <= 0f) { _motor.Stop(); return; }
            _motor.SetMoveIntent(_interaction != null && _interaction.IsTalking ? Vector2.zero : frame.Move);
        }

        private void ApplyToggle(SenseKind requested, SenseKind kind)
        {
            if ((requested & kind) != 0) TryToggleSense(kind);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _motor != null) _motor.Stop();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && _motor != null) _motor.Stop();
        }

        private void OnDisable()
        {
            if (_interaction != null) _interaction.EndConversation();
            if (_motor != null) _motor.Stop();
        }
    }
}
