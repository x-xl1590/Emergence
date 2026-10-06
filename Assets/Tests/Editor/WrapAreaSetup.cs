using System;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class WrapAreaSetup
    {
        public const string PrefabPath = "Assets/Prefabs/World/RectangularWrapArea.prefab";
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }
        [MenuItem("Perception/接入矩形边界循环区域")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Object.FindObjectOfType<PlayerController>();
            var relocation = Object.FindObjectOfType<PlayerRespawn>();
            if (player == null || relocation == null) throw new InvalidOperationException("缺少玩家或 PlayerRespawn。");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                var template = new GameObject("Rectangular Wrap Area", typeof(BoxCollider2D));
                try
                {
                    template.GetComponent<BoxCollider2D>().isTrigger = true;
                    template.GetComponent<BoxCollider2D>().size = new Vector2(12, 8);
                    template.AddComponent<RectangularWrapArea>();
                    prefab = PrefabUtility.SaveAsPrefabAsset(template, PrefabPath);
                }
                finally { Object.DestroyImmediate(template); }
            }
            if (Object.FindObjectsOfType<RectangularWrapArea>(true).Length > 0) return;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "创建矩形循环区域");
            instance.transform.position = player.transform.position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            var data = new SerializedObject(instance.GetComponent<RectangularWrapArea>());
            data.FindProperty("_player").objectReferenceValue = player;
            data.FindProperty("_relocation").objectReferenceValue = relocation;
            data.ApplyModifiedProperties();
            // 未知迷宫实际边界，先提供已接线的未启用实例，摆放完成后由关卡作者开启。
            instance.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            Selection.activeGameObject = instance;
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Debug.Log("WRAP_SETUP：已创建未启用的矩形循环设施；调整范围并确保对边空地后启用。");
        }
    }
}
