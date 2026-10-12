using System;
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
        /// <summary>该次死亡字幕已提交。0 表示没有可播放文案，不需要等待。</summary>
        public event Action<int> DeathHintRequested;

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
            string text = _defaultDeathText;
            Transform point = _respawn != null ? _respawn.CurrentRespawnPoint : null;
            if (point != null && point.TryGetComponent(out RespawnHint hint) &&
                !string.IsNullOrWhiteSpace(hint.DeathText)) text = hint.DeathText;
            int messageId = 0;
            if (_presenter != null)
            {
                _presenter.Clear();
                if (_presenter.Show(text, 100)) messageId = _presenter.CurrentMessageId;
            }
            DeathHintRequested?.Invoke(messageId);
        }
    }
}
