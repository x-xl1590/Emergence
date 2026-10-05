using System;
using System.Collections.Generic;
using System.IO;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class TilemapRoomBuilder
    {
        public const float CellSize = 0.5f;
        public static string LastScenePath { get; private set; }

        [MenuItem("Perception/从现有房间创建半单位瓦片场景")]
        public static void Build()
        {
            if (Application.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LastScenePath = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/PerceptionTilemap.unity");
            if (!AssetDatabase.CopyAsset("Assets/Scenes/PerceptionStart.unity", LastScenePath))
                throw new InvalidOperationException("现有整合场景复制失败。");
            var scene = EditorSceneManager.OpenScene(LastScenePath, OpenSceneMode.Single);
            var flow = Find<LevelFlow>();
            var flowData = new SerializedObject(flow);
            var world = (Transform)flowData.FindProperty("_worldRoot").objectReferenceValue;
            var probe = Find<WallContactProbe>();
            var vision = Find<VisionPresenter>();
            var group = world.GetComponent<WorldVisualGroup>();
            var oldWalls = world.GetComponentsInChildren<WallOutline>(true);
            if (oldWalls.Length == 0) throw new InvalidOperationException("原场景没有矩形墙体。");

            string artFolder = CreateArtFolder();
            Sprite sprite = CreateSprite(artFolder);
            Tile wallTile = CreateTile(artFolder + "/Wall.asset", sprite, new Color(0.38f, 0.39f, 0.32f), Tile.ColliderType.Grid);
            Tile floorTile = CreateTile(artFolder + "/Floor.asset", sprite, new Color(0.095f, 0.135f, 0.14f), Tile.ColliderType.None);
            var material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            AssetDatabase.CreateAsset(material, artFolder + "/TileUnlit.mat");

            var gridObject = new GameObject("Room Grid", typeof(Grid));
            gridObject.transform.SetParent(world, false);
            // 把网格中心落在半单位坐标上，使原有细墙量化后不会一律变成两格厚。
            gridObject.transform.localPosition = new Vector3(-CellSize * 0.5f, -CellSize * 0.5f);
            gridObject.GetComponent<Grid>().cellSize = new Vector3(CellSize, CellSize, 1f);
            Tilemap walls = CreateMap(gridObject.transform, "Walls", material, 0);
            Tilemap floor = CreateMap(gridObject.transform, "Floor", material, -10);
            var wallCells = new HashSet<Vector3Int>();
            Vector2 gridOffset = gridObject.transform.localPosition;
            foreach (WallOutline old in oldWalls)
            {
                var collider = old.GetComponent<BoxCollider2D>();
                if (collider == null) throw new InvalidOperationException("迁移源必须是矩形墙体。");
                Vector2 half = collider.size * 0.5f;
                Vector2 minimum = Vector2.positiveInfinity;
                Vector2 maximum = Vector2.negativeInfinity;
                foreach (var corner in new[] { new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y),
                    new Vector2(half.x, half.y), new Vector2(-half.x, half.y) })
                {
                    Vector2 point = world.InverseTransformPoint(old.transform.TransformPoint(collider.offset + corner));
                    minimum = Vector2.Min(minimum, point);
                    maximum = Vector2.Max(maximum, point);
                }
                int left = Mathf.FloorToInt((minimum.x - gridOffset.x + 0.0001f) / CellSize);
                int right = Mathf.CeilToInt((maximum.x - gridOffset.x - 0.0001f) / CellSize) - 1;
                int bottom = Mathf.FloorToInt((minimum.y - gridOffset.y + 0.0001f) / CellSize);
                int top = Mathf.CeilToInt((maximum.y - gridOffset.y - 0.0001f) / CellSize) - 1;
                for (int x = left; x <= right; x++)
                    for (int y = bottom; y <= top; y++) wallCells.Add(new Vector3Int(x, y, 0));
            }
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (Vector3Int cell in wallCells)
            {
                walls.SetTile(cell, wallTile);
                minX = Mathf.Min(minX, cell.x); minY = Mathf.Min(minY, cell.y);
                maxX = Mathf.Max(maxX, cell.x); maxY = Mathf.Max(maxY, cell.y);
            }
            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                    if (!wallCells.Contains(new Vector3Int(x, y, 0))) floor.SetTile(new Vector3Int(x, y, 0), floorTile);

            var body = walls.gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var tileCollider = walls.gameObject.AddComponent<TilemapCollider2D>();
            var composite = walls.gameObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Outlines;
            composite.vertexDistance = 0.001f;
            composite.generationType = CompositeCollider2D.GenerationType.Synchronous;
            tileCollider.usedByComposite = true;
            tileCollider.extrusionFactor = 0.0005f;
            var outline = walls.gameObject.AddComponent<WallOutline>();
            var goldObject = new GameObject("Contact Gold", typeof(LineRenderer));
            goldObject.transform.SetParent(walls.transform, false);
            var gold = goldObject.GetComponent<LineRenderer>();
            gold.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            gold.useWorldSpace = true;
            gold.positionCount = 0;
            gold.widthMultiplier = 0.045f;
            gold.numCapVertices = 3;
            gold.numCornerVertices = 3;
            gold.sortingOrder = 8;
            gold.enabled = false;
            var feedback = walls.gameObject.AddComponent<WallContactPresenter>();
            SetObject(feedback, "_line", gold);
            SetObject(feedback, "_probe", probe);
            SetObject(flow, "_arrivalWall", outline);
            SetArray(vision, "_wallFeedback", new Object[] { feedback });

            // 只删除副本中已迁移的旧墙与灰盒地面线，不碰主角、镜头、开场及拾取物。
            foreach (WallOutline old in oldWalls) Object.DestroyImmediate(old.gameObject);
            var retained = new List<Object> { walls.GetComponent<TilemapRenderer>(), floor.GetComponent<TilemapRenderer>() };
            var groupData = new SerializedObject(group).FindProperty("_renderers");
            for (int i = 0; i < groupData.arraySize; i++)
            {
                var renderer = groupData.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                if (renderer == null) continue;
                if (renderer.gameObject.name == "Floor Mark") Object.DestroyImmediate(renderer.gameObject);
                else retained.Add(renderer);
            }
            SetArray(group, "_renderers", retained.ToArray());
            group.SetVisible(false);
            CreatePalette(artFolder, wallTile, floorTile);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, LastScenePath);
            Debug.Log("TILEMAP_SCENE_CREATED: " + LastScenePath + " | " + artFolder);
        }

        private static string CreateArtFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art/Tiles")) AssetDatabase.CreateFolder("Assets/Art", "Tiles");
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Art/Tiles/PrototypeRoom");
            AssetDatabase.CreateFolder("Assets/Art/Tiles", Path.GetFileName(path));
            return path;
        }

        private static Sprite CreateSprite(string folder)
        {
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var pixels = new Color[32 * 32];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels); texture.Apply();
            string path = folder + "/Tile32.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 64f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Tile CreateTile(string path, Sprite sprite, Color color, Tile.ColliderType colliderType)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite; tile.color = color; tile.colliderType = colliderType;
            AssetDatabase.CreateAsset(tile, path);
            return tile;
        }

        private static Tilemap CreateMap(Transform parent, string name, Material material, int order)
        {
            var obj = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            obj.transform.SetParent(parent, false);
            var renderer = obj.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return obj.GetComponent<Tilemap>();
        }

        private static void CreatePalette(string folder, Tile wall, Tile floor)
        {
            var palette = GridPaletteUtility.CreateNewPalette(folder, "Room Palette", GridLayout.CellLayout.Rectangle,
                GridPalette.CellSizing.Manual, new Vector3(CellSize, CellSize, 1), GridLayout.CellSwizzle.XYZ);
            string path = AssetDatabase.GetAssetPath(palette);
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var map = contents.GetComponentInChildren<Tilemap>();
                map.SetTile(Vector3Int.zero, wall);
                map.SetTile(Vector3Int.right * 2, floor);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        private static T Find<T>() where T : Component
        {
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }
            throw new InvalidOperationException("场景缺少 " + typeof(T).Name);
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string property, Object[] values)
        {
            var data = new SerializedObject(target);
            var array = data.FindProperty(property);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
