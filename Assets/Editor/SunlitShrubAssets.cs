using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>导入用户提供的四张灌木外角与完整图，并创建独立画板，不修改当前地图。</summary>
    [InitializeOnLoad]
    public static class SunlitShrubAssets
    {
        public const string Root = "Assets/Art/SunlitCourtyard/Shrubs";
        private const string PalettePath = Root + "/Palettes/Shrub Corners.prefab";
        private static readonly string[] Corners =
        {
            "Shrub_OuterCorner_TopLeft", "Shrub_OuterCorner_TopRight",
            "Shrub_OuterCorner_BottomLeft", "Shrub_OuterCorner_BottomRight"
        };
        private static readonly string[] Edges = { "Shrub_Edge_Top", "Shrub_Edge_Right", "Shrub_Edge_Bottom", "Shrub_Edge_Left", "Shrub_Center" };
        private static readonly string[] Narrow = { "Shrub_Narrow_Top", "Shrub_Narrow_Bottom", "Shrub_Narrow_Vertical",
            "Shrub_Narrow_Left", "Shrub_Narrow_Right", "Shrub_Narrow_Horizontal", "Shrub_Narrow_Isolated" };
        [Serializable] private sealed class Job { public string outputPath; }

        static SunlitShrubAssets() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string request = Path.GetFullPath(".SunlitShrubAssetsRequest.json");
            if (!File.Exists(request)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                return;
            }
            string output = null;
            try
            {
                output = Path.GetFullPath(JsonUtility.FromJson<Job>(File.ReadAllText(request)).outputPath);
                Directory.CreateDirectory(output);
                File.Delete(request);
                string before = Hash(SunlitPlayableLevel01.MainPath);
                bool dirty = SceneManager.GetActiveScene().isDirty;
                string scenePath = SceneManager.GetActiveScene().path;
                Import();
                if (Hash(SunlitPlayableLevel01.MainPath) != before || SceneManager.GetActiveScene().isDirty != dirty ||
                    SceneManager.GetActiveScene().path != scenePath)
                    throw new InvalidOperationException("素材导入不应改变已加载关卡。");
                OpenPalette();
                File.WriteAllText(Path.Combine(output, "灌木导入_PASS.txt"),
                    "SHRUB_ASSETS_IMPORT_PASS\n5 张原始 PNG 已按方向命名；4 个单格 Tile；1 个独立四角画板。\n" +
                    "四角 Sprite 为 640×640、PPU 2560，每块对应现有 Grid 的 0.25 世界单位；2×2 拼成 0.5 单位灌木。\n" +
                    "原独立左上图偏移 8px；正式四角 Tile 统一引用完整图四象限切片，拼缝已对齐。\n" +
                    "完整图 1280×1280，PPU 2560；保留透明度与像素，Point 过滤，无压缩、无 mipmap。\n" +
                    "原主场景磁盘 hash、当前场景及未保存状态不变。\n");
            }
            catch (Exception exception)
            {
                if (output != null) File.WriteAllText(Path.Combine(output, "灌木导入_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
            }
        }

        public static void Import()
        {
            EnsureFolder(Root + "/Tiles");
            EnsureFolder(Root + "/Tiles/Map");
            EnsureFolder(Root + "/Palettes");
            EnsureFolder(Root + "/Materials");
            foreach (string key in Corners.Concat(new[] { "Shrub_Full" }))
            {
                string path = Root + "/Textures/" + key + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("缺少灌木图片：" + path);
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                int expected = key == "Shrub_Full" ? 1280 : 640;
                if (width != expected || height != expected) throw new InvalidOperationException("灌木源图尺寸异常：" + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = key == "Shrub_Full" ? SpriteImportMode.Multiple : SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 2560f;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spritePivot = new Vector2(0.5f, 0.5f);
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                if (key == "Shrub_Full") SliceFull(importer);
            }
            var alignedSprites = AssetDatabase.LoadAllAssetsAtPath(Root + "/Textures/Shrub_Full.png")
                .OfType<Sprite>().ToDictionary(sprite => sprite.name);
            foreach (string key in Corners)
            {
                if (!alignedSprites.TryGetValue(key, out Sprite sprite))
                    throw new InvalidOperationException("灌木对齐 Sprite 未生成：" + key);
                string path = Root + "/Tiles/" + key + ".asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.name = key;
                    AssetDatabase.CreateAsset(tile, path);
                }
                tile.sprite = sprite;
                tile.color = Color.white;
                tile.transform = Matrix4x4.identity;
                tile.flags = TileFlags.LockColor;
                tile.colliderType = Tile.ColliderType.None;
                EditorUtility.SetDirty(tile);
            }
            // 地图 Tile 沿用 0.25 格；单格窄墙用全宽/全高切片，避免重复微小叶点。
            foreach (string key in Corners.Concat(Edges).Concat(Narrow))
            {
                string path = Root + "/Tiles/Map/" + key + ".asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.name = key;
                    AssetDatabase.CreateAsset(tile, path);
                }
                tile.sprite = alignedSprites[key];
                tile.color = Color.white;
                int narrowIndex = Array.IndexOf(Narrow, key);
                tile.transform = key == "Shrub_Center" ? Matrix4x4.Scale(new Vector3(2.5f, 2.5f, 1f)) :
                    Matrix4x4.Scale(new Vector3(narrowIndex >= 0 && narrowIndex < 3 || narrowIndex == 6 ? 0.5f : 1f,
                    narrowIndex >= 3 ? 0.5f : 1f, 1f));
                tile.flags = TileFlags.LockColor | TileFlags.LockTransform;
                tile.colliderType = Tile.ColliderType.None;
                EditorUtility.SetDirty(tile);
            }
            string shadePath = Root + "/Tiles/Map/Shrub_ShadeContinuous.asset";
            var shadeTile = AssetDatabase.LoadAssetAtPath<Tile>(shadePath);
            if (shadeTile == null)
            {
                shadeTile = ScriptableObject.CreateInstance<Tile>();
                shadeTile.name = "Shrub_ShadeContinuous";
                AssetDatabase.CreateAsset(shadeTile, shadePath);
            }
            shadeTile.sprite = alignedSprites["Shrub_ShadeSolid"];
            shadeTile.color = Color.white;
            shadeTile.transform = Matrix4x4.identity;
            shadeTile.flags = TileFlags.None;
            shadeTile.colliderType = Tile.ColliderType.None;
            EditorUtility.SetDirty(shadeTile);
            string materialPath = Root + "/Materials/ShrubUnlit.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) throw new InvalidOperationException("缺少 URP 2D Sprite Unlit Shader。");
                material = new Material(shader) { name = "ShrubUnlit" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath) == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                GameObject temporary = null;
                try
                {
                    temporary = new GameObject("四角灌木 · Shrub Corners", typeof(Grid));
                    SceneManager.MoveGameObjectToScene(temporary, preview);
                    temporary.GetComponent<Grid>().cellSize = new Vector3(0.25f, 0.25f, 1f);
                    var layer = new GameObject("四角拼接", typeof(Tilemap), typeof(TilemapRenderer));
                    SceneManager.MoveGameObjectToScene(layer, preview);
                    layer.transform.SetParent(temporary.transform, false);
                    layer.GetComponent<TilemapRenderer>().sharedMaterial = material;
                    var map = layer.GetComponent<Tilemap>();
                    for (int i = 0; i < Corners.Length; i++)
                        map.SetTile(new Vector3Int(i % 2, 1 - i / 2, 0), AssetDatabase.LoadAssetAtPath<Tile>(Root + "/Tiles/" + Corners[i] + ".asset"));
                    if (PrefabUtility.SaveAsPrefabAsset(temporary, PalettePath) == null) throw new IOException("保存灌木画板失败。");
                }
                finally
                {
                    if (temporary != null) Object.DestroyImmediate(temporary);
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }
            if (!AssetDatabase.LoadAllAssetsAtPath(PalettePath).OfType<GridPalette>().Any())
            {
                var settings = ScriptableObject.CreateInstance<GridPalette>();
                settings.name = "Palette Settings";
                settings.cellSizing = GridPalette.CellSizing.Manual;
                settings.transparencySortMode = TransparencySortMode.Default;
                settings.transparencySortAxis = Vector3.forward;
                AssetDatabase.AddObjectToAsset(settings, PalettePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(PalettePath, ImportAssetOptions.ForceSynchronousImport);
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
            var tiles = palette.GetComponentInChildren<Tilemap>();
            if (!GridPaintingState.palettes.Contains(palette) || tiles.GetUsedTilesCount() != 4)
                throw new InvalidOperationException("灌木画板注册或四角 Tile 引用有误。");
        }

        private static void SliceFull(TextureImporter importer)
        {
            // 独立左上图片存在 8px 偏移；统一从完整图切片，不改用户原 PNG 像素。
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(rect => rect.name);
            var rects = Corners.Concat(new[] { "Shrub_Full" }).Concat(Edges).Concat(Narrow).Concat(new[] { "Shrub_ShadeSolid" }).Select((key, index) => new SpriteRect
            {
                name = key,
                spriteID = previous.TryGetValue(key, out SpriteRect old) ? old.spriteID : GUID.Generate(),
                rect = index < 4 ? new Rect(index % 2 * 640, (1 - index / 2) * 640, 640, 640) :
                    index == 4 ? new Rect(0, 0, 1280, 1280) : index < 10 ? EdgeRect(index - 5) :
                    index < 17 ? NarrowRect(index - 10) : new Rect(608, 608, 64, 64),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f)
            }).ToArray();
            provider.SetSpriteRects(rects);
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null) names.SetNameFileIdPairs(rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static Rect EdgeRect(int index)
        {
            switch (index)
            {
                case 0: return new Rect(320, 640, 640, 640);
                case 1: return new Rect(640, 320, 640, 640);
                case 2: return new Rect(320, 0, 640, 640);
                case 3: return new Rect(0, 320, 640, 640);
                default: return new Rect(512, 512, 256, 256);
            }
        }

        private static Rect NarrowRect(int index)
        {
            switch (index)
            {
                case 0: return new Rect(0, 640, 1280, 640);
                case 1: return new Rect(0, 0, 1280, 640);
                case 2: return new Rect(0, 320, 1280, 640);
                case 3: return new Rect(0, 0, 640, 1280);
                case 4: return new Rect(640, 0, 640, 1280);
                case 5: return new Rect(320, 0, 640, 1280);
                default: return new Rect(0, 0, 1280, 1280);
            }
        }

        [MenuItem("Perception/庭院第一关/打开四角灌木画板")]
        public static void OpenPalette()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
            if (palette == null) throw new InvalidOperationException("四角灌木素材尚未导入。");
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            GridPaintingState.palette = palette;
            Selection.activeObject = palette;
            EditorGUIUtility.PingObject(palette);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
        private static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }
    }
}
