using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class SmellSetup
    {
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }
        [MenuItem("Perception/接入嗅觉与玩家轨迹")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Object.FindObjectOfType<PlayerController>();
            if (player == null) throw new InvalidOperationException("缺少玩家。");
            const string materialPath = "Assets/Art/Scent/ScentSmoke.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                var shader = Shader.Find("Perception/Scent Smoke");
                if (shader == null) throw new InvalidOperationException("缺少 ScentSmoke.shader。");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("接入嗅觉轨迹");
            var trail = Object.FindObjectOfType<ScentTrail>();
            if (trail == null)
            {
                var root = new GameObject("Player Scent Trail");
                Undo.RegisterCreatedObjectUndo(root, "创建气味记录");
                trail = Undo.AddComponent<ScentTrail>(root);
            }
            Set(Add<ScentTrailEmitter>(player.gameObject), "_trail", trail);
            var presenter = Add<SmellPresenter>(player.gameObject);
            Set(presenter, "_trail", trail);
            Set(presenter, "_senses", player.GetComponent<SenseController>());
            Set(presenter, "_smokeMaterial", material);
            bool hasPickup = false;
            foreach (var pickup in Object.FindObjectsOfType<SensePickup>(true))
                if (new SerializedObject(pickup).FindProperty("_sense").intValue == (int)SenseKind.Smell) hasPickup = true;
            if (!hasPickup)
            {
                var item = new GameObject("Smell Pickup");
                Undo.RegisterCreatedObjectUndo(item, "创建嗅觉拾取物");
                item.transform.position = HearingSetup.ChoosePosition(player.transform.position, 1.6f, Vector2.left);
                var collider = Undo.AddComponent<CircleCollider2D>(item);
                collider.isTrigger = true;
                collider.radius = 0.28f;
                var pickup = Undo.AddComponent<SensePickup>(item);
                var data = new SerializedObject(pickup);
                data.FindProperty("_sense").intValue = (int)SenseKind.Smell;
                data.FindProperty("_enableOnPickup").boolValue = true;
                data.ApplyModifiedProperties();
                var diamond = Undo.AddComponent<DiamondVisual>(item);
                Set(diamond, "_material", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat"));
                data = new SerializedObject(diamond);
                data.FindProperty("_radius").floatValue = 0.16f;
                data.FindProperty("_color").colorValue = new Color(0.68f, 0.82f, 0.58f, 0.9f);
                data.ApplyModifiedProperties();
            }
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("SMELL_SETUP：气味记录、玩家采样与烟雾表现、嗅觉拾取物已接线。");
        }
        private static T Add<T>(GameObject target) where T : Component =>
            target.TryGetComponent<T>(out var item) ? item : Undo.AddComponent<T>(target);
        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }
    }
}
