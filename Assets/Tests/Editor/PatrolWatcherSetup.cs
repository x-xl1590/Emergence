using System;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>基于已有 Watcher 创建带固定点位的巡逻预制体，保留原怪物参数。</summary>
    public static class PatrolWatcherSetup
    {
        public const string PrefabPath = "Assets/Prefabs/Enemies/PatrollingWatcher.prefab";
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程批处理。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Perception/接入巡逻视觉怪物")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Object.FindObjectOfType<PlayerController>();
            var respawn = Object.FindObjectOfType<PlayerRespawn>();
            if (player == null || respawn == null) throw new InvalidOperationException("缺少玩家或重生组件。");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                var root = new GameObject("Patrolling Watcher");
                try
                {
                    var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Watcher.prefab");
                    if (source == null) throw new InvalidOperationException("缺少原 Watcher 预制体。");
                    var monster = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                    monster.transform.localPosition = Vector3.zero;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(monster.transform);
                    var route = monster.AddComponent<PatrolRoute>();
                    var points = new GameObject("Patrol Points");
                    points.transform.SetParent(root.transform, false);
                    var data = new SerializedObject(route);
                    var list = data.FindProperty("_points");
                    list.arraySize = 2;
                    for (int i = 0; i < 2; i++)
                    {
                        var point = new GameObject("Point " + (i == 0 ? "A" : "B"));
                        point.transform.SetParent(points.transform, false);
                        point.transform.localPosition = Vector3.right * (i * 2f);
                        list.GetArrayElementAtIndex(i).objectReferenceValue = point.transform;
                    }
                    data.ApplyModifiedPropertiesWithoutUndo();
                    Set(monster.GetComponent<EnemyBrain>(), "_patrol", route);
                    prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                }
                finally { Object.DestroyImmediate(root); }
            }
            if (Object.FindObjectsOfType<PatrolRoute>(true).Length != 0) return;
            Vector3 position = FindClearRoute(player.transform.position, out Vector3 destination);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("接入巡逻视觉怪物");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "创建巡逻怪物");
            instance.transform.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            var pointB = instance.transform.Find("Patrol Points/Point B");
            pointB.position = destination;
            PrefabUtility.RecordPrefabInstancePropertyModifications(pointB);
            Set(instance.GetComponentInChildren<VisionLink>(), "_observer", player.GetComponent<VisionSensor>());
            var respawnData = new SerializedObject(respawn);
            var enemies = respawnData.FindProperty("_enemies");
            int index = enemies.arraySize++;
            enemies.GetArrayElementAtIndex(index).objectReferenceValue = instance.GetComponentInChildren<EnemyBrain>();
            respawnData.ApplyModifiedProperties();
            Selection.activeGameObject = instance;
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Debug.Log("PATROL_WATCHER_SETUP：巡逻预制体与主场景实例已接线，Observer 与重生列表已配置。");
        }

        private static Vector3 FindClearRoute(Vector3 player, out Vector3 destination)
        {
            // 主场景地板可能未铺满，复用已有连通空位搜索，而不是把地板图片当成通行许可。
            var start = HearingSetup.ChoosePosition(player, 5f, Vector2.right);
            var maps = Object.FindObjectsOfType<Tilemap>();
            foreach (float length in new[] { 2f, 1f, 0.5f })
                foreach (var direction in new[] { Vector3.right, Vector3.up, Vector3.left, Vector3.down })
                {
                    bool clear = true;
                    for (int step = 0; step <= 10 && clear; step++)
                    {
                        Vector3 point = start + direction * (length * step / 10f);
                        foreach (var hit in Physics2D.OverlapCircleAll(point, 0.3f))
                            if (!hit.isTrigger) { clear = false; break; }
                        foreach (var map in maps)
                            if (map.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0)
                                for (int x = -1; x <= 1; x++)
                                    for (int y = -1; y <= 1; y++)
                                        if (map.HasTile(map.WorldToCell(point + new Vector3(x * 0.3f, y * 0.3f)))) clear = false;
                    }
                    if (clear) { destination = start + direction * length; return start; }
                }
            throw new InvalidOperationException("未找到短直线巡逻空地，可手动拖入 PatrollingWatcher 预制体并配置点位。");
        }
        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }
    }
}
