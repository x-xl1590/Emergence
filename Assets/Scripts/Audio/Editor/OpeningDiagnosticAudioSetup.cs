using System;
using System.Linq;
using Perception.Audio;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perception.EditorAudio
{
    /// <summary>交付包的增量接线工具：只添加诊断字音，不替换整张场景或其他库条目。</summary>
    public static class OpeningDiagnosticAudioSetup
    {
        private const string CueId = "OPENING_DIAGNOSTIC_TICK";
        private const string ClipPath = "Assets/Audio/OpeningDiagnostic/OPENING_DIAGNOSTIC_TICK.wav";

        [MenuItem("Perception/音频/接入开场机械字音")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出 Play Mode 后接线。");
            var scene = EditorSceneManager.GetActiveScene();
            var preludes = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<OpeningPrelude>(true)).ToArray();
            var managers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SfxManager>(true)).ToArray();
            if (preludes.Length != 1 || managers.Length != 1)
                throw new InvalidOperationException("请打开游戏主场景，需有一个 OpeningPrelude 和一个 SfxManager。");
            var presenter = new SerializedObject(preludes[0]).FindProperty("_diagnosticsPresenter").objectReferenceValue as ScreenTextPresenter;
            var library = managers[0].Library;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (presenter == null || library == null || clip == null)
                throw new InvalidOperationException("缺少 Diagnostics、音效库或机械字音素材，请检查引用。");

            Undo.RecordObject(presenter, "诊断显字与音频同步");
            var presenterData = new SerializedObject(presenter);
            presenterData.FindProperty("_oneCharacterPerFrame").boolValue = true;
            presenterData.ApplyModifiedProperties();
            Undo.RecordObject(library, "接入开场机械字音");
            var data = new SerializedObject(library);
            var cues = data.FindProperty("_cues");
            SerializedProperty entry = null;
            for (int i = 0; i < cues.arraySize; i++)
                if (cues.GetArrayElementAtIndex(i).FindPropertyRelative("_id").stringValue == CueId)
                    entry = cues.GetArrayElementAtIndex(i);
            if (entry == null)
            {
                int index = cues.arraySize; cues.arraySize++;
                entry = cues.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("_id").stringValue = CueId;
                entry.FindPropertyRelative("_clip").objectReferenceValue = clip;
                entry.FindPropertyRelative("_volume").floatValue = .38f;
                entry.FindPropertyRelative("_loop").boolValue = false;
                entry.FindPropertyRelative("_startSeconds").floatValue = 0f;
                entry.FindPropertyRelative("_endSeconds").floatValue = 0f;
                entry.FindPropertyRelative("_minimumInterval").floatValue = 0f;
                entry.FindPropertyRelative("_priority").intValue = 64;
            }
            // 重复执行保留已调好的素材与音量，不覆盖其他库条目。
            data.ApplyModifiedProperties();
            var feedback = presenter.GetComponent<OpeningDiagnosticAudio>();
            if (feedback == null) feedback = Undo.AddComponent<OpeningDiagnosticAudio>(presenter.gameObject);
            Undo.RecordObject(feedback, "接线开场机械字音");
            var binding = new SerializedObject(feedback);
            binding.FindProperty("_presenter").objectReferenceValue = presenter;
            binding.FindProperty("_sfx").objectReferenceValue = managers[0];
            binding.FindProperty("_cueId").stringValue = CueId;
            binding.ApplyModifiedProperties();
            EditorUtility.SetDirty(library);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = presenter.gameObject;
            Debug.Log("开场机械字音已接入 Diagnostics；保存场景即可。重复执行不会重复添加组件。");
        }
    }
}
