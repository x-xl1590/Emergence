using Perception.Player;
using Perception.World;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>将死亡事件转成字幕请求；每次死亡读取当前检查点，避免缓存旧房间文案。</summary>
    [DisallowMultipleComponent]
    public sealed class DeathTextRelay : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private ScreenTextPresenter _presenter;
        [Tooltip("重生点没有配置死亡提示时使用；也留空则不显示。")]
        [SerializeField, TextArea(2, 6)] private string _defaultDeathText = string.Empty;
        [Tooltip("弹幕致死专用文案，覆盖当前重生点的死亡文字；留空则不显示弹幕死亡字幕。")]
        [SerializeField, TextArea(2, 6)] private string _projectileDeathText = "若你选择触碰，便要接受疼痛";

        private void OnEnable()
        {
            if (_health != null) _health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Died -= OnDied;
        }

        private void OnDied()
        {
            if (_presenter == null || (_respawn != null && _respawn.IsRetrying)) return;
            string text = _defaultDeathText;
            if (_health.LastDamageSource == Health.DamageSource.Projectile) text = _projectileDeathText;
            else
            {
                Transform point = _respawn != null ? _respawn.CurrentRespawnPoint : null;
                if (point != null && point.TryGetComponent(out RespawnHint hint) &&
                    !string.IsNullOrWhiteSpace(hint.DeathText)) text = hint.DeathText;
            }
            _presenter.Clear();
            _presenter.Show(text, 100);
        }
    }
}
