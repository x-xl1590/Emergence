using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// <summary>在正式第一关替换美术并摆放无碰撞装饰，保留原始地图占格与玩法接线。</summary>
    [InitializeOnLoad]
    public static class CartoonCourtyardApply
    {
        public const string MarkerName = "Cartoon 20261012 Active";
        private const string HedgeGroundName = "01b Ground Under Hedge Edges";
        private const string ArtPath = "World/Room Grid/Sunlit Courtyard Level 01";
        [Serializable] private sealed class Job { public string action = "apply"; public string outputPath; public bool installCharacter = true; }
        private static bool _busy;
        private static double _nextPoll;
        static CartoonCourtyardApply()
        {
            EditorApplication.update += Poll;
            EditorSceneManager.sceneSaving += (scene, path) =>
            {
                if (path == CartoonLevel01Migration.TargetPath && !EditorApplication.isPlayingOrWillChangePlaymode) Rebuild(scene);
            };
        }

        private static void Poll()
        {
            if (_busy || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string request = Path.GetFullPath(".CartoonCourtyardRequest.json");
            if (!File.Exists(request)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                return;
            }
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                if (job == null || string.IsNullOrWhiteSpace(job.outputPath)) throw new InvalidOperationException("缺少输出目录。");
                output = Path.GetFullPath(job.outputPath); Directory.CreateDirectory(output); File.Delete(request);
                _busy = true;
                if (job.action == "migrate") CartoonLevel01Migration.Migrate(output, job.installCharacter);
                else if (job.action == "apply") Apply(output, job.installCharacter);
                else if (job.action == "capture") CaptureViews(output);
                else if (job.action == "export") Export(output);
                else if (job.action == "validate-animation") { CartoonCourtyardAnimationValidation.Begin(output); return; }
                else throw new InvalidOperationException("未知作业：" + job.action);
                File.WriteAllText(Path.Combine(output, "Cartoon_" + job.action + "_PASS.txt"), "CARTOON_COURTYARD_" + job.action.ToUpperInvariant() + "_PASS\n", new UTF8Encoding(false));
            }
            catch (Exception error)
            {
                if (output != null) File.WriteAllText(Path.Combine(output, "Cartoon_ERROR.txt"), error.ToString());
                Debug.LogException(error);
            }
            finally { _busy = false; }
        }

        public static void Apply(string output, bool installCharacter)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != CartoonLevel01Migration.TargetPath || SceneManager.sceneCount != 1) throw new InvalidOperationException("请只打开正式独立第一关 10_Level01_SunlitCourtyard，再提交作业。");
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmssfff");
            File.Copy(CartoonLevel01Migration.TargetPath, Path.Combine(output, "修改前_磁盘_" + stamp + ".unity"));
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(output, "修改前_未保存_" + stamp + ".unity"), true)) throw new IOException("未保存场景备份失败。");
            string before = CartoonLevel01Validation.CaptureGameplaySnapshot(scene);
            File.WriteAllText(Path.Combine(output, "玩法签名_修改前.txt"), before);
            CartoonCourtyardAssets.Import();
            var root = GameObject.Find(ArtPath).transform;
            var marker = root.Find(MarkerName);
            if (marker == null) { marker = new GameObject(MarkerName).transform; marker.SetParent(root, false); }
            var grass = root.Find("00 Garden Grass").GetComponent<Tilemap>();
            var floor = root.Find("01 Garden Floor").GetComponent<Tilemap>();
            string floorBefore = CellSignature(floor);
            string grassBefore = CellSignature(grass);
            PaintGround(grass, "Grass"); PaintGround(floor, "Floor");
            var water = GameObject.Find("World/Room Grid/Poolcore Level 01/02 Shallow Water - Visual Only").GetComponent<Tilemap>();
            string waterBefore = CellSignature(water);
            foreach (var cell in Cells(water).ToArray()) water.SetTile(cell, CartoonCourtyardAssets.Ground("Water", cell.x, cell.y));
            water.color = Color.white;
            if (water.GetComponent<TilemapRenderer>().sharedMaterial == null) water.GetComponent<TilemapRenderer>().sharedMaterial = CartoonCourtyardAssets.Material;
            if (CellSignature(water) != waterBefore) throw new InvalidOperationException("换图改变了外部水面占格。");
            Rebuild(scene);
            Decorate(root, marker, floor);
            InstallMechanisms(scene, root, marker);
            RegisterVisuals(root);
            if (CellSignature(floor) != floorBefore || CellSignature(grass) != grassBefore) throw new InvalidOperationException("换图改变了原地面/草地占格。");
            if (root.GetComponentsInChildren<Collider2D>(true).Length != 0) throw new InvalidOperationException("美术层不应添加 Collider。");
            string after = CartoonLevel01Validation.CaptureGameplaySnapshot(scene);
            CartoonLevel01Validation.AssertGameplayUnchanged(before, after);
            File.WriteAllText(Path.Combine(output, "玩法签名_换图后.txt"), after);
            // 角色安装是独立且明确的呈现改动；其 API 自身校验原角色碰撞/移动/感官参数。
            if (installCharacter)
            {
                var type = typeof(CartoonCourtyardApply).Assembly.GetType("Perception.Editor.CourtyardCharacterInstaller");
                var method = type?.GetMethod("Install", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (method == null) throw new InvalidOperationException("未找到角色安装器；请先导入 CharacterStaging，或设置 installCharacter=false。");
                method.Invoke(null, new object[] { scene });
            }
            HideConfirmedRespawnDebugMarker(scene, after, output);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("正式场景保存失败。");
            CaptureViews(output);
            File.WriteAllText(Path.Combine(output, "地图验收.txt"), "原墙体、地面、草地占格及玩法签名一致。\n美术使用独立 Cartoon20261012 素材目录；原图保留。\n原树墙 Tilemap/Renderer 实例保留，保存时持续按原碰撞占格生成新外观。\n新增装饰无碰撞，位于非通行格；新机关外观只读原状态，运行中隐藏旧外观，不修改原玩法字段。\n" + "地面格=" + Cells(floor).Count() + "；墙格=" + Cells(GameObject.Find("World/Room Grid/Walls").GetComponent<Tilemap>()).Count() + "。\n", new UTF8Encoding(false));
            var underlay = root.Find(HedgeGroundName)?.GetComponent<Tilemap>();
            File.AppendAllText(Path.Combine(output, "地图验收.txt"), "原Floor签名、原Grass签名保持一致；原草地格=" + Cells(grass).Count() +
                "。独立纯视觉墙下铺装=" + (underlay != null ? Cells(underlay).Count() : 0) +
                "格；只在内部墙格补底，八邻接同时面向草/空区的混合边界不补。原墙体碰撞/遮挡不变。\n" +
                "补底已校验：无Collider；材质/排序与Floor一致；Renderer已登记WorldVisualGroup。\n", new UTF8Encoding(false));
            var view = SceneView.lastActiveSceneView;
            if (view != null) { view.in2DMode = true; view.drawGizmos = false; view.LookAtDirect(new Vector3(-1.3f, -6.4f, 0f), Quaternion.identity, 7f); }
        }

        private static void HideConfirmedRespawnDebugMarker(Scene scene, string expectedGameplay, string output)
        {
            // 用户已确认的纯调试圆圈。只关此精确路径的图片，不关GO或子检查点，也不碰其它圆形对象。
            var flow = scene.GetRootGameObjects().SingleOrDefault(root => root.name == "Level Flow");
            var marker = flow != null ? flow.transform.Find("respawn") : null;
            var renderer = marker != null ? marker.GetComponent<SpriteRenderer>() : null;
            if (renderer == null) throw new InvalidOperationException("未找到已确认的起点调试图片 Level Flow/respawn；停止，不猜测其它对象。");
            bool wasEnabled = renderer.enabled;
            renderer.enabled = false;
            try
            {
                // 不排除Renderer、不放宽签名：只临时恢复获准改变的这一位，再比较全场景。
                renderer.enabled = wasEnabled;
                CartoonLevel01Validation.AssertGameplayUnchanged(expectedGameplay, CartoonLevel01Validation.CaptureGameplaySnapshot(scene));
            }
            finally { renderer.enabled = false; }
            EditorUtility.SetDirty(renderer);
            File.WriteAllText(Path.Combine(output, "已确认视觉清理.txt"),
                "Level Flow/respawn/SpriteRenderer.enabled: " + wasEnabled + " -> False\n" +
                "只关闭已确认的纯调试起点圆圈图片。GO、Transform、子检查点、PlayerRespawn引用、音频及其余对象全部保留。\n" +
                "临时恢复旧enabled后的完整玩法签名与换图前一致；finally恢复本项disabled。未修改校验器或排除该Renderer。\n",
                new UTF8Encoding(false));
        }

        public static bool IsActive(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != CartoonLevel01Migration.TargetPath) return false;
            var world = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "World");
            return world != null && world.transform.Find("Room Grid/Sunlit Courtyard Level 01/" + MarkerName) != null;
        }

        public static void Rebuild(Scene scene)
        {
            if (!IsActive(scene)) return;
            var root = GameObject.Find(ArtPath).transform;
            var source = GameObject.Find("World/Room Grid/Walls").GetComponent<Tilemap>();
            var top = root.GetComponentsInChildren<Tilemap>(true).Single(m => m.name == "03 Hedge Top");
            var shade = root.GetComponentsInChildren<Tilemap>(true).Single(m => m.name == "02 Thin Hedge Shade");
            bool usesUrpSunlight = root.GetComponentInChildren<CourtyardSunlight>(true) != null;
            var mask = new HashSet<Vector3Int>(Cells(source));
            bool useHedge47 = CartoonCourtyardAssets.Hedge47Active;
            var tiles47 = useHedge47 ? CartoonCourtyardAssets.LoadHedge47() : null;
            var tiles = useHedge47 ? null : CartoonCourtyardAssets.HedgeNames.ToDictionary(key => key, CartoonCourtyardAssets.Hedge);
            if (tiles != null && tiles.Values.Any(tile => tile == null)) throw new InvalidOperationException("卡通树墙 Tile 尚未完整导入。");
            Func<int, int, bool> hasWall = (x, y) => mask.Contains(new Vector3Int(x, y, 0));
            top.ClearAllTiles(); shade.ClearAllTiles();
            top.color = Color.white; shade.color = new Color(0.52f, 0.62f, 0.43f, 1f);
            top.transform.localPosition = Vector3.zero; shade.transform.localPosition = new Vector3(0, -0.04f, 0.01f);
            // 新贴图接入保留并发安装的 Lit 材质与阳光；保存不能把关卡材质管理的结果强制退回 Unlit。
            if (top.GetComponent<TilemapRenderer>().sharedMaterial == null) top.GetComponent<TilemapRenderer>().sharedMaterial = CartoonCourtyardAssets.Material;
            if (shade.GetComponent<TilemapRenderer>().sharedMaterial == null) shade.GetComponent<TilemapRenderer>().sharedMaterial = CartoonCourtyardAssets.Material;
            shade.GetComponent<TilemapRenderer>().enabled = !usesUrpSunlight;
            top.GetComponent<TilemapRenderer>().sortingOrder = 3; shade.GetComponent<TilemapRenderer>().sortingOrder = 2;
            foreach (var cell in mask)
            {
                if (useHedge47)
                {
                    // 同一个原始碰撞格仍绘制一个256瓦片；斜向空格决定四象限内凹角。
                    Tile tile = tiles47[CartoonHedgeTopology.ReadMask(hasWall, cell.x, cell.y)];
                    top.SetTile(cell, tile);
                    if (!mask.Contains(cell + Vector3Int.down) && !usesUrpSunlight) shade.SetTile(cell, tile);
                    continue;
                }
                bool up = !mask.Contains(cell + Vector3Int.up), down = !mask.Contains(cell + Vector3Int.down);
                bool left = !mask.Contains(cell + Vector3Int.left), right = !mask.Contains(cell + Vector3Int.right);
                string key = up && down && left && right ? "Narrow_Isolated" :
                    left && right ? (up ? "Narrow_Top" : down ? "Narrow_Bottom" : "Narrow_Vertical") :
                    up && down ? (left ? "Narrow_Left" : right ? "Narrow_Right" : "Narrow_Horizontal") :
                    up && left ? "OuterCorner_TopLeft" : up && right ? "OuterCorner_TopRight" :
                    down && left ? "OuterCorner_BottomLeft" : down && right ? "OuterCorner_BottomRight" :
                    up ? "Edge_Top" : right ? "Edge_Right" : down ? "Edge_Bottom" : left ? "Edge_Left" : "Center";
                top.SetTile(cell, tiles[key]);
                if (down && !usesUrpSunlight) shade.SetTile(cell, tiles[key]);
            }
            top.CompressBounds(); shade.CompressBounds(); top.RefreshAllTiles(); shade.RefreshAllTiles();
            if (Cells(top).Count() != mask.Count) throw new InvalidOperationException("树墙视觉占格数与原碰撞不同。");
            LevelTilemapStyleWindow.ReapplyScene(scene);
            RebuildHedgeGround(root, mask, useHedge47);
            RegisterVisuals(root);
            if (useHedge47)
            {
                var underlay = root.Find(HedgeGroundName).GetComponent<TilemapRenderer>();
                var floorRenderer = root.Find("01 Garden Floor").GetComponent<TilemapRenderer>();
                if (underlay.sharedMaterial != floorRenderer.sharedMaterial || underlay.sortingLayerID != floorRenderer.sortingLayerID || underlay.sortingOrder != floorRenderer.sortingOrder)
                    throw new InvalidOperationException("墙下铺装必须保持原Floor材质与排序。");
                var registered = new SerializedObject(GameObject.Find("World").GetComponent<WorldVisualGroup>()).FindProperty("_renderers");
                if (!Enumerable.Range(0, registered.arraySize).Any(index => registered.GetArrayElementAtIndex(index).objectReferenceValue == underlay))
                    throw new InvalidOperationException("墙下铺装没有登记到原世界视觉显隐组。");
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void RebuildHedgeGround(Transform root, HashSet<Vector3Int> walls, bool enabled)
        {
            var holder = root.Find(HedgeGroundName);
            if (!enabled)
            {
                if (holder != null) { holder.GetComponent<Tilemap>().ClearAllTiles(); holder.GetComponent<TilemapRenderer>().enabled = false; }
                return;
            }
            var floor = root.Find("01 Garden Floor").GetComponent<Tilemap>();
            var grass = root.Find("00 Garden Grass").GetComponent<Tilemap>();
            string floorBefore = CellSignature(floor), grassBefore = CellSignature(grass);
            var floorCells = new HashSet<Vector3Int>(Cells(floor));
            if (holder == null)
            {
                holder = new GameObject(HedgeGroundName, typeof(Tilemap), typeof(TilemapRenderer)).transform;
                holder.SetParent(root, false);
            }
            holder.localPosition = floor.transform.localPosition; holder.localRotation = floor.transform.localRotation; holder.localScale = floor.transform.localScale;
            holder.gameObject.layer = floor.gameObject.layer;
            var underlay = holder.GetComponent<Tilemap>();
            var renderer = holder.GetComponent<TilemapRenderer>();
            var floorRenderer = floor.GetComponent<TilemapRenderer>();
            if (holder.GetComponentsInChildren<Collider2D>(true).Length != 0) throw new InvalidOperationException("墙下视觉铺装不能含碰撞组件。");
            underlay.tileAnchor = floor.tileAnchor; underlay.orientation = floor.orientation; underlay.orientationMatrix = floor.orientationMatrix;
            underlay.color = floor.color; underlay.ClearAllTiles();
            renderer.sharedMaterial = floorRenderer.sharedMaterial;
            renderer.sortingLayerID = floorRenderer.sortingLayerID; renderer.sortingOrder = floorRenderer.sortingOrder;
            renderer.mode = floorRenderer.mode; renderer.enabled = floorRenderer.enabled;
            foreach (var cell in walls)
            {
                bool touchesFloor = false, facesOutside = false;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    if (x == 0 && y == 0) continue;
                    var neighbor = cell + new Vector3Int(x, y, 0);
                    if (floorCells.Contains(neighbor)) touchesFloor = true;
                    else if (!walls.Contains(neighbor)) facesOutside = true;
                }
                // 外围的混合拐角继续露草，避免为了修内墙而向庭院外侧补出方形白边。
                if (touchesFloor && !facesOutside) underlay.SetTile(cell, GroundForCell("Floor", cell));
            }
            underlay.CompressBounds(); underlay.RefreshAllTiles();
            if (CellSignature(floor) != floorBefore || CellSignature(grass) != grassBefore || Cells(underlay).Any(cell => !walls.Contains(cell)))
                throw new InvalidOperationException("视觉补底改变了原地面/草地占格，或越过原墙格。");
        }

        private static Tile GroundForCell(string family, Vector3Int cell)
        {
            int bx = Mathf.FloorToInt(cell.x / 4f), by = Mathf.FloorToInt(cell.y / 4f);
            bool alternate = ((bx * 173 + by * 79) & 7) == 0;
            return CartoonCourtyardAssets.Ground(family + (alternate ? "B" : "A"), cell.x, cell.y);
        }

        private static void PaintGround(Tilemap map, string family)
        {
            foreach (var cell in Cells(map).ToArray())
            {
                map.SetTile(cell, GroundForCell(family, cell));
            }
            map.color = Color.white;
            if (map.GetComponent<TilemapRenderer>().sharedMaterial == null) map.GetComponent<TilemapRenderer>().sharedMaterial = CartoonCourtyardAssets.Material;
        }

        private static void Decorate(Transform root, Transform marker, Tilemap floor)
        {
            var holder = marker.Find("Decorations");
            if (holder != null) Object.DestroyImmediate(holder.gameObject);
            holder = new GameObject("Decorations").transform; holder.SetParent(marker, false);
            var wall = GameObject.Find("World/Room Grid/Walls").GetComponent<Tilemap>();
            var grass = root.Find("00 Garden Grass").GetComponent<Tilemap>();
            var reserved = new HashSet<Vector3Int>();
            var targets = new[] { new Vector2(-10,-6), new Vector2(7,-6), new Vector2(-7,-10), new Vector2(4,-10), new Vector2(-9,-3), new Vector2(7,-2), new Vector2(-5,12), new Vector2(12,12), new Vector2(-3,18), new Vector2(8,19), new Vector2(-5,5), new Vector2(2,5) };
            string[] keys = { "Bench", "FlowerPlanter", "Cypress", "WhiteFlowers", "Lantern", "FlowerPlanter", "Cypress", "Bench", "WhiteFlowers", "FlowerPlanter", "Cypress", "WhiteFlowers" };
            for (int i = 0; i < targets.Length; i++)
            {
                Vector3Int cell = grass.WorldToCell(targets[i]);
                var candidates = new List<Vector3Int>();
                for (int y = -8; y <= 8; y++) for (int x = -8; x <= 8; x++) candidates.Add(cell + new Vector3Int(x, y, 0));
                var safe = candidates.OrderBy(c => (grass.GetCellCenterWorld(c) - (Vector3)targets[i]).sqrMagnitude)
                    .Where(c => SafeDecor(c, floor, wall, grass, reserved)).Take(1).ToArray();
                if (safe.Length == 0) continue;
                cell = safe[0];
                for (int y = -2; y <= 2; y++) for (int x = -3; x <= 3; x++) reserved.Add(cell + new Vector3Int(x, y, 0));
                var renderer = MakeProp(holder, keys[i] + " " + (i + 1), keys[i], keys[i] == "Bench" ? 1.5f : keys[i] == "Cypress" ? 1.15f : 0.85f, 4);
                renderer.transform.position = grass.GetCellCenterWorld(cell);
            }
        }
        private static bool SafeDecor(Vector3Int cell, Tilemap floor, Tilemap wall, Tilemap grass, HashSet<Vector3Int> reserved)
        {
            var water = GameObject.Find("World/Room Grid/Poolcore Level 01/02 Shallow Water - Visual Only").GetComponent<Tilemap>();
            for (int y = -2; y <= 2; y++) for (int x = -3; x <= 3; x++)
            {
                var c = cell + new Vector3Int(x, y, 0);
                if (!grass.HasTile(c) || floor.HasTile(c) || wall.HasTile(c) || water.HasTile(c) || reserved.Contains(c)) return false;
            }
            return true;
        }

        private static void InstallMechanisms(Scene scene, Transform root, Transform marker)
        {
            var holder = marker.Find("Mechanism Visuals");
            if (holder != null) Object.DestroyImmediate(holder.gameObject);
            holder = new GameObject("Mechanism Visuals").transform; holder.SetParent(marker, false);
            var plate = All<PressurePlate>(scene).OrderBy(p => Vector2.Distance(p.transform.position, new Vector2(6.45f, 16.47f))).First();
            var door = new SerializedObject(plate).FindProperty("_door").objectReferenceValue as Door;
            if (door == null) throw new InvalidOperationException("第一关压板没有门引用。");
            var pickup = All<SensePickup>(scene).OrderBy(p => Vector2.Distance(p.transform.position, new Vector2(-2.1f, -5.88f))).First();
            var plateArt = MakeProp(holder, "Pressure Plate", "PlateIdle", 0.68f, 8);
            var doorArt = MakeProp(holder, "Garden Gate", "GateClosed", 1.2f, 8);
            var pickupArt = MakeProp(holder, "Vision Crystal", "VisionCrystal", 0.55f, 8);
            var originals = plate.GetComponentsInChildren<Renderer>(true).Concat(door.GetComponentsInChildren<Renderer>(true)).Concat(pickup.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();
            var visual = holder.gameObject.AddComponent<CartoonCourtyardMechanismVisual>();
            visual.Configure(GameObject.Find("World").GetComponent<WorldVisualGroup>(), plate, door, pickup, plateArt, doorArt, pickupArt,
                CartoonCourtyardAssets.Prop("PlateIdle"), CartoonCourtyardAssets.Prop("PlatePressed"), CartoonCourtyardAssets.Prop("GateClosed"), CartoonCourtyardAssets.Prop("GateOpen"), originals);
            visual.RefreshVisuals(true);
        }
        private static SpriteRenderer MakeProp(Transform parent, string name, string key, float width, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer)); go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<SpriteRenderer>(); renderer.sprite = CartoonCourtyardAssets.Prop(key);
            renderer.sharedMaterial = CartoonCourtyardAssets.Material; renderer.sortingOrder = order;
            go.transform.localScale = Vector3.one * (width / renderer.sprite.bounds.size.x);
            return renderer;
        }
        private static void RegisterVisuals(Transform root)
        {
            var data = new SerializedObject(GameObject.Find("World").GetComponent<WorldVisualGroup>());
            var property = data.FindProperty("_renderers");
            var renderers = new HashSet<Renderer>();
            var markers = new HashSet<Renderer>(root.GetComponentsInChildren<CartoonCourtyardMechanismVisual>(true).Select(visual => (Renderer)visual.PickupMarker).Where(marker => marker != null));
            for (int i = 0; i < property.arraySize; i++) if (property.GetArrayElementAtIndex(i).objectReferenceValue is Renderer r && !markers.Contains(r)) renderers.Add(r);
            foreach (Renderer item in root.GetComponentsInChildren<Renderer>(true)) if (!markers.Contains(item)) renderers.Add(item);
            property.arraySize = renderers.Count; int index = 0;
            foreach (Renderer item in renderers) property.GetArrayElementAtIndex(index++).objectReferenceValue = item;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void CaptureViews(string output)
        {
            if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().path != CartoonLevel01Migration.TargetPath) throw new InvalidOperationException("截图只用于独立第一关。");
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("编辑截图必须在非运行状态执行。");
            Directory.CreateDirectory(output);
            var camera = Camera.main;
            if (camera == null) throw new InvalidOperationException("缺少主摄像机。");
            var scene = SceneManager.GetActiveScene();
            // 新开场景后 ExecuteAlways 可能尚未进入 Update；让现有光照控制器刷新既定配置。
            // 不重设参数，也不切换 Light2D.enabled，以免重入 URP 的灯光注册。
            foreach (var shafts in All<CourtyardSunShafts>(scene).Where(item => item.isActiveAndEnabled)) shafts.ApplySettings();
            var all = All<Renderer>(scene).ToArray();
            var previous = all.Select(r => r.forceRenderingOff).ToArray();
            Vector3 cameraPosition = camera.transform.position; Quaternion cameraRotation = camera.transform.rotation;
            float cameraSize = camera.orthographicSize, cameraAspect = camera.aspect; bool orthographic = camera.orthographic;
            GameObject characterPreview = null;
            try
            {
                // 只预览正式世界；不能解禁闲置解锁演出、角色遮挡层或其他表现系统。
                foreach (var group in All<WorldVisualGroup>(scene))
                {
                    var registered = new SerializedObject(group).FindProperty("_renderers");
                    for (int i = 0; i < registered.arraySize; i++)
                        if (registered.GetArrayElementAtIndex(i).objectReferenceValue is Renderer renderer) renderer.forceRenderingOff = false;
                }
                foreach (var presentation in All<Perception.UI.SenseUnlockPresentation>(scene))
                    foreach (var renderer in presentation.GetComponentsInChildren<Renderer>(true)) renderer.forceRenderingOff = true;
                foreach (var visual in All<CartoonCourtyardMechanismVisual>(scene))
                {
                    visual.RefreshVisuals(true);
                    var sources = new SerializedObject(visual).FindProperty("_originalVisuals");
                    for (int i = 0; i < sources.arraySize; i++) if (sources.GetArrayElementAtIndex(i).objectReferenceValue is Renderer original) original.forceRenderingOff = true;
                }
                var type = typeof(CartoonCourtyardApply).Assembly.GetType("Perception.Editor.CourtyardCharacterInstaller");
                var preview = type?.GetMethod("CreateEditorPreview", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var appearance = All<Perception.Player.PlayerAppearance>(SceneManager.GetActiveScene()).SingleOrDefault();
                if (preview != null && appearance != null) characterPreview = preview.Invoke(null, new object[] { appearance }) as GameObject;
                if (characterPreview != null && appearance != null && appearance.GetType().GetProperty("CharacterRenderer")?.GetValue(appearance) is Renderer existingCharacter)
                    existingCharacter.forceRenderingOff = true;
                camera.orthographic = true;
                Capture(camera, Path.Combine(output, "01_第一关_全地图.png"), new Vector3(0, -0.5f, -10), 21f, 1600, 2400);
                Capture(camera, Path.Combine(output, "02_第一关_下庭.png"), new Vector3(-1.3f, -6.4f, -10), 6.8f, 1800, 1200);
                Capture(camera, Path.Combine(output, "03_第一关_上庭.png"), new Vector3(3.4f, 13.6f, -10), 5f, 1800, 1200);
                Capture(camera, Path.Combine(output, "04_角色与瓦片比例.png"), new Vector3(-1.9f, -6.9f, -10), 2.8f, 1600, 1000);
                if (appearance != null) Capture(camera, Path.Combine(output, "05_原摄像机缩放_玩家视角.png"), new Vector3(appearance.transform.position.x, appearance.transform.position.y, -10), cameraSize, 1920, 1080);
                if (CartoonCourtyardAssets.Hedge47Active)
                {
                    Capture(camera, Path.Combine(output, "06_树墙_L转角与T接头.png"), new Vector3(0.335f, 14.595f, -10), 1.35f, 1800, 1200);
                    Capture(camera, Path.Combine(output, "07_树墙_内部双凹角.png"), new Vector3(-3.415f, 14.595f, -10), 1.1f, 1500, 1200);
                    Capture(camera, Path.Combine(output, "08_树墙_一格宽直墙.png"), new Vector3(4.085f, 13.095f, -10), 1.35f, 1500, 1200);
                }
            }
            finally
            {
                for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].forceRenderingOff = previous[i];
                if (characterPreview != null) Object.DestroyImmediate(characterPreview);
                camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                camera.orthographicSize = cameraSize; camera.aspect = cameraAspect; camera.orthographic = orthographic;
            }
        }
        private static void Capture(Camera camera, string path, Vector3 position, float size, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf); var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var active = RenderTexture.active; var previousTarget = camera.targetTexture;
            try
            {
                camera.transform.SetPositionAndRotation(position, Quaternion.identity); camera.orthographicSize = size; camera.aspect = (float)width / height;
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply(); File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally { camera.targetTexture = previousTarget; RenderTexture.active = active; Object.DestroyImmediate(pixels); target.Release(); Object.DestroyImmediate(target); }
        }
        internal static void CopyPipelineCameraData(Camera source, Camera target)
        {
            var data = source.GetComponents<Component>().FirstOrDefault(component => component != null && component.GetType().Name == "UniversalAdditionalCameraData");
            if (data == null) return;
            var copy = target.gameObject.GetComponent(data.GetType()) ?? target.gameObject.AddComponent(data.GetType());
            EditorUtility.CopySerialized(data, copy);
        }
        private static void Export(string output)
        {
            AssetDatabase.ExportPackage(new[] { CartoonCourtyardAssets.Root, "Assets/Scripts/World/CartoonAnimatedTile.cs" }, Path.Combine(output, "阳光庭院_卡通瓦片与道具.unitypackage"), ExportPackageOptions.Recurse);
        }
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
        private static IEnumerable<Vector3Int> Cells(Tilemap map) { foreach (var c in map.cellBounds.allPositionsWithin) if (map.HasTile(c)) yield return c; }
        private static string CellSignature(Tilemap map) => string.Join(";", Cells(map).Select(c => c.ToString()));
    }
}
