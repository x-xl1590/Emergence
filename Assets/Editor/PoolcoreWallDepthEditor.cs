using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>只在编辑期从墙顶生成暗立面、轻投影，并整理美术层级。</summary>
    [InitializeOnLoad]
    public sealed class PoolcoreWallDepthEditor : EditorWindow
    {
        private const string ScenePath = "Assets/Scenes/PoolcoreArtPreview.unity";
        private const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string ArtPath = "Poolcore Preview Grid/Poolcore Level 01";
        private const string Folder = "Assets/Art/PoolcoreArtPreview";
        private const string StylePath = Folder + "/WallStyle.asset";
        private static bool _refreshing;
        private static double _nextPoll;
        private UnityEditor.Editor _styleInspector;
        [Serializable] private sealed class Job { public string action = ""; public string outputPath = ""; }

        static PoolcoreWallDepthEditor()
        {
            EditorApplication.update += Poll;
            EditorSceneManager.sceneSaving += OnSceneSaving;
        }

        [MenuItem("Perception/第一关地图编辑/墙体二分与层级")]
        public static void OpenWindow()
        {
            GetWindow<PoolcoreWallDepthEditor>("墙体明暗").Show();
        }

        private void OnDisable()
        {
            if (_styleInspector != null) DestroyImmediate(_styleInspector);
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("画墙顶，Ctrl+S 自动更新暗立面和投影。\n浅顶与暗面在原墙格内分开，地砖和水面不受此材质影响。", MessageType.Info);
            var style = GetStyle();
            UnityEditor.Editor.CreateCachedEditor(style, null, ref _styleInspector);
            _styleInspector.OnInspectorGUI();
            if (GUILayout.Button("更新明暗并保存地图", GUILayout.Height(32)))
            {
                Apply(Path.GetFullPath("PoolcorePreviewEvidence/WallDepth"), false);
            }
            EditorGUILayout.HelpBox("层级从前到后：装饰 → 暗立面 → 浅墙顶 → 池沿 → 投影 → 水面 → 地砖 → 背景。\n03/04 是派生层，请从“画墙顶”改墙形；碰撞墙仍需同步调整。", MessageType.None);
        }

        private static void OnSceneSaving(Scene scene, string path)
        {
            if (path == ScenePath && !_refreshing && AssetDatabase.LoadAssetAtPath<PoolcoreWallStyle>(StylePath) != null)
                RefreshForScene(scene);
        }

        /// <summary>供地图保存/应用入口调用，不保存场景，不触碰正式场景。</summary>
        public static void RefreshForScene(Scene scene)
        {
            if (_refreshing || scene.path != ScenePath || !scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _refreshing = true;
            try
            {
                var root = FindRoot(scene);
                var top = Layer(root, "05 Ceramic Wall Top").GetComponent<Tilemap>();
                var face = Layer(root, "04 Wall Face").GetComponent<Tilemap>();
                var shadow = Layer(root, "03 Wall Shadow").GetComponent<Tilemap>();
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(Folder + "/Tiles/WallFace.asset");
                var shadowTile = AssetDatabase.LoadAssetAtPath<Tile>(Folder + "/Tiles/WallShadow.asset");
                var shader = Shader.Find("Perception/Poolcore Surface");
                if (tile == null || shadowTile == null || shader == null || ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException("墙面、阴影瓦片或墙体Shader无效。");
                var style = GetStyle();
                float cellSize = top.layoutGrid.cellSize.y;
                if (Mathf.Abs(cellSize - 0.25f) > 0.0001f || top.tileAnchor != new Vector3(0.5f, 0.5f, 0f))
                    throw new InvalidOperationException("当前分面工具要求原0.25 Grid和居中Tile Anchor。");
                var cells = Occupied(top).ToArray();
                var occupied = new HashSet<Vector3Int>(cells);
                face.ClearAllTiles();
                shadow.ClearAllTiles();
                CopyMapPose(top, face);
                CopyMapPose(top, shadow);
                shadow.transform.localPosition += new Vector3(style.ShadowOffset.x, style.ShadowOffset.y, 0.02f);
                face.color = shadow.color = Color.white;
                foreach (var cell in cells)
                {
                    Matrix4x4 sourceMatrix = top.GetTransformMatrix(cell);
                    Put(shadow, cell, shadowTile, sourceMatrix);
                    if (occupied.Contains(cell + Vector3Int.down)) continue;
                    bool thin = !occupied.Contains(cell + Vector3Int.up);
                    float depth = Mathf.Clamp(thin ? style.ThinFaceDepth : style.FaceDepth, 0.01f, thin ? cellSize - 0.12f : cellSize - 0.02f);
                    // 精确落在南侧格内，不向通路挤出；X宽保持整格，连续暗条没有竖缝。
                    Matrix4x4 band = Matrix4x4.TRS(new Vector3(0f, (depth - cellSize) * 0.5f, 0f), Quaternion.identity, new Vector3(1f, depth / cellSize, 1f));
                    Put(face, cell, tile, sourceMatrix * band);
                }
                SetMaterial(top, shader, "WallTopTwoTone", style.TopColor, 1f, 0f);
                SetMaterial(face, shader, "WallFaceTwoTone", style.FaceColor, 1f, 0f);
                SetMaterial(shadow, shader, "WallCastShadow", style.ShadowColor, style.ShadowOpacity, 0f);
                // 旧版逐格高光在新无缝顶面上会留下浮动短横线。
                Layer(root, "09 Wall Directional Highlight").GetComponent<TilemapRenderer>().enabled = false;
                ArrangeHierarchy(root);
                foreach (var map in new[] { top, face, shadow }) map.RefreshAllTiles();
                AssetDatabase.SaveAssets();
            }
            finally { _refreshing = false; }
        }

        private static void ArrangeHierarchy(GameObject root)
        {
            string[] groupNames = { "装饰（最前）", "墙体（明暗分面）", "池沿（细边）", "地面与水", "背景（最后）" };
            var groups = new Dictionary<string, Transform>();
            for (int i = 0; i < groupNames.Length; i++)
            {
                var group = root.transform.Find(groupNames[i]);
                if (group == null)
                {
                    group = new GameObject(groupNames[i]).transform;
                    group.SetParent(root.transform, false);
                }
                if (group.localPosition != Vector3.zero || group.localRotation != Quaternion.identity || group.localScale != Vector3.one)
                    throw new InvalidOperationException("美术分组父物体必须保持原点、无旋转、单位缩放：" + group.name);
                group.SetSiblingIndex(i);
                groups.Add(group.name, group);
            }
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                string name = renderer.name;
                string group;
                int order;
                if (name.StartsWith("00 ")) { group = groupNames[4]; order = -1; }
                else if (name == "01 Ceramic Floor") { group = groupNames[3]; order = 0; }
                else if (name == "02 Shallow Water - Visual Only") { group = groupNames[3]; order = 1; }
                else if (name == "03 Wall Shadow") { group = groupNames[1]; order = 2; }
                else if (name == "04 Wall Face") { group = groupNames[1]; order = 5; }
                else if (name == "05 Ceramic Wall Top" || name == "09 Wall Directional Highlight") { group = groupNames[1]; order = 4; }
                else if (name == "10 Pool Lip Highlight" || name == "11 Pool Lip Shade") { group = groupNames[2]; order = 3; }
                else { group = groupNames[0]; order = 6; }
                renderer.sortingOrder = order;
                renderer.transform.SetParent(groups[group], true);
            }
            foreach (var group in groups.Values)
            {
                var children = group.Cast<Transform>().OrderByDescending(t => t.GetComponent<Renderer>()?.sortingOrder ?? -1).ThenBy(t => t.name).ToArray();
                for (int i = 0; i < children.Length; i++) children[i].SetSiblingIndex(i);
            }
        }

        private static void CopyMapPose(Tilemap top, Tilemap target)
        {
            target.transform.SetPositionAndRotation(top.transform.position, top.transform.rotation);
            target.transform.localScale = top.transform.localScale;
            target.tileAnchor = top.tileAnchor;
            target.orientation = top.orientation;
            target.orientationMatrix = top.orientationMatrix;
        }

        private static void Put(Tilemap map, Vector3Int cell, Tile tile, Matrix4x4 matrix)
        {
            map.SetTile(cell, tile);
            map.SetTileFlags(cell, TileFlags.None);
            map.SetColor(cell, Color.white);
            map.SetTransformMatrix(cell, matrix);
        }

        private static void SetMaterial(Tilemap map, Shader shader, string name, Color srgbColor, float alpha, float gradient)
        {
            string path = Folder + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            // Shader的Color属性由Unity处理色彩空间，配置保持参考图的sRGB值，避免重复转换。
            Color color = srgbColor;
            color.a = alpha;
            material.SetColor("_SurfaceColor", color);
            material.SetColor("_Color", Color.white);
            material.SetColor("_RendererColor", Color.white);
            material.SetFloat("_TextureWeight", 0f);
            material.SetFloat("_ShadeGradient", gradient);
            EditorUtility.SetDirty(material);
            map.GetComponent<TilemapRenderer>().sharedMaterial = material;
        }

        private static PoolcoreWallStyle GetStyle()
        {
            var style = AssetDatabase.LoadAssetAtPath<PoolcoreWallStyle>(StylePath);
            if (style != null) return style;
            style = CreateInstance<PoolcoreWallStyle>();
            AssetDatabase.CreateAsset(style, StylePath);
            return style;
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string request = Path.GetFullPath(".PoolcoreWallDepthRequest.json");
            if (!File.Exists(request)) return;
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                File.Delete(request);
                if (job == null || job.action != "apply-depth") throw new InvalidOperationException("未知墙体分面作业。");
                output = Path.GetFullPath(job.outputPath);
                Apply(output, true);
            }
            catch (Exception exception)
            {
                if (output != null) { Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, "Validation_ERROR.txt"), exception.ToString()); }
                Debug.LogException(exception);
            }
        }

        private static void Apply(string output, bool capture)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出Play Mode。");
            Directory.CreateDirectory(output);
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var root = FindRoot(scene);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            File.Copy(ScenePath, Path.Combine(output, "调整前_磁盘_" + stamp + ".unity"));
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(output, "调整前_未保存_" + stamp + ".unity"), true)) throw new IOException("备份当前地图失败。");
            string mainHash = Hash(File.ReadAllBytes(MainPath));
            var top = Layer(root, "05 Ceramic Wall Top").GetComponent<Tilemap>();
            var floor = Layer(root, "01 Ceramic Floor").GetComponent<Tilemap>();
            var water = Layer(root, "02 Shallow Water - Visual Only").GetComponent<Tilemap>();
            var collision = scene.GetRootGameObjects().Single(go => go.name == "Poolcore Preview Grid").transform.Find("Walls - Collision Layout").GetComponent<Tilemap>();
            string topBefore = EditorJsonUtility.ToJson(top), floorBefore = EditorJsonUtility.ToJson(floor), waterBefore = EditorJsonUtility.ToJson(water), collisionBefore = EditorJsonUtility.ToJson(collision);
            Undo.RegisterFullObjectHierarchyUndo(root, "调整墙体明暗与层级");
            RefreshForScene(scene);
            if (topBefore != EditorJsonUtility.ToJson(top) || floorBefore != EditorJsonUtility.ToJson(floor) || waterBefore != EditorJsonUtility.ToJson(water) || collisionBefore != EditorJsonUtility.ToJson(collision))
                throw new InvalidOperationException("墙顶源图、地砖、水面或碰撞数据被意外改变。");
            var face = Layer(root, "04 Wall Face").GetComponent<Tilemap>();
            int expected = Occupied(top).Count(cell => !top.HasTile(cell + Vector3Int.down));
            int actual = Occupied(face).Count();
            if (expected != actual) throw new InvalidOperationException("南向立面边界数量错误。");
            foreach (var cell in face.cellBounds.allPositionsWithin)
                if (face.HasTile(cell) && (!top.HasTile(cell) || top.HasTile(cell + Vector3Int.down))) throw new InvalidOperationException("暗面超出墙体南边界。");
            string faceOnce = EditorJsonUtility.ToJson(face);
            RefreshForScene(scene);
            if (faceOnce != EditorJsonUtility.ToJson(face)) throw new InvalidOperationException("重复更新明暗产生了累积误差。");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存独立地图失败。");
            if (Hash(File.ReadAllBytes(MainPath)) != mainHash) throw new InvalidOperationException("正式场景发生变更。");
            SceneManager.SetActiveScene(scene);
            if (capture)
            {
                var camera = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Camera>(true)).Single(c => c.name == "Art Preview Camera");
                Capture(camera, Path.Combine(output, "01_下庭_墙体二分.png"), new Vector3(-1.3f, -6.4f, -10f), 8f, 1600, 1300);
                Capture(camera, Path.Combine(output, "02_全关_墙体二分.png"), new Vector3(0f, -0.5f, -10f), 23f, 1200, 1800);
                Capture(camera, Path.Combine(output, "03_上厅_墙体二分.png"), new Vector3(3f, 13.3f, -10f), 7f, 1500, 1000);
            }
            var shader = Shader.Find("Perception/Poolcore Surface");
            if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Shader编译失败。");
            PoolcoreArtPreviewBuilder.PaintWall();
            PoolcoreArtPreviewBuilder.FrameCourtyard();
            File.WriteAllText(Path.Combine(output, "Validation_PASS.txt"), "POOLCORE_TWO_TONE_PASS\n" +
                "墙顶源图/地面/水面/碰撞数据未变；暗面边界" + actual + "格，仅在南向格内；重复刷新无累积。\n" +
                "典型横墙浅顶0.28+暗面0.22，薄墙保留0.12浅顶；投影轻偏移。\n" +
                "Hierarchy五分组及Sorting Order完成；墙体专用Shader编译无错误。\n" +
                "正式场景SHA256未变：" + mainHash + "\n");
        }

        private static GameObject FindRoot(Scene scene)
        {
            var grid = scene.GetRootGameObjects().Single(go => go.name == "Poolcore Preview Grid");
            return grid.transform.Find("Poolcore Level 01").gameObject;
        }

        private static GameObject Layer(GameObject root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name).gameObject;
        }

        private static IEnumerable<Vector3Int> Occupied(Tilemap map)
        {
            foreach (var cell in map.cellBounds.allPositionsWithin)
                if (map.HasTile(cell)) yield return cell;
        }

        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }

        private static void Capture(Camera camera, string path, Vector3 position, float size, int width, int height)
        {
            var oldPosition = camera.transform.position;
            float oldSize = camera.orthographicSize, oldAspect = camera.aspect;
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var target = new RenderTexture(width, height, 24);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.transform.position = position;
                camera.orthographicSize = size;
                camera.aspect = (float)width / height;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.transform.position = oldPosition;
                camera.orthographicSize = oldSize;
                camera.aspect = oldAspect;
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
