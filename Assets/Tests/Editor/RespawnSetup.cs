using System;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>给当前主场景补充死亡与重生接线，不创建新场景，不重建现有布局。</summary>
    public static class RespawnSetup
    {
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("此入口仅供隔离批处理工程使用。");
            ConfigurePrefab();
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
        }

        [MenuItem("Perception/接入当前场景的死亡与重生")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var scene = EditorSceneManager.GetActiveScene();
            var player = Find<PlayerController>();
            var flow = Find<LevelFlow>();
            var health = player.GetComponent<Health>();
            if (health == null) health = Undo.AddComponent<Health>(player.gameObject);
            var respawn = flow.GetComponent<PlayerRespawn>();
            if (respawn == null) respawn = Undo.AddComponent<PlayerRespawn>(flow.gameObject);
            var data = new SerializedObject(respawn);
            if (data.FindProperty("_respawnPoint").objectReferenceValue == null)
            {
                var point = new GameObject("Player Respawn Point");
                Undo.RegisterCreatedObjectUndo(point, "创建重生点");
                point.transform.SetParent(flow.transform, false);
                point.transform.SetPositionAndRotation(player.transform.position, player.transform.rotation);
                data.FindProperty("_respawnPoint").objectReferenceValue = point.transform;
            }
            Set(data, "_health", health);
            Set(data, "_player", player);
            Set(data, "_body", player.GetComponent<Rigidbody2D>());
            Set(data, "_motor", player.GetComponent<ActorMotor2D>());
            Set(data, "_senses", player.GetComponent<SenseController>());
            Set(data, "_cameraFollow", Find<PlayerCameraFollow>());
            var enemies = FindAll<EnemyBrain>();
            foreach (var enemy in enemies)
            {
                if (enemy.GetComponent<ContactAttack>() == null) Undo.AddComponent<ContactAttack>(enemy.gameObject);
                ConfigureStopDistance(enemy);
            }
            SetArray(data, "_enemies", enemies);
            SetArray(data, "_wallFeedback", FindAll<WallContactPresenter>());
            data.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            // 交互菜单保留用户保存时机；批处理只保存隔离工程中的副本。
            if (Application.isBatchMode)
            {
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            Debug.Log("RESPAWN_SETUP_READY：主场景已接入生命、接触攻击、重生点与怪物复位。");
        }

        private static void ConfigurePrefab()
        {
            const string path = "Assets/Prefabs/Enemies/Watcher.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<ContactAttack>() == null) root.AddComponent<ContactAttack>();
                ConfigureStopDistance(root.GetComponent<EnemyBrain>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureStopDistance(EnemyBrain enemy)
        {
            var data = new SerializedObject(enemy);
            data.FindProperty("_stopDistance").floatValue = 0.05f;
            data.ApplyModifiedProperties();
        }

        private static T Find<T>() where T : Component
        {
            var all = FindAll<T>();
            if (all.Length == 0) throw new InvalidOperationException("场景缺少 " + typeof(T).Name);
            return all[0];
        }

        private static T[] FindAll<T>() where T : Component
        {
            var result = new System.Collections.Generic.List<T>();
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<T>(true));
            return result.ToArray();
        }

        private static void Set(SerializedObject data, string field, Object value) => data.FindProperty(field).objectReferenceValue = value;
        private static void SetArray(SerializedObject data, string field, Object[] values)
        {
            var array = data.FindProperty(field);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
