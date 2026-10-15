using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>从第五关原网格的四边形及 UV 还原外观瓦片，不推测或重建碰撞地图。</summary>
    public static class Level05TilemapMigration
    {
        public const string ScenePath = "Assets/Scenes/GameScenes.unity";
        public const string Folder = "Assets/Art/Level05StarNight/Tilemap";
        public const string Palette = "Assets/Art/Tiles/LevelPalettes/L05_星夜.prefab";
        private const string Baked = "Assets/Art/Level05StarNight/Baked/";
        private const float Cell = .25f;

        [MenuItem("Perception/表现接入/第五关地形转为 Tilemap")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play。");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes，不自动切换或覆盖场景。");
            var components = Components(scene);
            var root = components.OfType<Transform>().Single(t => t.name == "50_Level05_StarNight");
            var grid = root.GetComponentsInChildren<Grid>(true).Single();
            if ((grid.cellSize - new Vector3(Cell, Cell, 1f)).sqrMagnitude > .000001f || grid.cellGap != Vector3.zero)
                throw new InvalidOperationException("第五关 Grid 已改变，请检查后再迁移。");
            if (root.GetComponentsInChildren<Tilemap>(true).Any() || File.Exists(Palette) || AssetDatabase.IsValidFolder(Folder))
                throw new InvalidOperationException("第五关 Tilemap/素材/调色板已存在；拒绝重新生成覆盖已编辑内容。");

            var sources = root.GetComponentsInChildren<MeshFilter>(true)
                .Where(m => m.name.StartsWith("Level05Ground64_", StringComparison.Ordinal) || m.name.StartsWith("Level05Wall64_", StringComparison.Ordinal)).ToArray();
            if (sources.Length == 0) throw new InvalidOperationException("未找到第五关原地形网格。");
            var groundSources = sources.Where(m => m.name.StartsWith("Level05Ground", StringComparison.Ordinal)).ToArray();
            var wallSources = sources.Except(groundSources).ToArray();
            var ground = ReadGround(grid, groundSources);
            var walls = ReadWalls(grid, wallSources);
            var oldRenderers = sources.Select(m => m.GetComponent<MeshRenderer>()).ToArray();
            if (oldRenderers.Any(r => r == null || !r.enabled)) throw new InvalidOperationException("原地形存在已禁用部分，不能把它重新显示。");
            var group = components.OfType<WorldVisualGroup>().Single(g => References(g, oldRenderers[0]));
            if (!oldRenderers.All(r => References(group, r))) throw new InvalidOperationException("部分原地形没有登记世界视觉显隐。");

            // 除新增瓦片、旧地形的渲染开关、Grid 子列表和视觉列表，其他组件的序列化内容必须完全不变。
            var allowed = new HashSet<Component>(oldRenderers.Cast<Component>()) { grid.transform, group };
            var snapshot = components.Where(c => !allowed.Contains(c)).ToDictionary(c => c, c => EditorJsonUtility.ToJson(c));
            var oldTransforms = components.OfType<Transform>().ToDictionary(t => t, t => t.localToWorldMatrix);
            var bodyLinks = components.OfType<Collider2D>().ToDictionary(c => c, c => c.attachedRigidbody);

            AssetDatabase.CreateFolder("Assets/Art/Level05StarNight", "Tilemap");
            AssetDatabase.CreateFolder(Folder, "Tiles");
            var groundSprites = ImportAtlas("Level05GroundPattern.png", false);
            var wallSprites = ImportAtlas("Level05WallAtlas.png", true);
            var groundTiles = MakeTiles(groundSprites, ground.Values.Distinct(), "地面");
            var wallTiles = MakeTiles(wallSprites, walls.Values.Distinct(), "墙体");
            var groundMap = CreateMap(grid, "L05_地面", new Vector3(.5f, .5f, 0f), groundSources[0].GetComponent<MeshRenderer>(), ground, groundTiles);
            var wallMap = CreateMap(grid, "L05_墙体外观", Vector3.zero, wallSources[0].GetComponent<MeshRenderer>(), walls, wallTiles);

            foreach (var renderer in oldRenderers) renderer.enabled = false;
            using (var data = new SerializedObject(group))
            {
                var array = data.FindProperty("_renderers");
                var retained = Enumerable.Range(0, array.arraySize).Select(i => array.GetArrayElementAtIndex(i).objectReferenceValue)
                    .Where(o => !oldRenderers.Contains(o as MeshRenderer)).ToList();
                retained.Add(groundMap.GetComponent<TilemapRenderer>());
                retained.Add(wallMap.GetComponent<TilemapRenderer>());
                array.arraySize = retained.Count;
                for (int i = 0; i < retained.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = retained[i];
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            LevelTilePaletteBuilder.CreateLevel05();
            foreach (var pair in snapshot)
                if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new InvalidOperationException("非地形组件被改变：" + (pair.Key != null ? pair.Key.name + "/" + pair.Key.GetType().Name : "已删除"));
            foreach (var pair in oldTransforms)
                if (pair.Key.localToWorldMatrix != pair.Value) throw new InvalidOperationException("原对象世界变换改变：" + pair.Key.name);
            foreach (var pair in bodyLinks)
                if (pair.Key.attachedRigidbody != pair.Value) throw new InvalidOperationException("原碰撞所属刚体改变：" + pair.Key.name);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Validate(scene);
            Directory.CreateDirectory("Logs/Level05Tilemap");
            File.WriteAllText("Logs/Level05Tilemap/migration.txt", $"地面 {ground.Count} 格 / {groundTiles.Count} 种；墙体 {walls.Count} 格 / {wallTiles.Count} 种；原网格渲染器 {oldRenderers.Length} 个已禁用。原组件、变换、碰撞及附属刚体核对通过。\n");
            Debug.Log("LEVEL05_TILEMAP_MIGRATION_PASS：布局、UV、其他组件及碰撞不变；新增两张可绘制外观画布和调色板。");
        }

        public static void BatchInstall()
        {
            RequireIsolated();
            EditorSceneManager.OpenScene(ScenePath);
            Install();
            if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene())) throw new IOException("场景保存失败。");
        }

        internal static void RequireIsolated()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("批处理只能在隔离工程执行。");
        }

        internal static Component[] Components(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(o => o.GetComponentsInChildren<Component>(true)).Where(c => c != null).ToArray();

        private static Dictionary<Vector3Int, int> ReadGround(Grid grid, MeshFilter[] sources)
        {
            var cells = new Dictionary<Vector3Int, int>();
            foreach (var source in sources)
            {
                var mesh = source.sharedMesh;
                CheckMesh(mesh);
                var v = mesh.vertices; var uv = mesh.uv;
                for (int i = 0; i < v.Length; i += 4)
                {
                    var a = Local(grid, source, v[i]); var b = Local(grid, source, v[i + 2]);
                    CheckQuad(grid, source, v, i, a, b);
                    var delta = uv[i + 2] - uv[i];
                    if (Vector2.Distance(delta, (Vector2)(b - a)) > .0001f) throw new Exception("地面 UV 密度不是每世界单位一个纹理周期。");
                    int x0 = CellIndex(a.x), y0 = CellIndex(a.y), x1 = CellIndex(b.x), y1 = CellIndex(b.y);
                    for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
                    {
                        float u = uv[i].x + x * Cell - a.x, w = uv[i].y + y * Cell - a.y;
                        int tx = Mod(CellIndex(u), 4), ty = Mod(CellIndex(w), 4);
                        AddCell(cells, new Vector3Int(x, y, 0), ty * 4 + tx);
                    }
                }
            }
            return cells;
        }

        private static Dictionary<Vector3Int, int> ReadWalls(Grid grid, MeshFilter[] sources)
        {
            var cells = new Dictionary<Vector3Int, int>();
            foreach (var source in sources)
            {
                var mesh = source.sharedMesh;
                CheckMesh(mesh);
                var v = mesh.vertices; var uv = mesh.uv;
                for (int i = 0; i < v.Length; i += 4)
                {
                    var a = Local(grid, source, v[i]); var b = Local(grid, source, v[i + 2]);
                    CheckQuad(grid, source, v, i, a, b);
                    if (Vector2.Distance((Vector2)(b - a), new Vector2(Cell, Cell)) > .0001f) throw new Exception("墙体尺寸不是一格。");
                    var mid = (a + b) * .5f;
                    int tx = Mathf.RoundToInt((uv[i].x * 1040f - 2f) / 260f);
                    int ty = Mathf.RoundToInt((uv[i].y * 1040f - 2f) / 260f);
                    var expectedMin = new Vector2((tx * 260 + 2) / 1040f, (ty * 260 + 2) / 1040f);
                    if (tx < 0 || tx > 3 || ty < 0 || ty > 3 || Vector2.Distance(uv[i], expectedMin) > .00001f ||
                        Vector2.Distance(uv[i + 2] - uv[i], Vector2.one * (256f / 1040f)) > .00001f)
                        throw new Exception("墙体 UV 不符合原图集的 256 像素切片及 2 像素留边。");
                    AddCell(cells, new Vector3Int(CellIndex(mid.x), CellIndex(mid.y), 0), ty * 4 + tx);
                }
            }
            return cells;
        }

        private static void CheckMesh(Mesh mesh)
        {
            if (mesh == null || mesh.vertexCount % 4 != 0 || mesh.subMeshCount != 1) throw new Exception("原网格不是单材质独立四边形。");
            var indices = mesh.triangles;
            if (indices.Length != mesh.vertexCount / 4 * 6) throw new Exception("网格三角形数量错误。");
            int[] pattern = { 0, 1, 2, 0, 2, 3 };
            for (int i = 0; i < indices.Length; i++) if (indices[i] != i / 6 * 4 + pattern[i % 6]) throw new Exception("网格四边形索引顺序改变。");
            if (mesh.colors32.Any(c => !c.Equals(new Color32(255, 255, 255, 255)))) throw new Exception("网格含额外顶点调色，不能直接替换。");
        }

        private static Vector3 Local(Grid grid, MeshFilter source, Vector3 point) => grid.transform.InverseTransformPoint(source.transform.TransformPoint(point));
        private static void CheckQuad(Grid grid, MeshFilter source, Vector3[] vertices, int i, Vector3 a, Vector3 b)
        {
            if (b.x <= a.x || b.y <= a.y || Mathf.Abs(a.z) > .0001f || Mathf.Abs(b.z) > .0001f ||
                Vector3.Distance(Local(grid, source, vertices[i + 1]), new Vector3(a.x, b.y, 0f)) > .0001f ||
                Vector3.Distance(Local(grid, source, vertices[i + 3]), new Vector3(b.x, a.y, 0f)) > .0001f)
                throw new Exception("地形四边形有额外变换，需要单独处理。");
        }
        private static int CellIndex(float value)
        {
            int index = Mathf.RoundToInt(value / Cell);
            if (Mathf.Abs(index * Cell - value) > .0001f) throw new Exception("地形没有对齐原 0.25 网格：" + value);
            return index;
        }
        private static int Mod(int value, int count) => (value % count + count) % count;
        private static void AddCell(Dictionary<Vector3Int, int> cells, Vector3Int position, int tile)
        {
            if (cells.ContainsKey(position)) throw new Exception("原地形格子重叠：" + position);
            cells.Add(position, tile);
        }

        private static Dictionary<int, Sprite> ImportAtlas(string file, bool wall)
        {
            string path = Folder + "/" + file;
            if (!AssetDatabase.CopyAsset(Baked + file, path)) throw new IOException("复制原图集失败。");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 1024f;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteGenerateFallbackPhysicsShape = false;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            var factories = new SpriteDataProviderFactories(); factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var rects = new List<SpriteRect>();
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                rects.Add(new SpriteRect { name = (wall ? "L05_Wall_" : "L05_Ground_") + (y * 4 + x).ToString("D2"),
                    rect = new Rect(x * (wall ? 260 : 256) + (wall ? 2 : 0), y * (wall ? 260 : 256) + (wall ? 2 : 0), 256, 256),
                    alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f), spriteID = GUID.Generate() });
            provider.SetSpriteRects(rects.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply(); importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => int.Parse(s.name.Substring(s.name.Length - 2)));
        }

        private static Dictionary<int, Tile> MakeTiles(Dictionary<int, Sprite> sprites, IEnumerable<int> ids, string type)
        {
            var result = new Dictionary<int, Tile>();
            foreach (int id in ids.OrderBy(i => i))
            {
                var tile = ScriptableObject.CreateInstance<Tile>();
                tile.name = "L05_" + type + "_" + id.ToString("D2");
                tile.sprite = sprites[id]; tile.color = Color.white; tile.colliderType = Tile.ColliderType.None;
                tile.flags = TileFlags.LockColor; tile.transform = Matrix4x4.identity;
                AssetDatabase.CreateAsset(tile, Folder + "/Tiles/" + tile.name + ".asset"); result.Add(id, tile);
            }
            return result;
        }

        private static Tilemap CreateMap(Grid grid, string name, Vector3 anchor, MeshRenderer original,
            Dictionary<Vector3Int, int> cells, Dictionary<int, Tile> tiles)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(grid.transform, false); go.layer = original.gameObject.layer;
            var map = go.GetComponent<Tilemap>(); map.tileAnchor = anchor;
            var renderer = go.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = original.sharedMaterial;
            renderer.sortingLayerID = original.sortingLayerID; renderer.sortingOrder = original.sortingOrder;
            renderer.mode = TilemapRenderer.Mode.Chunk;
            var positions = cells.Keys.ToArray();
            map.SetTiles(positions, positions.Select(p => (TileBase)tiles[cells[p]]).ToArray());
            map.CompressBounds();
            return map;
        }

        private static bool References(WorldVisualGroup group, Renderer renderer)
        {
            using (var data = new SerializedObject(group))
            {
                var array = data.FindProperty("_renderers");
                return Enumerable.Range(0, array.arraySize).Any(i => array.GetArrayElementAtIndex(i).objectReferenceValue == renderer);
            }
        }

        public static void Validate(Scene scene)
        {
            var root = Components(scene).OfType<Transform>().Single(t => t.name == "50_Level05_StarNight");
            var grid = root.GetComponentInChildren<Grid>();
            var meshes = root.GetComponentsInChildren<MeshFilter>(true);
            var expected = new[] { ReadGround(grid, meshes.Where(m => m.name.StartsWith("Level05Ground64_")).ToArray()),
                ReadWalls(grid, meshes.Where(m => m.name.StartsWith("Level05Wall64_")).ToArray()) };
            string[] names = { "L05_地面", "L05_墙体外观" };
            for (int i = 0; i < names.Length; i++)
            {
                var map = root.GetComponentsInChildren<Tilemap>(true).Single(m => m.name == names[i]);
                if (map.GetComponent<Collider2D>() != null) throw new Exception("外观画布不应有碰撞。");
                int count = 0;
                foreach (var cell in map.cellBounds.allPositionsWithin) if (map.HasTile(cell)) count++;
                if (count != expected[i].Count) throw new Exception("迁移格子数量不一致。");
                foreach (var pair in expected[i])
                {
                    var tile = map.GetTile<Tile>(pair.Key);
                    if (tile == null || tile.colliderType != Tile.ColliderType.None || !tile.name.EndsWith(pair.Value.ToString("D2")))
                        throw new Exception("瓦片内容与原网格 UV 不一致：" + pair.Key);
                }
            }
            if (meshes.Where(m => m.name.StartsWith("Level05Ground64_") || m.name.StartsWith("Level05Wall64_"))
                .Any(m => m.GetComponent<MeshRenderer>().enabled)) throw new Exception("旧地形重复渲染。");
        }
    }
}
