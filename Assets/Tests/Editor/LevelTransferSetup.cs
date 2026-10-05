using System;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class LevelTransferSetup
    {
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离批处理工程使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Perception/接入关卡结束点")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var scene = EditorSceneManager.GetActiveScene();
            PlayerRespawn respawn = null;
            LevelEnd existing = null;
            WorldVisualGroup world = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (respawn == null) respawn = root.GetComponentInChildren<PlayerRespawn>(true);
                if (existing == null) existing = root.GetComponentInChildren<LevelEnd>(true);
                if (world == null) world = root.GetComponentInChildren<WorldVisualGroup>(true);
            }
            if (respawn == null || respawn.CurrentRespawnPoint == null) throw new InvalidOperationException("请先配置现有 PlayerRespawn 与 Player Respawn Point。");
            if (existing != null) { Selection.activeGameObject = existing.gameObject; return; }
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("接入关卡结束点");
            var item = new GameObject("Level End", typeof(BoxCollider2D), typeof(LevelEnd));
            Undo.RegisterCreatedObjectUndo(item, "接入关卡结束点");
            item.transform.SetParent(world != null ? world.transform : null, false);
            // 仅给占位点一个不与当前起点重叠的位置，最终位置由关卡编辑摆放。
            item.transform.position = respawn.CurrentRespawnPoint.position + Vector3.right * 2f;
            item.GetComponent<BoxCollider2D>().isTrigger = true;
            item.GetComponent<BoxCollider2D>().size = Vector2.one;
            var data = new SerializedObject(item.GetComponent<LevelEnd>());
            data.FindProperty("_respawn").objectReferenceValue = respawn;
            data.FindProperty("_destination").objectReferenceValue = respawn.CurrentRespawnPoint;
            data.ApplyModifiedPropertiesWithoutUndo();
            Selection.activeGameObject = item;
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undo);
            Debug.Log("LEVEL_TRANSFER_SETUP：Level End 已引用现有 Player Respawn Point。请摆放起点/出口，复制出口并指定其他起点即可双向通行。", item);
        }
    }
}
