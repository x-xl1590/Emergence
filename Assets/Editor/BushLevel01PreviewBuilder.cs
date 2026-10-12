using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>
    /// 从正式第一关复制出灌木预览场景。只换复制场景里的三层地面与树墙 Tile 引用；
    /// 原关卡、玩法碰撞、灯光、材质和现有 Cartoon20261012 素材保持原状。
    /// </summary>
    [InitializeOnLoad]
    public static class BushLevel01PreviewBuilder
    {
        private const string SourceScene = CartoonLevel01Migration.TargetPath;
        private const string PreviewScene = "Assets/Scenes/Previews/Level01_BushTilesPreview.unity";
        private const string BushRoot = "Assets/Art/SunlitCourtyard/BushPreview";
        private const string RequestFile = ".BushLevel01PreviewRequest.json";
        private const string ArtPath = "World/Room Grid/Sunlit Courtyard Level 01";
        private static bool _busy;

        [Serializable]
        private sealed class Job
        {
            public string action = "build";
            public string outputPath;
        }

        static BushLevel01PreviewBuilder()
        {
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (Application.isBatchMode || _busy || !File.Exists(RequestFile) || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            BuildFromRequest();
        }

        [MenuItem("Perception/庭院第一关/生成灌木预览变体")]
        public static void BuildFromMenu()
        {
            string output = EditorUtility.OpenFolderPanel("选择灌木预览输出目录", Path.GetFullPath("."), "");
            if (!string.IsNullOrEmpty(output)) Build(output);
        }

        public static void BuildFromRequest()
        {
            if (_busy) return;
            _busy = true;
            string output = null;
            try
            {
                string request = Path.GetFullPath(RequestFile);
                if (!File.Exists(request)) throw new FileNotFoundException("缺少灌木预览请求。", request);
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                if (job == null || string.IsNullOrWhiteSpace(job.outputPath))
                    throw new InvalidOperationException("请求中缺少 outputPath。");
                output = Path.GetFullPath(job.outputPath);
                Directory.CreateDirectory(output);
                File.Delete(request);
                if (job.action == "capture")
                {
                    Scene current = SceneManager.GetActiveScene();
                    if (current.path != PreviewScene || SceneManager.sceneCount != 1)
                        throw new InvalidOperationException("重新截图时请只打开灌木预览场景。");
                    // 正式场景的树冠 Renderer 可能因为旧外观切换而被关闭；变体必须显示新灌木。
                    var art = GameObject.Find(ArtPath);
                    var top = art.GetComponentsInChildren<Tilemap>(true).Single(map => map.name == "03 Hedge Top");
                    top.GetComponent<TilemapRenderer>().enabled = true;
                    EditorSceneManager.MarkSceneDirty(current);
                    if (!EditorSceneManager.SaveScene(current)) throw new IOException("灌木预览场景保存失败。");
                    WriteRenderProbe(current, output);
                    CaptureViews(current, output);
                    File.WriteAllText(Path.Combine(output, "灌木重新截图_PASS.txt"),
                        "BUSH_LEVEL01_RECAPTURE_PASS\n", new UTF8Encoding(false));
                }
                else if (job.action == "build")
                {
                    Build(output);
                    File.WriteAllText(Path.Combine(output, "灌木预览_PASS.txt"),
                        "BUSH_LEVEL01_PREVIEW_PASS\n" + PreviewScene + "\n", new UTF8Encoding(false));
                }
                else throw new InvalidOperationException("未知灌木预览作业：" + job.action);
            }
            catch (Exception error)
            {
                if (output != null)
                    File.WriteAllText(Path.Combine(output, "灌木预览_ERROR.txt"), error.ToString(), new UTF8Encoding(false));
                Debug.LogException(error);
            }
            finally { _busy = false; }
        }

        public static void Build(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出 Play 后生成预览。");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded.isDirty && !string.IsNullOrEmpty(loaded.path))
                    throw new InvalidOperationException("已加载场景有未保存工作：" + loaded.path + "；先保留该工作再生成预览。");
            }
            CartoonHedgeTopology.ValidateProtocol();
            var masks = CartoonHedgeTopology.Masks.ToArray();
            var missing = masks.Select(HedgeImage).Where(path => !File.Exists(path)).ToArray();
            if (missing.Length != 0)
                throw new FileNotFoundException("缺少 " + missing.Length + "/47 张 256 像素灌木图。首个：" + missing[0]);
            if (!File.Exists(SourceScene)) throw new FileNotFoundException("独立第一关缺失。", SourceScene);
            string sourceHash = Hash(SourceScene);
            string sourceMetaHash = File.Exists(SourceScene + ".meta") ? Hash(SourceScene + ".meta") : "<无meta>";

            Directory.CreateDirectory(output);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmssfff");
            Backup(SourceScene, Path.Combine(output, "正式第一关_换图前备份_" + stamp + ".unity"));
            if (File.Exists(PreviewScene))
                Backup(PreviewScene, Path.Combine(output, "旧灌木预览_覆盖前备份_" + stamp + ".unity"));

            EnsureFolder("Assets/Scenes/Previews");
            EnsureFolder(BushRoot + "/Tiles");
            var hedgeTiles = ImportHedgeTiles(masks);
            AssetDatabase.SaveAssets();
            if (AssetDatabase.LoadMainAssetAtPath(PreviewScene) != null && !AssetDatabase.DeleteAsset(PreviewScene))
                throw new IOException("旧灌木预览场景不能移除；备份已保留在输出目录。");
            if (!AssetDatabase.CopyAsset(SourceScene, PreviewScene))
                throw new IOException("复制正式第一关为独立灌木预览失败。");

            Scene scene = EditorSceneManager.OpenScene(PreviewScene, OpenSceneMode.Single);
            if (scene.path != PreviewScene || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("灌木预览必须单独打开。");
            var art = GameObject.Find(ArtPath);
            var walls = GameObject.Find("World/Room Grid/Walls")?.GetComponent<Tilemap>();
            if (art == null || walls == null) throw new InvalidOperationException("第一关美术层或原墙体未找到。");
            var maps = art.GetComponentsInChildren<Tilemap>(true);
            Tilemap floor = maps.Single(map => map.name == "01 Garden Floor");
            Tilemap grass = maps.Single(map => map.name == "00 Garden Grass");
            Tilemap underlay = maps.Single(map => map.name == "01b Ground Under Hedge Edges");
            Tilemap top = maps.Single(map => map.name == "03 Hedge Top");
            var wallCells = Cells(walls).ToArray();
            var floorCells = Cells(floor).ToArray();
            var grassCells = Cells(grass).ToArray();
            var underlayCells = Cells(underlay).ToArray();
            var wallSet = new HashSet<Vector3Int>(wallCells);
            if (wallCells.Length == 0 || floorCells.Length == 0 || grassCells.Length == 0 ||
                underlayCells.Any(cell => !wallSet.Contains(cell)) ||
                art.GetComponentsInChildren<Collider2D>(true).Length != 0)
                throw new InvalidOperationException("正式地图几何或纯美术层状态不符合预期，停止换图。");
            string wallSignature = Signature(wallCells), floorSignature = Signature(floorCells);
            string grassSignature = Signature(grassCells), underlaySignature = Signature(underlayCells);

            RepaintWithOriginalPack(floor, floorCells, "FloorSimple");
            RepaintWithOriginalPack(grass, grassCells, "GrassCalm");
            RepaintWithOriginalPack(underlay, underlayCells, "FloorSimple");
            top.ClearAllTiles();
            foreach (Vector3Int cell in wallCells)
            {
                int mask = CartoonHedgeTopology.ReadMask((x, y) =>
                    wallSet.Contains(new Vector3Int(x, y, 0)), cell.x, cell.y);
                top.SetTile(cell, hedgeTiles[mask]);
            }
            top.CompressBounds();
            top.RefreshAllTiles();
            top.GetComponent<TilemapRenderer>().enabled = true;
            // 原树墙阴影是整片深绿；预览新灌木时关闭这层旧外观。
            Tilemap shade = maps.Single(map => map.name == "02 Thin Hedge Shade");
            shade.GetComponent<TilemapRenderer>().enabled = false;
            if (Signature(Cells(walls)) != wallSignature || Signature(Cells(floor)) != floorSignature ||
                Signature(Cells(grass)) != grassSignature || Signature(Cells(underlay)) != underlaySignature ||
                Signature(Cells(top)) != wallSignature || art.GetComponentsInChildren<Collider2D>(true).Length != 0)
                throw new InvalidOperationException("灌木换图改变了原占格或增加了 Collider。");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("独立灌木预览场景保存失败。");
            CaptureViews(scene, output);
            if (Hash(SourceScene) != sourceHash ||
                (File.Exists(SourceScene + ".meta") ? Hash(SourceScene + ".meta") : "<无meta>") != sourceMetaHash)
                throw new InvalidOperationException("正式第一关或其 meta 在预览制作期间发生变化，请检查并行编辑。");
            File.WriteAllText(Path.Combine(output, "变体接入说明.txt"),
                "独立预览：" + PreviewScene + "\n正式关卡 SHA256：" + sourceHash +
                "\n地砖/墙下补底：阳光庭院原包 FloorSimple 4×4；草地：原包 GrassCalm 4×4。\n" +
                "灌木：BushPreview 47 张静态 Tile（256×256，PPU 1024）。\n" +
                "原墙体=" + wallCells.Length + "格；地砖=" + floorCells.Length + "格；草地=" + grassCells.Length +
                "格；墙下补底=" + underlayCells.Length + "格；新树冠=" + Cells(top).Count() + "格。\n" +
                "保持复制场景内既有 Tilemap、Renderer、材质、光照、角色、机关、感官和原 Walls 碰撞。\n" +
                "四帧动画的现有草地在此对照版换为原包静态草地；水动画沿用原场景。\n",
                new UTF8Encoding(false));
        }

        private static Dictionary<int, Tile> ImportHedgeTiles(IEnumerable<int> masks)
        {
            var result = new Dictionary<int, Tile>();
            foreach (int mask in masks)
            {
                string image = HedgeImage(mask);
                AssetDatabase.ImportAsset(image, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(image) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("灌木 PNG 导入失败：" + image);
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                if (width != 256 || height != 256)
                    throw new InvalidOperationException("灌木图必须为 256×256：" + image);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 1024f; // 256px 恰好覆盖正式 Grid 的 0.25 单位。
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 256;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spritePivot = new Vector2(0.5f, 0.5f);
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(image);
                if (sprite == null) throw new InvalidOperationException("灌木 Sprite 不存在：" + image);
                string tilePath = BushRoot + "/Tiles/Hedge47_" + mask.ToString("D3") + ".asset";
                Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (tile == null)
                {
                    if (AssetDatabase.LoadMainAssetAtPath(tilePath) != null)
                        throw new InvalidOperationException("灌木 Tile 路径已有不同类型资源：" + tilePath);
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.name = "Hedge47_" + mask.ToString("D3");
                    AssetDatabase.CreateAsset(tile, tilePath);
                }
                tile.sprite = sprite;
                tile.color = Color.white;
                tile.transform = Matrix4x4.identity;
                tile.flags = TileFlags.LockColor | TileFlags.LockTransform;
                tile.colliderType = Tile.ColliderType.None; // 原 Walls Tilemap 继续承载所有碰撞。
                EditorUtility.SetDirty(tile);
                result.Add(mask, tile);
            }
            return result;
        }

        private static string HedgeImage(int mask) =>
            BushRoot + "/Textures/Tiles256/Hedge47_" + mask.ToString("D3") + ".png";

        private static void RepaintWithOriginalPack(Tilemap map, IEnumerable<Vector3Int> cells, string family)
        {
            foreach (Vector3Int cell in cells)
            {
                Tile tile = SunlitCourtyardAssets.Tile(family, cell.x, cell.y);
                if (tile == null || tile.sprite == null || tile.colliderType != Tile.ColliderType.None)
                    throw new InvalidOperationException("阳光庭院原包 Tile 缺失或带碰撞：" + family + " / " + cell);
                map.SetTile(cell, tile);
            }
            map.RefreshAllTiles();
        }

        private static void CaptureViews(Scene scene, string output)
        {
            // 复制场景刚打开时 ExecuteAlways 可能尚未刷新；只应用现有灯光参数。
            foreach (CourtyardSunShafts shafts in All<CourtyardSunShafts>(scene).Where(item => item.isActiveAndEnabled))
                shafts.ApplySettings();
            Camera sourceCamera = All<Camera>(scene).FirstOrDefault(camera => camera.CompareTag("MainCamera"));
            if (sourceCamera == null) throw new InvalidOperationException("预览场景没有 MainCamera。");
            var all = All<Renderer>(scene).ToArray();
            var hidden = all.Select(renderer => renderer.forceRenderingOff).ToArray();
            GameObject previewCharacter = null;
            Camera camera = sourceCamera;
            Vector3 oldPosition = camera.transform.position;
            Quaternion oldRotation = camera.transform.rotation;
            float oldSize = camera.orthographicSize;
            float oldAspect = camera.aspect;
            bool oldOrthographic = camera.orthographic;
            try
            {
                foreach (WorldVisualGroup group in All<WorldVisualGroup>(scene))
                {
                    var refs = new SerializedObject(group).FindProperty("_renderers");
                    for (int i = 0; i < refs.arraySize; i++)
                        if (refs.GetArrayElementAtIndex(i).objectReferenceValue is Renderer renderer)
                            renderer.forceRenderingOff = false;
                }
                foreach (Perception.UI.SenseUnlockPresentation presentation in All<Perception.UI.SenseUnlockPresentation>(scene))
                    foreach (Renderer renderer in presentation.GetComponentsInChildren<Renderer>(true))
                        renderer.forceRenderingOff = true;
                foreach (CartoonCourtyardMechanismVisual mechanism in All<CartoonCourtyardMechanismVisual>(scene))
                {
                    var originals = new SerializedObject(mechanism).FindProperty("_originalVisuals");
                    for (int i = 0; i < originals.arraySize; i++)
                        if (originals.GetArrayElementAtIndex(i).objectReferenceValue is Renderer renderer)
                            renderer.forceRenderingOff = true;
                }
                var appearance = All<Perception.Player.PlayerAppearance>(scene).SingleOrDefault();
                var installer = typeof(BushLevel01PreviewBuilder).Assembly.GetType("Perception.Editor.CourtyardCharacterInstaller");
                var create = installer?.GetMethod("CreateEditorPreview", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (create != null && appearance != null)
                {
                    previewCharacter = create.Invoke(null, new object[] { appearance }) as GameObject;
                    if (previewCharacter != null &&
                        appearance.GetType().GetProperty("CharacterRenderer")?.GetValue(appearance) is Renderer oldCharacter)
                        oldCharacter.forceRenderingOff = true;
                }
                Capture(camera, Path.Combine(output, "01_灌木版_全地图.png"), new Vector3(0f, -0.5f, -10f), 21f, 1600, 2400);
                Capture(camera, Path.Combine(output, "02_灌木版_下庭.png"), new Vector3(-1.3f, -6.4f, -10f), 6.8f, 1800, 1200);
                Capture(camera, Path.Combine(output, "03_灌木版_上庭.png"), new Vector3(3.4f, 13.6f, -10f), 5f, 1800, 1200);
                Capture(camera, Path.Combine(output, "04_灌木版_LT墙角.png"), new Vector3(0.335f, 14.595f, -10f), 1.35f, 1800, 1200);
            }
            finally
            {
                for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].forceRenderingOff = hidden[i];
                if (previewCharacter != null) Object.DestroyImmediate(previewCharacter);
                camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                camera.orthographicSize = oldSize;
                camera.aspect = oldAspect;
                camera.orthographic = oldOrthographic;
            }
        }

        private static void WriteRenderProbe(Scene scene, string output)
        {
            var art = GameObject.Find(ArtPath);
            var top = art.GetComponentsInChildren<Tilemap>(true).Single(map => map.name == "03 Hedge Top");
            var renderer = top.GetComponent<TilemapRenderer>();
            Vector3Int cell = Cells(top).First();
            TileBase tile = top.GetTile(cell);
            Sprite sprite = top.GetSprite(cell);
            var group = GameObject.Find("World").GetComponent<WorldVisualGroup>();
            var refs = new SerializedObject(group).FindProperty("_renderers");
            bool registered = Enumerable.Range(0, refs.arraySize).Any(i =>
                refs.GetArrayElementAtIndex(i).objectReferenceValue == renderer);
            Camera camera = All<Camera>(scene).First(item => item.CompareTag("MainCamera"));
            File.WriteAllText(Path.Combine(output, "灌木渲染诊断.txt"),
                "scene=" + scene.path + "\n" +
                "tile_count=" + Cells(top).Count() + "; sample=" + cell + "\n" +
                "tile=" + (tile != null ? tile.name : "<null>") + "; sprite=" + (sprite != null ? sprite.name : "<null>") + "\n" +
                "sprite_bounds=" + (sprite != null ? sprite.bounds.ToString() : "<null>") + "\n" +
                "top_active=" + top.gameObject.activeInHierarchy + "; renderer_enabled=" + renderer.enabled +
                "; force_off=" + renderer.forceRenderingOff + "; group_registered=" + registered + "\n" +
                "map_color=" + top.color + "; material=" + (renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "<null>") +
                "; sorting=" + renderer.sortingOrder + "; layer=" + top.gameObject.layer +
                "; camera_culls_layer=" + ((camera.cullingMask & (1 << top.gameObject.layer)) != 0) + "\n", new UTF8Encoding(false));
        }

        private static void Capture(Camera camera, string path, Vector3 position, float size, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var priorActive = RenderTexture.active;
            var priorTarget = camera.targetTexture;
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = size;
                camera.aspect = (float)width / height;
                camera.transform.SetPositionAndRotation(position, Quaternion.identity);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = priorTarget;
                RenderTexture.active = priorActive;
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static void Backup(string source, string destination)
        {
            File.Copy(source, destination, false);
            if (File.Exists(source + ".meta")) File.Copy(source + ".meta", destination + ".meta", false);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static string Signature(IEnumerable<Vector3Int> cells) =>
            string.Join(";", cells.OrderBy(cell => cell.x).ThenBy(cell => cell.y).ThenBy(cell => cell.z)
                .Select(cell => cell.x + "," + cell.y + "," + cell.z));

        private static IEnumerable<Vector3Int> Cells(Tilemap map)
        {
            foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
                if (map.HasTile(cell)) yield return cell;
        }

        private static IEnumerable<T> All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        private static string Hash(string path)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
        }
    }
}
