using System;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在当前场景创建已接线的机关；不保存场景、不改变现有瓦片，支持整体撤销。</summary>
    public static class PressurePlateSetup
    {
        [MenuItem("Perception/添加压力板与门")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var scene = EditorSceneManager.GetActiveScene();
            WorldVisualGroup group = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                group = root.GetComponentInChildren<WorldVisualGroup>(true);
                if (group != null) break;
            }
            int layer = LayerMask.NameToLayer("VisionBlocker");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Tiles/PrototypeRoom/Tile32.png");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
            if (group == null || layer < 0 || sprite == null || material == null)
                throw new InvalidOperationException("请在主场景操作：需要 WorldVisualGroup、VisionBlocker 层和现有 Tile32 图片、TileUnlit 材质。");

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("添加压力板与门");
            var pair = new GameObject("Pressure Plate and Door");
            Undo.RegisterCreatedObjectUndo(pair, "添加压力板与门");
            pair.SetActive(false);
            pair.transform.SetParent(group.transform, false);
            if (Selection.activeTransform != null && Selection.activeTransform.gameObject.scene == scene)
                pair.transform.position = Selection.activeTransform.position;

            var plateObject = new GameObject("Pressure Plate", typeof(BoxCollider2D), typeof(ActorOverlapArea), typeof(PressurePlate));
            plateObject.transform.SetParent(pair.transform, false);
            var plateBox = plateObject.GetComponent<BoxCollider2D>();
            plateBox.isTrigger = true;
            plateBox.size = new Vector2(0.8f, 0.8f);
            var plateVisual = Visual(plateObject.transform, sprite, material, plateBox.size, new Color(0.45f, 0.34f, 0.16f), 2);

            var doorObject = new GameObject("Door", typeof(Door));
            doorObject.transform.SetParent(pair.transform, false);
            doorObject.transform.localPosition = new Vector3(2f, 0f, 0f);
            var blocker = new GameObject("Blocker", typeof(BoxCollider2D));
            blocker.transform.SetParent(doorObject.transform, false);
            blocker.layer = layer;
            blocker.GetComponent<BoxCollider2D>().size = new Vector2(0.5f, 1f);
            var doorVisual = Visual(doorObject.transform, sprite, material, new Vector2(0.5f, 1f), new Color(0.4f, 0.65f, 0.75f), 5);
            var clearance = new GameObject("Clearance", typeof(BoxCollider2D), typeof(ActorOverlapArea));
            clearance.transform.SetParent(doorObject.transform, false);
            clearance.GetComponent<BoxCollider2D>().isTrigger = true;
            clearance.GetComponent<BoxCollider2D>().size = new Vector2(0.7f, 1.2f);

            var door = doorObject.GetComponent<Door>();
            Set(door, "_blocker", blocker.GetComponent<Collider2D>());
            Set(door, "_clearance", clearance.GetComponent<ActorOverlapArea>());
            Set(door, "_visual", doorVisual);
            Set(plateObject.GetComponent<PressurePlate>(), "_door", door);
            Set(plateObject.GetComponent<PressurePlate>(), "_visual", plateVisual);

            var data = new SerializedObject(group);
            var renderers = data.FindProperty("_renderers");
            int index = renderers.arraySize;
            renderers.arraySize += 2;
            renderers.GetArrayElementAtIndex(index).objectReferenceValue = plateVisual;
            renderers.GetArrayElementAtIndex(index + 1).objectReferenceValue = doorVisual;
            data.ApplyModifiedProperties();
            pair.SetActive(true);
            Selection.activeGameObject = pair;
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undo);
            Debug.Log("机关已接线。请将 Door 移到瓦片门洞，Pressure Plate 移到可站立位置；调整尺寸后保存场景。", pair);
        }

        private static SpriteRenderer Visual(Transform parent, Sprite sprite, Material material, Vector2 size, Color color, int order)
        {
            var item = new GameObject("Visual", typeof(SpriteRenderer));
            item.transform.SetParent(parent, false);
            item.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
            var renderer = item.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
