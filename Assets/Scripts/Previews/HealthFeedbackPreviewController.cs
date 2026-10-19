using Perception.Player;
using Perception.World;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Previews
{
    /// <summary>
    /// 仅挂独立预览场景。按钮通过正式生命 API 切换状态；红边与回血仍由正式组件处理。
    /// 不连接重生、剧情、存档或关卡流程。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HealthFeedbackPreviewController : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private PlayerHealthRecovery _recovery;
        [SerializeField] private Button _fiveHealth;
        [SerializeField] private Button _twoHealth;
        [SerializeField] private Button _oneHealth;
        [SerializeField] private Button _recover;
        private static readonly Color Idle = new Color(.09f, .15f, .17f, .96f);
        private static readonly Color Selected = new Color(.42f, .11f, .13f, .98f);

        public Health PreviewHealth => _health;
        public bool IsRecovering => _recovery != null && _recovery.enabled;

        private void Start() => ShowOneHealth();

        public void ShowFiveHealth() => ShowHealth(5);
        public void ShowTwoHealth() => ShowHealth(2);
        public void ShowOneHealth() => ShowHealth(1);

        private void ShowHealth(int amount)
        {
            if (_health == null) return;
            if (_recovery != null) _recovery.enabled = false;
            _health.Revive(0f);
            int damage = _health.MaxHealth - Mathf.Clamp(amount, 1, _health.MaxHealth);
            if (damage > 0) _health.TryApplyDamage(damage);
            UpdateButtons();
        }

        /// <summary>重新启用正式恢复组件，其 OnEnable 从完整无伤等待开始。</summary>
        public void BeginRecovery()
        {
            if (_recovery == null || _health == null || _health.IsDead) return;
            _recovery.enabled = false;
            _recovery.enabled = true;
            UpdateButtons();
        }

        private void Update() => UpdateButtons();

        private void UpdateButtons()
        {
            if (_health == null) return;
            bool recovering = IsRecovering;
            SetSelected(_fiveHealth, !recovering && _health.CurrentHealth == 5);
            SetSelected(_twoHealth, !recovering && _health.CurrentHealth == 2);
            SetSelected(_oneHealth, !recovering && _health.CurrentHealth == 1);
            SetSelected(_recover, recovering);
        }

        private static void SetSelected(Button button, bool selected)
        {
            if (button != null && button.targetGraphic != null)
                button.targetGraphic.color = selected ? Selected : Idle;
        }
    }
}
