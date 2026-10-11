using System;
using System.IO;
using System.Linq;
using System.Text;
using Perception.World;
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
    /// <summary>为独立地图场景提供明确的绘制层、碰撞墙和显式应用入口。</summary>
    [InitializeOnLoad]
    public sealed class PoolcoreMapEditor : EditorWindow
    {
        private const string EditPath = "Assets/Scenes/PoolcoreArtPreview.unity";
        private const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string PreviewGrid = "Poolcore Preview Grid";
        private const string PreviewArt = PreviewGrid + "/Poolcore Level 01";
        private const string MainArt = "World/Room Grid/Poolcore Level 01";
        private const string WallName = "Walls - Collision Layout";
        private const string Prefix = "Perception.PoolcoreMapEditor.";
        private static readonly string[] ArtGroups = { "装饰（最前）", "墙体（明暗分面）", "池沿（细边）", "地面与水", "背景（最后）" };
        private static readonly Type[] PropComponentTypes = { typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(FloatingWaterProp), typeof(WaterPropSplash) };
        private static readonly Type[] ArtComponentTypes = new[] { typeof(Tilemap), typeof(TilemapRenderer), typeof(SpriteRenderer), typeof(MeshFilter), typeof(MeshRenderer) }.Concat(PropComponentTypes).ToArray();
        private static double _nextPoll;
        private static string Evidence => SessionState.GetString(Prefix + "Output", Path.GetFullPath("PoolcorePreviewEvidence/MapEdit"));
        [Serializable] private sealed class Job { public string action = ""; public string outputPath = ""; }

        static PoolcoreMapEditor() { EditorApplication.update += Poll; }

        [MenuItem("Perception/第一关地图编辑/打开地图编辑工具")]
        public static void OpenMap()
        {
            RequireEditMode();
            if (SceneManager.GetActiveScene().path != EditPath) PoolcoreArtPreviewBuilder.OpenScene();
            if (SceneManager.GetActiveScene().path != EditPath) return;
            EnsureCollision();
            var window = GetWindow<PoolcoreMapEditor>("第一关地图");
            window.minSize = new Vector2(270, 430);
            window.Show();
            PoolcoreArtPreviewBuilder.PaintFloor();
            PoolcoreArtPreviewBuilder.FrameCourtyard();
            var mainRect = EditorGUIUtility.GetMainWindowPosition();
            window.position = new Rect(mainRect.xMax - 310f, mainRect.y + 95f, 300f, 500f);
            var paletteType = typeof(GridPaintingState).Assembly.GetType("UnityEditor.Tilemaps.GridPaintPaletteWindow");
            if (paletteType != null)
                EditorWindow.GetWindow(paletteType).position = new Rect(mainRect.xMax - 730f, mainRect.y + 95f, 410f, 510f);
            window.Focus();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("第一关 · 地图编辑", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("在 Scene 里画地图，Ctrl+S 保存。\n改完点击“应用到主场景”，再回主场景试玩。", MessageType.Info);
            if (SceneManager.GetActiveScene().path != EditPath)
            {
                if (GUILayout.Button("打开独立地图场景", GUILayout.Height(32))) OpenMap();
                return;
            }
            EditorGUILayout.LabelField("当前绘制层", GridPaintingState.scenePaintTarget == null ? "未选择" : GridPaintingState.scenePaintTarget.name);
            if (GUILayout.Button("画地面", GUILayout.Height(28))) PoolcoreArtPreviewBuilder.PaintFloor();
            if (GUILayout.Button("画水面", GUILayout.Height(28))) PoolcoreArtPreviewBuilder.PaintWater();
            if (GUILayout.Button("画墙顶", GUILayout.Height(28))) PoolcoreArtPreviewBuilder.PaintWall();
            if (GUILayout.Button("墙体明暗 / 二分比例", GUILayout.Height(28))) PoolcoreWallDepthEditor.OpenWindow();
            if (GUILayout.Button("改碰撞墙（红色显示）", GUILayout.Height(28))) SelectCollision();
            EditorGUILayout.HelpBox("地砖选完整2×2；水纹整组为8×8。\n画墙顶后 Ctrl+S，自动更新暗面和投影。\n改变墙的位置时，也要同步改碰撞墙。", MessageType.None);
            if (GUILayout.Button("查看全关 / 隐藏碰撞预览"))
            {
                Find(SceneManager.GetActiveScene(), PreviewGrid + "/" + WallName).GetComponent<TilemapRenderer>().enabled = false;
                PoolcoreArtPreviewBuilder.FrameWhole();
            }
            if (GUILayout.Button("保存地图")) EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            if (GUILayout.Button("应用到主场景", GUILayout.Height(32))) ApplyToMain();
            if (GUILayout.Button("回主场景试玩"))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
                PoolcoreLevel01Validation.StartInteractivePreview();
            }
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string request = Path.GetFullPath(".PoolcoreMapEditorRequest.json");
            if (!File.Exists(request)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                File.Delete(request);
                if (job == null || (job.action != "open-tools" && job.action != "validate-apply")) throw new InvalidOperationException("未知地图编辑作业。");
                SessionState.SetString(Prefix + "Output", Path.GetFullPath(job.outputPath));
                Directory.CreateDirectory(Evidence);
                if (job.action == "open-tools") OpenMap();
                Scene edit = SceneManager.GetSceneByPath(EditPath);
                if (!edit.IsValid() || !edit.isLoaded) throw new InvalidOperationException("地图场景未打开。");
                if (job.action == "open-tools")
                {
                    if (!EditorSceneManager.SaveScene(edit)) throw new IOException("无法保存地图编辑场景。");
                    if (GridPaintingState.scenePaintTarget != ArtLeaf(Find(edit, PreviewArt).transform, "01 Ceramic Floor").gameObject) throw new InvalidOperationException("地面画板目标不正确。");
                }
                ValidateApplyCopy(edit);
                File.WriteAllText(Path.Combine(Evidence, "Validation_PASS.txt"), "POOLCORE_MAP_EDITOR_PASS\n" + EditPath +
                    (job.action == "open-tools" ? "\n编辑工具已打开，默认为地面层。" : "\n仅验证已加载独立场景，未打开工具或切换绘制层。") +
                    "\n分组回写与逐格复制验证通过；水Tilemap对象身份保持不变。\n回写只发生在未保存的临时副本，正式主场景未应用、未保存。\n");
            }
            catch (Exception exception)
            {
                Directory.CreateDirectory(Evidence);
                File.WriteAllText(Path.Combine(Evidence, "Validation_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
            }
        }

        private static void EnsureCollision()
        {
            Scene edit = SceneManager.GetSceneByPath(EditPath);
            var grid = Find(edit, PreviewGrid);
            if (grid.transform.Find(WallName) != null) return;
            Scene main = SceneManager.GetSceneByPath(MainPath);
            bool opened = !main.IsValid() || !main.isLoaded;
            if (opened) main = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Additive);
            try
            {
                var source = Find(main, "World/Room Grid/Walls").GetComponent<Tilemap>();
                var go = new GameObject(WallName, typeof(Tilemap), typeof(TilemapRenderer));
                SceneManager.MoveGameObjectToScene(go, edit);
                go.transform.SetParent(grid.transform, false);
                CopyTransform(source.transform, go.transform);
                CopyMap(source, go.GetComponent<Tilemap>());
                var renderer = go.GetComponent<TilemapRenderer>();
                renderer.sharedMaterial = source.GetComponent<TilemapRenderer>().sharedMaterial;
                renderer.sortingOrder = 30;
                renderer.enabled = false;
                EditorSceneManager.MarkSceneDirty(edit);
            }
            finally { if (opened) EditorSceneManager.CloseScene(main, true); SceneManager.SetActiveScene(edit); }
        }

        private static void SelectCollision()
        {
            EnsureCollision();
            var go = Find(SceneManager.GetActiveScene(), PreviewGrid + "/" + WallName);
            go.GetComponent<TilemapRenderer>().enabled = true;
            go.GetComponent<Tilemap>().color = new Color(1f, 0.2f, 0.15f, 0.55f);
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            GridPaintingState.palette = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Tiles/PrototypeRoom/Room Palette.prefab");
            GridPaintingState.scenePaintTarget = go;
            Selection.activeGameObject = go;
            if (GridPaintingState.gridBrush is GridBrush brush)
            {
                brush.size = Vector3Int.one;
                brush.pivot = Vector3Int.zero;
                brush.SetTile(Vector3Int.zero, AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/PrototypeRoom/Wall.asset"));
            }
            ToolManager.SetActiveTool<PaintTool>();
        }

        private static void ApplyToMain()
        {
            RequireEditMode();
            Scene edit = SceneManager.GetActiveScene();
            if (edit.path != EditPath) throw new InvalidOperationException("请先打开独立地图场景。");
            PoolcoreWallDepthEditor.RefreshForScene(edit);
            if (!EditorSceneManager.SaveScene(edit)) throw new IOException("保存地图失败。");
            Scene main = SceneManager.GetSceneByPath(MainPath);
            bool opened = !main.IsValid() || !main.isLoaded;
            if (opened) main = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Additive);
            try
            {
                Directory.CreateDirectory(Evidence);
                string backup = Path.Combine(Evidence, "应用前_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                File.Copy(MainPath, backup + "_磁盘.unity");
                if (!EditorSceneManager.SaveScene(main, backup + "_内存.unity", true)) throw new IOException("备份失败。");
                Transfer(edit, main);
                EditorSceneManager.MarkSceneDirty(main);
                if (!EditorSceneManager.SaveScene(main)) throw new IOException("保存主场景失败。");
                Debug.Log("地图已应用到主场景；原Tilemap、踩水与玩法引用保留。备份：" + Evidence);
            }
            finally { if (opened) EditorSceneManager.CloseScene(main, true); SceneManager.SetActiveScene(edit); }
        }

        private static void Transfer(Scene edit, Scene main)
        {
            var sourceArt = Find(edit, PreviewArt);
            var targetArt = Find(main, MainArt);
            var nodes = sourceArt.GetComponentsInChildren<Transform>(true).Where(t => t != sourceArt.transform).ToArray();
            var groups = nodes.Where(t => ArtGroups.Contains(t.name)).ToArray();
            if (targetArt.transform.Cast<Transform>().Where(t => ArtGroups.Contains(t.name)).GroupBy(t => t.name).Any(g => g.Count() != 1))
                throw new InvalidOperationException("主场景美术分组名称重复。");
            foreach (var group in groups)
            {
                if (group.parent != sourceArt.transform) throw new InvalidOperationException("不支持嵌套美术分组：" + group.name);
                ValidateGroup(group);
                var targetGroup = targetArt.transform.Find(group.name);
                if (targetGroup != null) ValidateGroup(targetGroup);
            }
            if (groups.GroupBy(t => t.name).Any(g => g.Count() != 1)) throw new InvalidOperationException("美术分组名称重复。");
            var leaves = nodes.Except(groups).ToArray();
            if (leaves.GroupBy(t => t.name).Any(g => g.Count() != 1)) throw new InvalidOperationException("美术叶子对象名称重复，无法安全应用。");
            // 完整预检在创建分组、改父级或复制数据之前完成；不自动新增或删除装饰。
            var pairs = leaves.Select(source =>
            {
                if (source.childCount != 0 || (source.parent != sourceArt.transform && !groups.Contains(source.parent)))
                    throw new InvalidOperationException("只支持已知分组内的美术叶子对象：" + source.name);
                ValidateArtComponents(source);
                var target = ArtLeaf(targetArt.transform, source.name);
                if (target.childCount != 0) throw new InvalidOperationException("主场景对应美术对象含子物体，无法安全改父级：" + source.name);
                ValidateArtComponents(target);
                foreach (Type type in ArtComponentTypes)
                    if ((source.GetComponent(type) != null) != (target.GetComponent(type) != null))
                    {
                        bool addProp = IsWaterProp(source.name) && PropComponentTypes.Contains(type) && source.GetComponent(type) != null && target.GetComponent(type) == null;
                        if (!addProp) throw new InvalidOperationException("主场景对象组件不匹配 " + type.Name + "：" + source.name);
                    }
                return new { source, target, groupName = source.parent == sourceArt.transform ? null : source.parent.name };
            }).ToArray();
            var sourceWalls = Find(edit, PreviewGrid + "/" + WallName).GetComponent<Tilemap>();
            var targetWalls = Find(main, "World/Room Grid/Walls").GetComponent<Tilemap>();
            if (sourceWalls == null || targetWalls == null) throw new InvalidOperationException("碰撞布局缺少Tilemap。");
            var water = ArtLeaf(targetArt.transform, "02 Shallow Water - Visual Only").GetComponent<Tilemap>();
            if (water == null) throw new InvalidOperationException("主场景水面缺少Tilemap。");
            foreach (var group in groups)
            {
                if (targetArt.transform.Find(group.name) != null) continue;
                var go = new GameObject(group.name);
                SceneManager.MoveGameObjectToScene(go, main);
                go.transform.SetParent(targetArt.transform, false);
            }
            CopyTransform(sourceArt.transform, targetArt.transform);
            foreach (var pair in pairs)
            {
                var parent = pair.groupName == null ? targetArt.transform : targetArt.transform.Find(pair.groupName);
                pair.target.SetParent(parent, false);
                pair.target.SetSiblingIndex(pair.source.GetSiblingIndex());
                CopyTransform(pair.source, pair.target);
                if (pair.source.TryGetComponent<Tilemap>(out var map)) CopyMap(map, pair.target.GetComponent<Tilemap>());
                foreach (Type type in new[] { typeof(TilemapRenderer), typeof(SpriteRenderer), typeof(MeshFilter), typeof(MeshRenderer) })
                {
                    var component = pair.source.GetComponent(type);
                    if (component != null) EditorUtility.CopySerialized(component, pair.target.GetComponent(type));
                }
                if (IsWaterProp(pair.source.name))
                {
                    foreach (Type type in PropComponentTypes)
                    {
                        var sourceComponent = pair.source.GetComponent(type);
                        if (sourceComponent == null) continue;
                        var targetComponent = pair.target.GetComponent(type);
                        if (targetComponent == null) targetComponent = pair.target.gameObject.AddComponent(type);
                        EditorUtility.CopySerialized(sourceComponent, targetComponent);
                    }
                }
            }
            var mainVisuals = main.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<WorldVisualGroup>(true)).FirstOrDefault();
            foreach (var pair in pairs.Where(p => IsWaterProp(p.source.name)))
            {
                var targetBody = pair.target.GetComponent<Rigidbody2D>();
                foreach (Type type in new[] { typeof(FloatingWaterProp), typeof(WaterPropSplash) })
                {
                    var component = pair.target.GetComponent(type);
                    if (component == null) continue;
                    var data = new SerializedObject(component);
                    data.FindProperty("_waterTiles").objectReferenceValue = water;
                    data.FindProperty("_body").objectReferenceValue = targetBody;
                    if (data.FindProperty("_worldVisuals") != null) data.FindProperty("_worldVisuals").objectReferenceValue = mainVisuals;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            foreach (var group in groups.OrderBy(t => t.GetSiblingIndex()))
                targetArt.transform.Find(group.name).SetSiblingIndex(group.GetSiblingIndex());
            if (water != ArtLeaf(targetArt.transform, "02 Shallow Water - Visual Only").GetComponent<Tilemap>())
                throw new InvalidOperationException("水面对象被替换。");
            Color originalColor = targetWalls.color;
            CopyTransform(sourceWalls.transform, targetWalls.transform);
            CopyMap(sourceWalls, targetWalls);
            targetWalls.color = originalColor;
        }

        private static void ValidateApplyCopy(Scene edit)
        {
            // 在未保存的预览副本验证完整回写，不触碰正式场景磁盘和内存。
            Scene previousActive = SceneManager.GetActiveScene();
            Scene main = SceneManager.GetSceneByPath(MainPath);
            bool opened = !main.IsValid() || !main.isLoaded;
            if (opened) main = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Additive);
            Scene scratch = EditorSceneManager.NewPreviewScene();
            try
            {
                var world = new GameObject("World");
                SceneManager.MoveGameObjectToScene(world, scratch);
                var grid = new GameObject("Room Grid", typeof(Grid));
                grid.transform.SetParent(world.transform, false);
                var art = Object.Instantiate(Find(main, MainArt), grid.transform, false);
                art.name = "Poolcore Level 01";
                var walls = new GameObject("Walls", typeof(Tilemap));
                walls.transform.SetParent(grid.transform, false);
                var water = ArtLeaf(art.transform, "02 Shallow Water - Visual Only").GetComponent<Tilemap>();
                Transfer(edit, scratch);
                if (water != ArtLeaf(art.transform, "02 Shallow Water - Visual Only").GetComponent<Tilemap>()) throw new InvalidOperationException("水面对象被替换。");
                var source = Find(edit, PreviewArt);
                foreach (var map in source.GetComponentsInChildren<Tilemap>())
                {
                    string path = AnimationUtility.CalculateTransformPath(map.transform, source.transform);
                    var target = art.transform.Find(path).GetComponent<Tilemap>();
                    if (Signature(map) != Signature(target) || map.transform.localPosition != target.transform.localPosition ||
                        map.transform.localRotation != target.transform.localRotation || map.transform.localScale != target.transform.localScale ||
                        map.tileAnchor != target.tileAnchor || map.orientation != target.orientation || map.orientationMatrix != target.orientationMatrix)
                        throw new InvalidOperationException("回写验证失败：" + path);
                }
                foreach (string name in new[] { "06 Ring - Decoration", "07 Duck - Decoration" })
                {
                    var sourceProp = ArtLeaf(source.transform, name);
                    var targetProp = ArtLeaf(art.transform, name);
                    var body = targetProp.GetComponent<Rigidbody2D>();
                    var circle = targetProp.GetComponent<CircleCollider2D>();
                    var floating = targetProp.GetComponent<FloatingWaterProp>();
                    var splash = targetProp.GetComponent<WaterPropSplash>();
                    if (body == null || body.bodyType != RigidbodyType2D.Dynamic || !body.simulated || circle == null || !circle.enabled || circle.isTrigger ||
                        circle.attachedRigidbody != body || floating == null || !floating.enabled || splash == null || !splash.enabled)
                        throw new InvalidOperationException("水上道具实体组件回写无效：" + name);
                    foreach (var component in new Component[] { floating, splash })
                    {
                        var data = new SerializedObject(component);
                        if (data.FindProperty("_waterTiles").objectReferenceValue != water || data.FindProperty("_body").objectReferenceValue != body)
                            throw new InvalidOperationException("水上道具未重接临时副本的水面和刚体：" + name);
                        var worldVisuals = data.FindProperty("_worldVisuals");
                        if (worldVisuals != null && worldVisuals.objectReferenceValue != null)
                            throw new InvalidOperationException("临时副本不能引用源场景的视觉组：" + name);
                        var iterator = data.GetIterator();
                        while (iterator.Next(true))
                        {
                            if (iterator.propertyType != SerializedPropertyType.ObjectReference) continue;
                            var reference = iterator.objectReferenceValue;
                            if (reference == null || EditorUtility.IsPersistent(reference)) continue;
                            if ((reference is Component referencedComponent && referencedComponent.gameObject.scene != scratch) ||
                                (reference is GameObject referencedObject && referencedObject.scene != scratch))
                                throw new InvalidOperationException("水上道具泄漏其他场景引用：" + name + "/" + iterator.propertyPath);
                        }
                    }
                    var sourceSplash = new SerializedObject(sourceProp.GetComponent<WaterPropSplash>());
                    var targetSplash = new SerializedObject(splash);
                    var sourceMaterial = sourceSplash.FindProperty("_foamMaterial").objectReferenceValue;
                    if (sourceMaterial == null || !EditorUtility.IsPersistent(sourceMaterial) || targetSplash.FindProperty("_foamMaterial").objectReferenceValue != sourceMaterial)
                        throw new InvalidOperationException("水花材质资产引用没有保留：" + name);
                    var sourceSprites = sourceSplash.FindProperty("_waterSprites");
                    var targetSprites = targetSplash.FindProperty("_waterSprites");
                    if (sourceSprites.arraySize == 0 || sourceSprites.arraySize != targetSprites.arraySize)
                        throw new InvalidOperationException("水花裁片数量回写不一致：" + name);
                    for (int i = 0; i < sourceSprites.arraySize; i++)
                    {
                        var sprite = sourceSprites.GetArrayElementAtIndex(i).objectReferenceValue;
                        if (sprite == null || !EditorUtility.IsPersistent(sprite) || targetSprites.GetArrayElementAtIndex(i).objectReferenceValue != sprite)
                            throw new InvalidOperationException("水花裁片资产引用没有保留：" + name + "/" + i);
                    }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scratch);
                if (opened) EditorSceneManager.CloseScene(main, true);
                if (previousActive.IsValid() && previousActive.isLoaded) SceneManager.SetActiveScene(previousActive);
            }
        }

        private static Transform ArtLeaf(Transform root, string name)
        {
            var matches = root.GetComponentsInChildren<Transform>(true).Where(t => t != root && t.name == name &&
                ArtComponentTypes.Any(type => t.GetComponent(type) != null)).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException("主场景必须有唯一的已有美术对象：" + name + "；新增装饰暂不支持自动应用，请先在主场景添加。");
            return matches[0];
        }

        private static void ValidateGroup(Transform group)
        {
            if (group.GetComponents<Component>().Length != 1 || group.localPosition != Vector3.zero ||
                group.localRotation != Quaternion.identity || group.localScale != Vector3.one)
                throw new InvalidOperationException("美术分组必须是无组件、无位移旋转缩放的空父物：" + group.name);
        }

        private static bool IsWaterProp(string name) => name == "06 Ring - Decoration" || name == "07 Duck - Decoration";

        private static void ValidateArtComponents(Transform leaf)
        {
            if (!ArtComponentTypes.Any(type => leaf.GetComponent(type) != null) ||
                leaf.GetComponents<Component>().Any(c => c == null || (c.GetType() != typeof(Transform) && !ArtComponentTypes.Contains(c.GetType()))))
                throw new InvalidOperationException("美术叶子含不支持的组件，应用不会修改该对象：" + leaf.name);
        }

        private static GameObject Find(Scene scene, string path)
        {
            string[] parts = path.Split('/');
            var root = scene.GetRootGameObjects().SingleOrDefault(go => go.name == parts[0]);
            var result = root == null ? null : parts.Length == 1 ? root.transform : root.transform.Find(string.Join("/", parts.Skip(1)));
            if (result == null) throw new InvalidOperationException(scene.path + " 中找不到 " + path);
            return result.gameObject;
        }
        private static void CopyTransform(Transform source, Transform target)
        {
            target.localPosition = source.localPosition; target.localRotation = source.localRotation; target.localScale = source.localScale;
        }
        private static void CopyMap(Tilemap source, Tilemap target)
        {
            if (target == null) throw new InvalidOperationException("目标缺少Tilemap。");
            target.ClearAllTiles(); target.color = source.color; target.tileAnchor = source.tileAnchor;
            target.orientation = source.orientation; target.orientationMatrix = source.orientationMatrix;
            foreach (Vector3Int cell in source.cellBounds.allPositionsWithin)
            {
                var tile = source.GetTile(cell); if (tile == null) continue;
                target.SetTile(cell, tile); target.SetTileFlags(cell, TileFlags.None);
                target.SetColor(cell, source.GetColor(cell)); target.SetTransformMatrix(cell, source.GetTransformMatrix(cell)); target.SetTileFlags(cell, source.GetTileFlags(cell));
            }
            target.CompressBounds(); target.RefreshAllTiles();
        }
        private static string Signature(Tilemap map)
        {
            var value = new StringBuilder(map.color.ToString());
            foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
                if (map.HasTile(cell)) value.Append(cell).Append(AssetDatabase.GetAssetPath(map.GetTile(cell))).Append(map.GetColor(cell)).Append(map.GetTransformMatrix(cell).ToString("F6")).Append(map.GetTileFlags(cell));
            return value.ToString();
        }
        private static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出Play，再编辑地图。");
        }
    }
}
