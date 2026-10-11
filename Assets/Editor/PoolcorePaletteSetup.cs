using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.Editor
{
    /// <summary>只整理池核画板与编辑目标，不重拼或保存用户场景。</summary>
    [InitializeOnLoad]
    public static class PoolcorePaletteSetup
    {
        private const string Folder = "Assets/Art/PoolcoreLevel01/Palettes";
        private const string TilesFolder = "Assets/Art/PoolcoreLevel01/Tiles/";
        private const string Template = "Assets/Art/Tiles/PrototypeRoom/Room Palette.prefab";
        private const string Root = "World/Room Grid/Poolcore Level 01/";
        private const string FloorPalette = "池核_地砖墙顶";
        private const string WaterPalette = "池核_水面";
        private const string FacePalette = "池核_墙立面";
        private static double _nextPoll;
        private static string RequestPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../.PoolcorePaletteRequest.json"));

        [Serializable]
        private sealed class Job
        {
            public string action;
            public string outputPath;
        }

        static PoolcorePaletteSetup()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        [MenuItem("Perception/池核画板/地面（完整砖 2×2）")]
        public static void OpenFloor() => Open(FloorPalette, "01 Ceramic Floor", 2);

        [MenuItem("Perception/池核画板/墙顶（完整砖 2×2）")]
        public static void OpenWall() => Open(FloorPalette, "05 Ceramic Wall Top", 2);

        [MenuItem("Perception/池核画板/水面（完整水纹 8×8）")]
        public static void OpenWater() => Open(WaterPalette, "02 Shallow Water - Visual Only", 8);

        [MenuItem("Perception/池核画板/灰色墙立面（完整块 2×2）")]
        public static void OpenFace() => Open(FacePalette, "04 Wall Face", 2);

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            if (!File.Exists(RequestPath)) return;
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(RequestPath));
                File.Delete(RequestPath);
                if (job == null || job.action != "build-open") throw new InvalidOperationException("画板作业只接受 build-open。");
                output = Path.GetFullPath(job.outputPath);
                Directory.CreateDirectory(output);
                string scenePath = Path.GetFullPath("Assets/Scenes/PerceptionWatcher.unity");
                string before = Hash(scenePath);
                OpenFloor();
                Validate(FloorPalette, 24);
                Validate(WaterPalette, 128);
                Validate(FacePalette, 4);
                if (Hash(scenePath) != before) throw new InvalidOperationException("画板操作不应写入主场景。");
                if (GridPaintingState.scenePaintTarget == null || GridPaintingState.scenePaintTarget.name != "01 Ceramic Floor")
                    throw new InvalidOperationException("画板未正确指向地面层。");
                File.WriteAllText(Path.Combine(output, "Validation_PASS.txt"),
                    "POOLCORE_PALETTE_PASS\n三个池核画板资源已生成，全部瓦片 Sprite 引用有效。\n" +
                    "地砖/墙顶24格，水面128格，墙立面4格；预选完整2×2地砖笔刷。\n" +
                    "当前画板为池核_地砖墙顶，Active Tilemap为01 Ceramic Floor。\n" +
                    "旧Room Palette和主场景保持不变，未重拼、未保存用户地图。\n主场景SHA256: " + before + "\n");
            }
            catch (Exception exception)
            {
                if (!string.IsNullOrEmpty(output)) File.WriteAllText(Path.Combine(output, "Validation_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
            }
        }

        private static void Open(string paletteName, string targetName, int blockSize)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("先退出 Play Mode，再编辑池核地图。");
            var target = GameObject.Find(Root + targetName);
            if (target == null) throw new InvalidOperationException("当前主场景未找到池核层：" + targetName);
            EnsurePalettes();
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + paletteName + ".prefab");
            if (!GridPaintingState.palettes.Contains(palette)) throw new InvalidOperationException("池核画板尚未注册。");
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            GridPaintingState.palette = palette;
            Selection.activeGameObject = target;
            GridPaintingState.scenePaintTarget = target;
            var brush = GridPaintingState.gridBrush as GridBrush;
            if (brush != null)
            {
                var paletteMap = palette.GetComponentInChildren<Tilemap>();
                // 初次打开即选完整图案，避免把四分之一砖当成整块砖来刷。
                brush.Pick(palette.GetComponent<Grid>(), paletteMap.gameObject,
                    new BoundsInt(Vector3Int.zero, new Vector3Int(blockSize, blockSize, 1)), Vector3Int.zero);
            }
            ToolManager.SetActiveTool<PaintTool>();
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.drawGizmos = false;
            SceneView.RepaintAll();
            Debug.Log("池核画板已打开：" + paletteName + " → " + targetName + "。左键框选完整图案后，用画笔在 Scene 绘制。");
        }

        private static void EnsurePalettes()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/PoolcoreLevel01", "Palettes");
            CreatePalette(FloorPalette, new[] { "Light", "Mid", "Dark", "LightCracked", "MidCracked", "DarkCracked" }, 2, 3, Color.white);
            CreatePalette(WaterPalette, new[] { "WaterA", "WaterB" }, 8, 2, Color.white);
            CreatePalette(FacePalette, new[] { "WallFace" }, 2, 1, new Color(0.65f, 0.67f, 0.69f, 1f));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void CreatePalette(string name, string[] keys, int cuts, int columns, Color color)
        {
            string path = Folder + "/" + name + ".prefab";
            // 保留用户后来手工整理的画板布局；菜单切层不会覆盖它。
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            if (!AssetDatabase.CopyAsset(Template, path)) throw new IOException("无法创建池核画板：" + path);
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                contents.name = name;
                contents.GetComponent<Grid>().cellSize = new Vector3(0.25f, 0.25f, 1f);
                var map = contents.GetComponentInChildren<Tilemap>();
                map.name = "Poolcore Tiles";
                map.ClearAllTiles();
                map.color = color;
                var renderer = map.GetComponent<TilemapRenderer>();
                renderer.sharedMaterial = GameObject.Find(Root + "01 Ceramic Floor").GetComponent<TilemapRenderer>().sharedMaterial;
                for (int i = 0; i < keys.Length; i++)
                {
                    int originX = i % columns * (cuts + 1);
                    int originY = -(i / columns) * (cuts + 1);
                    for (int y = 0; y < cuts; y++)
                        for (int x = 0; x < cuts; x++)
                        {
                            string tilePath = TilesFolder + keys[i] + "_" + x + "_" + y + ".asset";
                            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                            if (tile == null || tile.sprite == null) throw new InvalidOperationException("缺少池核切片：" + tilePath);
                            map.SetTile(new Vector3Int(originX + x, originY + y, 0), tile);
                        }
                }
                map.CompressBounds();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        private static void Validate(string name, int expected)
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + name + ".prefab");
            if (palette == null) throw new InvalidOperationException("缺少画板：" + name);
            var map = palette.GetComponentInChildren<Tilemap>();
            int count = 0;
            foreach (var cell in map.cellBounds.allPositionsWithin)
            {
                if (!map.HasTile(cell)) continue;
                if (map.GetSprite(cell) == null) throw new InvalidOperationException("画板 Sprite 丢失：" + name);
                count++;
            }
            if (count != expected) throw new InvalidOperationException("画板格数不正确：" + name + " " + count);
        }

        private static string Hash(string path)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", string.Empty);
        }
    }
}
