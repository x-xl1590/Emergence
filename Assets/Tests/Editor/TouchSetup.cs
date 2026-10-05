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
    /// <summary>只增加触觉接线与原型对象，保留现有场景布局和材质。</summary>
    public static class TouchSetup
    {
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离批处理工程使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Perception/接入触觉与环境弹幕")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Find<PlayerController>();
            var group = Find<WorldVisualGroup>();
            if (player == null || group == null) throw new InvalidOperationException("需要主场景中的玩家与 WorldVisualGroup。");
            var projectilePrefab = ProjectilePrefab();
            var boxPrefab = BoxPrefab();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("接入触觉与环境弹幕");
            bool firstInstall = player.GetComponent<TouchDamageReceiver>() == null;
            Add<TouchInteractor>(player.gameObject);
            Add<TouchDamageReceiver>(player.gameObject);
            Add<PlayerHealthPresenter>(player.gameObject);
            if (firstInstall) Edit(player.GetComponent<Health>(), d => d.FindProperty("_maxHealth").intValue = 3);
            bool hasPickup = false;
            foreach (var pickup in All<SensePickup>())
                if (new SerializedObject(pickup).FindProperty("_sense").intValue == (int)SenseKind.Touch) hasPickup = true;
            if (!hasPickup)
            {
                Vector3 point = HearingSetup.ChoosePosition(player.transform.position, 1.3f, Vector2.down);
                var item = New("Touch Pickup", group.transform);
                item.transform.position = point;
                item.AddComponent<CircleCollider2D>().isTrigger = true;
                item.GetComponent<CircleCollider2D>().radius = 0.28f;
                var pickup = item.AddComponent<SensePickup>();
                Edit(pickup, d => d.FindProperty("_sense").intValue = (int)SenseKind.Touch);
                var diamond = item.AddComponent<DiamondVisual>();
                Set(diamond, "_material", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat"));
                Edit(diamond, d =>
                {
                    d.FindProperty("_radius").floatValue = 0.16f;
                    d.FindProperty("_color").colorValue = new Color(0.92f, 0.66f, 0.52f, 0.9f);
                });
            }
            if (Find<PushableBox>() == null)
            {
                Vector3 point = HearingSetup.ChoosePosition(player.transform.position, 2.6f, Vector2.down);
                var box = (GameObject)PrefabUtility.InstantiatePrefab(boxPrefab, group.transform);
                Undo.RegisterCreatedObjectUndo(box, "接入触觉");
                box.name = "Pushable Box";
                box.transform.position = point;
                Edit(group, d =>
                {
                    var list = d.FindProperty("_renderers");
                    int index = list.arraySize++;
                    list.GetArrayElementAtIndex(index).objectReferenceValue = box.GetComponentInChildren<SpriteRenderer>();
                });
            }
            if (Find<AmbientProjectileEmitter>() == null)
            {
                Vector3 point = HearingSetup.ChoosePosition(player.transform.position, 4f, Vector2.down);
                var item = New("Ambient Projectile Area", group.transform);
                item.transform.position = point;
                var emitter = item.AddComponent<AmbientProjectileEmitter>();
                Set(emitter, "_prefab", projectilePrefab);
                Set(emitter, "_worldVisuals", group);
                Edit(emitter, d =>
                {
                    d.FindProperty("_areaSize").vector2Value = new Vector2(2.5f, 0.2f);
                    d.FindProperty("_direction").vector2Value = Vector2.up;
                });
            }
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Undo.CollapseUndoOperations(undo);
            Debug.Log("TOUCH_SETUP：原场景已添加触觉拾取、可推箱和环境弹幕。旧对象位置不变，箱子与弹幕死亡后不复位。");
        }

        private static AmbientProjectile ProjectilePrefab()
        {
            EnsureFolder();
            const string path = "Assets/Prefabs/World/AmbientProjectile.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing.GetComponent<AmbientProjectile>();
            var root = new GameObject("AmbientProjectile");
            root.SetActive(false);
            var visual = root.AddComponent<AmbientProjectileVisual>();
            root.AddComponent<AmbientProjectile>();
            var image = Visual(root.transform, new Vector2(0.09f, 0.18f), new Color(0.88f, 0.79f, 0.88f, 0.5f));
            image.sortingOrder = 8;
            Set(visual, "_image", image);
            root.SetActive(true);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<AmbientProjectile>();
        }

        private static GameObject BoxPrefab()
        {
            EnsureFolder();
            const string path = "Assets/Prefabs/World/PushableBox.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var root = new GameObject("PushableBox", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PushableBox));
            root.GetComponent<BoxCollider2D>().size = new Vector2(0.5f, 0.5f);
            Visual(root.transform, new Vector2(0.5f, 0.5f), new Color(0.58f, 0.39f, 0.23f));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static SpriteRenderer Visual(Transform parent, Vector2 size, Color color)
        {
            var child = new GameObject("Image", typeof(SpriteRenderer));
            child.transform.SetParent(parent, false);
            var image = child.GetComponent<SpriteRenderer>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Tiles/PrototypeRoom/Tile32.png");
            image.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
            image.color = color;
            image.sortingOrder = 4;
            child.transform.localScale = new Vector3(size.x / image.sprite.bounds.size.x, size.y / image.sprite.bounds.size.y, 1f);
            return image;
        }
        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/World")) AssetDatabase.CreateFolder("Assets/Prefabs", "World");
        }
        private static GameObject New(string name, Transform parent)
        {
            var item = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(item, "接入触觉");
            item.transform.SetParent(parent, false);
            return item;
        }
        private static T Add<T>(GameObject item) where T : Component => item.GetComponent<T>() ?? Undo.AddComponent<T>(item);
        private static T Find<T>() where T : Component { var list = All<T>(); return list.Count > 0 ? list[0] : null; }
        private static System.Collections.Generic.List<T> All<T>() where T : Component
        {
            var result = new System.Collections.Generic.List<T>();
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects()) result.AddRange(root.GetComponentsInChildren<T>(true));
            return result;
        }
        private static void Edit(Object target, Action<SerializedObject> edit)
        {
            var data = new SerializedObject(target);
            edit(data);
            data.ApplyModifiedProperties();
        }
        private static void Set(Object target, string field, Object value) => Edit(target, d => d.FindProperty(field).objectReferenceValue = value);
    }
}
