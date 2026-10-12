using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Flow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Editor
{
    /// <summary>只创建缺失的场景骨架，不覆盖任何 agent 已经编辑的场景内容。</summary>
    public static class SceneStructureSetup
    {
        [MenuItem("Perception/场景流程/创建缺失的七个场景")]
        public static void CreateMissingScenes()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                EnsureSceneDirectory();
                for (int i = 0; i < GameSceneCatalog.Count; i++) CreateSceneIfMissing(GameSceneCatalog.GetAt(i));
                UpdateBuildSettings();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[SceneStructureSetup] 七个内容场景和 Build Settings 已就绪；已存在场景均未覆盖。");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        public static void CreateAllFromBatch()
        {
            CreateMissingScenes();
            ValidateOrThrow();
            EditorApplication.Exit(0);
        }

        [MenuItem("Perception/场景流程/验证场景结构")]
        public static void ValidateMenu()
        {
            ValidateOrThrow();
            Debug.Log("[SceneStructureSetup] 场景结构验证通过。");
        }

        public static void ValidateOrThrow()
        {
            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            if (buildScenes.Length < GameSceneCatalog.Count)
                throw new InvalidOperationException("Build Settings 中的正式场景数量不足。");

            for (int i = 0; i < GameSceneCatalog.Count; i++)
            {
                GameSceneDefinition definition = GameSceneCatalog.GetAt(i);
                if (!File.Exists(definition.Path)) throw new FileNotFoundException("缺少正式场景。", definition.Path);
                if (!buildScenes[i].enabled || buildScenes[i].path != definition.Path)
                    throw new InvalidOperationException("Build Settings 顺序错误：" + definition.Path);

                Scene scene = EditorSceneManager.OpenScene(definition.Path, OpenSceneMode.Single);
                SceneFlowController[] flows = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<SceneFlowController>(true)).ToArray();
                if (flows.Length != 1 || flows[0].SceneId != definition.Id)
                    throw new InvalidOperationException(definition.Path + " 必须且只能有一个匹配的 SceneFlowController。");
                if (definition.Id == GameSceneId.Opening && !flows[0].ResetsSessionOnAwake)
                    throw new InvalidOperationException("开场场景必须在 Awake 清空上一局会话。");
                if (definition.Id != GameSceneId.Opening && flows[0].ResetsSessionOnAwake)
                    throw new InvalidOperationException(definition.Path + " 不应清空跨关会话。");
            }
        }

        private static void EnsureSceneDirectory()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder(GameSceneCatalog.SceneRoot))
                AssetDatabase.CreateFolder("Assets/Scenes", "Game");
        }

        private static void CreateSceneIfMissing(GameSceneDefinition definition)
        {
            if (File.Exists(definition.Path)) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.055f, 1f);

            var flowObject = new GameObject("Scene Flow");
            SceneFlowController flow = flowObject.AddComponent<SceneFlowController>();
            var serializedFlow = new SerializedObject(flow);
            serializedFlow.FindProperty("_sceneId").enumValueIndex = (int)definition.Id;
            serializedFlow.FindProperty("_resetSessionOnAwake").boolValue = definition.Id == GameSceneId.Opening;
            serializedFlow.ApplyModifiedPropertiesWithoutUndo();

            string contentName = definition.Id == GameSceneId.Opening ? "Opening Content" :
                definition.Id == GameSceneId.Ending ? "Ending Content" : "Level Content";
            new GameObject(contentName);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, definition.Path))
                throw new IOException("保存场景失败：" + definition.Path);
        }

        private static void UpdateBuildSettings()
        {
            var ordered = new List<EditorBuildSettingsScene>();
            var canonicalPaths = new HashSet<string>();
            for (int i = 0; i < GameSceneCatalog.Count; i++)
            {
                string path = GameSceneCatalog.GetAt(i).Path;
                canonicalPaths.Add(path);
                ordered.Add(new EditorBuildSettingsScene(path, true));
            }

            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (!canonicalPaths.Contains(scene.path)) ordered.Add(scene);
            EditorBuildSettings.scenes = ordered.ToArray();
        }
    }
}
