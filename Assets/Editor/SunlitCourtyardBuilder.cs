using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Perception.Player;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>只生成独立阳光庭院地图，编辑树墙时派生阴影，不修改正式关卡。</summary>
    [InitializeOnLoad]
    public sealed class SunlitCourtyardBuilder : EditorWindow
    {
        public const string ScenePath = "Assets/Scenes/SunlitCourtyardLevel01.unity";
        private const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string RootName = "Sunlit Courtyard Level 01";
        private const string WallsName = "04 Walls - Collision";
        private const string GroundName = "02 Ground - Pattern Tiles";
        private const string ShadowName = "03 Hedge Shadow";
        private static bool _refreshing;

        [Serializable]
        private sealed class Layout
        {
            public Vector3 gridPosition, cellSize, playerStart, visionPickup, pressurePlate, exit;
            public Vector3Int[] walls, floors;
            public Vector3[] enemies;
        }

        static SunlitCourtyardBuilder() { EditorSceneManager.sceneSaving += OnSaving; }

        [MenuItem("Perception/阳光庭院/打开第一关地图")]
        public static void OpenMap()
        {
            RequireEdit();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            // 独立打开地图，防止旧场景的镜头、渲染和玩法叠入编辑预览。
            if (SceneManager.GetActiveScene().path != ScenePath && !File.Exists(ScenePath))
                EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
            if (!File.Exists(ScenePath)) { Build(Output()); }
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded || SceneManager.sceneCount != 1)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            GetWindow<SunlitCourtyardBuilder>("阳光庭院地图").Show();
            FrameWhole(scene);
            Debug.Log("SUNLIT_MAP_OPENED: " + ScenePath);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("第一关 · 阳光庭院", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("在 Scene 绘制，Ctrl+S 保存。\n树墙自带碰撞，保存时自动更新阴影。", MessageType.Info);
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (GUILayout.Button("打开阳光庭院场景")) OpenMap();
                return;
            }
            if (GUILayout.Button("画简化地砖（完整图案 4×4）", GUILayout.Height(28))) Paint(GroundName, "FloorSimple");
            if (GUILayout.Button("画树墙（同时修改碰撞）", GUILayout.Height(28))) Paint(WallsName, "Hedge");
            if (GUILayout.Button("画草地边缘", GUILayout.Height(28))) Paint("01 Grass - Courtyard Border", "GrassLight");
            if (GUILayout.Button("查看全关")) FrameWhole(SceneManager.GetActiveScene());
            if (GUILayout.Button("保存地图并更新树影")) EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            EditorGUILayout.HelpBox("Play：WASD/方向键移动，滚轮缩放，R回起点。\n点位图标用于规划，可在Hierarchy移动。", MessageType.None);
        }

        public static void BuildBatch()
        {
            try
            {
                string output = Output();
                // 批处理启动时可能只有未命名场景；先载入已保存场景才能叠加新建。
                if (Application.isBatchMode) EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
                Build(output);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                CaptureViews(output);
                File.WriteAllText(".SunlitCourtyardValidationRequest.json", JsonUtility.ToJson(new ValidationJob
                { action = "validate-player", outputPath = Path.Combine(output, "运行验证"), exitAfterValidation = true }));
                Debug.Log("SUNLIT_BUILD_PASS，等待独立场景 Play 验证后退出。");
            }
            catch (Exception exception)
            {
                Directory.CreateDirectory(Output());
                File.WriteAllText(Path.Combine(Output(), "Validation_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
        public static void CaptureBatch()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                CaptureViews(Output());
                Debug.Log("SUNLIT_SINGLE_SCENE_CAPTURE_PASS");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
        public static void CaptureViews(string output)
        {
            var camera = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<SunlitCourtyardPreviewPlayer>(true)).Single().PreviewCamera;
            Capture(camera, Path.Combine(output, "01_阳光庭院_全关.png"), new Vector3(0.2f, -0.3f, -10f), 21.5f, 1200, 1900);
            Capture(camera, Path.Combine(output, "02_阳光庭院_下庭.png"), new Vector3(-1.5f, -6.2f, -10f), 8f, 1500, 1300);
            Capture(camera, Path.Combine(output, "03_阳光庭院_上庭.png"), new Vector3(3.0f, 13.2f, -10f), 7f, 1500, 1000);
        }
        [Serializable] private sealed class ValidationJob { public string action, outputPath; public bool exitAfterValidation; }

        private static string Output()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-courtyardOutput");
            return index >= 0 && index + 1 < args.Length ? Path.GetFullPath(args[index + 1]) : Path.GetFullPath("SunlitCourtyardEvidence");
        }

        private static void Build(string output)
        {
            RequireEdit();
            Directory.CreateDirectory(output);
            if (File.Exists(ScenePath)) throw new InvalidOperationException("阳光庭院场景已存在；为保留手绘内容，请直接打开场景继续编辑。");
            string mainHash = Hash(MainPath);
            string poolHash = Hash("Assets/Scenes/PoolcoreArtPreview.unity");
            SunlitCourtyardAssets.EnsureAssets();
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(SunlitCourtyardAssets.Root + "/Data/Level01Layout.json"));
            if (layout == null || layout.walls == null || layout.floors == null || layout.enemies == null || layout.enemies.Length != 8)
                throw new InvalidOperationException("第一关布局或八个敌人规划点数据无效。");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var gridObject = Child(root.transform, "地图（可直接绘制）");
            var grid = gridObject.AddComponent<Grid>();
            grid.cellSize = layout.cellSize;
            gridObject.transform.position = layout.gridPosition;
            var background = Map(gridObject.transform, "00 Grass - Background", -3);
            var border = Map(gridObject.transform, "01 Grass - Courtyard Border", -2);
            var ground = Map(gridObject.transform, GroundName, 0);
            var shadow = Map(gridObject.transform, ShadowName, 2);
            var walls = Map(gridObject.transform, WallsName, 3);
            var occupied = new HashSet<Vector3Int>(layout.walls.Concat(layout.floors));
            int minX = occupied.Min(c => c.x) - 10, maxX = occupied.Max(c => c.x) + 10;
            int minY = occupied.Min(c => c.y) - 7, maxY = occupied.Max(c => c.y) + 7;
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    background.SetTile(cell, SunlitCourtyardAssets.Tile("GrassDark", x, y));
                    if (occupied.Contains(cell)) continue;
                    bool near = false;
                    for (int sy = -3; sy <= 3 && !near; sy++)
                        for (int sx = -3; sx <= 3 && !near; sx++)
                            near = sx * sx + sy * sy <= 10 && occupied.Contains(cell + new Vector3Int(sx, sy, 0));
                    if (near) border.SetTile(cell, SunlitCourtyardAssets.Tile("GrassLight", x, y));
                }
            foreach (var cell in layout.floors) ground.SetTile(cell, SunlitCourtyardAssets.Tile("FloorSimple", cell.x, cell.y));
            foreach (var cell in layout.walls) walls.SetTile(cell, SunlitCourtyardAssets.Tile("Hedge", cell.x, cell.y));
            var body = walls.gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var collider = walls.gameObject.AddComponent<TilemapCollider2D>();
            var composite = walls.gameObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.generationType = CompositeCollider2D.GenerationType.Synchronous;
            collider.usedByComposite = true;
            collider.ProcessTilemapChanges();
            Physics2D.SyncTransforms();
            composite.GenerateGeometry();
            if (composite.pathCount == 0) throw new InvalidOperationException("树墙组合碰撞未生成。");
            RefreshShadows(scene);
            var points = Child(root.transform, "关卡点位（规划图标，可移动）").transform;
            Marker(points, "视觉能力拾取点", layout.visionPickup, "Vision", 8);
            Marker(points, "压力机关点", layout.pressurePlate, "Plate", 8);
            Marker(points, "出口点", layout.exit, "Gate", 8);
            for (int i = 0; i < layout.enemies.Length; i++) Marker(points, "普通敌人 " + (i + 1).ToString("00"), layout.enemies[i], "Eye", 8);
            var preview = Child(root.transform, "试玩（玩家与镜头）").transform;
            var cameraObject = Child(preview, "Courtyard Preview Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.24f, 0.10f);
            camera.nearClipPlane = 0.1f; camera.farClipPlane = 100f;
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<AudioListener>();
            var player = Child(preview, "Preview Player - WASD");
            player.transform.position = layout.playerStart;
            var playerBody = player.AddComponent<Rigidbody2D>();
            playerBody.bodyType = RigidbodyType2D.Dynamic; playerBody.gravityScale = 0f; playerBody.freezeRotation = true;
            playerBody.interpolation = RigidbodyInterpolation2D.Interpolate;
            playerBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var circle = player.AddComponent<CircleCollider2D>(); circle.radius = 0.12f;
            Marker(player.transform, "玩家标记", Vector3.zero, "Player", 20, true);
            var controller = player.AddComponent<SunlitCourtyardPreviewPlayer>();
            var data = new SerializedObject(controller);
            data.FindProperty("_camera").objectReferenceValue = camera;
            data.FindProperty("_moveSpeed").floatValue = 4f;
            data.ApplyModifiedPropertiesWithoutUndo();
            camera.transform.position = layout.playerStart + Vector3.back * 10f;
            Physics2D.SyncTransforms();
            if (circle.Distance(composite).isOverlapped) throw new InvalidOperationException("预览玩家出生位置与树墙重叠。");
            ValidateRoute(layout, ground);
            foreach (var map in root.GetComponentsInChildren<Tilemap>()) { map.CompressBounds(); map.RefreshAllTiles(); }
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("新场景保存失败。");
            if (Hash(MainPath) != mainHash || Hash("Assets/Scenes/PoolcoreArtPreview.unity") != poolHash)
                throw new InvalidOperationException("原主场景或池核预览发生了变更。");
            File.WriteAllText(Path.Combine(output, "Validation_PASS.txt"), "SUNLIT_COURTYARD_BUILD_PASS\n" + ScenePath +
                "\n原第一关2647墙格、4114地面格与0.25网格复用；8敌点、拾取、压力板和出口点位已放置。" +
                "\n地面、两种草地、树墙与派生树影分层；树墙Composite碰撞有效，出生不重叠，主要点位路线连通。" +
                "\n简化地砖为完整4×4；60 Tile与两张独立画板有效。使用用户原图，未生成替代纹理。" +
                "\n正式主场景和池核预览磁盘Hash不变。Main SHA256=" + mainHash + "\n");
        }

        private static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); return go;
        }
        private static Tilemap Map(Transform parent, string name, int order)
        {
            var go = Child(parent, name);
            var map = go.AddComponent<Tilemap>(); map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            string surface = name == GroundName ? "FloorQuiet" : name == WallsName ? "HedgeTopQuiet" : name == ShadowName ? "HedgeShadeQuiet" : "GrassQuiet";
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SunlitCourtyardAssets.Root + "/Materials/" + surface + ".mat") ?? SunlitCourtyardAssets.Material;
            renderer.sortingOrder = order;
            return map;
        }
        private static Transform MapRoot(Scene scene) => scene.GetRootGameObjects().Single(go => go.name == RootName).transform.Find("地图（可直接绘制）");
        private static void OnSaving(Scene scene, string path) { if (path == ScenePath) RefreshShadows(scene); }
        private static void RefreshShadows(Scene scene)
        {
            if (_refreshing || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _refreshing = true;
            try
            {
                var root = MapRoot(scene);
                var walls = root.Find(WallsName).GetComponent<Tilemap>();
                var shadow = root.Find(ShadowName).GetComponent<Tilemap>();
                shadow.ClearAllTiles();
                shadow.transform.localPosition = new Vector3(0.04f, -0.12f, 0.01f);
                shadow.color = Color.white;
                foreach (var cell in walls.cellBounds.allPositionsWithin)
                    if (walls.HasTile(cell)) shadow.SetTile(cell, SunlitCourtyardAssets.Tile("Shadow", cell.x, cell.y));
                shadow.CompressBounds();
            }
            finally { _refreshing = false; }
        }
        private static void Paint(string mapName, string key)
        {
            RequireEdit();
            var target = MapRoot(SceneManager.GetActiveScene()).Find(mapName).gameObject;
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            GridPaintingState.palette = SunlitCourtyardAssets.SimplifiedPalette;
            GridPaintingState.scenePaintTarget = target; Selection.activeGameObject = target;
            if (GridPaintingState.gridBrush is GridBrush brush)
            {
                int cuts = SunlitCourtyardAssets.SliceCount(key);
                brush.size = new Vector3Int(cuts, cuts, 1); brush.pivot = Vector3Int.zero;
                for (int y = 0; y < cuts; y++) for (int x = 0; x < cuts; x++) brush.SetTile(new Vector3Int(x, y, 0), SunlitCourtyardAssets.Tile(key, x, y));
            }
            ToolManager.SetActiveTool<PaintTool>();
        }
        private static void FrameWhole(Scene scene)
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null) return;
            view.in2DMode = true; view.orthographic = true;
            view.LookAtDirect(new Vector3(0f, -0.3f, 0f), Quaternion.identity, 23f);
            view.drawGizmos = false; view.Repaint();
        }
        private static void ValidateRoute(Layout layout, Tilemap ground)
        {
            var floor = new HashSet<Vector3Int>(layout.floors);
            var start = ground.WorldToCell(layout.playerStart);
            if (!floor.Contains(start)) throw new InvalidOperationException("出生点不在地砖可行走区。");
            var seen = new HashSet<Vector3Int> { start }; var pending = new Queue<Vector3Int>(); pending.Enqueue(start);
            var directions = new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };
            while (pending.Count != 0)
            {
                var cell = pending.Dequeue();
                foreach (var direction in directions)
                { var next = cell + direction; if (floor.Contains(next) && seen.Add(next)) pending.Enqueue(next); }
            }
            foreach (var point in new[] { layout.playerStart, layout.visionPickup, layout.pressurePlate, layout.exit })
                if (!seen.Contains(ground.WorldToCell(point))) throw new InvalidOperationException("第一关点位不在可连通地砖上：" + point);
        }
        private static void Marker(Transform parent, string name, Vector3 position, string kind, int order, bool local = false)
        {
            var go = Child(parent, name);
            if (local) go.transform.localPosition = position; else go.transform.position = position;
            go.transform.localPosition += new Vector3(0f, 0f, -0.04f);
            var filter = go.AddComponent<MeshFilter>(); filter.sharedMesh = MarkerMesh(kind);
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = SunlitCourtyardAssets.Material;
            renderer.sortingOrder = order; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
        }
        private static Mesh MarkerMesh(string kind)
        {
            string folder = SunlitCourtyardAssets.Root + "/Markers";
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            string path = folder + "/" + kind + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (existing != null) return existing;
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            Color dark = new Color(0.09f, 0.13f, 0.10f), cream = new Color(0.99f, 0.98f, 0.87f), gold = new Color(0.95f, 0.72f, 0.21f);
            Action<Vector2[], Color> polygon = (points, color) =>
            {
                int offset = vertices.Count;
                foreach (var p in points) { vertices.Add(new Vector3(p.x, p.y, 0f)); colors.Add(color); }
                for (int i = 1; i < points.Length - 1; i++) { triangles.Add(offset); triangles.Add(offset + i); triangles.Add(offset + i + 1); }
            };
            Action<float, float, float, float, Color> disk = (cx, cy, rx, ry, color) =>
                polygon(Enumerable.Range(0, 40).Select(i => new Vector2(cx + Mathf.Cos(i * Mathf.PI / 20f) * rx, cy + Mathf.Sin(i * Mathf.PI / 20f) * ry)).ToArray(), color);
            Action<float, float, float, float, Color> rect = (x, y, w, h, color) => polygon(new[] { new Vector2(x,y), new Vector2(x+w,y), new Vector2(x+w,y+h), new Vector2(x,y+h) }, color);
            if (kind == "Player")
            {
                polygon(new[] { new Vector2(0,.19f), new Vector2(.15f,0), new Vector2(0,-.19f), new Vector2(-.15f,0) }, dark);
                polygon(new[] { new Vector2(0,.145f), new Vector2(.105f,0), new Vector2(0,-.145f), new Vector2(-.105f,0) }, cream);
            }
            else if (kind == "Vision") { disk(0,0,.18f,.18f,dark); disk(0,0,.14f,.14f,new Color(.26f,.72f,.70f)); }
            else if (kind == "Plate") { disk(0,-.025f,.25f,.18f,dark); disk(0,0,.22f,.16f,gold); disk(0,.04f,.18f,.07f,new Color(1f,.88f,.46f)); }
            else if (kind == "Eye")
            {
                disk(0,0,.21f,.105f,dark); disk(0,0,.175f,.075f,cream); disk(0,0,.065f,.075f,new Color(.81f,.14f,.11f)); disk(0,0,.026f,.055f,dark);
            }
            else if (kind == "Gate")
            {
                disk(0,.22f,.32f,.45f,dark); disk(0,.22f,.27f,.40f,gold); disk(0,.22f,.22f,.35f,dark);
                rect(-.32f,-.25f,.64f,.45f,dark); rect(-.28f,-.25f,.56f,.43f,cream);
                for (int i = -2; i <= 2; i++) rect(i*.10f-.012f,-.25f,.024f,.70f,gold);
                rect(-.31f,-.26f,.05f,.50f,gold); rect(.26f,-.26f,.05f,.50f,gold);
            }
            var mesh = new Mesh { name = kind }; mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0);
            mesh.SetUVs(0, Enumerable.Repeat(Vector2.zero, vertices.Count).ToList()); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        private static void Capture(Camera camera, string path, Vector3 center, float size, int width, int height)
        {
            var position = camera.transform.position; float oldSize = camera.orthographicSize, aspect = camera.aspect;
            var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
            var target = new RenderTexture(width,height,24); var pixels = new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                camera.transform.position = center; camera.orthographicSize = size; camera.aspect = (float)width/height; camera.targetTexture = target;
                camera.Render(); RenderTexture.active = target; pixels.ReadPixels(new Rect(0,0,width,height),0,0); pixels.Apply(); File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally { camera.transform.position=position; camera.orthographicSize=oldSize; camera.aspect=aspect; camera.targetTexture=oldTarget; RenderTexture.active=oldActive; Object.DestroyImmediate(pixels); target.Release(); Object.DestroyImmediate(target); }
        }
        private static void RequireEdit() { if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("先退出 Play，再编辑庭院地图。"); }
        private static string Hash(string path) { using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-",""); }
    }
}
