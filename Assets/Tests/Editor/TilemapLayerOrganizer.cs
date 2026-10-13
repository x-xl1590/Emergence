using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>编辑器一次性整理：按关卡命名，删除经引用检查的旧画布，不修改瓦片或物理数据。</summary>
    public static class TilemapLayerOrganizer
    {
        public const string CollisionName = "ALL_碰撞墙_全关卡";
        private const string DirectoryPath = "Logs/TilemapOrganization";
        private static readonly Dictionary<string, string> Uses = new Dictionary<string, string>
        {
            { "Level01 Ground", "地面" }, { "Level01 Grass", "草地" },
            { "Level01 Canopy", "树冠" }, { "Level01 Water", "水面" },
            { "Level02_Ground", "雪地" }, { "Level02_Paving", "道路" },
            { "Level02_Snow_Transitions", "雪地边缘" }, { "Level02_Hedge_Display", "树篱外观" },
            { "Level03_Ground", "洞穴地面" }, { "Level03_Rock_Display", "岩壁外观" },
            { "Level04 Cream Ground", "浅色地面" }, { "Level04 Sage Beds", "植被地块" },
            { "Floor Artwork", "补充地面" }, { "Walls Artwork", "旧墙外观" },
            { "Walls (1) Artwork", "旧墙外观" }, { "00 Garden Grass", "旧草地" },
            { "01 Garden Floor", "旧庭院地面" }, { "03 Hedge Top", "旧树篱顶部" },
            { "02 Thin Hedge Shade", "旧树篱阴影" }, { "01b Ground Under Hedge Edges", "旧树篱底边" }
        };

        private sealed class Entry
        {
            public Tilemap Map;
            public string Path, Name, Reason;
            public bool Remove;
        }

        private static Scene CurrentScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请退出 Play 并等待编译结束。");
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            return scene;
        }

        private static Component[] Components(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Component>(true)).Where(c => c != null).ToArray();

        private static List<Entry> Plan(Scene scene)
        {
            var components = Components(scene);
            var result = new List<Entry>();
            foreach (var map in components.OfType<Tilemap>())
            {
                string path = SceneHierarchyOrganizer.PathOf(map.transform);
                string level = Enumerable.Range(1, 5).Select(i => "L0" + i)
                    .FirstOrDefault(s => path.Contains("Level" + s.Substring(1) + "_"));
                string name = map.name;
                if (map.GetComponent<TilemapCollider2D>() != null) name = CollisionName;
                else if (level != null && Uses.TryGetValue(map.name, out var use)) name = level + "_" + use;
                else if (path == "World/Room Grid/Floor") name = "ALL_旧灰盒地面";
                else if (map.name == "Tilemap") name = "LEGACY_空画布";

                var entry = new Entry { Map = map, Path = path, Name = name };
                bool knownLegacy = path == "World/Room Grid/Floor" || path == "90_Legacy 保留旧对象/Grid/Tilemap" ||
                    level != null && (map.name.EndsWith(" Artwork", StringComparison.Ordinal) ||
                    new[] { "00 Garden Grass", "01 Garden Floor", "03 Hedge Top", "02 Thin Hedge Shade", "01b Ground Under Hedge Edges" }.Contains(map.name));
                var renderer = map.GetComponent<TilemapRenderer>();
                bool unused = map.GetUsedTilesCount() == 0 || renderer != null && !renderer.enabled;
                bool pureLeaf = map.transform.childCount == 0 && map.GetComponents<Component>()
                    .All(c => c is Transform || c is Tilemap || c is TilemapRenderer) && map.GetComponentInParent<Animator>() == null;
                var blockers = new List<string>();
                if (knownLegacy && unused && pureLeaf)
                {
                    foreach (var component in components)
                    {
                        if (component.gameObject == map.gameObject || component is Transform) continue;
                        using (var data = new SerializedObject(component))
                        {
                            var p = data.GetIterator();
                            while (p.Next(true))
                            {
                                if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                                Object target = p.objectReferenceValue;
                                bool pointsHere = target == map.gameObject || target is Component c && c.gameObject == map.gameObject;
                                if (!pointsHere) continue;
                                // 世界显隐仅控制 forceRenderingOff，不会重新启用禁用的旧 Renderer；可从注册表移除。
                                if (component is WorldVisualGroup && p.propertyPath.StartsWith("_renderers.Array.data[", StringComparison.Ordinal) && target == renderer) continue;
                                blockers.Add(component.GetType().Name + "." + p.propertyPath);
                            }
                        }
                    }
                    entry.Remove = blockers.Count == 0;
                }
                entry.Reason = entry.Remove ? (map.GetUsedTilesCount() == 0 ? "空画布，无玩法引用" : "已关闭渲染的旧外观，无玩法引用") :
                    blockers.Count > 0 ? "保留引用：" + string.Join(",", blockers) : "保留现有地图、碰撞或子对象";
                result.Add(entry);
            }
            var duplicates = result.Where(e => !e.Remove).GroupBy(e => e.Name).Where(g => g.Count() > 1).ToArray();
            if (duplicates.Length > 0) throw new InvalidOperationException("命名仍有重复，请检查：" + string.Join(",", duplicates.Select(g => g.Key)));
            return result;
        }

        private static string Report(IEnumerable<Entry> entries) => string.Join("\n", entries.Select(e =>
            (e.Remove ? "REMOVE" : "KEEP") + " | " + e.Path + " -> " + e.Name + " | tiles=" + e.Map.GetUsedTilesCount() +
            " | " + e.Reason));

        [MenuItem("Perception/整理/检查瓦片图层")]
        public static void Inspect()
        {
            Directory.CreateDirectory(DirectoryPath);
            File.WriteAllText(DirectoryPath + "/plan.txt", Report(Plan(CurrentScene())));
            Debug.Log("TILEMAP_INSPECT_PASS：报告见 " + DirectoryPath + "/plan.txt");
        }

        [MenuItem("Perception/整理/统一瓦片命名并清理旧画布")]
        public static void Organize()
        {
            var scene = CurrentScene();
            var entries = Plan(scene);
            Directory.CreateDirectory(DirectoryPath);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存当前编辑内容，未整理。");
            string backup = DirectoryPath + "/GameScenes-before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity";
            File.Copy(scene.path, backup, false);
            string report = Report(entries);
            var removed = new HashSet<GameObject>(entries.Where(e => e.Remove).Select(e => e.Map.gameObject));
            var components = Components(scene);
            // 瓦片全部序列化数据、实体配置、世界变换和物理归属均逐项比较。
            var kept = components.Where(c => !removed.Contains(c.gameObject)).ToArray();
            var settings = kept.Where(c => !(c is Transform)).ToDictionary(c => c, c => EditorJsonUtility.ToJson(c));
            var transforms = kept.OfType<Transform>().ToDictionary(t => t, t => t.localToWorldMatrix);
            var active = kept.OfType<Transform>().ToDictionary(t => t, t => t.gameObject.activeSelf);
            var bodies = kept.OfType<Collider2D>().ToDictionary(c => c, c => c.attachedRigidbody);
            var geometry = kept.OfType<CompositeCollider2D>().ToDictionary(c => c, Geometry);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("统一瓦片图层命名并清理旧画布");
            try
            {
                foreach (var group in kept.OfType<WorldVisualGroup>())
                {
                    using (var data = new SerializedObject(group))
                    {
                        var list = data.FindProperty("_renderers");
                        var values = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                        var retained = values.Where(v => !(v is Renderer r) || !removed.Contains(r.gameObject)).ToArray();
                        if (retained.Length == values.Length) continue;
                        list.arraySize = retained.Length;
                        for (int i = 0; i < retained.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = retained[i];
                        data.ApplyModifiedProperties();
                        settings[group] = EditorJsonUtility.ToJson(group);
                    }
                }
                foreach (var entry in entries.Where(e => !e.Remove && e.Map.name != e.Name))
                {
                    Undo.RecordObject(entry.Map.gameObject, "命名瓦片图层");
                    entry.Map.name = entry.Name;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(entry.Map.gameObject);
                }
                foreach (var entry in entries.Where(e => e.Remove)) Undo.DestroyObjectImmediate(entry.Map.gameObject);
                foreach (var pair in settings)
                    if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                        throw new InvalidOperationException("保留组件的数据发生变化：" + pair.Key);
                foreach (var pair in transforms)
                {
                    if (pair.Key == null || pair.Key.gameObject.activeSelf != active[pair.Key]) throw new InvalidOperationException("对象或启用状态改变。");
                    for (int i = 0; i < 16; i++)
                        if (Mathf.Abs(pair.Key.localToWorldMatrix[i] - pair.Value[i]) > 0.00001f)
                            throw new InvalidOperationException("世界位置、旋转或缩放改变：" + pair.Key.name);
                }
                foreach (var pair in bodies)
                    if (pair.Key.attachedRigidbody != pair.Value) throw new InvalidOperationException("刚体归属发生变化。");
                foreach (var pair in geometry)
                    if (Geometry(pair.Key) != pair.Value) throw new InvalidOperationException("墙体合并碰撞轮廓发生变化。");
                foreach (var component in Components(scene))
                {
                    using (var data = new SerializedObject(component))
                    {
                        var p = data.GetIterator();
                        while (p.Next(true))
                            if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0)
                                throw new InvalidOperationException("发现缺失引用：" + component.name + "/" + p.propertyPath);
                    }
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存整理结果失败。");
                Undo.CollapseUndoOperations(undo);
                File.WriteAllText(DirectoryPath + "/result.txt", "PASS " + entries.Count + " -> " + (entries.Count - removed.Count) +
                    " Tilemaps; removed=" + removed.Count + "\n保留地图/组件数据、世界变换、启用状态、物理归属、合并碰撞轮廓完全一致；引用完整。\nbackup=" + backup + "\n" + report);
                Debug.Log("TILEMAP_ORGANIZATION_PASS：" + entries.Count + " -> " + (entries.Count - removed.Count) + " 张画布。");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        private static string Geometry(CompositeCollider2D collider)
        {
            var text = new StringBuilder();
            for (int i = 0; i < collider.pathCount; i++)
            {
                var points = new Vector2[collider.GetPathPointCount(i)];
                collider.GetPath(i, points);
                text.Append("|");
                foreach (var p in points) text.Append(p.x.ToString("R")).Append(',').Append(p.y.ToString("R")).Append(';');
            }
            return text.ToString();
        }
    }
}
