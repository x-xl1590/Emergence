using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTests
{
    /// <summary>只整理当前编辑场景的组织层级；保留世界变换、组件配置、物理归属和开场生命周期。</summary>
    public static class SceneHierarchyOrganizer
    {
        private const string ScenePath = "Assets/Scenes/GameScenes.unity";
        private const string ReportDirectory = "Logs/HierarchyOrganization";
        private const string SystemsName = "00_Systems 系统配置";
        private static readonly Dictionary<string, Transform> Groups = new Dictionary<string, Transform>();

        private sealed class Snapshot
        {
            public Transform Transform;
            public string Path;
            public Matrix4x4 Matrix;
            public bool ActiveSelf, ActiveHierarchy, InWorld;
            public string Prefab;
            public Component[] Components;
            public readonly Dictionary<Component, string> Settings = new Dictionary<Component, string>();
            public readonly Dictionary<Collider2D, Rigidbody2D> Bodies = new Dictionary<Collider2D, Rigidbody2D>();
        }

        [MenuItem("Perception/整理/整理当前 GameScenes 层级")]
        public static void Organize()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在非 Play、编译完成的编辑状态整理。");
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("请先打开 GameScenes；整理工具不会替换当前打开的场景。");
            if (scene.GetRootGameObjects().Any(g => g.name == SystemsName))
            {
                Debug.Log("HIERARCHY_ALREADY_ORGANIZED：已有整理分组，不重复移动对象。");
                SceneConfigurationWindow.ShowWindow();
                return;
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var byPath = all.ToDictionary(PathOf);
            if (!byPath.TryGetValue("World", out var world) || !byPath.ContainsKey("World/Room Grid/Walls"))
                throw new InvalidOperationException("场景基础层级与预期不同，未执行整理。");

            Directory.CreateDirectory(ReportDirectory);
            // 先保存当前编辑内容，再复制备份；绝不从旧磁盘场景覆盖编辑器里的修改。
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("整理前场景保存失败。");
            string backup = ReportDirectory + "/GameScenes-before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity";
            File.Copy(ScenePath, backup, false);
            var before = all.Select(t => Capture(t, world)).ToArray();
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("整理 GameScenes 层级");
            Groups.Clear();
            try
            {
                Transform systems = Group(scene, null, SystemsName);
                Transform opening = Group(scene, null, "10_Opening 开场演出");
                Transform independent = Group(scene, null, "40_Independent 常驻区域");
                Transform ui = Group(scene, null, "50_UI 界面");
                Transform legacy = Group(scene, null, "90_Legacy 保留旧对象");
                Transform levels = Group(scene, world, "20_Levels 关卡玩法");
                Transform walls = byPath["World/Room Grid/Walls"];

                foreach (string name in new[] { "Level Flow", "Sound Field", "Player Scent Trail", "Presentation Audio" })
                    MoveIfPresent(byPath, name, systems);
                foreach (string name in new[] { "Opening Sequence", "Opening Suspended Diamond", "Sense Unlock Presentation" })
                    MoveIfPresent(byPath, name, opening);
                foreach (string name in new[] { "Game HUD", "Screen Text", "Opening Prelude", "UI EventSystem" })
                    MoveIfPresent(byPath, name, ui);
                MoveIfPresent(byPath, "Background Music", legacy);
                MoveIfPresent(byPath, "Grid", legacy);
                // 保留重生点内部父子结构，音乐以 IsChildOf 判断所属关卡。
                MoveIfPresent(byPath, "respawn (1)", Group(scene, systems, "Checkpoints 额外重生点"));

                foreach (Transform t in all.Where(t => t.parent == walls).ToArray())
                {
                    if (t.name == "Contact Gold") continue;
                    // 没有独立刚体的触发器原先依附 Walls，保留其静态物理归属。
                    bool inheritedBody = t.GetComponentsInChildren<Collider2D>(true)
                        .Any(c => c.attachedRigidbody != null && !c.attachedRigidbody.transform.IsChildOf(t) && c.attachedRigidbody.transform != t);
                    Transform owner = inheritedBody ? Group(scene, walls, "Static Interactions 静态交互") : levels;
                    Move(t, CategoryGroup(scene, owner, t));
                }
                foreach (Transform t in all.Where(t => t.parent == world).ToArray())
                {
                    if (t == levels || t.name == "Room Grid" || t.name == "Integrated Presentation") continue;
                    if (!t.gameObject.activeSelf && (t.name == "1" || t.name == "1 (1)" || t.name == "3"))
                        Move(t, Group(scene, world, "90_Legacy 停用占位图"));
                    else Move(t, CategoryGroup(scene, levels, t));
                }
                foreach (string name in new[] { "Hearing Noise Area", "Smell Pickup", "RectangularWrapArea", "Scent Marker Examples",
                    "DarknessWatcher", "DarknessWatcher (1)", "Watcher", "Watcher (1)", "Watcher (2)", "Watcher (3)", "new set", "GameObject" })
                {
                    if (!byPath.TryGetValue(name, out var t)) continue;
                    Move(t, CategoryGroup(scene, independent, t));
                    if (name == "new set") Rename(t, "L02_CheckpointTrigger 更新重生点");
                    if (name == "GameObject") Rename(t, "L05_DualPlateCharge 双板触觉蓄力");
                }
                // 根的排序只影响编辑器显示；不改任何脚本或实体的激活状态。
                var roots = new[] { systems, opening, byPath.GetValueOrDefault("Player"), byPath.GetValueOrDefault("Main Camera"), world, independent, ui, legacy };
                for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetSiblingIndex(i);

                Physics2D.SyncTransforms();
                Validate(before, world);
                var report = new StringBuilder("PASS：世界矩阵、启用状态、World归属、组件配置、Prefab来源和碰撞刚体归属保持一致。\n备份：" + backup + "\n\n");
                foreach (var item in before)
                    if (item.Path != PathOf(item.Transform)) report.AppendLine(item.Path + "\n  -> " + PathOf(item.Transform));
                File.WriteAllText(ReportDirectory + "/changes.txt", report.ToString());
                File.WriteAllText(ReportDirectory + "/hierarchy.txt", string.Join("\n", scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => PathOf(t))));
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("整理后场景保存失败。");
                Undo.CollapseUndoOperations(undoGroup);
                Selection.activeGameObject = systems.gameObject;
                SceneConfigurationWindow.ShowWindow();
                Debug.Log("HIERARCHY_ORGANIZATION_PASS：层级已整理并保存，原对象配置验证通过。备份：" + backup);
            }
            catch (Exception error)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                File.WriteAllText(ReportDirectory + "/failure.txt", error.ToString());
                throw;
            }
            finally { Groups.Clear(); }
        }

        private static Snapshot Capture(Transform t, Transform world)
        {
            var snapshot = new Snapshot { Transform = t, Path = PathOf(t), Matrix = t.localToWorldMatrix,
                ActiveSelf = t.gameObject.activeSelf, ActiveHierarchy = t.gameObject.activeInHierarchy,
                InWorld = t == world || t.IsChildOf(world), Prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject),
                Components = t.GetComponents<Component>() };
            foreach (var component in snapshot.Components)
            {
                if (component == null) throw new InvalidOperationException("存在 Missing Script：" + snapshot.Path);
                if (!(component is Transform)) snapshot.Settings[component] = EditorJsonUtility.ToJson(component);
                if (component is Collider2D collider) snapshot.Bodies[collider] = collider.attachedRigidbody;
            }
            return snapshot;
        }

        private static void Validate(IEnumerable<Snapshot> snapshots, Transform world)
        {
            foreach (var item in snapshots)
            {
                Transform t = item.Transform;
                if (t == null) throw new InvalidOperationException("原对象被删除：" + item.Path);
                for (int i = 0; i < 16; i++)
                    if (Mathf.Abs(t.localToWorldMatrix[i] - item.Matrix[i]) > 0.001f)
                        throw new InvalidOperationException("世界变换改变：" + item.Path);
                if (t.gameObject.activeSelf != item.ActiveSelf || t.gameObject.activeInHierarchy != item.ActiveHierarchy ||
                    (t == world || t.IsChildOf(world)) != item.InWorld)
                    throw new InvalidOperationException("启用状态或开场World归属改变：" + item.Path);
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) != item.Prefab ||
                    !item.Components.SequenceEqual(t.GetComponents<Component>()))
                    throw new InvalidOperationException("组件或Prefab来源改变：" + item.Path);
                foreach (var pair in item.Settings)
                    if (EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                        throw new InvalidOperationException("组件序列化配置改变：" + item.Path + " / " + pair.Key.GetType().Name);
                foreach (var pair in item.Bodies)
                    if (pair.Key.attachedRigidbody != pair.Value)
                        throw new InvalidOperationException("碰撞刚体归属改变：" + item.Path);
            }
        }

        private static Transform CategoryGroup(Scene scene, Transform parent, Transform item)
        {
            var types = item.GetComponentsInChildren<Component>(true).Where(c => c != null).Select(c => c.GetType().Name).ToArray();
            string category = types.Contains("DualPlateCharge") || types.Contains("Door") ? "30_Mechanisms 机关" :
                types.Contains("LevelEnd") || types.Contains("RespawnPointTrigger") ? "60_Transfers 出口与检查点" :
                types.Contains("SingingNpc") ? "20_NPC 对话" :
                types.Contains("SensePickup") ? "40_Pickups 感官拾取" :
                types.Contains("ScentMarker") ? "50_Scent 气味线索" :
                types.Contains("EnemyBrain") ? (item.name.StartsWith("Trap") ? "15_Traps 接触陷阱" : "10_Enemies 怪物") :
                types.Contains("PushableBox") ? "35_Boxes 箱子" : "70_Areas 区域与弹幕";
            return Group(scene, Group(scene, parent, LevelName(item.position)), category);
        }

        internal static string LevelName(Vector3 position)
        {
            if (position.x < 30f) return "L01 第一关";
            if (position.x < 110f) return position.y < 40f ? "L02 第二关" : "L03 第三关";
            if (position.x < 170f) return "L04 第四关";
            return position.y < 45f ? "L05 第五关" : "L05_Upper 上方附加区域";
        }

        private static Transform Group(Scene scene, Transform parent, string name)
        {
            string key = (parent != null ? parent.GetInstanceID().ToString() : "root") + "/" + name;
            if (Groups.TryGetValue(key, out var result)) return result;
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            Undo.RegisterCreatedObjectUndo(go, "创建组织分组");
            if (parent != null) Undo.SetTransformParent(go.transform, parent, "设置组织分组");
            // 组织节点保持世界原点和单位比例；不会将旧World偏移重复叠加到实体。
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            Groups.Add(key, go.transform);
            return go.transform;
        }
        private static void MoveIfPresent(Dictionary<string, Transform> items, string path, Transform parent)
        { if (items.TryGetValue(path, out var t)) Move(t, parent); }
        private static void Move(Transform t, Transform parent)
        {
            Undo.SetTransformParent(t, parent, "保持世界变换调整分组");
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        private static void Rename(Transform t, string name)
        {
            Undo.RecordObject(t.gameObject, "命名配置入口");
            t.name = name;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
        }
        internal static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
