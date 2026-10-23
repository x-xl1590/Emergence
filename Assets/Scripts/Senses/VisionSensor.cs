using System;
using UnityEngine;

namespace Perception.Senses
{
    /// <summary>视觉开启时按游戏摄像机画面判定目标中心，不查询墙体；不负责渲染或 AI。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SenseController))]
    public sealed class VisionSensor : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [Tooltip("玩家实际使用的游戏摄像机。留空时在启用组件时取得 Main Camera；范围随镜头位置、缩放和比例变化。")]
        [SerializeField] private Camera _viewCamera;

        public event Action Invalidated;
        public event Action<bool> VisionStateChanged;
        public bool HasVision => isActiveAndEnabled && _senses != null &&
            _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Vision);

        private void Awake()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_viewCamera == null) _viewCamera = Camera.main;
        }

        private void OnEnable()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_viewCamera == null) _viewCamera = Camera.main;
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

        public bool CanSee(Transform target)
        {
            if (!HasVision || _viewCamera == null || !_viewCamera.isActiveAndEnabled ||
                target == null || !target.gameObject.activeInHierarchy)
                return false;
            Vector3 point = _viewCamera.WorldToViewportPoint(target.position);
            return point.z >= _viewCamera.nearClipPlane && point.z <= _viewCamera.farClipPlane &&
                point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
        }

        private void OnDrawGizmosSelected()
        {
            var view = _viewCamera != null ? _viewCamera : Camera.main;
            if (view == null) return;
            float depth = view.WorldToViewportPoint(transform.position).z;
            Gizmos.color = new Color(0.8f, 0.76f, 0.4f, 0.5f);
            Vector3 a = view.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
            Vector3 b = view.ViewportToWorldPoint(new Vector3(1f, 0f, depth));
            Vector3 c = view.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
            Vector3 d = view.ViewportToWorldPoint(new Vector3(0f, 1f, depth));
            Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, c); Gizmos.DrawLine(c, d); Gizmos.DrawLine(d, a);
        }
    }
}
