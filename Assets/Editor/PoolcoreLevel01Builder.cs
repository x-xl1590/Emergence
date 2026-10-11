using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    // 只在编辑器拼装美术；碰撞、AI、机关和感官继续使用主场景原有组件。
    public static class PoolcoreLevel01Builder
    {
        public const string ScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        public const string ArtPath = "Assets/Art/PoolcoreLevel01";
        public const string RootName = "Poolcore Level 01";
        public static string OutputDirectoryOverride { get; set; }
        public static string OutputDirectory => OutputDirectoryOverride
            ?? Environment.GetEnvironmentVariable("POOLCORE_OUTPUT_DIR")
            ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../PoolcorePreviewEvidence"));

        private static readonly Dictionary<string, string> Sources = new Dictionary<string, string>
        {
            { "Light", "06F74ECE9C9C0262094FCC37B2D3C3DF" },
            { "Mid", "5B9CC31C1E53B48C08880E4BAEA56DBC" },
            { "Dark", "9A6EB6A71E2089A8E3A287B90A7E8A1C" },
            { "LightCracked", "B33F2E91D26A10D1654304E042DE975D" },
            { "MidCracked", "C5E865AC1C6999DACD7821EA72BC86CC" },
            { "DarkCracked", "1DB1787EB03AAF946A54E855F3DD8E96" },
            { "WaterA", "0C74A137CA3456B31EF6908C55E1EF5F" },
            { "WaterB", "58D3821E64E2681DBE0453F2D2A12F97" },
            { "WallFace", "13A7FCFE04F80E4A5D7A5FB156AFE62C" },
            { "Corner", "92487D6EDDFEBF1A2315B9837901AC5F" },
            { "Deep", "ACAEA8AAD7FF92A9A27EF5E2023AA76F" },
            { "Duck", "2F4D0A260E2B97CF2D10EF83430AA33F" },
            { "Fish", "D261079606621AD0261DE6841FC902C3" },
            { "Ring", "1EB0B1FDB39D6935D34CD9C6B1CE05B1" }
        };
        private static readonly Dictionary<string, Tile[]> Tiles = new Dictionary<string, Tile[]>();
        private static Material _material;

        [MenuItem("Perception/池核第一关/按当前地图拼装瓦片")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请先退出 Play Mode 再拼装。");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(OutputDirectory);
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Art/PoolcoreLevel01/Tiles"));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var world = scene.GetRootGameObjects().Single(go => go.name == "World");
            var grid = world.transform.Find("Room Grid");
            var source = grid.Find("Walls").GetComponent<Tilemap>();
            var other = grid.Find("Walls (1)").GetComponent<Tilemap>();
            var group = world.GetComponent<WorldVisualGroup>();
            if (Mathf.Abs(grid.GetComponent<Grid>().cellSize.x - 0.25f) > 0.0001f)
                throw new InvalidOperationException("当前工具以原第一关 0.25 网格拼装，未改 Grid 尺寸。");
            string wallsBefore = TileSignature(source), otherBefore = TileSignature(other);
            var colliderBefore = world.GetComponentsInChildren<Collider2D>(true)
                .ToDictionary(c => c.GetInstanceID(), c => EditorJsonUtility.ToJson(c));
            var existing = grid.Find(RootName);
            // 已有美术层本轮会调整视觉高度；原玩法对象和关卡 Grid 的世界变换仍逐一校验。
            var transformsBefore = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true))
                .Where(t => existing == null || (t != existing && !t.IsChildOf(existing)))
                .ToDictionary(t => t.GetInstanceID(), t => t.localToWorldMatrix);
            var previousWaterTransform = existing == null ? null : existing.Find("02 Shallow Water - Visual Only");
            var previousWater = previousWaterTransform == null ? null : previousWaterTransform.GetComponent<Tilemap>();
            _material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
            if (_material == null)
            {
                string materialPath = ArtPath + "/PoolcoreUnlit.mat";
                _material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (_material == null)
                {
                    _material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
                    AssetDatabase.CreateAsset(_material, materialPath);
                }
            }
            Tiles.Clear();
            foreach (string key in Sources.Keys)
            {
                int cuts = key.StartsWith("Water") ? 8 : IsSurface(key) ? 2 : 1;
                Import(key, cuts);
                if (cuts > 1) Tiles[key] = CreateTiles(key, cuts);
            }
            var root = existing != null ? existing.gameObject : new GameObject(RootName);
            if (existing == null) root.transform.SetParent(grid, false);
            var floor = CreateMap(root.transform, "01 Ceramic Floor", 0);
            var water = CreateMap(root.transform, "02 Shallow Water - Visual Only", 1);
            var shadow = CreateMap(root.transform, "03 Wall Shadow", 2);
            var face = CreateMap(root.transform, "04 Wall Face", 2);
            var wall = CreateMap(root.transform, "05 Ceramic Wall Top", 3);
            var wallLight = CreateMap(root.transform, "09 Wall Directional Highlight", 3);
            var poolLight = CreateMap(root.transform, "10 Pool Lip Highlight", 2);
            var poolShade = CreateMap(root.transform, "11 Pool Lip Shade", 2);
            shadow.transform.localPosition = new Vector3(0.065f, -0.33f, 0.02f);
            shadow.color = new Color(0.12f, 0.19f, 0.19f, 0.32f);
            face.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            face.color = new Color(0.65f, 0.67f, 0.69f, 1f);
            // 水面保留原 PNG 自带透明细节，其余部分完全覆盖下方砖缝。
            water.color = new Color(0.91f, 0.99f, 1f, 1f);
            wall.color = new Color(0.94f, 0.96f, 0.985f, 1f);
            wallLight.transform.localPosition = new Vector3(0f, 0f, -0.015f);
            wallLight.color = new Color(1f, 1f, 0.98f, 0.7f);
            poolLight.color = new Color(1f, 1f, 0.97f, 0.86f);
            poolShade.color = new Color(0.28f, 0.43f, 0.43f, 0.65f);

            var cells = new HashSet<Vector3Int>();
            var rows = new SortedDictionary<int, List<int>>();
            foreach (Vector3Int pos in source.cellBounds.allPositionsWithin)
            {
                if (!source.HasTile(pos)) continue;
                cells.Add(pos);
                if (!rows.ContainsKey(pos.y)) rows[pos.y] = new List<int>();
                rows[pos.y].Add(pos.x);
                wall.SetTile(pos, Slice(ChooseWall(pos), pos, 2));
                face.SetTile(pos, Slice("WallFace", pos, 2));
                shadow.SetTile(pos, Slice("Dark", pos, 2));
            }
            // 光从左上方照入，墙体上边和左边用原砖立面压成细条，不增加新的贴图。
            foreach (var pos in cells)
            {
                if (!cells.Contains(pos + Vector3Int.up)) SetStrip(wallLight, pos, 0f, 0.47f, 1f, 0.06f);
                else if (!cells.Contains(pos + Vector3Int.left)) SetStrip(wallLight, pos, -0.47f, 0f, 0.06f, 1f);
            }
            int floorCount = 0, waterCount = 0;
            for (int y = rows.Keys.Min(); y <= rows.Keys.Max(); y++)
            {
                int left, right;
                if (rows.TryGetValue(y, out var row)) { left = row.Min(); right = row.Max(); }
                else
                {
                    int below = rows.Keys.Last(k => k < y), above = rows.Keys.First(k => k > y);
                    left = Mathf.Max(rows[below].Min(), rows[above].Min());
                    right = Mathf.Min(rows[below].Max(), rows[above].Max());
                }
                for (int x = left; x <= right; x++)
                {
                    var pos = new Vector3Int(x, y, 0);
                    if (cells.Contains(pos)) continue;
                    floor.SetTile(pos, Slice(ChooseFloor(pos), pos, 2));
                    floorCount++;
                    Vector3 center = source.GetCellCenterWorld(pos);
                    if (!IsWater(center)) continue;
                    water.SetTile(pos, Slice(Noise(FloorDiv(x, 8), FloorDiv(y, 8)) < 0.5f ? "WaterA" : "WaterB", pos, 8));
                    waterCount++;
                }
            }
            // 只补视觉出口踏步；不添加碰撞、Trigger 或地形玩法。
            Vector3Int landing0 = source.WorldToCell(new Vector3(9.8f, 17.95f));
            Vector3Int landing1 = source.WorldToCell(new Vector3(10.7f, 19.45f));
            for (int y = landing0.y; y <= landing1.y; y++)
                for (int x = landing0.x; x <= landing1.x; x++)
                {
                    var pos = new Vector3Int(x, y, 0);
                    if (!cells.Contains(pos)) floor.SetTile(pos, Slice("Mid", pos, 2));
                }
            BuildPoolEdges(water, poolLight, poolShade);
            var background = SpriteObject(root.transform, "00 Deep Teal Backdrop", "Deep", new Vector2(0.25f, -0.5f), -1);
            background.drawMode = SpriteDrawMode.Tiled;
            background.size = new Vector2(50f, 66f);
            background.color = new Color(0.43f, 0.61f, 0.59f, 1f);
            SpriteObject(root.transform, "06 Ring - Decoration", "Ring", new Vector2(7.9f, 10.8f), 2, 0.9f);
            SpriteObject(root.transform, "07 Duck - Decoration", "Duck", new Vector2(4.8f, -3.6f), 2, 0.75f);
            var fish = SpriteObject(root.transform, "08 Fish - Decoration", "Fish", new Vector2(8.5f, 12f), 2, 0.5f);
            fish.color = new Color(0.8f, 0.95f, 0.95f, 0.78f);
            source.GetComponent<TilemapRenderer>().enabled = false;
            var oldConcept = world.transform.Find("3");
            if (oldConcept != null && oldConcept.TryGetComponent<SpriteRenderer>(out var concept)) concept.enabled = false;
            AppendReferences(group, root.GetComponentsInChildren<Renderer>(true));
            foreach (var map in root.GetComponentsInChildren<Tilemap>()) { map.RefreshAllTiles(); map.CompressBounds(); }

            if (wallsBefore != TileSignature(source) || otherBefore != TileSignature(other))
                throw new InvalidOperationException("原关卡的瓦片几何发生了非预期变更。");
            var colliderAfter = world.GetComponentsInChildren<Collider2D>(true);
            if (colliderAfter.Length != colliderBefore.Count || colliderAfter.Any(c =>
                !colliderBefore.TryGetValue(c.GetInstanceID(), out string json) || json != EditorJsonUtility.ToJson(c)))
                throw new InvalidOperationException("原碰撞组件发生了非预期变更。");
            foreach (Transform t in scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)))
                if (transformsBefore.TryGetValue(t.GetInstanceID(), out Matrix4x4 matrix) && matrix != t.localToWorldMatrix)
                    throw new InvalidOperationException("原对象位置或尺度发生变更：" + t.name);
            if (root.GetComponentsInChildren<Collider2D>(true).Length != 0)
                throw new InvalidOperationException("美术预览不能包含碰撞组件。");
            if (previousWater != null && previousWater != water)
                throw new InvalidOperationException("重铺水面时不能替换 Tilemap 对象，避免丢失已有踩水引用。");
            EditorUtility.SetDirty(group);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            string report = $"PASS: Level 01 Poolcore art built in {ScenePath}\n" +
                $"Original wall cells unchanged: {cells.Count}\nOther level cells unchanged: {otherBefore.Split(';').Length - 1}\n" +
                $"Visual floor cells: {floorCount}; shallow water cells: {waterCount}\n" +
                $"Existing colliders unchanged: {colliderBefore.Count}\nOriginal transforms unchanged.\n" +
                $"All {root.GetComponentsInChildren<Renderer>(true).Length} art renderers registered once in existing WorldVisualGroup.\n" +
                "Existing art root and shallow-water Tilemap identities retained. Wall face 0.25; cast shadow 0.08.\n" +
                "No runtime classes, colliders, layer changes, camera/player/sense startup changes.\n";
            File.WriteAllText(Path.Combine(OutputDirectory, "build-validation.txt"), report);
            Debug.Log(report);
        }

        private static bool IsSurface(string key) => key == "WallFace" || key == "Light" || key == "Mid" || key == "Dark" || key.EndsWith("Cracked");
        private static string SourcePath(string key) => ArtPath + "/Textures/" + Sources[key] + ".png";
        private static void Import(string key, int cuts)
        {
            string path = SourcePath(key);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = cuts > 1 ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            importer.spritePixelsPerUnit = cuts > 1 ? 640f / cuts / 0.25f : (key == "Deep" || key == "Corner" ? 640f : 2048f);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            if (cuts > 1)
            {
                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                var previous = provider.GetSpriteRects().ToDictionary(rect => rect.name);
                var slices = new List<SpriteRect>();
                float px = 640f / cuts;
                for (int y = 0; y < cuts; y++)
                    for (int x = 0; x < cuts; x++)
                    {
                        string name = key + "_" + x + "_" + y;
                        slices.Add(new SpriteRect { name = name, spriteID = previous.TryGetValue(name, out var old) ? old.spriteID : GUID.Generate(),
                            rect = new Rect(x * px, y * px, px, px), alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) });
                    }
                provider.SetSpriteRects(slices.ToArray());
                var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                if (names != null) names.SetNameFileIdPairs(slices.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
                provider.Apply();
            }
            importer.SaveAndReimport();
        }
        private static Tile[] CreateTiles(string key, int cuts)
        {
            Directory.CreateDirectory(ArtPath + "/Tiles");
            var sprites = AssetDatabase.LoadAllAssetsAtPath(SourcePath(key)).OfType<Sprite>().ToDictionary(s => s.name);
            var result = new Tile[cuts * cuts];
            for (int y = 0; y < cuts; y++) for (int x = 0; x < cuts; x++)
            {
                string name = key + "_" + x + "_" + y, path = ArtPath + "/Tiles/" + name + ".asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, path); }
                tile.sprite = sprites[name]; tile.color = Color.white; tile.colliderType = Tile.ColliderType.None;
                tile.flags = TileFlags.LockColor; tile.transform = Matrix4x4.identity;
                EditorUtility.SetDirty(tile); result[x + y * cuts] = tile;
            }
            return result;
        }
        private static Tilemap CreateMap(Transform parent, string name, int order)
        {
            var existing = parent.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            if (existing == null) go.transform.SetParent(parent, false);
            var map = go.GetComponent<Tilemap>();
            if (map == null) throw new InvalidOperationException("既有美术对象缺少 Tilemap：" + name);
            map.ClearAllTiles();
            map.color = Color.white;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var renderer = go.GetComponent<TilemapRenderer>(); renderer.sharedMaterial = _material; renderer.sortingOrder = order;
            renderer.enabled = true;
            return map;
        }
        private static SpriteRenderer SpriteObject(Transform parent, string name, string key, Vector2 point, int order, float scale = 1f)
        {
            var existing = parent.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name, typeof(SpriteRenderer));
            if (existing == null)
            {
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(point.x, point.y, -0.01f);
                go.transform.localScale = Vector3.one * scale;
            }
            var renderer = go.GetComponent<SpriteRenderer>(); renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SourcePath(key));
            renderer.sharedMaterial = _material; renderer.sortingOrder = order; return renderer;
        }
        private static void SetStrip(Tilemap map, Vector3Int pos, float x, float y, float width, float height)
        {
            map.SetTile(pos, Slice("WallFace", pos, 2));
            map.SetTileFlags(pos, TileFlags.None);
            map.SetTransformMatrix(pos, Matrix4x4.TRS(new Vector3(x * 0.25f, y * 0.25f, -0.005f),
                Quaternion.identity, new Vector3(width, height, 1f)));
        }
        private static void BuildPoolEdges(Tilemap water, Tilemap light, Tilemap shade)
        {
            foreach (var pos in water.cellBounds.allPositionsWithin)
            {
                if (!water.HasTile(pos)) continue;
                // 水面低于池沿：上、左边收暗，朝向光的下、右边呈现细亮线。
                if (!water.HasTile(pos + Vector3Int.up)) SetStrip(shade, pos, 0f, 0.45f, 1f, 0.10f);
                else if (!water.HasTile(pos + Vector3Int.left)) SetStrip(shade, pos, -0.45f, 0f, 0.10f, 1f);
                if (!water.HasTile(pos + Vector3Int.down)) SetStrip(light, pos, 0f, -0.475f, 1f, 0.05f);
                else if (!water.HasTile(pos + Vector3Int.right)) SetStrip(light, pos, 0.475f, 0f, 0.05f, 1f);
            }
        }
        private static int Mod(int value, int divisor) => ((value % divisor) + divisor) % divisor;
        private static int FloorDiv(int value, int divisor) => Mathf.FloorToInt(value / (float)divisor);
        private static Tile Slice(string key, Vector3Int p, int cuts) => Tiles[key][Mod(p.x, cuts) + Mod(p.y, cuts) * cuts];
        private static float Noise(int x, int y)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + 197); h = (h ^ (h >> 13)) * 1274126177; return (h ^ (h >> 16)) / (float)uint.MaxValue; }
        }
        private static string ChooseFloor(Vector3Int p)
        {
            // 规则的明暗砖组保留原砖高光，去掉随机裂纹和跳色亮斑。
            int block = Mod(FloorDiv(p.x, 2) + FloorDiv(p.y, 2), 4);
            return block == 0 ? "Mid" : "Light";
        }
        private static string ChooseWall(Vector3Int p) => "Mid";
        private static bool IsWater(Vector3 p) =>
            (p.x > 3.75f && p.x < 10.5f && p.y > 9.25f && p.y < 17.15f) ||
            (p.x > -4.1f && p.x < -0.6f && p.y > -0.25f && p.y < 8.75f) ||
            (p.x < -7.55f && p.y > -6.7f && p.y < -0.15f) ||
            (p.x > 3.9f && p.y > -6.7f && p.y < -0.15f) ||
            (p.y < -13.3f);
        private static string TileSignature(Tilemap map)
        {
            var lines = new List<string>(); foreach (Vector3Int p in map.cellBounds.allPositionsWithin)
                if (map.HasTile(p)) lines.Add(p + ":" + AssetDatabase.GetAssetPath(map.GetTile(p)));
            return string.Join(";", lines) + ";";
        }
        private static void AppendReferences(WorldVisualGroup group, IEnumerable<Renderer> renderers)
        {
            var data = new SerializedObject(group); var list = data.FindProperty("_renderers");
            var unique = new List<Renderer>();
            var seen = new HashSet<Renderer>();
            for (int i = 0; i < list.arraySize; i++)
            {
                var renderer = list.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                if (renderer != null && seen.Add(renderer)) unique.Add(renderer);
            }
            foreach (var renderer in renderers)
                if (renderer != null && seen.Add(renderer)) unique.Add(renderer);
            list.arraySize = unique.Count;
            for (int i = 0; i < unique.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = unique[i];
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
