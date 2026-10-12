using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Perception.World;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Editor
{
    /// <summary>只替换正式第一关的瓦片外观，保留既有玩法对象和碰撞；编辑墙体时保存派生树顶。</summary>
    [InitializeOnLoad]
    public sealed class SunlitPlayableLevel01 : EditorWindow
    {
        public const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        public const string ArtRootPath = "World/Room Grid/Sunlit Courtyard Level 01";
        private const string ArtName = "Sunlit Courtyard Level 01";
        private static bool _refreshing;
        [Serializable] private sealed class Job { public string action; public string outputPath; }

        static SunlitPlayableLevel01()
        {
            EditorApplication.update += Poll;
            EditorSceneManager.sceneSaving += OnSaving;
        }

        [MenuItem("Perception/庭院第一关/打开正式关卡")]
        public static void OpenMain()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().path != MainPath || SceneManager.sceneCount != 1)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
            }
            GetWindow<SunlitPlayableLevel01>("正式第一关").Show();
            Frame();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("第一关 · 可玩庭院", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("直接使用正式玩家、怪物、感官、压板、门与出口。\nPlay 沿用完整关卡流程；日常修改后 Ctrl+S 保存。", MessageType.Info);
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().path != MainPath)
            {
                if (GUILayout.Button("打开正式第一关")) OpenMain();
                return;
            }
            if (GUILayout.Button("画地砖 · 完整 4×4")) Paint(ArtRootPath + "/01 Garden Floor", "FloorSimple");
            if (GUILayout.Button("画草地 · 完整 4×4")) Paint(ArtRootPath + "/00 Garden Grass", "GrassCalm");
            if (GUILayout.Button("画树墙 · 同步原碰撞")) Paint("World/Room Grid/Walls", "Hedge");
            if (GUILayout.Button("保存并更新树墙")) EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            if (GUILayout.Button("查看下庭")) Frame();
            EditorGUILayout.HelpBox("树墙画在原 Walls 碰撞层，保存后同步灌木轮廓，并保留已配置的光照材质。", MessageType.None);
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = Path.GetFullPath(".SunlitPlayableLevel01Request.json");
            if (!File.Exists(request)) return;
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                if (job == null || job.action != "apply") throw new InvalidOperationException("未知正式庭院接入作业。");
                output = Path.GetFullPath(job.outputPath);
                Directory.CreateDirectory(output);
                File.Delete(request);
                Apply(output);
            }
            catch (Exception exception)
            {
                if (output != null) File.WriteAllText(Path.Combine(output, "接入_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
            }
        }

        private static void Apply(string output)
        {
            foreach (var loaded in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt))
            {
                if (!loaded.isDirty) continue;
                string backup = Path.Combine(output, "未保存工作_" + loaded.name + "_" + DateTime.Now.ToString("HHmmssfff") + ".unity");
                if (string.IsNullOrEmpty(loaded.path) || !EditorSceneManager.SaveScene(loaded, backup, true) || !EditorSceneManager.SaveScene(loaded))
                    throw new IOException("无法保存当前用户场景，未执行接入。");
            }
            File.Copy(MainPath, Path.Combine(output, "正式关卡_接入前_" + DateTime.Now.ToString("HHmmssfff") + ".unity"));
            var scene = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
            var world = scene.GetRootGameObjects().Single(go => go.name == "World");
            var grid = world.transform.Find("Room Grid");
            var sourceWalls = grid.Find("Walls").GetComponent<Tilemap>();
            var pool = grid.Find("Poolcore Level 01");
            if (grid.Find(ArtName) != null) throw new InvalidOperationException("正式庭院已经接入，后续请直接编辑场景，避免重复覆盖。");
            var sourceFloor = pool.Find("01 Ceramic Floor").GetComponent<Tilemap>();
            var water = pool.Find("02 Shallow Water - Visual Only").GetComponent<Tilemap>();
            var floorCells = Cells(sourceFloor).ToArray();
            var wallCells = Cells(sourceWalls).ToArray();
            var oldWaterCells = Cells(water).ToArray();
            string gameplayBefore = SunlitPlayableValidation.CaptureGameplaySnapshot(scene, true);
            SunlitCourtyardAssets.EnsureAssets();
            var root = new GameObject(ArtName);
            root.transform.SetParent(grid, false);
            var grass = Map(root.transform, "00 Garden Grass", -1);
            var floor = Map(root.transform, "01 Garden Floor", 0);
            Map(root.transform, "02 Thin Hedge Shade", 2);
            Map(root.transform, "03 Hedge Top", 3);
            var occupied = floorCells.Concat(wallCells).ToArray();
            int minX = occupied.Min(c => c.x) - 8, maxX = occupied.Max(c => c.x) + 8;
            int minY = occupied.Min(c => c.y) - 7, maxY = occupied.Max(c => c.y) + 7;
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                    grass.SetTile(new Vector3Int(x, y, 0), SunlitCourtyardAssets.Tile("GrassCalm", x, y));
            foreach (var cell in floorCells) floor.SetTile(cell, SunlitCourtyardAssets.Tile("FloorSimple", cell.x, cell.y));
            RefreshHedges(scene);

            // 水面仅在树墙外造景，正式庭院内部保留连续地砖。
            int keptWater = SunlitCourtyardExteriorPonds.Arrange(scene);

            var group = world.GetComponent<WorldVisualGroup>();
            var data = new SerializedObject(group);
            var refs = data.FindProperty("_renderers");
            var existing = new HashSet<Renderer>();
            for (int i = 0; i < refs.arraySize; i++) existing.Add(refs.GetArrayElementAtIndex(i).objectReferenceValue as Renderer);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                if (existing.Add(renderer))
                {
                    int index = refs.arraySize++;
                    refs.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
                }
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (var map in root.GetComponentsInChildren<Tilemap>()) { map.CompressBounds(); map.RefreshAllTiles(); }
            water.RefreshAllTiles();
            if (root.GetComponentsInChildren<Collider2D>(true).Length != 0) throw new InvalidOperationException("新美术层不应带额外碰撞。");
            SunlitPlayableValidation.AssertGameplayUnchanged(gameplayBefore, SunlitPlayableValidation.CaptureGameplaySnapshot(scene, true));
            if (!Cells(floor).SequenceEqual(floorCells)) throw new InvalidOperationException("地面格子发生变化。");
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("正式第一关保存失败。");
            File.WriteAllText(Path.Combine(output, "接入_PASS.txt"),
                "SUNLIT_PLAYABLE_ART_APPLIED\n正式场景：" + MainPath + "\n" +
                "新地面=" + floorCells.Length + "；树墙=" + wallCells.Length + "；外部造景水格=" + keptWater + "/" + oldWaterCells.Length + "。\n" +
                "所有瓦片使用用户原图和普通Sprite-Unlit材质；地砖与草地完整4×4，树墙2×2，下沿阴影0.07。\n" +
                "原玩家、敌人、拾取、感官、压力板、门、出口、碰撞与玩法引用签名前后一致。\n" +
                "新图层已注册WorldVisualGroup。现有水Tilemap实例与踩水引用保留。\n", new UTF8Encoding(false));
            OpenMain();
            Debug.Log("SUNLIT_PLAYABLE_ART_APPLIED");
        }

        private static void OnSaving(Scene scene, string path)
        {
            if (path == MainPath && !EditorApplication.isPlayingOrWillChangePlaymode) RefreshHedges(scene);
        }

        private static void RefreshHedges(Scene scene)
        {
            if (_refreshing) return;
            var world = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "World");
            var grid = world == null ? null : world.transform.Find("Room Grid");
            var root = grid == null ? null : grid.Find(ArtName);
            if (root == null) return;
            _refreshing = true;
            try
            {
                // 原关卡背景排序为 -2；庭院草地置于其上、地砖之下。
                root.Find("00 Garden Grass").GetComponent<TilemapRenderer>().sortingOrder = -1;
                SunlitCourtyardHedgeStyle.Rebuild(scene);
            }
            finally { _refreshing = false; }
        }

        private static Tilemap Map(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(parent, false);
            var map = go.GetComponent<Tilemap>();
            map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            var renderer = go.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = SunlitCourtyardAssets.Material;
            renderer.sortingOrder = order;
            return map;
        }

        private static IEnumerable<Vector3Int> Cells(Tilemap map)
        {
            foreach (var cell in map.cellBounds.allPositionsWithin) if (map.HasTile(cell)) yield return cell;
        }
        private static bool Ellipse(Vector2 point, Vector2 center, Vector2 radius)
        {
            var d = point - center;
            return d.x * d.x / (radius.x * radius.x) + d.y * d.y / (radius.y * radius.y) <= 1f;
        }
        private static void Frame()
        {
            var view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
            view.in2DMode = true; view.orthographic = true; view.drawGizmos = false;
            view.LookAtDirect(new Vector3(-1.3f, -6.4f, 0f), Quaternion.identity, 8f);
            view.Repaint();
        }
        private static void Paint(string path, string key)
        {
            var target = GameObject.Find(path);
            if (target == null) throw new InvalidOperationException("绘制图层不存在：" + path);
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            GridPaintingState.palette = SunlitCourtyardAssets.SimplifiedPalette;
            GridPaintingState.scenePaintTarget = target;
            Selection.activeGameObject = target;
            if (GridPaintingState.gridBrush is GridBrush brush)
            {
                int cuts = SunlitCourtyardAssets.SliceCount(key);
                brush.size = new Vector3Int(cuts, cuts, 1); brush.pivot = Vector3Int.zero;
                for (int y = 0; y < cuts; y++) for (int x = 0; x < cuts; x++)
                    brush.SetTile(new Vector3Int(x, y, 0), SunlitCourtyardAssets.Tile(key, x, y));
            }
            ToolManager.SetActiveTool<PaintTool>();
        }
    }
}
