using System;
using Perception.Player;
using UnityEngine;
using UnityEngine.Playables;

namespace Perception.World
{
    /// <summary>用 Timeline 曲线移镜头；单目标等待台词，双目标巡看结束后再交给对白。</summary>
    [DisallowMultipleComponent]
    public sealed partial class DialogueCameraSequence : MonoBehaviour
    {
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private PlayerCameraFollow _cameraFollow;
        [SerializeField] private PlayableDirector _director;
        [Tooltip("镜头看向的场景对象，不移动玩家或目标。")]
        [SerializeField] private Transform _focus;
        [Tooltip("可选第二目标。配置后完整播放 Timeline：先看 Focus，再看第二目标，返回玩家后才显示对白。留空保持原单目标流程。")]
        [SerializeField] private Transform _secondFocus;
        [Tooltip("用于给立绘和台词框留出画面空间，单位为世界坐标。")]
        [SerializeField] private Vector2 _focusOffset;
        [SerializeField, Min(0.01f)] private float _focusSize = 2.4f;
        [Tooltip("仅单目标模式：Timeline 到达目标的时间，此处暂停等待读完对白。双目标的停留由 Timeline 曲线决定。")]
        [SerializeField, Min(0f)] private float _holdTime = 2f;
        [Tooltip("由 Timeline 的 AnimationTrack 驱动：0 是原镜头，1 是目标镜头。")]
        [SerializeField, Range(0f, 1f)] private float _blend;
        [Tooltip("双目标 Timeline 驱动：0 看第一个目标，1 看第二个目标；返程仍由 Blend 从 1 降至 0。")]
        [SerializeField, Range(0f, 1f)] private float _secondBlend;

        private Vector3 _initialPosition;
        private Vector3 _targetPosition;
        private Vector3 _secondTargetPosition;
        private bool _tour;
        private float _initialSize;
        private bool _followWasEnabled;
        private bool _ownsCamera;
        private bool _returning;
        private double _duration;
        private double _holdingAt;

        public bool IsRunning { get; private set; }
        public bool IsHolding { get; private set; }
        public bool IsComplete { get; private set; }

        public bool Begin()
        {
            if (!isActiveAndEnabled || IsRunning || _viewCamera == null || _cameraFollow == null ||
                _focus == null || _director == null || !_director.isActiveAndEnabled ||
                _director.playableAsset == null) return false;

            _duration = _director.playableAsset.duration;
            if (double.IsNaN(_duration) || double.IsInfinity(_duration) || _duration <= 0d) return false;
            _tour = _secondFocus != null;
            if (!_tour && _holdTime >= _duration)
            {
                Debug.LogError($"镜头 Timeline 只有 {_duration:F3} 秒，未覆盖 Hold Time（{_holdTime:F3} 秒）及返程。请检查 Timeline 的结束时间，建议使用 Based On Clips。", this);
                return false;
            }

            _initialPosition = _viewCamera.transform.position;
            _initialSize = _viewCamera.orthographicSize;
            _targetPosition = _focus.position + (Vector3)_focusOffset;
            _targetPosition.z = _initialPosition.z;
            _secondTargetPosition = _tour ? _secondFocus.position + (Vector3)_focusOffset : _targetPosition;
            _secondTargetPosition.z = _initialPosition.z;
            _followWasEnabled = _cameraFollow.enabled;
            _ownsCamera = true;
            _cameraFollow.enabled = false;
            _holdingAt = Math.Max(0d, _holdTime);
            _returning = false;
            _blend = 0f;
            _secondBlend = 0f;
            IsComplete = false;
            IsHolding = !_tour && _holdingAt <= 0d;
            IsRunning = true;

            // 世界暂停时，仍由未缩放时间手动推进镜头；不改变全局暂停的归属。
            _director.timeUpdateMode = DirectorUpdateMode.Manual;
            _director.extrapolationMode = DirectorWrapMode.Hold;
            _director.time = 0d;
            _director.Play();
            _director.Evaluate();
            ApplyCameraPose();
            return true;
        }

        private void Update()
        {
            if (!IsRunning) return;
            if (_viewCamera == null || _director == null || !_director.isActiveAndEnabled)
            {
                CancelAndRestore();
                return;
            }
            if (IsHolding) return;

            double endTime = _tour || _returning ? _duration : _holdingAt;
            _director.time = Math.Min(endTime, _director.time + Time.unscaledDeltaTime);
            _director.Evaluate();
            ApplyCameraPose();

            if (_director.time < endTime) return;
            if (_tour || _returning)
            {
                RestoreCamera();
                IsComplete = true;
            }
            else
            {
                IsHolding = true;
            }
        }

        public void ReturnToPlayer()
        {
            if (!IsRunning) return;
            _returning = true;
            IsHolding = false;
        }

        private void ApplyCameraPose()
        {
            float blend = Mathf.Clamp01(_blend);
            Vector3 target = _tour ? Vector3.Lerp(_targetPosition, _secondTargetPosition, Mathf.Clamp01(_secondBlend)) : _targetPosition;
            _viewCamera.transform.position = Vector3.Lerp(_initialPosition, target, blend);
            _viewCamera.orthographicSize = Mathf.Lerp(_initialSize, _focusSize, blend);
        }

        public void CancelAndRestore()
        {
            if (!_ownsCamera) return;
            RestoreCamera();
            IsComplete = false;
        }

        private void RestoreCamera()
        {
            IsRunning = false;
            IsHolding = false;
            _returning = false;
            if (!_ownsCamera) return;
            _ownsCamera = false;

            // Stop 可能恢复 AnimationTrack 的绑定值，先停时间轴再恢复相机，避免末帧回弹。
            if (_director != null) _director.Stop();
            _blend = 0f;
            _secondBlend = 0f;
            if (_viewCamera != null)
            {
                _viewCamera.transform.position = _initialPosition;
                _viewCamera.orthographicSize = _initialSize;
            }
            if (_cameraFollow != null) _cameraFollow.enabled = _followWasEnabled;
        }

        private void OnDisable()
        {
            CancelAndRestore();
#if UNITY_EDITOR
            StopPreview();
#endif
        }

        private void OnDestroy() => OnDisable();
    }
}
