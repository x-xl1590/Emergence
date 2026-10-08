using System;
using UnityEngine;

namespace Perception.Senses
{
    /// <summary>全周视觉判定：感官开启、距离范围、阻挡层无遮挡；不负责渲染或 AI。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SenseController))]
    public sealed class VisionSensor : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField, Min(0.01f)] private float _range = 6f;
        [Tooltip("只选择遮挡视觉的墙体层，不包含玩家、怪物或拾取触发器。")]
        [SerializeField] private LayerMask _blockerMask;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[1];

        public event Action Invalidated;
        public event Action<bool> VisionStateChanged;
        public float Range => _range;
        public bool HasVision => isActiveAndEnabled && _senses != null &&
            _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Vision);

        private void Awake()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
        }

        private void OnEnable()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_senses != null) _senses.Changed += OnSenseChanged;
            VisionStateChanged?.Invoke(HasVision);
        }

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            Invalidated?.Invoke();
            VisionStateChanged?.Invoke(false);
        }

        private void OnSenseChanged(SenseChange change)
        {
            if (change.Kind != SenseKind.Vision) return;
            if (!change.IsEnabled) Invalidated?.Invoke();
            VisionStateChanged?.Invoke(HasVision);
        }

        public bool CanSee(Transform target, bool ignoreObstacles = false)
        {
            if (!isActiveAndEnabled || _senses == null || !_senses.isActiveAndEnabled ||
                !_senses.IsEnabled(SenseKind.Vision) || target == null || !target.gameObject.activeInHierarchy)
                return false;
            Vector2 origin = transform.position;
            Vector2 destination = target.position;
            if ((destination - origin).sqrMagnitude > _range * _range) return false;
            if (ignoreObstacles) return true;
            // 只需要知道是否存在一个阻挡物，复用单元素缓冲区；触发器不遮挡视觉。
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_blockerMask);
            return Physics2D.Linecast(origin, destination, filter, _hits) == 0;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.8f, 0.76f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, _range);
        }
    }
}
