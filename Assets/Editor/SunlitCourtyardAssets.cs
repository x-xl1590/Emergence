using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// <summary>只创建阳光庭院自己的切片、瓦片、材质和画板，不依赖旧关卡资源。</summary>
    public static class SunlitCourtyardAssets
    {
        public const string Root = "Assets/Art/SunlitCourtyard";
        private const string MaterialPath = Root + "/Materials/CourtyardUnlit.mat";
        private const string PalettePath = Root + "/Palettes/Sunlit Courtyard.prefab";
        private const string SimplifiedPalettePath = Root + "/Palettes/Sunlit Courtyard Simplified.prefab";
        private const int DefaultCuts = 2;
        private const int ImageSize = 640;
        private const float CellSize = 0.25f;
        private static readonly string[] OriginalKeys = { "Floor", "Hedge", "Shadow", "GrassLight", "GrassDark" };
        private static readonly string[] Keys = OriginalKeys.Concat(new[]
        {
            "FloorSimple", "StoneLight", "StoneLightCracked", "StoneMid", "StoneMidCracked", "StoneDark", "StoneDarkCracked", "GrassCalm"
        }).ToArray();
        private static readonly string[] SimplifiedKeys =
        {
            "FloorSimple", "Hedge", "Shadow", "GrassLight", "GrassDark",
            "StoneLight", "StoneLightCracked", "StoneMid", "StoneMidCracked", "StoneDark", "StoneDarkCracked", "GrassCalm"
        };
        private static readonly Dictionary<string, string> TextureFiles = new Dictionary<string, string>
        {
            { "Floor", "Floor.png" }, { "Hedge", "Hedge.png" }, { "Shadow", "HedgeShadow.png" },
            { "GrassLight", "GrassLight.png" }, { "GrassDark", "GrassDark.png" },
            { "FloorSimple", "FloorSimple.png" },
            { "GrassCalm", "GrassCalm.png" },
            { "StoneLight", "StoneLight.png" }, { "StoneLightCracked", "StoneLightCracked.png" },
            { "StoneMid", "StoneMid.png" }, { "StoneMidCracked", "StoneMidCracked.png" },
            { "StoneDark", "StoneDark.png" }, { "StoneDarkCracked", "StoneDarkCracked.png" }
        };
        private static readonly Dictionary<string, Tile[]> Tiles = new Dictionary<string, Tile[]>();

        public static Material Material => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath)
            ?? throw new InvalidOperationException("阳光庭院材质尚未生成，请先调用 EnsureAssets。");

        public static GameObject Palette => AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath)
            ?? throw new InvalidOperationException("阳光庭院画板尚未生成，请先调用 EnsureAssets。");

        public static GameObject SimplifiedPalette => AssetDatabase.LoadAssetAtPath<GameObject>(SimplifiedPalettePath)
            ?? throw new InvalidOperationException("阳光庭院简化画板尚未生成，请先调用 EnsureAssets。");

        public static int SliceCount(string key)
        {
            if (!TextureFiles.ContainsKey(key)) throw new ArgumentException("未知阳光庭院瓦片：" + key, nameof(key));
            return key == "FloorSimple" || key == "GrassCalm" ? 4 : DefaultCuts;
        }

        public static void EnsureAssets()
        {
            foreach (string key in Keys)
            {
                if (!File.Exists(Path.GetFullPath(TexturePath(key))))
                    throw new FileNotFoundException("请先安装阳光庭院原图：" + TexturePath(key), TexturePath(key));
            }
            EnsureFolder(Root + "/Tiles");
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Palettes");
            foreach (string key in Keys)
            {
                ImportSlices(key);
                EnsureTiles(key);
            }
            EnsureMaterial();
            EnsurePalette();
            EnsureSimplifiedPalette();
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(PalettePath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(SimplifiedPalettePath, ImportAssetOptions.ForceSynchronousImport);
            if (!GridPaintingState.palettes.Contains(Palette) || !GridPaintingState.palettes.Contains(SimplifiedPalette))
                throw new InvalidOperationException("阳光庭院画板没有注册到 Unity Tile Palette。");
        }

        /// <summary>按世界格坐标循环取得切片；简化地砖与稀疏草地为 4×4，其余为 2×2，负坐标顺序一致。</summary>
        public static Tile Tile(string key, int x, int y)
        {
            int cuts = SliceCount(key);
            int sliceX = (x % cuts + cuts) % cuts;
            int sliceY = (y % cuts + cuts) % cuts;
            if (!Tiles.TryGetValue(key, out Tile[] tiles))
            {
                tiles = new Tile[cuts * cuts];
                for (int row = 0; row < cuts; row++)
                    for (int column = 0; column < cuts; column++)
                        tiles[column + row * cuts] = AssetDatabase.LoadAssetAtPath<Tile>(TilePath(key, column, row));
                Tiles[key] = tiles;
            }
            return tiles[sliceX + sliceY * cuts]
                ?? throw new InvalidOperationException("缺少阳光庭院瓦片，请先调用 EnsureAssets：" + TilePath(key, sliceX, sliceY));
        }

        private static string TexturePath(string key) => Root + "/Textures/" + TextureFiles[key];
        private static string SliceName(string key, int x, int y) => key + "_" + x + "_" + y;
        private static string TilePath(string key, int x, int y) => Root + "/Tiles/" + SliceName(key, x, y) + ".asset";

        private static void ImportSlices(string key)
        {
            int cuts = SliceCount(key);
            string path = TexturePath(key);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("无法读取阳光庭院纹理导入器：" + path);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (width != ImageSize || height != ImageSize)
                throw new InvalidOperationException("阳光庭院原图必须为 640×640：" + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ImageSize / cuts / CellSize;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (provider == null) throw new InvalidOperationException("无法初始化 Sprite 切片提供器：" + path);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(rect => rect.name);
            var slices = new List<SpriteRect>(cuts * cuts);
            int pixels = ImageSize / cuts;
            for (int y = 0; y < cuts; y++)
                for (int x = 0; x < cuts; x++)
                {
                    string name = SliceName(key, x, y);
                    slices.Add(new SpriteRect
                    {
                        name = name,
                        spriteID = previous.TryGetValue(name, out SpriteRect old) ? old.spriteID : GUID.Generate(),
                        rect = new Rect(x * pixels, y * pixels, pixels, pixels),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f)
                    });
                }
            provider.SetSpriteRects(slices.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null) names.SetNameFileIdPairs(slices.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void EnsureTiles(string key)
        {
            int cuts = SliceCount(key);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(TexturePath(key)).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            var result = new Tile[cuts * cuts];
            for (int y = 0; y < cuts; y++)
                for (int x = 0; x < cuts; x++)
                {
                    string name = SliceName(key, x, y);
                    if (!sprites.TryGetValue(name, out Sprite sprite)) throw new InvalidOperationException("缺少庭院切片：" + name);
                    string path = TilePath(key, x, y);
                    var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                    if (tile == null)
                    {
                        tile = ScriptableObject.CreateInstance<Tile>();
                        tile.name = name;
                        tile.color = Color.white;
                        tile.transform = Matrix4x4.identity;
                        tile.flags = TileFlags.LockColor;
                        AssetDatabase.CreateAsset(tile, path);
                    }
                    var colliderType = key == "Hedge" ? UnityEngine.Tilemaps.Tile.ColliderType.Grid : UnityEngine.Tilemaps.Tile.ColliderType.None;
                    if (tile.sprite != sprite || tile.colliderType != colliderType)
                    {
                        tile.sprite = sprite;
                        tile.colliderType = colliderType;
                        EditorUtility.SetDirty(tile);
                    }
                    result[x + y * cuts] = tile;
                }
            Tiles[key] = result;
        }

        private static void EnsureMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            if (shader == null) throw new InvalidOperationException("项目中找不到 Unity Sprite 着色器。");
            var material = new Material(shader) { name = "CourtyardUnlit" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        private static void EnsurePalette()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
            if (existing == null)
            {
                // 在预览 Scene 中构建临时对象，避免往用户当前地图中添加对象。
                Scene preview = EditorSceneManager.NewPreviewScene();
                GameObject temporary = null;
                try
                {
                    temporary = new GameObject("Sunlit Courtyard", typeof(Grid));
                    SceneManager.MoveGameObjectToScene(temporary, preview);
                    var grid = temporary.GetComponent<Grid>();
                    grid.cellSize = new Vector3(CellSize, CellSize, 1f);
                    grid.cellLayout = GridLayout.CellLayout.Rectangle;
                    var layer = new GameObject("Courtyard Tiles", typeof(Tilemap), typeof(TilemapRenderer));
                    SceneManager.MoveGameObjectToScene(layer, preview);
                    layer.transform.SetParent(temporary.transform, false);
                    var map = layer.GetComponent<Tilemap>();
                    layer.GetComponent<TilemapRenderer>().sharedMaterial = Material;
                    for (int index = 0; index < OriginalKeys.Length; index++)
                        for (int y = 0; y < DefaultCuts; y++)
                            for (int x = 0; x < DefaultCuts; x++)
                                map.SetTile(new Vector3Int(index % 3 * 3 + x, -(index / 3) * 3 + y, 0), Tile(OriginalKeys[index], x, y));
                    map.CompressBounds();
                    existing = PrefabUtility.SaveAsPrefabAsset(temporary, PalettePath);
                    if (existing == null) throw new IOException("无法保存阳光庭院画板。");
                }
                finally
                {
                    if (temporary != null) Object.DestroyImmediate(temporary);
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            // 只补注册设置，不改已有画板的格子、布局、尺寸或材质。
            if (existing.GetComponent<Grid>() == null || existing.GetComponentInChildren<Tilemap>(true) == null)
                throw new InvalidOperationException("现有阳光庭院画板缺少 Grid 或 Tilemap，请保留备份后检查。");
            if (AssetDatabase.LoadAllAssetsAtPath(PalettePath).OfType<GridPalette>().Any()) return;
            var paletteSettings = ScriptableObject.CreateInstance<GridPalette>();
            paletteSettings.name = "Palette Settings";
            paletteSettings.cellSizing = GridPalette.CellSizing.Manual;
            paletteSettings.transparencySortMode = TransparencySortMode.Default;
            paletteSettings.transparencySortAxis = Vector3.forward;
            AssetDatabase.AddObjectToAsset(paletteSettings, PalettePath);
            EditorUtility.SetDirty(paletteSettings);
        }

        private static void EnsureSimplifiedPalette()
        {
            bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(SimplifiedPalettePath) != null;
            Scene preview = default;
            GameObject contents = null;
            try
            {
                if (existed)
                {
                    contents = PrefabUtility.LoadPrefabContents(SimplifiedPalettePath);
                }
                else
                {
                    preview = EditorSceneManager.NewPreviewScene();
                    contents = new GameObject("Sunlit Courtyard Simplified", typeof(Grid));
                    SceneManager.MoveGameObjectToScene(contents, preview);
                    contents.GetComponent<Grid>().cellSize = new Vector3(CellSize, CellSize, 1f);
                    var layer = new GameObject("Simplified Courtyard Tiles", typeof(Tilemap), typeof(TilemapRenderer));
                    SceneManager.MoveGameObjectToScene(layer, preview);
                    layer.transform.SetParent(contents.transform, false);
                    layer.GetComponent<TilemapRenderer>().sharedMaterial = Material;
                }
                var maps = contents.GetComponentsInChildren<Tilemap>(true);
                if (contents.GetComponent<Grid>() == null || maps.Length == 0)
                    throw new InvalidOperationException("简化画板缺少 Grid 或 Tilemap，停止更新以保护已有布局。");
                var map = maps[0];
                var used = new HashSet<TileBase>();
                foreach (var layer in maps)
                {
                    var tiles = new TileBase[layer.GetUsedTilesCount()];
                    layer.GetUsedTilesNonAlloc(tiles);
                    foreach (var tile in tiles) used.Add(tile);
                }
                bool changed = !existed;
                for (int index = 0; index < SimplifiedKeys.Length; index++)
                {
                    string key = SimplifiedKeys[index];
                    int cuts = SliceCount(key);
                    bool complete = true;
                    for (int y = 0; y < cuts; y++)
                        for (int x = 0; x < cuts; x++)
                            complete &= used.Contains(Tile(key, x, y));
                    if (complete) continue;

                    // 保留原画板布局；六种石砖为备选，新稀疏草地在末尾补完整 4×4 图案。
                    var origin = index == 0 ? Vector3Int.zero : index < 5
                        ? new Vector3Int(6 + (index - 1) * 3, 0, 0)
                        : new Vector3Int((index - 5) * 3, -4, 0);
                    var area = new BoundsInt(origin, new Vector3Int(cuts, cuts, 1));
                    if (HasPaletteTile(maps, area))
                        origin = new Vector3Int(maps.Max(layer => layer.cellBounds.xMax) + 2, 0, 0);
                    for (int y = 0; y < cuts; y++)
                        for (int x = 0; x < cuts; x++)
                        {
                            var tile = Tile(key, x, y);
                            map.SetTile(origin + new Vector3Int(x, y, 0), tile);
                            used.Add(tile);
                        }
                    changed = true;
                }
                if (changed)
                {
                    map.CompressBounds();
                    if (PrefabUtility.SaveAsPrefabAsset(contents, SimplifiedPalettePath) == null)
                        throw new IOException("无法保存阳光庭院简化画板。");
                }
            }
            finally
            {
                if (contents != null)
                {
                    if (existed) PrefabUtility.UnloadPrefabContents(contents);
                    else Object.DestroyImmediate(contents);
                }
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }

            if (AssetDatabase.LoadAllAssetsAtPath(SimplifiedPalettePath).OfType<GridPalette>().Any()) return;
            var settings = ScriptableObject.CreateInstance<GridPalette>();
            settings.name = "Palette Settings";
            settings.cellSizing = GridPalette.CellSizing.Manual;
            settings.transparencySortMode = TransparencySortMode.Default;
            settings.transparencySortAxis = Vector3.forward;
            AssetDatabase.AddObjectToAsset(settings, SimplifiedPalettePath);
            EditorUtility.SetDirty(settings);
        }

        private static bool HasPaletteTile(Tilemap[] maps, BoundsInt area)
        {
            foreach (var layer in maps)
                foreach (var cell in area.allPositionsWithin)
                    if (layer.HasTile(cell)) return true;
            return false;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
