#if UNITY_EDITOR
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace Perception.World
{
    // 预览沿用 AnimationTrack 的生命周期，不调用运行时 Begin，不暂停世界或消耗区域。
    public sealed partial class DialogueCameraSequence : IAnimationWindowPreview
    {
        private static DialogueCameraSequence _previewOwner;
        private Camera _previewCamera;
        private Vector3 _previewLocalPosition;
        private Vector3 _previewWorldPosition;
        private float _previewSize;

        public void StartPreview()
        {
            if (Application.isPlaying || _viewCamera == null || _focus == null ||
                !isActiveAndEnabled || !AnimationMode.InAnimationMode()) return;
            if (_previewOwner == this && _previewCamera != null) return;
            if (_previewOwner != null) _previewOwner.StopPreview();
            _previewOwner = this;
            _previewCamera = _viewCamera;
            _previewLocalPosition = _previewCamera.transform.localPosition;
            _previewWorldPosition = _previewCamera.transform.position;
            _previewSize = _previewCamera.orthographicSize;

            // 把间接修改的相机也登记为预览属性，Unity 才能保护保存及 Prefab 覆盖。
            RegisterPreviewProperty(_previewCamera.transform, "m_LocalPosition.x", _previewLocalPosition.x);
            RegisterPreviewProperty(_previewCamera.transform, "m_LocalPosition.y", _previewLocalPosition.y);
            RegisterPreviewProperty(_previewCamera.transform, "m_LocalPosition.z", _previewLocalPosition.z);
            RegisterPreviewProperty(_previewCamera, "orthographic size", _previewSize);
            EditorApplication.update += RefreshPreview;
            AssemblyReloadEvents.beforeAssemblyReload += StopPreview;
            EditorApplication.quitting += StopPreview;
            EditorApplication.playModeStateChanged += OnPreviewPlayModeChanged;
            EditorSceneManager.sceneSaving += OnPreviewSceneSaving;
        }

        public void StopPreview()
        {
            EditorApplication.update -= RefreshPreview;
            AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
            EditorApplication.quitting -= StopPreview;
            EditorApplication.playModeStateChanged -= OnPreviewPlayModeChanged;
            EditorSceneManager.sceneSaving -= OnPreviewSceneSaving;
            if (_previewCamera != null)
            {
                _previewCamera.transform.localPosition = _previewLocalPosition;
                _previewCamera.orthographicSize = _previewSize;
            }
            _previewCamera = null;
            if (_previewOwner == this) _previewOwner = null;
        }

        // Timeline 的此回调在动画属性求值之前，因此在属性应用后才更新相机，避免落后一帧。
        public void UpdatePreviewGraph(PlayableGraph graph) { }
        public Playable BuildPreviewGraph(PlayableGraph graph, Playable inputPlayable) => inputPlayable;
        private void OnDidApplyAnimationProperties()
        {
            if (!Application.isPlaying) ApplyPreviewPose();
        }

        private void RefreshPreview()
        {
            if (this == null || !isActiveAndEnabled || _viewCamera != _previewCamera ||
                _focus == null || EditorApplication.isPlayingOrWillChangePlaymode ||
                !AnimationMode.InAnimationMode())
            {
                StopPreview();
                return;
            }
            // 同时支持在预览停留时拖动 Focus、调整目标尺寸。
            ApplyPreviewPose();
        }

        private void ApplyPreviewPose()
        {
            if (_previewCamera == null || _focus == null) return;
            Vector3 target = _focus.position + (Vector3)_focusOffset;
            if (_secondFocus != null)
                target = Vector3.Lerp(target, _secondFocus.position + (Vector3)_focusOffset, Mathf.Clamp01(_secondBlend));
            target.z = _previewWorldPosition.z;
            _previewCamera.transform.position = Vector3.Lerp(_previewWorldPosition, target, Mathf.Clamp01(_blend));
            _previewCamera.orthographicSize = Mathf.Lerp(_previewSize, _focusSize, Mathf.Clamp01(_blend));
        }

        private void OnPreviewPlayModeChanged(PlayModeStateChange state) => StopPreview();

        private void OnPreviewSceneSaving(Scene scene, string path)
        {
            if (_previewCamera == null || (scene != gameObject.scene && scene != _previewCamera.gameObject.scene)) return;
            StopPreview();
            // 保存前退出 Timeline 预览，防止下一次采样把镜头再次留在预览位置。
            if (TimelineEditor.inspectedDirector == _director) TimelineEditor.GetWindow()?.ClearTimeline();
        }

        private static void RegisterPreviewProperty(Component target, string property, float value)
        {
            AnimationMode.AddPropertyModification(
                EditorCurveBinding.FloatCurve("", target.GetType(), property),
                new PropertyModification
                {
                    target = target,
                    propertyPath = property,
                    value = value.ToString("R", CultureInfo.InvariantCulture)
                }, true);
        }
    }
}
#endif
