using UnityEngine;

namespace Perception.World
{
    /// <summary>挂在重生目标点上的死亡文案；随当前检查点切换，不管理重生过程。</summary>
    [DisallowMultipleComponent]
    public sealed class RespawnHint : MonoBehaviour
    {
        [Tooltip("此点成为当前重生点后，玩家死亡时显示。留空使用默认死亡提示。")]
        [SerializeField, TextArea(2, 6)] private string _deathText = string.Empty;
        public string DeathText => _deathText;
        [Tooltip("此检查点本次游玩累计多少次真实死亡后才提示；主动重试不计入。")]
        [SerializeField, Min(1)] private int _minimumDeaths = 1;
        [SerializeField] private bool _requiresVisionUnlock;
        [SerializeField] private bool _showOnce;
        private int _deaths;
        private bool _shown;

        /// <summary>只由原死亡字幕调用；未解锁视觉的序章不消耗第一关提示计数。</summary>
        public string RegisterDeath(bool hasVision)
        {
            if (!isActiveAndEnabled || (_requiresVisionUnlock && !hasVision)) return string.Empty;
            _deaths++;
            if (_deaths < Mathf.Max(1, _minimumDeaths) || (_showOnce && _shown)) return string.Empty;
            _shown = true;
            return _deathText;
        }
    }
}
