using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class ScentMarkerSetup
    {
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }
        [MenuItem("Perception/接入固定气味标记与路径")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Object.FindObjectOfType<PlayerController>();
            if (player == null || player.GetComponent<SmellPresenter>() == null || Camera.main == null)
                throw new InvalidOperationException("请先接入玩家嗅觉与主摄像机。");
            var point = MakePrefab("Assets/Prefabs/World/ScentPoint.prefab", ScentMarker.Shape.Point);
            var path = MakePrefab("Assets/Prefabs/World/ScentPath.prefab", ScentMarker.Shape.Path);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("接入永久气味线索");
            var hint = player.GetComponent<SmellHintPresenter>();
            if (hint == null) hint = Undo.AddComponent<SmellHintPresenter>(player.gameObject);
            Set(hint, "_senses", player.GetComponent<SenseController>());
            Set(hint, "_viewCamera", Camera.main);
            Set(player.GetComponent<SmellPresenter>(), "_viewCamera", Camera.main);
            if (Object.FindObjectsOfType<ScentMarker>(true).Length == 0)
            {
                var examples = new GameObject("Scent Marker Examples");
                Undo.RegisterCreatedObjectUndo(examples, "创建气味示例");
                examples.transform.position = player.transform.position;
                var pointInstance = (GameObject)PrefabUtility.InstantiatePrefab(point, examples.transform);
                Undo.RegisterCreatedObjectUndo(pointInstance, "创建气味点");
                pointInstance.transform.localPosition = new Vector3(-1.5f, 0.7f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pointInstance.transform);
                var pathInstance = (GameObject)PrefabUtility.InstantiatePrefab(path, examples.transform);
                Undo.RegisterCreatedObjectUndo(pathInstance, "创建气味路径");
                pathInstance.transform.localPosition = new Vector3(1.2f, -1f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pathInstance.transform);
                Selection.activeGameObject = examples;
            }
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Debug.Log("SCENT_MARKER_SETUP：点与路径示例、淡文字提示已接入；玩家轨迹寿命与容量未修改。");
        }
        private static GameObject MakePrefab(string path, ScentMarker.Shape shape)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var root = new GameObject(shape == ScentMarker.Shape.Point ? "Scent Point" : "Scent Path", typeof(ScentMarker));
            try
            {
                var data = new SerializedObject(root.GetComponent<ScentMarker>());
                data.FindProperty("_shape").enumValueIndex = (int)shape;
                if (shape == ScentMarker.Shape.Path)
                {
                    data.FindProperty("_color").colorValue = new Color(242f / 255f, 163f / 255f, 163f / 255f, 0.28f);
                    data.FindProperty("_hint").stringValue = "一股淡淡的腥味沿地面延伸。";
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }
    }
}
