using Perception.World;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Perception.EditorTools
{
    /// <summary>展示镜头目的地及绑定诊断；只编辑当前选中的镜头组件。</summary>
    [CustomEditor(typeof(DialogueCameraSequence))]
    public sealed class DialogueCameraSequenceEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            serializedObject.Update();
            var sequence = (DialogueCameraSequence)target;
            var director = serializedObject.FindProperty("_director").objectReferenceValue as PlayableDirector;
            var camera = serializedObject.FindProperty("_viewCamera").objectReferenceValue as Camera;
            var focus = serializedObject.FindProperty("_focus").objectReferenceValue as Transform;
            var secondFocus = serializedObject.FindProperty("_secondFocus").objectReferenceValue as Transform;
            var animator = sequence.GetComponent<Animator>();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("选择此场景对象后打开 Timeline，开启 Preview 并拖动时间轴。关闭 Preview、切换时间轴或关闭窗口会恢复相机。保存场景时也会退出预览。\nFocus 决定画面中心的位置，Focus Size 决定可见范围；它们不是相对移动距离。", MessageType.Info);
            if (camera != null && focus != null)
            {
                Vector3 targetPosition = focus.position + (Vector3)serializedObject.FindProperty("_focusOffset").vector2Value;
                EditorGUILayout.LabelField("目标世界坐标", $"X {targetPosition.x:F2}，Y {targetPosition.y:F2}");
                EditorGUILayout.LabelField("目标画面高度", (2f * serializedObject.FindProperty("_focusSize").floatValue).ToString("F2") + " 世界单位");
                if (secondFocus != null)
                {
                    Vector3 second = secondFocus.position + (Vector3)serializedObject.FindProperty("_focusOffset").vector2Value;
                    EditorGUILayout.LabelField("第二目标世界坐标", $"X {second.x:F2}，Y {second.y:F2}");
                    EditorGUILayout.HelpBox("双目标：完整播放 Timeline 后再显示对白。Blend 控制离开/返回玩家，Second Blend 控制两目标之间移动；Hold Time 不参与此模式。", MessageType.Info);
                }
            }
            if (camera == null || focus == null || director == null || animator == null)
                EditorGUILayout.HelpBox("请配置 View Camera、Focus、Director，并在本对象上保留 Animator。", MessageType.Warning);
            if (director != null && director.gameObject != sequence.gameObject)
                EditorGUILayout.HelpBox("Director 引用了其他对象。复制组件后请改为本对象的 PlayableDirector，避免操作原演出。", MessageType.Error);
            if (director != null && director.playableAsset is TimelineAsset timeline)
            {
                float hold = serializedObject.FindProperty("_holdTime").floatValue;
                EditorGUILayout.LabelField("Timeline 总时长", secondFocus != null ? $"{timeline.duration:F3} 秒；返回后对白" : $"{timeline.duration:F3} 秒；独白停留点 {hold:F3} 秒");
                if (secondFocus == null && timeline.duration <= hold)
                    EditorGUILayout.HelpBox("Timeline 在抵达目标之前就结束了。请把 Timeline 的 Duration Mode 改为 Based On Clips，或延长结束时间。", MessageType.Error);
                bool mismatch = false;
                foreach (var track in timeline.GetOutputTracks())
                    if (IsCameraBlendTrack(track) && director.GetGenericBinding(track) != animator) mismatch = true;
                if (mismatch)
                {
                    EditorGUILayout.HelpBox("镜头进度轨道没有绑定本对象的 Animator，可能只播放独白而没有正确移镜头。", MessageType.Error);
                    if (animator != null && GUILayout.Button("修复本对象的镜头轨道绑定"))
                    {
                        Undo.RecordObject(director, "修复镜头轨道绑定");
                        foreach (var track in timeline.GetOutputTracks())
                            if (IsCameraBlendTrack(track)) director.SetGenericBinding(track, animator);
                        EditorUtility.SetDirty(director);
                    }
                }
            }
            using (new EditorGUI.DisabledScope(director == null || Application.isPlaying))
            {
                if (GUILayout.Button("打开此对象的 Timeline"))
                    TimelineEditor.GetOrCreateWindow().SetTimeline(director);
            }
        }

        private static bool IsCameraBlendTrack(TrackAsset track)
        {
            if (!(track is AnimationTrack)) return false;
            foreach (var clip in track.GetClips())
                if (clip.asset is AnimationPlayableAsset animation && animation.clip != null)
                    foreach (var binding in AnimationUtility.GetCurveBindings(animation.clip))
                        if (binding.type == typeof(DialogueCameraSequence) && binding.propertyName == "_blend") return true;
            return false;
        }
    }
}
