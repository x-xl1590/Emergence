using System;
using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>按明确接线的关卡起点启停天气发射组；不改变复活、天气选择或已发射弹丸。</summary>
    [DisallowMultipleComponent]
    public sealed class LevelProjectileActivation : MonoBehaviour
    {
        [Serializable]
        private sealed class LevelGroup
        {
            [SerializeField] internal string _name;
            [Tooltip("进入这些检查点才切换关卡。第三关包含从第四关返回的额外重生点。")]
            [SerializeField] internal Transform[] _entryPoints = new Transform[0];
            [Tooltip("只用于开局/读档确定所属关卡；游玩中到达这些额外检查点不切换弹幕。")]
            [SerializeField] internal Transform[] _resumePoints = new Transform[0];
            [Tooltip("仅放天气发射组，不能放关卡、怪物或机关根。第四关留空。")]
            [SerializeField] internal GameObject[] _weatherRoots = new GameObject[0];
            [NonSerialized] internal bool[] InitiallyActive;
        }

        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private LevelGroup[] _levels = new LevelGroup[0];
        public int ActiveLevelIndex { get; private set; } = -1;

        private void Awake()
        {
            // 只缓存原启用配置，避免把用户手动关闭的发射组擅自打开。
            foreach (var level in _levels)
            {
                level.InitiallyActive = new bool[level._weatherRoots.Length];
                for (int i = 0; i < level._weatherRoots.Length; i++)
                    level.InitiallyActive[i] = level._weatherRoots[i] != null && level._weatherRoots[i].activeSelf;
            }
        }

        private void OnEnable()
        {
            if (_respawn == null)
            {
                Debug.LogError("关卡弹幕启停缺少 PlayerRespawn 引用。", this);
                enabled = false;
                return;
            }
            _respawn.CheckpointChanged += OnCheckpointChanged;
            Refresh(true);
        }

        private void OnDisable()
        {
            if (_respawn != null) _respawn.CheckpointChanged -= OnCheckpointChanged;
            Apply(-1);
        }

        private void OnCheckpointChanged()
        {
            // 读档恢复额外检查点也要找到正确关卡，但正常游玩中的额外检查点保持原发射状态。
            Refresh(SaveSession.HasLaunchRequest && SaveSession.PendingLoad != null);
        }

        private void Refresh(bool includeResumePoints)
        {
            Transform checkpoint = _respawn.CurrentRespawnPoint;
            for (int i = 0; i < _levels.Length; i++)
            {
                if (!Contains(_levels[i]._entryPoints, checkpoint) &&
                    !(includeResumePoints && Contains(_levels[i]._resumePoints, checkpoint))) continue;
                Apply(i);
                return;
            }
            // 未登记的新检查点不能误关当前关卡；首次启动未识别时则不生成跨关弹幕。
            if (ActiveLevelIndex < 0) Apply(-1);
        }

        private void Apply(int activeIndex)
        {
            ActiveLevelIndex = activeIndex;
            // 先关闭其它组，再启用目标，保证第五关 OnEnable 只恢复当前双板对应的天气。
            for (int i = 0; i < _levels.Length; i++)
                if (i != activeIndex) SetActive(_levels[i], false);
            if (activeIndex >= 0) SetActive(_levels[activeIndex], true);
        }

        private static void SetActive(LevelGroup level, bool active)
        {
            for (int i = 0; i < level._weatherRoots.Length; i++)
            {
                var root = level._weatherRoots[i];
                if (root != null) root.SetActive(active && level.InitiallyActive != null && level.InitiallyActive[i]);
            }
        }

        private static bool Contains(Transform[] points, Transform checkpoint)
        {
            if (checkpoint == null) return false;
            foreach (var point in points) if (point == checkpoint) return true;
            return false;
        }
    }
}
