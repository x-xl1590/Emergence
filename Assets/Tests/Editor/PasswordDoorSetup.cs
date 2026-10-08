using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class PasswordDoorSetup
    {
        public const string PrefabPath = "Assets/Prefabs/World/PasswordDoor.prefab";
        public static void BuildBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            BuildPrefab();
        }

        private static GameObject BuildPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null) return prefab;
            var root = new GameObject("Password Door");
            root.SetActive(false);
            try
            {
                var doorObject = new GameObject("Door", typeof(Door), typeof(SoundEmitter), typeof(MechanismSoundRelay));
                doorObject.transform.SetParent(root.transform, false);
                var blocker = new GameObject("Blocker", typeof(BoxCollider2D));
                blocker.transform.SetParent(doorObject.transform, false);
                blocker.layer = LayerMask.NameToLayer("VisionBlocker");
                blocker.GetComponent<BoxCollider2D>().size = new Vector2(0.5f, 1f);
                var clearance = new GameObject("Clearance", typeof(BoxCollider2D), typeof(ActorOverlapArea));
                clearance.transform.SetParent(doorObject.transform, false);
                clearance.GetComponent<BoxCollider2D>().isTrigger = true;
                clearance.GetComponent<BoxCollider2D>().size = new Vector2(0.7f, 1.2f);
                var door = doorObject.GetComponent<Door>();
                Set(door, "_blocker", blocker.GetComponent<BoxCollider2D>());
                Set(door, "_clearance", clearance.GetComponent<ActorOverlapArea>());
                Set(door, "_visual", Visual(doorObject.transform, new Vector2(0.5f, 1f), new Color(0.35f, 0.5f, 0.6f)));
                var terminalObject = new GameObject("Password Terminal", typeof(PasswordTerminal));
                terminalObject.transform.SetParent(root.transform, false);
                terminalObject.transform.localPosition = Vector3.left * 0.85f;
                Set(terminalObject.GetComponent<PasswordTerminal>(), "_door", door);
                Visual(terminalObject.transform, new Vector2(0.35f, 0.45f), new Color(0.75f, 0.68f, 0.4f));
                root.SetActive(true);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [MenuItem("Perception/添加密码门")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Object.FindObjectOfType<PlayerController>();
            if (player == null) throw new InvalidOperationException("请在主场景中操作，需要 Player。");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(BuildPrefab());
            Undo.RegisterCreatedObjectUndo(instance, "添加密码门");
            instance.transform.position = player.transform.position + Vector3.right * 2.5f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            Selection.activeGameObject = instance;
            BindSelected();
        }

        [MenuItem("Perception/接线选中密码门")]
        public static void BindSelected()
        {
            if (Application.isPlaying || Selection.activeGameObject == null) return;
            var terminal = Selection.activeGameObject.GetComponentInChildren<PasswordTerminal>(true);
            var player = Object.FindObjectOfType<PlayerController>();
            if (terminal == null || player == null || terminal.gameObject.scene != player.gameObject.scene)
                throw new InvalidOperationException("请选择主场景中密码门的根对象。");
            if (player.GetComponent<PasswordPanel>() == null) Undo.AddComponent<PasswordPanel>(player.gameObject);
            var data = new SerializedObject(player.GetComponent<VisionPresenter>());
            var groups = data.FindProperty("_worldGroups");
            WorldVisualGroup group = null;
            for (int i = 0; i < groups.arraySize && group == null; i++)
                group = groups.GetArrayElementAtIndex(i).objectReferenceValue as WorldVisualGroup;
            if (group == null) throw new InvalidOperationException("玩家 VisionPresenter 缺少 World Groups。");
            var visuals = new SerializedObject(group);
            var list = visuals.FindProperty("_renderers");
            foreach (var renderer in Selection.activeGameObject.GetComponentsInChildren<Renderer>(true))
            {
                bool exists = false;
                for (int i = 0; i < list.arraySize; i++) exists |= list.GetArrayElementAtIndex(i).objectReferenceValue == renderer;
                if (!exists) list.GetArrayElementAtIndex(list.arraySize++).objectReferenceValue = renderer;
            }
            visuals.ApplyModifiedProperties();
            var field = Object.FindObjectOfType<SoundField>();
            foreach (var sound in Selection.activeGameObject.GetComponentsInChildren<SoundEmitter>(true)) Set(sound, "_field", field);
            Debug.Log("密码门接线完成：默认密码 1234，输入初始 0000。请摆放门与终端后保存场景。", terminal);
        }

        private static SpriteRenderer Visual(Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject("Visual", typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Tiles/PrototypeRoom/Tile32.png");
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
            if (renderer.sprite == null) throw new InvalidOperationException("缺少 Tile32 占位图片。");
            go.transform.localScale = new Vector3(size.x / renderer.sprite.bounds.size.x, size.y / renderer.sprite.bounds.size.y, 1);
            renderer.color = color;
            renderer.sortingOrder = 5;
            return renderer;
        }

        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }
    }
}
