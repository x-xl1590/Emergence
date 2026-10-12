using Perception.Player;
using UnityEditor;
using UnityEngine;

namespace Perception.Editor
{
    [CustomEditor(typeof(PlayerSceneJumpTester))]
    public sealed class PlayerSceneJumpTesterEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var tester = (PlayerSceneJumpTester)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("运行时跳关", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("当前流程场景", tester.CurrentScene.ToString());

            if (!EditorApplication.isPlaying)
                EditorGUILayout.HelpBox("进入 Play Mode 后可使用下方按钮；目标场景可在上方选择。", MessageType.Info);

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying || !tester.IsReady))
            {
                if (GUILayout.Button("跳到选择场景（F8）")) tester.JumpToSelectedScene();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("上一场（PageUp）")) tester.JumpToPreviousScene();
                if (GUILayout.Button("下一场（PageDown）")) tester.JumpToNextScene();
                EditorGUILayout.EndHorizontal();

                if (GUILayout.Button("重载当前场景（F9）")) tester.ReloadCurrentScene();
            }
        }
    }
}
