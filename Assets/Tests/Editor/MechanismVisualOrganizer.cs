using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>将前两关表现收回机关内部，保留实体身份与物理归属；不整理其他关卡。</summary>
    public static class MechanismVisualOrganizer
    {
        private const string Report = "Logs/MechanismOrganization";
        private const string Prefabs = "Assets/Prefabs/World/Mechanisms";
        private static T Read<T>(Component component, string field) where T : Object =>
            new SerializedObject(component).FindProperty(field).objectReferenceValue as T;
        private static string PathOf(Component component) => SceneHierarchyOrganizer.PathOf(component.transform);
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static bool IsTarget(Component source) => source != null &&
            (PathOf(source).Contains("/L01 第一关/") || PathOf(source).Contains("/L02 第二关/"));

        [MenuItem("Perception/整理/第一二关机关美术收回对象内部")]
        public static void Organize()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请等待编译完成并退出 Play。");
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            var adapters = All<CartoonCourtyardMechanismVisual>(scene).Where(v =>
                IsTarget(Read<PressurePlate>(v, "_plate")) || IsTarget(Read<Door>(v, "_door"))).ToArray();
            if (adapters.Length == 0) throw new InvalidOperationException("没有找到前两关已接线的机关表现。");
            var detached = adapters.Where(v => v.gameObject != Read<PressurePlate>(v, "_plate")?.gameObject &&
                v.gameObject != Read<Door>(v, "_door")?.gameObject).ToArray();
            if (detached.Length == 0)
            {
                ExportPrefabs(scene);
                CheckPrefabs();
                Debug.Log("MECHANISM_ALREADY_ORGANIZED：保留已有机关与预制体配置。");
                return;
            }
            // 旧控制器将拆到各机关上，拒绝静默破坏指向旧组件的外部引用。
            foreach (var component in All<Component>(scene).Where(c => c != null && !(c is Transform)))
            {
                using (var data = new SerializedObject(component))
                {
                    var p = data.GetIterator();
                    while (p.Next(true))
                        if (p.propertyType == SerializedPropertyType.ObjectReference && detached.Contains(p.objectReferenceValue))
                            throw new InvalidOperationException("旧表现组件被引用，未调整：" + component.name + "/" + p.propertyPath);
                }
            }
            Directory.CreateDirectory(Report);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存当前编辑内容。");
            string backup = Report + "/GameScenes-before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity";
            File.Copy(scene.path, backup, false);
            var components = All<Component>(scene).Where(c => c != null && !(c is Transform) && !detached.Contains(c)).ToDictionary(c => c, c => EditorJsonUtility.ToJson(c));
            var matrices = All<Transform>(scene).ToDictionary(t => t, t => t.localToWorldMatrix);
            var bodies = All<Collider2D>(scene).ToDictionary(c => c, c => c.attachedRigidbody);
            var removed = new HashSet<Transform>();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("机关美术与逻辑同对象组织");
            try
            {
                foreach (var adapter in detached)
                {
                    var plate = Read<PressurePlate>(adapter, "_plate");
                    var door = Read<Door>(adapter, "_door");
                    if (Read<SensePickup>(adapter, "_pickup") != null) throw new InvalidOperationException("当前整理范围不包含拾取物。");
                    var world = Read<WorldVisualGroup>(adapter, "_world");
                    if (plate != null)
                    {
                        var image = Read<SpriteRenderer>(adapter, "_plateVisual");
                        var original = Read<SpriteRenderer>(plate, "_visual");
                        MoveImage(image, plate.transform, original);
                        var replacement = Undo.AddComponent<CartoonCourtyardMechanismVisual>(plate.gameObject);
                        replacement.Configure(world, plate, null, null, image, null, null,
                            Read<Sprite>(adapter, "_plateIdle"), Read<Sprite>(adapter, "_platePressed"), null, null,
                            OriginalImages(adapter, plate.transform));
                        replacement.enabled = adapter.enabled;
                        EditorUtility.SetDirty(replacement);
                    }
                    if (door != null)
                    {
                        var image = Read<SpriteRenderer>(adapter, "_doorVisual");
                        var original = Read<SpriteRenderer>(door, "_visual");
                        MoveImage(image, door.transform, original);
                        var replacement = Undo.AddComponent<CartoonCourtyardMechanismVisual>(door.gameObject);
                        replacement.Configure(world, null, door, null, null, image, null, null, null,
                            Read<Sprite>(adapter, "_gateClosed"), Read<Sprite>(adapter, "_gateOpen"),
                            OriginalImages(adapter, door.transform));
                        replacement.enabled = adapter.enabled;
                        EditorUtility.SetDirty(replacement);
                    }
                    var oldOwner = adapter.gameObject;
                    Undo.DestroyObjectImmediate(adapter);
                    // 只删除无引用、无其他内容的空组织节点，不删除旧拾取物等保留对象。
                    if (oldOwner.transform.childCount == 0 && oldOwner.GetComponents<Component>().Length == 1 && !Referenced(scene, oldOwner))
                    {
                        removed.Add(oldOwner.transform);
                        Undo.DestroyObjectImmediate(oldOwner);
                    }
                }
                foreach (var pair in components)
                    if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                        throw new InvalidOperationException("原玩法、渲染或碰撞配置改变：" + pair.Key);
                foreach (var pair in matrices)
                {
                    if (removed.Contains(pair.Key)) continue;
                    if (pair.Key == null) throw new InvalidOperationException("非空对象被移除。");
                    for (int i = 0; i < 16; i++)
                        if (Mathf.Abs(pair.Key.localToWorldMatrix[i] - pair.Value[i]) > 0.0001f)
                            throw new InvalidOperationException("世界变换改变：" + pair.Key.name);
                }
                foreach (var pair in bodies)
                    if (pair.Key.attachedRigidbody != pair.Value) throw new InvalidOperationException("碰撞刚体归属改变。");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("整理结果保存失败。");
                Undo.CollapseUndoOperations(undo);
                File.WriteAllText(Report + "/scene.txt", "PASS：原玩法、渲染、瓦片、碰撞、存档参数及世界变换保持不变；旧复合表现拆入各机关；backup=" + backup);
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
            ExportPrefabs(scene);
            CheckPrefabs();
            Selection.activeGameObject = All<PressurePlate>(scene).First(p => PathOf(p).Contains("/L02 第二关/")).gameObject;
            Debug.Log("MECHANISM_ORGANIZATION_PASS：前两关机关表现已收回对象内部，独立预制体和针对性检查完成。");
        }

        private static Renderer[] OriginalImages(Component adapter, Transform owner)
        {
            var list = new SerializedObject(adapter).FindProperty("_originalVisuals");
            return Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as Renderer)
                .Where(r => r != null && (r.transform == owner || r.transform.IsChildOf(owner))).ToArray();
        }
        private static void MoveImage(SpriteRenderer image, Transform owner, SpriteRenderer legacy)
        {
            if (image == null || image.GetComponent<Collider2D>() != null) throw new InvalidOperationException("目标图片无效或含碰撞体。");
            Undo.SetTransformParent(image.transform, owner, "保持世界变换收回机关图片");
            if (legacy != null && legacy != image && legacy.name == "Visual")
            {
                Undo.RecordObject(legacy.gameObject, "标记兼容旧图片");
                legacy.name = "Legacy Visual 原状态图";
            }
            Undo.RecordObject(image.gameObject, "命名美术子对象");
            image.name = "Visual";
        }
        private static bool Referenced(Scene scene, GameObject owner)
        {
            foreach (var component in All<Component>(scene).Where(c => c != null && !(c is Transform)))
            {
                using (var data = new SerializedObject(component))
                {
                    var p = data.GetIterator();
                    while (p.Next(true))
                        if (p.propertyType == SerializedPropertyType.ObjectReference &&
                            (p.objectReferenceValue == owner || p.objectReferenceValue == owner.transform)) return true;
                }
            }
            return false;
        }

        private static void ExportPrefabs(Scene scene)
        {
            if (!AssetDatabase.IsValidFolder(Prefabs)) AssetDatabase.CreateFolder("Assets/Prefabs/World", "Mechanisms");
            Component[] sources = {
                All<PressurePlate>(scene).Single(p => PathOf(p).Contains("/L01 第一关/")),
                All<Door>(scene).Single(d => PathOf(d).Contains("/L01 第一关/"))
            };
            foreach (var source in sources)
            {
                string path = Prefabs + "/" + (source is PressurePlate ? "PressurePlate" : "Door") + ".prefab";
                if (File.Exists(path)) continue; // 后续用户手动修改的模板不覆盖。
                // SaveAsPrefabAsset 不把场景原物体转换成实例，场景身份与引用完全保留。
                if (PrefabUtility.SaveAsPrefabAsset(source.gameObject, path) == null) throw new IOException("导出预制体失败。");
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    root.transform.localPosition = Vector3.zero;
                    foreach (var identity in root.GetComponentsInChildren<SaveIdentity>(true))
                    {
                        var data = new SerializedObject(identity);
                        data.FindProperty("_id").stringValue = "";
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        [MenuItem("Perception/整理/接线选中机关的声场与存档标识")]
        public static void WireSelected()
        {
            var owner = Selection.activeGameObject;
            if (EditorApplication.isPlayingOrWillChangePlaymode || owner == null || !owner.scene.IsValid() || EditorUtility.IsPersistent(owner))
                throw new InvalidOperationException("请在编辑模式选中场景里的机关实例。");
            if (owner.GetComponent<PressurePlate>() == null && owner.GetComponent<Door>() == null)
                throw new InvalidOperationException("请选择 PressurePlate 或 Door 根对象。");
            var world = owner.GetComponentInParent<WorldVisualGroup>(true);
            if (world == null) throw new InvalidOperationException("请先把机关放在 World 的对应关卡分组内。");
            var field = All<SoundField>(owner.scene).Single();
            var adapter = owner.GetComponent<CartoonCourtyardMechanismVisual>();
            if (adapter != null)
            {
                var data = new SerializedObject(adapter);
                data.FindProperty("_world").objectReferenceValue = world;
                data.ApplyModifiedProperties();
            }
            foreach (var emitter in owner.GetComponentsInChildren<SoundEmitter>(true))
            {
                var data = new SerializedObject(emitter);
                data.FindProperty("_field").objectReferenceValue = field;
                data.ApplyModifiedProperties();
            }
            var identity = owner.GetComponent<SaveIdentity>();
            if (identity != null && (string.IsNullOrEmpty(identity.Id) || All<SaveIdentity>(owner.scene).Any(i => i != identity && i.Id == identity.Id)))
            {
                var data = new SerializedObject(identity);
                data.FindProperty("_id").stringValue = Guid.NewGuid().ToString("N");
                data.ApplyModifiedProperties();
            }
            Debug.Log("机关声场与显隐已接线；只为当前选中实例补齐/去重存档ID。压力板目标门仍由 Inspector 指定。", owner);
        }

        [MenuItem("Perception/检查/机关预制体表现与变换")]
        public static void CheckPrefabs()
        {
            foreach (string name in new[] { "PressurePlate", "Door" })
            {
                var root = PrefabUtility.LoadPrefabContents(Prefabs + "/" + name + ".prefab");
                try
                {
                    var adapter = root.GetComponent<CartoonCourtyardMechanismVisual>();
                    var image = Read<SpriteRenderer>(adapter, name == "Door" ? "_doorVisual" : "_plateVisual");
                    if (image.transform.parent != root.transform) throw new Exception("图片不是机关直接子对象。");
                    image.transform.localPosition += new Vector3(0.17f, -0.12f, 0);
                    image.transform.localRotation = Quaternion.Euler(0, 0, 23);
                    image.transform.localScale *= 0.7f;
                    root.transform.position += new Vector3(2, 3, 0);
                    root.transform.localScale *= 1.4f;
                    Matrix4x4 matrix = image.transform.localToWorldMatrix;
                    var plate = root.GetComponent<PressurePlate>();
                    var door = root.GetComponent<Door>();
                    if (plate != null) typeof(PressurePlate).GetField("<IsPressed>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(plate, true);
                    if (door != null) door.UnlockPermanently();
                    adapter.RefreshVisuals(true);
                    Sprite expected = Read<Sprite>(adapter, plate != null ? "_platePressed" : "_gateOpen");
                    if (image.sprite != expected || image.forceRenderingOff) throw new Exception("状态换图或视觉开启异常。");
                    adapter.RefreshVisuals(false);
                    if (!image.forceRenderingOff) throw new Exception("视觉关闭没有隐藏。");
                    if (plate != null) typeof(PressurePlate).GetField("<IsPressed>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(plate, false);
                    adapter.RefreshVisuals(true);
                    if (plate != null && image.sprite != Read<Sprite>(adapter, "_plateIdle")) throw new Exception("压力板释放没有恢复。");
                    if (image.transform.localToWorldMatrix != matrix) throw new Exception("换图覆盖了编辑器调整的变换。");
                    foreach (var identity in root.GetComponentsInChildren<SaveIdentity>(true))
                        if (!string.IsNullOrEmpty(identity.Id)) throw new Exception("预制体不应携带场景对象的存档ID。");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Directory.CreateDirectory(Report);
            File.WriteAllText(Report + "/checks.txt", "PASS：预制体图片为机关子对象；移动/缩放/旋转与自定义偏移经换图后保持；压下/释放、开门图片、视觉开关通过；模板不携带场景存档ID。未进入Play。");
            Debug.Log("MECHANISM_PREFAB_CHECKS_PASS");
        }
    }
}
