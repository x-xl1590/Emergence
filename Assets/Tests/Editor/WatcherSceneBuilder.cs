using System;
using System.Collections.Generic;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在编辑器中生成预制体和已接线的测试场景，不参与运行时生成。</summary>
    public static class WatcherSceneBuilder
    {
        public static string LastScenePath { get; private set; }
        public static string LastPrefabPath { get; private set; }

        [MenuItem("Perception/创建视觉怪物测试场景")]
        public static void Build()
        {
            if (Application.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LastScenePath = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/PerceptionWatcher.unity");
            if (!AssetDatabase.CopyAsset("Assets/Scenes/PerceptionTilemap.unity", LastScenePath))
                throw new InvalidOperationException("无法复制瓦片场景。");
            var scene = EditorSceneManager.OpenScene(LastScenePath);
            var player = Find<PlayerController>();
            var flow = Find<LevelFlow>();
            var group = Find<WorldVisualGroup>();
            var world = group.transform;
            Tilemap walls = null, floor = null;
            foreach (var map in world.GetComponentsInChildren<Tilemap>(true))
            {
                if (map.name == "Walls") walls = map;
                if (map.name == "Floor") floor = map;
            }
            if (walls == null || floor == null) throw new InvalidOperationException("场景缺少 Walls 或 Floor。");
            int blockerLayer = EnsureBlockerLayer();
            walls.gameObject.layer = blockerLayer;
            var sensor = player.GetComponent<VisionSensor>();
            if (sensor == null) sensor = player.gameObject.AddComponent<VisionSensor>();
            Set(sensor, "_senses", player.GetComponent<SenseController>());
            var sensorData = new SerializedObject(sensor);
            sensorData.FindProperty("_viewCamera").objectReferenceValue = Camera.main;
            sensorData.ApplyModifiedPropertiesWithoutUndo();
            var flowData = new SerializedObject(flow);
            flowData.FindProperty("_skipOpening").boolValue = true;
            flowData.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "Enemies");
            LastPrefabPath = AssetDatabase.GenerateUniqueAssetPath("Assets/Prefabs/Enemies/Watcher.prefab");
            var template = new GameObject("Watcher");
            try
            {
                var body = template.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                template.AddComponent<CircleCollider2D>().radius = 0.22f;
                var motor = template.AddComponent<ActorMotor2D>();
                var motorData = new SerializedObject(motor);
                motorData.FindProperty("_moveSpeed").floatValue = 2.2f;
                motorData.ApplyModifiedPropertiesWithoutUndo();
                var link = template.AddComponent<VisionLink>();
                var brain = template.AddComponent<EnemyBrain>();
                Set(brain, "_vision", link);
                Set(brain, "_motor", motor);
                var visual = new GameObject("Body", typeof(SpriteRenderer));
                visual.transform.SetParent(template.transform, false);
                visual.transform.localScale = Vector3.one * 0.9f;
                var renderer = visual.GetComponent<SpriteRenderer>();
                renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Tiles/PrototypeRoom/Tile32.png");
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
                renderer.color = new Color(0.8f, 0.2f, 0.16f, 1f);
                renderer.sortingOrder = 10;
                if (renderer.sprite == null || renderer.sharedMaterial == null)
                    throw new InvalidOperationException("缺少占位图片或材质。");
                PrefabUtility.SaveAsPrefabAsset(template, LastPrefabPath);
            }
            finally { Object.DestroyImmediate(template); }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LastPrefabPath);
            var watcher = (GameObject)PrefabUtility.InstantiatePrefab(prefab, world);
            watcher.transform.localPosition = FindSpawn(floor, world);
            PrefabUtility.RecordPrefabInstancePropertyModifications(watcher.transform);
            Set(watcher.GetComponent<VisionLink>(), "_observer", sensor);
            var groupData = new SerializedObject(group);
            var list = groupData.FindProperty("_renderers");
            var visuals = watcher.GetComponentsInChildren<Renderer>();
            int oldCount = list.arraySize;
            list.arraySize += visuals.Length;
            for (int i = 0; i < visuals.Length; i++) list.GetArrayElementAtIndex(oldCount + i).objectReferenceValue = visuals[i];
            groupData.ApplyModifiedPropertiesWithoutUndo();
            group.SetVisible(false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("WATCHER_SCENE_CREATED: " + LastScenePath + " | " + LastPrefabPath);
        }

        private static Vector3 FindSpawn(Tilemap floor, Transform world)
        {
            float best = float.PositiveInfinity;
            Vector3 result = default;
            foreach (var cell in floor.cellBounds.allPositionsWithin)
            {
                if (!floor.HasTile(cell)) continue;
                Vector3 center = floor.GetCellCenterWorld(cell);
                bool clear = true;
                // 检查身体周围的地板，避免改变格子大小后把怪物放到墙边或窄缝中。
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        if (!floor.HasTile(floor.WorldToCell(center + new Vector3(x * 0.26f, y * 0.26f)))) clear = false;
                if (!clear) continue;
                Vector3 point = world.InverseTransformPoint(floor.GetCellCenterWorld(cell));
                float distance = ((Vector2)point).sqrMagnitude;
                if (distance < 4f || distance > 16f) continue;
                float score = ((Vector2)point - new Vector2(-2.3f, -0.75f)).sqrMagnitude;
                if (score >= best) continue;
                best = score;
                result = point;
            }
            if (float.IsPositiveInfinity(best)) throw new InvalidOperationException("出生点附近没有适合放置注视者的地板格。");
            return result;
        }

        private static int EnsureBlockerLayer()
        {
            int layer = LayerMask.NameToLayer("VisionBlocker");
            if (layer >= 0) return layer;
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = settings.FindProperty("layers");
            for (int i = 8; i < 32; i++)
            {
                if (!string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) continue;
                layers.GetArrayElementAtIndex(i).stringValue = "VisionBlocker";
                settings.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            throw new InvalidOperationException("没有空闲 Layer 可用于视觉阻挡。");
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static T Find<T>() where T : Component
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }
            throw new InvalidOperationException("缺少 " + typeof(T).Name);
        }

        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
