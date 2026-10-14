using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.EditorTests
{
    /// <summary>从当前关卡读取已使用 Tile，在隔离的 Prefab 编辑场景中生成调色板，不保存或改写游戏场景。</summary>
    public static class LevelTilePaletteBuilder
    {
        private const string Folder = "Assets/Art/Tiles/LevelPalettes";
        private const string Template = "Assets/Art/Tiles/PrototypeRoom/Room Palette.prefab";
        private static readonly string[] Names = { "L01_庭院", "L02_雪地", "L03_洞穴", "L04_浅色庭园", "L05_星夜", "ALL_共用碰撞" };
        private static readonly string[][] Layers =
        {
            new[] { "L01_地面", "L01_草地", "L01_树冠", "L01_水面", "L01_补充地面" },
            new[] { "L02_雪地", "L02_道路", "L02_雪地边缘", "L02_树篱外观", "L02_补充地面" },
            new[] { "L03_洞穴地面", "L03_岩壁外观" },
            new[] { "L04_浅色地面", "L04_植被地块" },
            new[] { "L05_地面", "L05_墙体外观" },
            new[] { TilemapLayerOrganizer.CollisionName }
        };

        [MenuItem("Perception/整理/创建各关卡调色板（不改地图）")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在编译完成的编辑状态创建调色板。");
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            var maps = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).ToDictionary(m => m.name);
            foreach (var layer in Layers.SelectMany(l => l))
                if (!maps.ContainsKey(layer)) throw new InvalidOperationException("找不到已命名画布：" + layer);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/Tiles", "LevelPalettes");
            // 不覆盖用户后续自行排列的调色板；重跑时明确指出已有资源。
            foreach (string name in Names)
                if (File.Exists(Folder + "/" + name + ".prefab")) throw new InvalidOperationException("调色板已存在，未覆盖：" + name);

            var components = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)).Where(c => c != null).ToArray();
            var snapshot = components.ToDictionary(c => c, c => EditorJsonUtility.ToJson(c));
            bool dirtyBefore = scene.isDirty;
            string diskBefore = Hash(scene.path);
            var tileAssets = maps.Values.SelectMany(UsedTiles).Distinct().ToDictionary(t => t, t => EditorJsonUtility.ToJson(t));
            var index = new StringBuilder("# 关卡调色板索引\n\n在 Tile Palette 左上选择调色板；Active Tilemap 另选目标画布。每组从左到右排列、最多 8 列，组间留一空行。行号从最上方第 1 行开始。\n\n");
            for (int i = 0; i < Names.Length; i++) Create(Names[i], Layers[i].Select(n => maps[n]).ToArray(), index, Names[i] == "L05_星夜" ? 4 : 8);
            foreach (var pair in snapshot)
                if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new InvalidOperationException("场景组件数据有变化：" + pair.Key);
            if (scene.isDirty != dirtyBefore || Hash(scene.path) != diskBefore)
                throw new InvalidOperationException("场景保存状态或磁盘内容有变化。");
            foreach (var pair in tileAssets)
                if (EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new InvalidOperationException("原 Tile 资源发生变化：" + pair.Key.name);
            File.WriteAllText("Docs/LevelPalettes.md", index.ToString(), new UTF8Encoding(false));
            Directory.CreateDirectory("Logs/LevelPalettes");
            File.WriteAllText("Logs/LevelPalettes/result.txt", "PASS：创建 " + Names.Length + " 个调色板；全部原场景组件、场景磁盘 SHA256、dirty 状态及原 Tile 资产数据保持不变。\n" + index);
            Debug.Log("LEVEL_PALETTES_PASS：关卡调色板已创建，场景和原 Tile 资源未改变。");
        }

        private static TileBase[] UsedTiles(Tilemap map)
        {
            var tiles = new TileBase[map.GetUsedTilesCount()];
            map.GetUsedTilesNonAlloc(tiles);
            return tiles.Where(t => t != null).OrderBy(t => t.name, StringComparer.Ordinal).ToArray();
        }

        [MenuItem("Perception/整理/创建第五关调色板（保留已有排布）")]
        public static void CreateLevel05()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play。");
            string path = Folder + "/L05_星夜.prefab";
            if (File.Exists(path)) throw new InvalidOperationException("第五关调色板已存在，未覆盖用户排布。");
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            var maps = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).ToArray();
            var sources = new[] { "L05_地面", "L05_墙体外观" }.Select(n => maps.Single(m => m.name == n)).ToArray();
            Create("L05_星夜", sources, new StringBuilder(), 4);
        }

        private static void Create(string name, Tilemap[] sources, StringBuilder index, int columns = 8)
        {
            string path = Folder + "/" + name + ".prefab";
            // 复制已有合法调色板容器及 GridPalette 子资产，保留原资源不变；LoadPrefabContents 使用独立预览场景。
            if (!AssetDatabase.CopyAsset(Template, path)) throw new IOException("无法创建调色板：" + path);
            var root = PrefabUtility.LoadPrefabContents(path);
            var expected = new Dictionary<Vector3Int, TileBase>();
            try
            {
                root.name = name;
                var grid = root.GetComponent<Grid>();
                var sourceGrid = sources[0].GetComponentInParent<Grid>();
                grid.cellSize = sourceGrid.cellSize;
                grid.cellGap = sourceGrid.cellGap;
                grid.cellLayout = sourceGrid.cellLayout;
                grid.cellSwizzle = sourceGrid.cellSwizzle;
                var map = root.GetComponentInChildren<Tilemap>();
                map.name = "素材_按用途分行";
                map.ClearAllTiles();
                map.color = Color.white;
                var renderer = map.GetComponent<TilemapRenderer>();
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                if (renderer.sharedMaterial == null || !renderer.sharedMaterial.shader.isSupported)
                    throw new InvalidOperationException("调色板预览材质不可用。");
                index.AppendLine("## " + name + "\n\n位置：`" + path + "`\n\n| 行 | 对应画布 | 素材数量 |\n| --- | --- | --- |");
                int row = 0;
                foreach (var source in sources)
                {
                    if (source.GetComponentInParent<Grid>().cellSize != grid.cellSize)
                        throw new InvalidOperationException("同一关卡存在不同格子尺寸，请分开制作调色板。");
                    var tiles = UsedTiles(source);
                    int rows = (tiles.Length + columns - 1) / columns;
                    index.AppendLine("| " + (row + 1) + "～" + (row + rows) + " | `" + source.name + "` | " + tiles.Length + " |");
                    for (int j = 0; j < tiles.Length; j++)
                    {
                        var position = new Vector3Int(j % columns, -row - j / columns, 0);
                        map.SetTile(position, tiles[j]);
                        expected.Add(position, tiles[j]);
                    }
                    row += rows + 1;
                }
                map.CompressBounds();
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new IOException("无法保存调色板：" + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var settings = AssetDatabase.LoadAllAssetsAtPath(path).OfType<GridPalette>().Single();
            if (settings.cellSizing != GridPalette.CellSizing.Manual) throw new InvalidOperationException("调色板必须使用手动格子大小。");
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<Tilemap>();
            foreach (var pair in expected)
                if (saved.GetTile(pair.Key) != pair.Value || saved.GetSprite(pair.Key) == null)
                    throw new InvalidOperationException("调色板素材引用或预览图片缺失：" + pair.Value.name);
            index.AppendLine();
        }

        private static string Hash(string path)
        {
            using (var sha = SHA256.Create()) using (var input = File.OpenRead(path))
                return Convert.ToBase64String(sha.ComputeHash(input));
        }
    }
}
