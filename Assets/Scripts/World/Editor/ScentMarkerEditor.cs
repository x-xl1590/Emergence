using UnityEditor;
using UnityEngine;

namespace Perception.World.Editor
{
    [CustomEditor(typeof(ScentMarker))]
    public sealed class ScentMarkerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var marker = (ScentMarker)target;
            if (marker.MarkerShape != ScentMarker.Shape.Path) return;
            EditorGUILayout.HelpBox("选中对象后，可在 Scene 中拖动编号点；顺序决定路径方向。坐标相对本对象，整体移动或复制即可搬运整条路径。", MessageType.Info);
            if (GUILayout.Button("在末尾添加路径点"))
            {
                serializedObject.Update();
                var points = serializedObject.FindProperty("_path");
                int index = points.arraySize++;
                points.GetArrayElementAtIndex(index).vector2Value = index > 0 ?
                    points.GetArrayElementAtIndex(index - 1).vector2Value + Vector2.right : Vector2.zero;
                serializedObject.ApplyModifiedProperties();
            }
        }
        private void OnSceneGUI()
        {
            var marker = (ScentMarker)target;
            if (marker.MarkerShape != ScentMarker.Shape.Path) return;
            serializedObject.Update();
            var points = serializedObject.FindProperty("_path");
            Handles.color = marker.Color;
            for (int i = 0; i < points.arraySize; i++)
            {
                Vector3 position = marker.GetPoint(i);
                Handles.Label(position + Vector3.up * 0.12f, "气味 " + (i + 1));
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.PositionHandle(position, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    points.GetArrayElementAtIndex(i).vector2Value = marker.transform.InverseTransformPoint(moved);
                    serializedObject.ApplyModifiedProperties();
                }
            }
        }
    }
}
