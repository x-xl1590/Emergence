using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class Door : MonoBehaviour
    {
        [Tooltip("门的实体碰撞体，不能勾选 Is Trigger。所在对象使用 VisionBlocker 层。")]
        [SerializeField] private Collider2D _blocker;
        [Tooltip("独立的防夹 Trigger 区域，必须完整覆盖门的碰撞体并略留余量。")]
        [SerializeField] private ActorOverlapArea _clearance;
        [SerializeField] private SpriteRenderer _visual;
        private readonly HashSet<PressurePlate> _sources = new HashSet<PressurePlate>();
        public bool IsOpen { get; private set; }
        public bool IsPermanentlyUnlocked { get; private set; }
        public event System.Action<bool> OpenChanged;
        public event System.Action PermanentlyUnlocked;
        private bool _hasSimulated;

        private void Awake()
        {
            if (_blocker == null || _blocker.isTrigger || _clearance == null)
            {
                Debug.LogError("Door 需要非 Trigger 的 Blocker 和独立的 Clearance 防夹区域。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            _hasSimulated = false;
            // 首次物理检查前先保持通行，避免出生点与门重叠时夹住实体。
            ApplyOpen(true);
        }

        public void SetSignal(PressurePlate source, bool active)
        {
            if (source == null) return;
            if (active) _sources.Add(source);
            else _sources.Remove(source);
        }

        private void FixedUpdate()
        {
            _sources.RemoveWhere(source => source == null || !source.isActiveAndEnabled);
            // 关闭着的门不能因为有人靠近而自动打开；防夹只延长已经打开的状态。
            bool keepOpen = IsOpen && _clearance.HasActor();
            ApplyOpen(IsPermanentlyUnlocked || _sources.Count > 0 || keepOpen, _hasSimulated);
            _hasSimulated = true;
        }

        /// <summary>本局永久打开；不写入资产，不随死亡或组件重新启用而重置。</summary>
        public void UnlockPermanently()
        {
            bool changed = !IsPermanentlyUnlocked;
            IsPermanentlyUnlocked = true;
            ApplyOpen(true, true);
            if (changed) PermanentlyUnlocked?.Invoke();
        }

        private void ApplyOpen(bool open, bool notify = false)
        {
            bool changed = IsOpen != open;
            IsOpen = open;
            if (_blocker != null) _blocker.enabled = !open;
            // enabled 与 WorldVisualGroup 的 forceRenderingOff 各司其职，闭眼不会被开关门覆盖。
            if (_visual != null) _visual.enabled = !open;
            // 初始化与禁用时的安全放行不是机关被触发，不播放开门声。
            if (notify && changed) OpenChanged?.Invoke(IsOpen);
        }

        private void OnDisable()
        {
            _sources.Clear();
            ApplyOpen(true);
        }
    }
}
