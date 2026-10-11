using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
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
    /// <summary>独立美术样板：复制当前第一关，替换墙面/阴影，不重铺正式关卡。</summary>
    [InitializeOnLoad]
    public static class PoolcoreArtPreviewBuilder
    {
        public const string ScenePath = "Assets/Scenes/PoolcoreArtPreview.unity";
        private const string ArtFolder = "Assets/Art/PoolcoreArtPreview";
        private const string SourceScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string SourceRootPath = "World/Room Grid/Poolcore Level 01";
        private const string PreviewRootPath = "Poolcore Preview Grid/Poolcore Level 01";
        private const string PaletteTemplate = "Assets/Art/Tiles/PrototypeRoom/Room Palette.prefab";
        private static readonly Dictionary<Object, Object> Copies = new Dictionary<Object, Object>();
        private static double _nextPoll;
        private static SceneView _isolatedView;
        private static ulong _previousViewMask;
        private static string RequestPath => Path.GetFullPath(".PoolcoreArtPreviewRequest.json");

        [Serializable]
        private sealed class Job
        {
            public string action;
            public string outputPath;
        }

        static PoolcoreArtPreviewBuilder()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            SceneView.beforeSceneGui -= ApplyViewMask;
            SceneView.beforeSceneGui += ApplyViewMask;
            AssemblyReloadEvents.beforeAssemblyReload -= RestoreView;
            AssemblyReloadEvents.beforeAssemblyReload += RestoreView;
        }

        [MenuItem("Perception/池核独立预览/打开独立场景")]
        public static void OpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // 只有用户主动切场景时才由 Unity 正常询问未保存内容。
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            FrameCourtyard();
        }

        [MenuItem("Perception/池核独立预览/编辑墙面（单格）")]
        public static void PaintFace() => Paint("04 Wall Face", "墙面与阴影", new Vector3Int(0, 0, 0), 1);

        [MenuItem("Perception/池核独立预览/编辑阴影（单格）")]
        public static void PaintShadow() => Paint("03 Wall Shadow", "墙面与阴影", new Vector3Int(2, 0, 0), 1);

        [MenuItem("Perception/池核独立预览/编辑地面（完整砖2×2）")]
        public static void PaintFloor() => Paint("01 Ceramic Floor", "地砖", Vector3Int.zero, 2);

        [MenuItem("Perception/池核独立预览/编辑墙顶（无缝单格）")]
        public static void PaintWall() => Paint("05 Ceramic Wall Top", "墙面与阴影", Vector3Int.zero, 1);

        [MenuItem("Perception/池核独立预览/编辑水面（完整水纹8×8）")]
        public static void PaintWater() => Paint("02 Shallow Water - Visual Only", "水面", Vector3Int.zero, 8);

        [MenuItem("Perception/池核独立预览/查看下庭")]
        public static void FrameCourtyard() => Frame(new Vector3(-1.3f, -6.4f), 8f);

        [MenuItem("Perception/池核独立预览/查看全关")]
        public static void FrameWhole() => Frame(new Vector3(0f, -0.5f), 23f);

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
                if (job == null || (job.action != "build-preview" && job.action != "update-surfaces"))
                    throw new InvalidOperationException("未知独立预览作业。");
                output = Path.GetFullPath(job.outputPath);
                Directory.CreateDirectory(output);
                if (job.action == "update-surfaces") UpdateSurfaces(output);
                else Build(output);
            }
            catch (Exception exception)
            {
                if (output != null) File.WriteAllText(Path.Combine(output, "Validation_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
            }
        }

        private static void UpdateSurfaces(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play Mode。");
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var root = Find(scene, PreviewRootPath);
            if (root == null) throw new InvalidOperationException("独立地图美术不存在。");
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            File.Copy(ScenePath, Path.Combine(output, "替换前_磁盘_" + stamp + ".unity"));
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(output, "替换前_未保存工作_" + stamp + ".unity"), true))
                throw new IOException("未保存地图备份失败。");
            string mainHash = Hash(File.ReadAllBytes(SourceScenePath));
            var floor = FindArtLayer(root, "01 Ceramic Floor").GetComponent<Tilemap>();
            var water = FindArtLayer(root, "02 Shallow Water - Visual Only").GetComponent<Tilemap>();
            string floorBefore = EditorJsonUtility.ToJson(floor), waterBefore = EditorJsonUtility.ToJson(water);
            string layoutBefore = LayoutSignature(root);
            var face = AssetDatabase.LoadAssetAtPath<Tile>(ArtFolder + "/Tiles/WallFace.asset");
            var shadow = AssetDatabase.LoadAssetAtPath<Tile>(ArtFolder + "/Tiles/WallShadow.asset");
            foreach (string name in new[] { "WallFace", "WallShadow" })
                AssetDatabase.ImportAsset(ArtFolder + "/Textures/" + name + ".png", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (face == null || shadow == null || face.sprite == null || shadow.sprite == null)
                throw new InvalidOperationException("墙面或阴影瓦片引用丢失。");
            foreach (var tile in new[] { face, shadow }) { tile.color = Color.white; EditorUtility.SetDirty(tile); }
            foreach (var map in root.GetComponentsInChildren<Tilemap>(true))
            {
                bool solid = map.name == "03 Wall Shadow" || map.name == "04 Wall Face" || map.name == "05 Ceramic Wall Top";
                bool edge = map.name == "09 Wall Directional Highlight" || map.name == "10 Pool Lip Highlight" || map.name == "11 Pool Lip Shade";
                if (!solid && !edge) continue;
                bool dark = map.name == "03 Wall Shadow" || map.name == "11 Pool Lip Shade";
                foreach (var cell in map.cellBounds.allPositionsWithin)
                {
                    if (!map.HasTile(cell)) continue;
                    Matrix4x4 matrix = map.GetTransformMatrix(cell);
                    TileFlags flags = map.GetTileFlags(cell);
                    Color color = map.GetColor(cell);
                    map.SetTile(cell, dark ? shadow : face);
                    map.SetTileFlags(cell, TileFlags.None);
                    map.SetColor(cell, solid ? Color.white : color);
                    map.SetTransformMatrix(cell, matrix);
                    map.SetTileFlags(cell, flags);
                }
                if (solid) map.color = Color.white;
                map.RefreshAllTiles();
            }
            string oldPalette = ArtFolder + "/Palettes/预览_地砖墙顶.prefab";
            string newPalette = ArtFolder + "/Palettes/预览_地砖.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(newPalette) == null && AssetDatabase.LoadAssetAtPath<GameObject>(oldPalette) != null)
            {
                string error = AssetDatabase.MoveAsset(oldPalette, newPalette);
                if (!string.IsNullOrEmpty(error)) throw new IOException(error);
            }
            if (EditorJsonUtility.ToJson(floor) != floorBefore || EditorJsonUtility.ToJson(water) != waterBefore || LayoutSignature(root) != layoutBefore)
                throw new InvalidOperationException("替换不能改变地砖、水面、布局或每格几何变换。");
            foreach (var map in root.GetComponentsInChildren<Tilemap>())
                if (map != floor && map != water)
                    foreach (var cell in map.cellBounds.allPositionsWithin)
                        if (map.HasTile(cell) && map.GetTile(cell) != face && map.GetTile(cell) != shadow)
                            throw new InvalidOperationException("非地砖层残留网格贴图：" + map.name);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存独立地图失败。");
            if (Hash(File.ReadAllBytes(SourceScenePath)) != mainHash) throw new InvalidOperationException("正式场景发生变更。");
            SceneManager.SetActiveScene(scene);
            var camera = Find(scene, "Art Preview Camera").GetComponent<Camera>();
            Capture(camera, output, "01_下庭_岸墙无网格.png", new Vector3(-1.3f, -6.4f, -10f), 8f, 1600, 1300);
            Capture(camera, output, "02_全关_岸墙无网格.png", new Vector3(0f, -0.5f, -10f), 23f, 1200, 1800);
            Capture(camera, output, "03_上厅_岸墙无网格.png", new Vector3(3f, 13.3f, -10f), 7f, 1500, 1000);
            PaintWall();
            FrameCourtyard();
            File.WriteAllText(Path.Combine(output, "Validation_PASS.txt"),
                "POOLCORE_SMOOTH_SURFACES_PASS\n独立场景：" + ScenePath + "\n" +
                "岸边/墙顶/墙面使用新浅色瓦片，阴影使用新深色瓦片，池沿细边已消除旧砖纹。\n" +
                "全部非地砖/水面图层只引用两张新色面；地砖和水面数据、全部瓦片位置及矩阵保持不变。\n" +
                "墙顶笔刷改为无缝单格；地砖画板单独命名。已生成3张Unity相机截图。\n主场景SHA256未变：" + mainHash + "\n");
        }

        private static string LayoutSignature(GameObject root)
        {
            var text = new StringBuilder();
            foreach (var map in root.GetComponentsInChildren<Tilemap>(true))
            {
                text.Append(map.name).Append(EditorJsonUtility.ToJson(map.transform));
                foreach (var cell in map.cellBounds.allPositionsWithin)
                    if (map.HasTile(cell)) text.Append(cell).Append(map.GetTransformMatrix(cell).ToString("F6"));
            }
            return Hash(Encoding.UTF8.GetBytes(text.ToString()));
        }

        private static void Build(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play Mode。");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("独立场景已存在，拒绝覆盖其中的手工编辑。");
            var sourceScene = SceneManager.GetSceneByPath(SourceScenePath);
            if (!sourceScene.IsValid() || !sourceScene.isLoaded) throw new InvalidOperationException("请先载入已有第一关。");
            var source = Find(sourceScene, SourceRootPath);
            if (source == null) throw new InvalidOperationException("找不到已有池核美术。");
            string diskHash = Hash(File.ReadAllBytes(SourceScenePath));
            string stateBefore = ArtSignature(source);
            bool wasDirty = sourceScene.isDirty;
            // 保存副本只用于灾难恢复，原场景继续载入并保留未保存标记。
            if (wasDirty && !EditorSceneManager.SaveScene(sourceScene, Path.Combine(output, "原场景_未保存内容备份.unity"), true))
                throw new IOException("无法备份当前未保存内容。");

            Copies.Clear();
            foreach (string child in new[] { "Textures", "Tiles", "Materials", "Meshes", "Palettes" }) EnsureFolder(ArtFolder + "/" + child);
            var faceTile = ImportFlatTile("WallFace");
            var shadowTile = ImportFlatTile("WallShadow");
            var preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            if (!SceneManager.SetActiveScene(preview)) throw new InvalidOperationException("无法切到新预览场景。");
            var gridObject = new GameObject("Poolcore Preview Grid", typeof(Grid));
            var sourceGrid = source.GetComponentInParent<Grid>();
            gridObject.transform.SetPositionAndRotation(sourceGrid.transform.position, sourceGrid.transform.rotation);
            gridObject.transform.localScale = sourceGrid.transform.lossyScale;
            var grid = gridObject.GetComponent<Grid>();
            grid.cellSize = sourceGrid.cellSize;
            grid.cellGap = sourceGrid.cellGap;
            grid.cellLayout = sourceGrid.cellLayout;
            grid.cellSwizzle = sourceGrid.cellSwizzle;
            var root = Object.Instantiate(source, gridObject.transform, false);
            root.name = "Poolcore Level 01";
            foreach (var map in root.GetComponentsInChildren<Tilemap>(true))
            {
                bool face = map.name == "04 Wall Face" || map.name == "05 Ceramic Wall Top" || map.name == "09 Wall Directional Highlight" || map.name == "10 Pool Lip Highlight";
                bool shadow = map.name == "03 Wall Shadow" || map.name == "11 Pool Lip Shade";
                foreach (var cell in map.cellBounds.allPositionsWithin)
                {
                    var tile = map.GetTile(cell);
                    if (tile == null) continue;
                    Matrix4x4 matrix = map.GetTransformMatrix(cell);
                    Color color = map.GetColor(cell);
                    TileFlags flags = map.GetTileFlags(cell);
                    map.SetTile(cell, face ? faceTile : shadow ? shadowTile : CopyTile(tile));
                    // SetTile 会刷新瓦片默认值，必须还原用户刷过的细高光矩阵与色值。
                    map.SetTileFlags(cell, TileFlags.None);
                    map.SetColor(cell, face || shadow ? Color.white : color);
                    map.SetTransformMatrix(cell, matrix);
                    map.SetTileFlags(cell, flags);
                }
                if (face || shadow) map.color = Color.white;
                map.RefreshAllTiles();
            }
            foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>(true)) sprite.sprite = CopySprite(sprite.sprite);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) filter.sharedMesh = CopyAsset(filter.sharedMesh, "Meshes", ".asset");
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(CopyMaterial).ToArray();
                renderer.enabled = true;
                renderer.forceRenderingOff = false;
            }
            if (root.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 || root.GetComponentsInChildren<Collider2D>(true).Length != 0)
                throw new InvalidOperationException("独立美术根节点意外包含玩法组件。");
            var camera = new GameObject("Art Preview Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(-1.3f, -6.4f, -10f);
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.15f, 0.15f, 1f);
            camera.depth = 100f;
            if (root.scene != preview || gridObject.scene != preview || camera.gameObject.scene != preview)
                throw new InvalidOperationException("美术对象必须属于独立场景。");
            // 编辑时可与未保存的主场景并存；通过场景剔除遮罩隔离取景，不占用游戏 Layer。
            ulong mask = EditorSceneManager.CalculateAvailableSceneCullingMask();
            EditorSceneManager.SetSceneCullingMask(preview, mask);
            camera.overrideSceneCullingMask = mask;
            CreatePalettes(root, faceTile, shadowTile);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(preview, ScenePath)) throw new IOException("独立场景保存失败。");
            Capture(camera, output, "01_下庭_新墙面阴影.png", new Vector3(-1.3f, -6.4f, -10f), 8f, 2000, 1600);
            Capture(camera, output, "02_全关_新墙面阴影.png", new Vector3(0f, -0.5f, -10f), 23f, 1200, 1800);
            Capture(camera, output, "03_上厅_新墙面阴影.png", new Vector3(3f, 13.3f, -10f), 7f, 1600, 1000);
            Validate(root, source, faceTile, shadowTile);
            if (diskHash != Hash(File.ReadAllBytes(SourceScenePath)) || stateBefore != ArtSignature(source) || sourceScene.isDirty != wasDirty)
                throw new InvalidOperationException("原场景保存状态或美术发生变化。");
            // 当前只进入编辑预览，不触发所有已加载场景的运行时流程。
            Selection.activeGameObject = FindArtLayer(root, "04 Wall Face").gameObject;
            PaintFace();
            FrameCourtyard();
            File.WriteAllText(Path.Combine(output, "Validation_PASS.txt"),
                "POOLCORE_ART_PREVIEW_PASS\n" + ScenePath + "\n" +
                "新墙面/阴影已导入，Sprite为0.25单格，图层和每格颜色为白色。\n" +
                "全部Tile、Sprite贴图、材质与栏杆Mesh使用独立资源；原美术布局、Grid与层偏移保持一致。\n" +
                "专属地面/墙顶、水面、墙面/阴影画板引用有效。\n" +
                "已导出三张Unity编辑器相机实拍；未进入Play，不含玩家/AI/碰撞。\n" +
                "原场景磁盘与内存美术、未保存标记保持不变。SHA256: " + diskHash + "\n");
            Debug.Log("独立池核美术预览已生成：" + ScenePath);
        }

        private static Tile ImportFlatTile(string name)
        {
            string path = ArtFolder + "/Textures/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new IOException("缺少用户贴图：" + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 2560f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = name;
            tile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            tile.color = Color.white;
            tile.colliderType = Tile.ColliderType.None;
            tile.flags = TileFlags.LockColor;
            AssetDatabase.CreateAsset(tile, ArtFolder + "/Tiles/" + name + ".asset");
            return tile;
        }

        private static TileBase CopyTile(TileBase source)
        {
            if (Copies.TryGetValue(source, out var cached)) return (TileBase)cached;
            if (!(source is Tile old)) throw new InvalidOperationException("未支持的自定义瓦片：" + source.name);
            var copy = CopyAsset(old, "Tiles", ".asset");
            copy.sprite = CopySprite(old.sprite);
            EditorUtility.SetDirty(copy);
            return copy;
        }

        private static Sprite CopySprite(Sprite source)
        {
            if (source == null) return null;
            if (Copies.TryGetValue(source, out var cached)) return (Sprite)cached;
            string oldPath = AssetDatabase.GetAssetPath(source);
            string path = ArtFolder + "/Textures/" + Path.GetFileName(oldPath);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null && !AssetDatabase.CopyAsset(oldPath, path))
                throw new IOException("无法复制贴图：" + oldPath);
            var copy = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == source.name);
            Copies[source] = copy;
            return copy;
        }

        private static Material CopyMaterial(Material source)
        {
            if (source == null) return null;
            if (Copies.TryGetValue(source, out var cached)) return (Material)cached;
            var copy = CopyAsset(source, "Materials", ".mat");
            foreach (string property in source.GetTexturePropertyNames())
            {
                var texture = source.GetTexture(property);
                string path = texture == null ? string.Empty : AssetDatabase.GetAssetPath(texture);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/")) continue;
                string newPath = ArtFolder + "/Textures/" + Path.GetFileName(path);
                if (AssetDatabase.LoadAssetAtPath<Texture>(newPath) == null && !AssetDatabase.CopyAsset(path, newPath))
                    throw new IOException("无法复制材质贴图：" + path);
                copy.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture>(newPath));
            }
            EditorUtility.SetDirty(copy);
            return copy;
        }

        private static T CopyAsset<T>(T source, string folder, string extension) where T : Object
        {
            if (source == null) return null;
            if (Copies.TryGetValue(source, out var cached)) return (T)cached;
            string path = ArtFolder + "/" + folder + "/" + source.name + extension;
            var copy = AssetDatabase.LoadAssetAtPath<T>(path);
            if (copy == null)
            {
                copy = Object.Instantiate(source);
                copy.name = source.name;
                AssetDatabase.CreateAsset(copy, path);
            }
            Copies[source] = copy;
            return copy;
        }

        private static void CreatePalettes(GameObject root, Tile face, Tile shadow)
        {
            CreatePalette("墙面与阴影", root, map =>
            {
                map.SetTile(Vector3Int.zero, face);
                map.SetTile(new Vector3Int(2, 0, 0), shadow);
            });
            CreatePalette("地砖", root, map => FillPalette(map,
                new[] { "Light", "Mid", "Dark", "LightCracked", "MidCracked", "DarkCracked" }, 2, 3));
            CreatePalette("水面", root, map => FillPalette(map, new[] { "WaterA", "WaterB" }, 8, 2));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void CreatePalette(string name, GameObject root, Action<Tilemap> fill)
        {
            string path = ArtFolder + "/Palettes/预览_" + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            if (!AssetDatabase.CopyAsset(PaletteTemplate, path)) throw new IOException("无法创建专属画板。");
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                contents.name = "预览_" + name;
                contents.GetComponent<Grid>().cellSize = root.GetComponentInParent<Grid>().cellSize;
                var map = contents.GetComponentInChildren<Tilemap>();
                map.ClearAllTiles();
                map.color = Color.white;
                map.GetComponent<TilemapRenderer>().sharedMaterial = root.GetComponentInChildren<TilemapRenderer>().sharedMaterial;
                fill(map);
                map.CompressBounds();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        private static void FillPalette(Tilemap map, string[] keys, int cuts, int columns)
        {
            for (int i = 0; i < keys.Length; i++)
                for (int y = 0; y < cuts; y++)
                    for (int x = 0; x < cuts; x++)
                    {
                        var original = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/PoolcoreLevel01/Tiles/" + keys[i] + "_" + x + "_" + y + ".asset");
                        if (original == null) throw new InvalidOperationException("缺少原始瓦片。");
                        map.SetTile(new Vector3Int(i % columns * (cuts + 1) + x, -(i / columns) * (cuts + 1) + y, 0), CopyTile(original));
                    }
        }

        private static void Paint(string name, string paletteName, Vector3Int origin, int size)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var root = scene.IsValid() && scene.isLoaded ? Find(scene, PreviewRootPath) : null;
            if (root == null) { Debug.LogWarning("请先打开 PoolcoreArtPreview 独立场景。"); return; }
            var target = FindArtLayer(root, name).gameObject;
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(ArtFolder + "/Palettes/预览_" + paletteName + ".prefab");
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            GridPaintingState.palette = palette;
            GridPaintingState.scenePaintTarget = target;
            Selection.activeGameObject = target;
            if (GridPaintingState.gridBrush is GridBrush brush)
                brush.Pick(palette.GetComponent<Grid>(), palette.GetComponentInChildren<Tilemap>().gameObject,
                    new BoundsInt(origin, new Vector3Int(size, size, 1)), Vector3Int.zero);
            ToolManager.SetActiveTool<PaintTool>();
        }

        private static void Frame(Vector3 center, float size)
        {
            var view = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
            if (_isolatedView != view)
            {
                RestoreView();
                _isolatedView = view;
                _previousViewMask = view.camera.overrideSceneCullingMask;
            }
            ApplyViewMask(view);
            view.in2DMode = true;
            view.drawGizmos = false;
            view.showGrid = false;
            view.LookAtDirect(center, Quaternion.identity, size);
            view.orthographic = true;
            view.Repaint();
        }

        private static void ApplyViewMask(SceneView view)
        {
            if (view != _isolatedView) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded || SceneManager.GetActiveScene() != scene || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                RestoreView();
                return;
            }
            view.camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
        }

        private static void RestoreView()
        {
            if (_isolatedView != null && _isolatedView.camera != null)
                _isolatedView.camera.overrideSceneCullingMask = _previousViewMask;
            _isolatedView = null;
        }

        private static void Capture(Camera camera, string output, string name, Vector3 position, float size, int width, int height)
        {
            Vector3 oldPosition = camera.transform.position;
            float oldSize = camera.orthographicSize, oldAspect = camera.aspect;
            var previous = RenderTexture.active;
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.transform.position = position;
                camera.orthographicSize = size;
                camera.aspect = (float)width / height;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(output, name), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                camera.transform.position = oldPosition;
                camera.orthographicSize = oldSize;
                camera.aspect = oldAspect;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static void Validate(GameObject root, GameObject source, Tile face, Tile shadow)
        {
            foreach (var map in root.GetComponentsInChildren<Tilemap>(true))
            {
                var original = FindArtLayer(source, map.name).GetComponent<Tilemap>();
                if (map.transform.position != original.transform.position || map.cellBounds != original.cellBounds)
                    throw new InvalidOperationException("原层偏移/范围发生变化：" + map.name);
                foreach (var cell in map.cellBounds.allPositionsWithin)
                {
                    var tile = map.GetTile(cell);
                    if (map.HasTile(cell) != original.HasTile(cell)) throw new InvalidOperationException("布局变化。");
                    if (tile == null) continue;
                    if (map.GetTransformMatrix(cell) != original.GetTransformMatrix(cell))
                        throw new InvalidOperationException("每格变换发生变化：" + map.name);
                    if (!AssetDatabase.GetAssetPath(tile).StartsWith(ArtFolder + "/") || map.GetSprite(cell) == null ||
                        !AssetDatabase.GetAssetPath(map.GetSprite(cell)).StartsWith(ArtFolder + "/"))
                        throw new InvalidOperationException("资源没有隔离或引用丢失。");
                    if (((map.name == "04 Wall Face" || map.name == "05 Ceramic Wall Top") && tile != face) || (map.name == "03 Wall Shadow" && tile != shadow))
                        throw new InvalidOperationException("新墙面/阴影没有全部替换。");
                }
            }
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.sharedMaterial != null && !AssetDatabase.GetAssetPath(renderer.sharedMaterial).StartsWith(ArtFolder + "/"))
                    throw new InvalidOperationException("材质没有隔离。");
            foreach (string name in new[] { "墙面与阴影", "地砖", "水面" })
            {
                var palette = AssetDatabase.LoadAssetAtPath<GameObject>(ArtFolder + "/Palettes/预览_" + name + ".prefab");
                if (!GridPaintingState.palettes.Contains(palette)) throw new InvalidOperationException("画板未注册。");
                var map = palette.GetComponentInChildren<Tilemap>();
                foreach (var cell in map.cellBounds.allPositionsWithin)
                    if (map.HasTile(cell) && map.GetSprite(cell) == null) throw new InvalidOperationException("画板贴图丢失。");
            }
        }

        private static Transform FindArtLayer(GameObject root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        }

        private static GameObject Find(Scene scene, string path)
        {
            string[] parts = path.Split('/');
            var root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == parts[0]);
            if (root == null || parts.Length == 1) return root;
            var child = root.transform.Find(string.Join("/", parts.Skip(1)));
            return child == null ? null : child.gameObject;
        }

        private static string ArtSignature(GameObject root)
        {
            var text = new StringBuilder();
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                text.Append(transform.GetInstanceID()).Append(EditorJsonUtility.ToJson(transform));
            foreach (var map in root.GetComponentsInChildren<Tilemap>(true))
                text.Append(EditorJsonUtility.ToJson(map));
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                text.Append(EditorJsonUtility.ToJson(renderer));
            return Hash(Encoding.UTF8.GetBytes(text.ToString()));
        }

        private static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", string.Empty);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
