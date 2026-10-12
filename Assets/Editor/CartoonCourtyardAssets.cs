using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;
using Perception.World;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>导入新庭院图集、稳定命名切片与画板；不修改源图片像素或原素材。</summary>
    public static class CartoonCourtyardAssets
    {
        public const string Root = "Assets/Art/SunlitCourtyard/Cartoon20261012";
        public const string PalettePath = Root + "/Palettes/Cartoon Courtyard.prefab";
        public const string Hedge47ActivationPath = Root + "/Tiles/Hedge47_Active.txt";
        public static readonly string[] PropNames = { "GateClosed", "GateOpen", "PlateIdle", "PlatePressed", "Bench", "FlowerPlanter", "Cypress", "Lantern", "WhiteFlowers", "GrassClumps", "VisionCrystal", "SteppingStone" };
        public static readonly string[] HedgeNames = { "OuterCorner_TopLeft", "OuterCorner_TopRight", "OuterCorner_BottomLeft", "OuterCorner_BottomRight", "Edge_Top", "Edge_Right", "Edge_Bottom", "Edge_Left", "Center", "Narrow_Top", "Narrow_Bottom", "Narrow_Vertical", "Narrow_Left", "Narrow_Right", "Narrow_Horizontal", "Narrow_Isolated" };
        public static readonly string[] OriginalBrickNames = Enumerable.Range(1, 6).Select(index => "OriginalBrick_" + index.ToString("D2")).ToArray();
        public static Material Material => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/CartoonUnlit.mat");
        public static Sprite Prop(string key) => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Textures/Tiles256/Prop_" + key + ".png");
        public static Tile Hedge(string key) => AssetDatabase.LoadAssetAtPath<Tile>(Root + "/Tiles/Hedge_" + key + ".asset");
        public static Tile Hedge47(int mask) => AssetDatabase.LoadAssetAtPath<Tile>(Root + "/Tiles/Hedge47_" + CartoonHedgeTopology.Normalize(mask).ToString("D3") + ".asset");
        public static bool Hedge47Active => File.Exists(Hedge47ActivationPath);
        public static Tile Ground(string key, int x, int y) => AssetDatabase.LoadAssetAtPath<Tile>(Root + "/Tiles/" + key + "_" + Mod(x, 4) + "_" + Mod(y, 4) + ".asset");
        private static int Mod(int value, int divisor) => (value % divisor + divisor) % divisor;

        public static void Import()
        {
            // 完整188张才开始导入47种规则；没有新图时继续使用保留的旧16种，部分到货则明确报错。
            bool importHedge47 = CheckHedge47Sources();
            bool importOriginalBricks = OriginalBrickNames.All(key => File.Exists(Root + "/Textures/Tiles256/" + key + ".png"));
            if (!importOriginalBricks && OriginalBrickNames.Any(key => File.Exists(Root + "/Textures/Tiles256/" + key + ".png")))
                Debug.LogWarning("六张重绘方砖尚未齐全，本次跳过整组方砖；原地图与既有素材继续保留。");
            foreach (string folder in new[] { "Tiles", "Materials", "Palettes" }) Folder(Root + "/" + folder);
            ImportTiles256();
            if (importOriginalBricks)
                foreach (string key in OriginalBrickNames) MakeTile(key, Single256(key, 1024f), Matrix4x4.identity);
            if (importHedge47)
            {
                foreach (int mask in CartoonHedgeTopology.Masks)
                    MakeAnimated("Hedge47_" + mask.ToString("D3"), Enumerable.Range(0, 4)
                        .Select(frame => Single256("Hedge47_" + frame + "_" + mask.ToString("D3"), 1024f)).ToArray());
                AssetDatabase.SaveAssets();
                // 激活标记最后写入，失败或中断不允许保存回调选到半套瓦片。
                File.WriteAllText(Hedge47ActivationPath, "HEDGE47_READY\nN1 NE2 E4 SE8 S16 SW32 W64 NW128\n47 masks, four 256px frames each; fixed 128px quadrants.\n");
                AssetDatabase.ImportAsset(Hedge47ActivationPath, ImportAssetOptions.ForceSynchronousImport);
            }
            string path = Root + "/Materials/CartoonUnlit.mat";
            if (Material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) throw new InvalidOperationException("缺少 URP 2D Sprite Unlit Shader。");
                AssetDatabase.CreateAsset(new Material(shader) { name = "CartoonUnlit" }, path);
            }
            Palette();
            AssetDatabase.SaveAssets();
        }

        private static bool CheckHedge47Sources()
        {
            CartoonHedgeTopology.ValidateProtocol();
            var paths = CartoonHedgeTopology.Masks.SelectMany(mask => Enumerable.Range(0, 4)
                .Select(frame => Root + "/Textures/Tiles256/Hedge47_" + frame + "_" + mask.ToString("D3") + ".png")).ToArray();
            var missing = paths.Where(path => !File.Exists(path)).ToArray();
            if (missing.Length == paths.Length && !Hedge47Active) return false;
            if (missing.Length != 0) throw new InvalidOperationException("47种树墙素材未齐：缺少" + missing.Length + "/188张。未激活新选图规则。\n" + string.Join("\n", missing.Take(8)));
            return true;
        }

        public static Dictionary<int, Tile> LoadHedge47()
        {
            if (!Hedge47Active) throw new InvalidOperationException("47种树墙尚未完成导入，不能提前启用。");
            var tiles = CartoonHedgeTopology.Masks.ToDictionary(mask => mask, Hedge47);
            foreach (var pair in tiles)
            {
                if (!(pair.Value is CartoonAnimatedTile)) throw new InvalidOperationException("缺少47种动画树墙Tile：" + pair.Key);
                var frames = new SerializedObject(pair.Value).FindProperty("_frames");
                if (frames == null || frames.arraySize != 4 || Enumerable.Range(0, 4).Any(index => !(frames.GetArrayElementAtIndex(index).objectReferenceValue is Sprite)))
                    throw new InvalidOperationException("47种树墙动画帧缺失：" + pair.Key + "；停止重铺，保留当前地图。");
            }
            return tiles;
        }

        private static void ImportTiles256()
        {
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
            {
                foreach (string variant in new[] { "A", "B" })
                    MakeTile("Floor" + variant + "_" + x + "_" + y, Single256("Ground_Floor_" + variant + "_" + x + "_" + y, 1024f), Matrix4x4.identity);
                var grass = Enumerable.Range(0, 4).Select(frame => Single256("Grass_" + frame + "_" + x + "_" + y, 1024f)).ToArray();
                MakeAnimated("GrassA_" + x + "_" + y, grass);
                MakeAnimated("GrassB_" + x + "_" + y, grass);
                MakeAnimated("Water_" + x + "_" + y, Enumerable.Range(0, 4).Select(frame => Single256("Water_" + frame + "_" + x + "_" + y, 1024f)).ToArray());
            }
            foreach (string key in HedgeNames)
                MakeAnimated("Hedge_" + key, Enumerable.Range(0, 4).Select(frame => Single256("Hedge_" + frame + "_" + key, 1024f)).ToArray());
            foreach (string key in PropNames)
            {
                Sprite sprite = Single256("Prop_" + key, 256f);
                MakeTile("Prop_" + key, sprite, Matrix4x4.identity);
            }
        }

        private static Sprite Single256(string key, float ppu)
        {
            string path = Root + "/Textures/Tiles256/" + key + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("缺少256像素素材：" + path);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (width != 256 || height != 256) throw new InvalidOperationException("交付瓦片必须为256×256：" + path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None; importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 256;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; settings.spriteAlignment = (int)SpriteAlignment.Center; settings.spritePivot = new Vector2(0.5f, 0.5f);
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void MakeAnimated(string key, Sprite[] frames)
        {
            string path = Root + "/Tiles/" + key + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<CartoonAnimatedTile>(path);
            if (tile == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) != null) throw new InvalidOperationException("已有非动画同名Tile，请勿覆盖：" + path);
                tile = ScriptableObject.CreateInstance<CartoonAnimatedTile>(); tile.name = key; AssetDatabase.CreateAsset(tile, path);
            }
            tile.Configure(frames, 4f); tile.color = Color.white; tile.transform = Matrix4x4.identity;
            tile.flags = TileFlags.LockColor | TileFlags.LockTransform;
            tile.colliderType = key.StartsWith("Hedge_", StringComparison.Ordinal) || key.StartsWith("Hedge47_", StringComparison.Ordinal) ? Tile.ColliderType.Grid : Tile.ColliderType.None;
            EditorUtility.SetDirty(tile);
        }

        private static void MakeTile(string key, Sprite sprite, Matrix4x4 transform)
        {
            string path = Root + "/Tiles/" + key + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); tile.name = key; AssetDatabase.CreateAsset(tile, path); }
            tile.sprite = sprite; tile.transform = transform; tile.color = Color.white;
            tile.flags = TileFlags.LockColor | TileFlags.LockTransform; tile.colliderType = Tile.ColliderType.None;
            EditorUtility.SetDirty(tile);
        }
        private static void Palette()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = new GameObject("Cartoon Courtyard", typeof(Grid));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                root.GetComponent<Grid>().cellSize = new Vector3(0.25f, 0.25f, 1f);
                var layer = new GameObject("可绘制素材", typeof(Tilemap), typeof(TilemapRenderer));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(layer, scene); layer.transform.SetParent(root.transform, false);
                var map = layer.GetComponent<Tilemap>();
                layer.GetComponent<TilemapRenderer>().sharedMaterial = Material;
                string[] keys = { "FloorA", "FloorB", "GrassA", "GrassB" };
                for (int q = 0; q < 4; q++) for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                    map.SetTile(new Vector3Int(q * 5 + x, y, 0), Ground(keys[q], x, y));
                for (int i = 0; i < HedgeNames.Length; i++) map.SetTile(new Vector3Int(i, -3, 0), Hedge(HedgeNames[i]));
                if (Hedge47Active)
                {
                    var tiles = LoadHedge47();
                    for (int i = 0; i < CartoonHedgeTopology.Masks.Count; i++)
                        map.SetTile(new Vector3Int(i % 24, -5 - i / 24, 0), tiles[CartoonHedgeTopology.Masks[i]]);
                }
                for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) map.SetTile(new Vector3Int(21 + x, y, 0), Ground("Water", x, y));
                for (int i = 0; i < PropNames.Length; i++) map.SetTile(new Vector3Int(i % 6 * 5, -9 - i / 6 * 5, 0), AssetDatabase.LoadAssetAtPath<Tile>(Root + "/Tiles/Prop_" + PropNames[i] + ".asset"));
                var bricks = OriginalBrickNames.Select(key => AssetDatabase.LoadAssetAtPath<Tile>(Root + "/Tiles/" + key + ".asset")).ToArray();
                if (bricks.All(tile => tile != null && tile.sprite != null))
                    for (int i = 0; i < bricks.Length; i++) map.SetTile(new Vector3Int(i * 2, -18, 0), bricks[i]);
                PrefabUtility.SaveAsPrefabAsset(root, PalettePath);
            }
            finally { if (root != null) Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
            if (!AssetDatabase.LoadAllAssetsAtPath(PalettePath).OfType<GridPalette>().Any())
            {
                var settings = ScriptableObject.CreateInstance<GridPalette>(); settings.name = "Palette Settings";
                settings.cellSizing = GridPalette.CellSizing.Manual; AssetDatabase.AddObjectToAsset(settings, PalettePath);
            }
        }
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        [MenuItem("Perception/庭院第一关/打开256卡通瓦片画板")]
        public static void OpenPalette()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
            if (palette == null) throw new InvalidOperationException("256卡通画板尚未导入。");
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            GridPaintingState.palette = palette;
        }
    }
}
