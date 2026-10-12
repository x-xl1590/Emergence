using System;
using UnityEngine;

namespace Perception.Senses
{
    [DisallowMultipleComponent]
    public sealed class SenseController : MonoBehaviour
    {
        [Tooltip("角色创建时已获得的感官；默认无感。只在首次初始化时读取。")]
        [SerializeField] private SenseKind _initialUnlocked = SenseKind.None;
        [Tooltip("初始开启的感官，未解锁的部分会自动排除。")]
        [SerializeField] private SenseKind _initialEnabled = SenseKind.None;

        private SenseState _state;

        /// <summary>先更新状态，再通知订阅者；重复设置不会发出通知。</summary>
        public event Action<SenseChange> Changed;

        public SenseKind Unlocked => State.Unlocked;
        public SenseKind Enabled => State.Enabled;

        // 允许其他组件在自己的 Awake 中查询，不依赖 Unity 的 Awake 调用顺序。
        private SenseState State => _state ?? (_state = new SenseState(_initialUnlocked, _initialEnabled));

        private void Awake()
        {
            _ = State;
        }

        public bool IsUnlocked(SenseKind kind) => State.IsUnlocked(kind);
        public bool IsEnabled(SenseKind kind) => State.IsEnabled(kind);

        public bool Unlock(SenseKind kind)
        {
            if (!State.Unlock(kind)) return false;
            // 获得感官不会强制开启；教学或流程可显式请求开启。
            Changed?.Invoke(new SenseChange(kind, false, false, true, false));
            return true;
        }

        public bool TrySetEnabled(SenseKind kind, bool enabled)
        {
            bool wasEnabled = State.IsEnabled(kind);
            if (!State.TrySetEnabled(kind, enabled)) return false;
            if (wasEnabled != enabled)
            {
                Changed?.Invoke(new SenseChange(kind, true, wasEnabled, true, enabled));
            }
            return true;
        }

        public bool TryToggle(SenseKind kind) => TrySetEnabled(kind, !IsEnabled(kind));

        /// <summary>仅用于载入进度：精确恢复已获得能力，所有感官关闭并通知已有表现订阅者。</summary>
        public void RestoreUnlocked(SenseKind unlocked)
        {
            var previous = State;
            _state = new SenseState(unlocked, SenseKind.None);
            foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
                if (previous.IsUnlocked(kind) != State.IsUnlocked(kind) || previous.IsEnabled(kind))
                    Changed?.Invoke(new SenseChange(kind, previous.IsUnlocked(kind), previous.IsEnabled(kind), State.IsUnlocked(kind), false));
        }

        private void OnValidate()
        {
            _initialUnlocked &= SenseKind.All;
            _initialEnabled &= _initialUnlocked;
        }
    }
}
