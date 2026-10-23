using System;
using UnityEngine;

namespace Perception.Senses
{
    /// <summary>注视者的双向联系，并根据观察者视觉开关管理自身图像；不禁用碰撞和攻击。</summary>
    [DisallowMultipleComponent]
    public sealed class VisionLink : MonoBehaviour, Perception.AI.IChaseTarget
    {
        [Tooltip("指定玩家的 VisionSensor；预制体实例放入场景后接线。")]
        [SerializeField] private VisionSensor _observer;
        public VisionSensor Observer => _observer;
        public event Action Broken;
        private Renderer[] _renderers;
        private bool[] _originalEnabled;
        private bool _warnedMissingObserver;

        private void OnEnable()
        {
            if (_observer == null && !_warnedMissingObserver)
            {
                Debug.LogWarning("VisionLink 缺少 Observer：请将场景中 Player 的 VisionSensor 拖入，否则怪物会一直隐藏且不会追踪。也可使用 Perception/补齐怪物玩家引用。", this);
                _warnedMissingObserver = true;
            }
            if (_renderers == null)
            {
                _renderers = GetComponentsInChildren<Renderer>(true);
                _originalEnabled = new bool[_renderers.Length];
                for (int i = 0; i < _renderers.Length; i++) _originalEnabled[i] = _renderers[i].enabled;
            }
            Subscribe();
            RefreshVisibility(_observer != null && _observer.HasVision);
        }

        private void OnDisable()
        {
            Unsubscribe();
            RefreshVisibility(false);
            Broken?.Invoke();
        }

        private void OnInvalidated() => Broken?.Invoke();

        public void Bind(VisionSensor observer)
        {
            Unsubscribe();
            _observer = observer;
            if (isActiveAndEnabled) Subscribe();
            RefreshVisibility(isActiveAndEnabled && _observer != null && _observer.HasVision);
            Broken?.Invoke();
        }

        private void Subscribe()
        {
            if (_observer == null) return;
            _observer.Invalidated += OnInvalidated;
            _observer.VisionStateChanged += RefreshVisibility;
        }

        private void Unsubscribe()
        {
            if (_observer == null) return;
            _observer.Invalidated -= OnInvalidated;
            _observer.VisionStateChanged -= RefreshVisibility;
        }

        private void RefreshVisibility(bool visible)
        {
            if (_renderers == null) return;
            // 使用 enabled 控制自身显隐，与世界组的 forceRenderingOff 独立；不误开启原本禁用的图形。
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].enabled = visible && _originalEnabled[i];
        }

        public bool TryGetTarget(out Vector2 position)
        {
            position = default;
            if (!isActiveAndEnabled || _observer == null || !_observer.CanSee(transform)) return false;
            position = _observer.transform.position;
            return true;
        }
    }
}
