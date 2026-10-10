using UnityEngine;

namespace Perception.Player
{
    public sealed class PlayerCameraFollow : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float _smoothTime = 0.3f;
        private Transform _target;
        private Vector3 _offset;
        private Vector3 _velocity;

        public void BeginFollowing(Transform target, Vector3 initialVelocity = default)
        {
            _target = target;
            _offset = transform.position - target.position;
            _velocity = initialVelocity;
        }

        private void LateUpdate()
        {
            if (_target == null || Time.deltaTime <= 0f) return;
            transform.position = Vector3.SmoothDamp(transform.position, _target.position + _offset,
                ref _velocity, _smoothTime, Mathf.Infinity, Time.deltaTime);
        }

        /// <summary>传送后保持原有构图偏移，直接对齐目标，不从死亡位置缓慢追过来。</summary>
        public void SnapToTarget()
        {
            if (_target == null) return;
            _velocity = Vector3.zero;
            transform.position = _target.position + _offset;
        }
    }
}
