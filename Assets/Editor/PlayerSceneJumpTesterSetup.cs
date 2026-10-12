using System;
using System.Linq;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Editor
{
    /// <summary>为当前场景的 Player 增量安装跳关测试器，不重建或覆盖其他场景对象。</summary>
    public static class PlayerSceneJumpTesterSetup
    {
        private const string LegacyScenePath = "Assets/Scenes/PerceptionWatcher.unity";

        [MenuItem("Perception/场景流程/给当前 Player 挂跳关测试器")]
        public static void InstallOnCurrentPlayer()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("当前没有可编辑场景。");
            Install(scene, true);
        }

        [MenuItem("Perception/场景流程/给旧整合场景 Player 挂跳关测试器")]
        public static void InstallOnLegacyScenePlayer()
        {
            Scene scene = SceneManager.GetSceneByPath(LegacyScenePath);
            bool openedByTool = !scene.IsValid() || !scene.isLoaded;
            if (openedByTool) scene = EditorSceneManager.OpenScene(LegacyScenePath, OpenSceneMode.Additive);

            try
            {
                Install(scene, !openedByTool);
            }
            finally
            {
                if (openedByTool && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Install(Scene scene, bool selectTester)
        {
            PlayerController player = FindPlayer(scene);
            SceneFlowController flow = FindOrCreateFlow(scene, player);
            PlayerSceneJumpTester tester = player.GetComponent<PlayerSceneJumpTester>();
            if (tester == null) tester = Undo.AddComponent<PlayerSceneJumpTester>(player.gameObject);

            var serializedTester = new SerializedObject(tester);
            serializedTester.FindProperty("_flow").objectReferenceValue = flow;
            serializedTester.ApplyModifiedProperties();

            EditorUtility.SetDirty(flow);
            EditorUtility.SetDirty(tester);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!string.IsNullOrEmpty(scene.path) && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("保存当前场景失败：" + scene.path);

            if (selectTester)
            {
                Selection.activeObject = tester;
                EditorGUIUtility.PingObject(tester);
            }
            Debug.Log("[PlayerSceneJumpTesterSetup] 已给 " + scene.path + " 的 Player 安装跳关测试器。F8 跳到选择场景，PageUp/PageDown 切换前后场，F9 重载。",
                selectTester ? tester : null);
        }

        private static PlayerController FindPlayer(Scene scene)
        {
            PlayerController[] players = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerController>(true)).ToArray();
            if (players.Length == 1) return players[0];
            if (players.Length == 0) throw new InvalidOperationException("当前场景没有 PlayerController，无法安装跳关测试器。");
            throw new InvalidOperationException("当前场景有多个 PlayerController，请先只保留正式 Player。数量：" + players.Length);
        }

        private static SceneFlowController FindOrCreateFlow(Scene scene, PlayerController player)
        {
            SceneFlowController[] flows = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<SceneFlowController>(true)).ToArray();
            if (flows.Length > 1) throw new InvalidOperationException("当前场景有多个 SceneFlowController，无法确定跳关入口。");

            SceneFlowController flow = flows.Length == 1 ? flows[0] : null;
            bool createdFlow = flow == null;
            if (createdFlow)
            {
                LevelFlow legacyFlow = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<LevelFlow>(true)).FirstOrDefault();
                GameObject host = legacyFlow != null ? legacyFlow.gameObject : new GameObject("Scene Flow Test Bridge");
                if (legacyFlow == null) Undo.RegisterCreatedObjectUndo(host, "创建场景流程测试入口");
                flow = Undo.AddComponent<SceneFlowController>(host);
            }

            var serializedFlow = new SerializedObject(flow);
            if (createdFlow)
            {
                serializedFlow.FindProperty("_sceneId").enumValueIndex = (int)ResolveSceneId(scene.path);
                serializedFlow.FindProperty("_resetSessionOnAwake").boolValue = false;
            }
            serializedFlow.FindProperty("_senses").objectReferenceValue = player.GetComponent<SenseController>();
            serializedFlow.FindProperty("_health").objectReferenceValue = player.GetComponent<Health>();
            serializedFlow.ApplyModifiedProperties();
            return flow;
        }

        private static GameSceneId ResolveSceneId(string scenePath)
        {
            for (int i = 0; i < GameSceneCatalog.Count; i++)
            {
                GameSceneDefinition definition = GameSceneCatalog.GetAt(i);
                if (string.Equals(definition.Path, scenePath, StringComparison.OrdinalIgnoreCase)) return definition.Id;
            }

            // 旧整合场景从第一关开始，供迁移期直接测试后续独立场景。
            return GameSceneId.Level01SunlitCourtyard;
        }
    }
}
