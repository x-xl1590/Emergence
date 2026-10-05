using UnityEditor;
using UnityEngine;

namespace Perception.Senses.Editor
{
    [CustomEditor(typeof(SenseController))]
    public sealed class SenseControllerEditor : UnityEditor.Editor
    {
        private static readonly SenseKind[] Kinds =
        {
            SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell
        };
        private static readonly string[] Labels = { "视觉", "听觉", "触觉", "嗅觉" };

        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                DrawDefaultInspector();
            }
            if (!Application.isPlaying) return;

            var senses = (SenseController)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("运行时状态与调试", EditorStyles.boldLabel);
            for (int i = 0; i < Kinds.Length; i++)
            {
                SenseKind kind = Kinds[i];
                bool unlocked = senses.IsUnlocked(kind);
                bool active = senses.IsEnabled(kind);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(Labels[i] + "：" + (!unlocked ? "未获得" : active ? "已开启" : "已关闭"));
                if (GUILayout.Button(!unlocked ? "解锁" : active ? "关闭" : "开启", GUILayout.Width(70f)))
                {
                    if (!unlocked) senses.Unlock(kind);
                    else senses.TryToggle(kind);
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.HelpBox("这些按钮仅用于播放时验证；停止播放会恢复初始配置。感官表现尚未实现。", MessageType.Info);
            Repaint();
        }
    }
}
