using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Level05.Editor
{
    /// <summary>第五关专用一次性铺图与验收工具；不参与运行时，不改写其他关卡。</summary>
    [InitializeOnLoad]
    public static class Level05TileIntegration
    {
        const string ScenePath = "Assets/Scenes/Game/50_Level05_StarNight.unity";
        const string Root = "Assets/Art/Level05StarNight";
        const string RequestFile = "Level05TileIntegration.request.json";
        const string Key = "Level05Tiles.";
        [Serializable] class Request { public string action; public string output; }
        [Serializable] class Setup { public SceneSetup[] scenes; }
        static double next;
        static bool busy;
        static Level05TileIntegration() { EditorApplication.update += Tick; Application.logMessageReceived += OnLog; }
        static void OnLog(string message, string stack, LogType type)
        {
            if (SessionState.GetString(Key + "stage", "") != "" && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                SessionState.SetString(Key + "error", SessionState.GetString(Key + "error", "") + message + "\n" + stack + "\n");
        }
        static void Need(bool yes, string message) { if (!yes) throw new InvalidOperationException(message); }
        static T[] All<T>(Scene s) where T : Component => s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        static T One<T>() where T : Component => All<T>(SceneManager.GetActiveScene()).Single();
        static void Tick()
        {
            if (busy || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (SessionState.GetString(Key + "stage", "") != "") { TestTick(); return; }
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(RequestFile)) return;
            busy = true;
            Request request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestFile));
            File.Delete(RequestFile);
            try
            {
                Directory.CreateDirectory(request.output);
                if (request.action == "apply") Apply(request.output);
                else if (request.action == "test") BeginTest(request.output);
                else if (request.action == "profile") Level05Performance.Begin(request.output);
                else if (request.action == "optimize") Level05TerrainBake.Apply(request.output);
                else if (request.action == "compact") Level05ChunkCompaction.Apply(request.output);
                else throw new InvalidOperationException("未知第五关动作");
            }
            catch (Exception e) { File.WriteAllText(Path.Combine(request.output, request.action + "_ERROR.txt"), e.ToString()); }
            finally { busy = false; }
        }
        static HashSet<Vector3Int> Cells(Tilemap map)
        {
            var result = new HashSet<Vector3Int>();
            foreach (var p in map.cellBounds.allPositionsWithin) if (map.HasTile(p)) result.Add(p);
            return result;
        }
        static Tile[] LoadTiles(string folder, string prefix, bool hex)
        {
            var tiles = new Tile[16];
            for (int i = 0; i < 16; i++)
            {
                string stem = prefix + (hex ? i.ToString("X") : i.ToString("D2"));
                string path = Root + "/" + folder + "/" + stem;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path + ".png");
                Need(sprite != null && Mathf.Approximately(sprite.pixelsPerUnit, 1024), "瓦片未按 1024 PPU 导入：" + path);
                tiles[i] = AssetDatabase.LoadAssetAtPath<Tile>(path + ".asset");
                if (tiles[i] == null)
                {
                    tiles[i] = ScriptableObject.CreateInstance<Tile>();
                    tiles[i].name = "Level05_" + stem;
                    tiles[i].sprite = sprite;
                    tiles[i].colliderType = Tile.ColliderType.None;
                    AssetDatabase.CreateAsset(tiles[i], path + ".asset");
                }
            }
            return tiles;
        }
        static Tilemap MakeMap(string name, Transform parent, int order, Vector3 offset, Material material)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            var renderer = go.GetComponent<TilemapRenderer>();
            renderer.sortingOrder = order;
            renderer.sharedMaterial = material;
            return go.GetComponent<Tilemap>();
        }
        static void Apply(string output)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene s = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !s.IsValid() || !s.isLoaded;
            Need(opened || !s.isDirty, "第五关有未保存内容，停止铺图以保护修改。");
            if (opened) s = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Need(!All<Transform>(s).Any(t => (t.name == "Level05 Ground" || t.name == "Level05 Baked Terrain")), "第五关已经铺图，拒绝重复叠加。");
                var wall = All<Tilemap>(s).Single(t => t.name == "Walls (1)");
                var floor = All<Tilemap>(s).Single(t => t.name == "Floor");
                var group = All<WorldVisualGroup>(s).Single();
                var cells = Cells(wall);
                Need(cells.Count == 3078 && cells.Count(c => c.y > 200) > 500, "原墙格基线或上方区域不符。");
                Need(All<SceneFlowController>(s).Length == 1 && All<SceneExit>(s).Length == 0, "原流程基线不符。");
                var grid = wall.GetComponentInParent<Grid>();
                Need(grid.cellSize == new Vector3(.25f, .25f, 1), "网格尺度变化。");
                var originalComponents = All<Component>(s).Where(c => c != null && c != group && c != grid.transform && c != wall.GetComponent<TilemapRenderer>() && c != floor.GetComponent<TilemapRenderer>()).ToDictionary(c => c, c => EditorJsonUtility.ToJson(c));
                File.Copy(ScenePath, Path.Combine(output, "BeforeApply.unity"), true);
                var groundTiles = LoadTiles("Ground", "L05_ground_", false);
                var wallTiles = LoadTiles("Wall", "L05_wall_m", true);
                var material = wall.GetComponent<TilemapRenderer>().sharedMaterial;
                var ground = MakeMap("Level05 Ground", grid.transform, -10, Vector3.zero, material);
                var display = MakeMap("Level05 Walls Display", grid.transform, 0, new Vector3(-.125f, -.125f, 0), material);

                // 仅为地面绘制封住地图边界上的三个开口，不创建任何墙或 Collider。
                // 坐标来自恢复地图；入口仍完全保留可通行性，外部空白与上方隔离区不相连。
                var outline = new HashSet<Vector3Int>(cells);
                for (int x = 797; x <= 810; x++) outline.Add(new Vector3Int(x, 31, 0));
                for (int x = 817; x <= 823; x++) outline.Add(new Vector3Int(x, 238, 0));
                for (int x = 784; x <= 790; x++) outline.Add(new Vector3Int(x, -88, 0));
                var outside = new HashSet<Vector3Int>();
                var queue = new Queue<Vector3Int>();
                var start = new Vector3Int(730, -90, 0); outside.Add(start); queue.Enqueue(start);
                var directions = new[] {Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down};
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    foreach (var d in directions)
                    {
                        var n = p + d;
                        if (n.x < 730 || n.x > 892 || n.y < -90 || n.y > 302 || outline.Contains(n) || !outside.Add(n)) continue;
                        queue.Enqueue(n);
                    }
                }
                var groundCells = new HashSet<Vector3Int>(Cells(floor));
                for (int x = 732; x <= 890; x++) for (int y = -88; y <= 300; y++)
                {
                    var p = new Vector3Int(x, y, 0);
                    if (!outside.Contains(p)) groundCells.Add(p);
                }
                foreach (var p in groundCells)
                    ground.SetTile(p, groundTiles[((-p.y % 4 + 4) % 4) * 4 + (p.x % 4 + 4) % 4]);
                // 显示单元以原网格顶点为中心；四角分别读取相邻逻辑墙格，碰撞继续由旧 Tilemap 提供。
                var candidates = new HashSet<Vector3Int>();
                foreach (var p in cells) { candidates.Add(p); candidates.Add(p + Vector3Int.right); candidates.Add(p + Vector3Int.up); candidates.Add(p + Vector3Int.right + Vector3Int.up); }
                foreach (var p in candidates)
                {
                    int mask = (cells.Contains(p + Vector3Int.left) ? 1 : 0) | (cells.Contains(p) ? 2 : 0) |
                        (cells.Contains(p + Vector3Int.left + Vector3Int.down) ? 4 : 0) | (cells.Contains(p + Vector3Int.down) ? 8 : 0);
                    display.SetTile(p, wallTiles[mask]);
                }
                ground.CompressBounds(); display.CompressBounds();
                wall.GetComponent<TilemapRenderer>().enabled = false;
                floor.GetComponent<TilemapRenderer>().enabled = false;
                var serialized = new SerializedObject(group);
                var renderers = serialized.FindProperty("_renderers");
                foreach (var r in new[] { ground.GetComponent<TilemapRenderer>(), display.GetComponent<TilemapRenderer>() })
                { int index = renderers.arraySize; renderers.InsertArrayElementAtIndex(index); renderers.GetArrayElementAtIndex(index).objectReferenceValue = r; }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                foreach (var pair in originalComponents) Need(EditorJsonUtility.ToJson(pair.Key) == pair.Value, "意外修改原组件：" + pair.Key.name + " / " + pair.Key.GetType().Name);
                Need(Cells(wall).SetEquals(cells), "逻辑墙格改变。");
                Need(ground.GetComponent<Collider2D>() == null && display.GetComponent<Collider2D>() == null, "显示层不允许碰撞。");
                EditorSceneManager.MarkSceneDirty(s);
                Need(EditorSceneManager.SaveScene(s), "保存第五关失败。");
                var report = new StringBuilder();
                report.AppendLine("PASS: original gameplay components and transforms unchanged; only original floor/wall renderer enabled flags and WorldVisualGroup registration changed.");
                report.AppendLine("Walls original=" + cells.Count + "; upper=" + cells.Count(p => p.y > 200) + "; ground display=" + groundCells.Count + "; dual-grid display=" + candidates.Count);
                report.AppendLine("World grid=" + grid.transform.position + "; cell=" + grid.cellSize + "; sprite=256px/1024PPU; display offset=(-0.125,-0.125)");
                report.AppendLine("Player=" + All<PlayerController>(s).Single().transform.position + "; respawn=" + All<PlayerRespawn>(s).Single().CurrentRespawnPoint.position);
                foreach (var types in All<MonoBehaviour>(s).Where(c => c != null).GroupBy(c => c.GetType().Name).OrderBy(g => g.Key)) report.AppendLine(types.Key + "=" + types.Count());
                report.AppendLine("Final exit: 原地图未配置，待用户确认。 No region connection added.");
                File.WriteAllText(Path.Combine(output, "apply_PASS.txt"), report.ToString());
            }
            finally
            {
                if (opened && s.IsValid() && s.isLoaded) EditorSceneManager.CloseScene(s, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        static void Log(string text) { File.AppendAllText(Path.Combine(SessionState.GetString(Key + "output", ""), "PlayReport.txt"), DateTime.Now.ToString("HH:mm:ss ") + text + "\n"); }
        static void Stage(string value) { SessionState.SetString(Key + "stage", value); SessionState.SetFloat(Key + "deadline", (float)EditorApplication.timeSinceStartup + 60); SessionState.SetFloat(Key + "ready", -1); }
        static void BeginTest(string output)
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode, "已有 Play 会话，不能打断。");
            for (int i = 0; i < SceneManager.sceneCount; i++) Need(!SceneManager.GetSceneAt(i).isDirty, "已有未保存场景，暂不切换 Play。");
            SessionState.SetString(Key + "setup", JsonUtility.ToJson(new Setup { scenes = EditorSceneManager.GetSceneManagerSetup() }));
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetString(Key + "output", output);
            SessionState.SetString(Key + "error", "");
            SessionState.SetBool(Key + "background", Application.runInBackground);
            Stage("Enter");
            EditorApplication.EnterPlaymode();
        }
        static bool Ready(int level)
        {
            if (Level05EntryTransition.IsRunning || SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().path != GameSceneCatalog.GetPath((GameSceneId)level)) return false;
            float t = SessionState.GetFloat(Key + "ready", -1);
            if (t < 0) { SessionState.SetFloat(Key + "ready", Time.time + 1); return false; }
            return Time.time >= t;
        }
        static void Jump(int target, bool preserve, string nextStage)
        {
            var tester = One<PlayerSceneJumpTester>(); Need(tester.IsReady, "跳关器未就绪");
            var so = new SerializedObject(tester);
            so.FindProperty("_targetScene").intValue = target;
            so.FindProperty("_preservePlayerState").boolValue = preserve;
            so.ApplyModifiedPropertiesWithoutUndo();
            Stage(nextStage); tester.JumpToSelectedScene();
        }
        static void CheckBaseline()
        {
            var p = One<PlayerController>(); var r = One<PlayerRespawn>(); var senses = p.GetComponent<SenseController>();
            Need(p.isActiveAndEnabled && p.CanUseInput && p.GetComponent<Rigidbody2D>().simulated, "玩家未正常交接");
            Need(Vector3.Distance(p.transform.position, new Vector3(191.9f, -2.5f, 0)) < .25f && Vector3.Distance(r.CurrentRespawnPoint.position, new Vector3(191.9f, -2.5f, 0)) < .01f, "出生/重生点变化");
            Need(senses.Unlocked == (SenseKind.Vision | SenseKind.Hearing | SenseKind.Smell) && senses.Enabled == SenseKind.Vision, "无会话基准错误");
            Need(Cells(All<Tilemap>(SceneManager.GetActiveScene()).Single(t => t.name == "Walls (1)")).Count == 3078, "墙格变化");
            Need(One<SceneFlowController>().SceneId == (GameSceneId)5 && All<SceneExit>(SceneManager.GetActiveScene()).Length == 1 && One<Level05CompletionGate>() != null, "流程/出口基准改变");
            foreach (var t in All<Transform>(SceneManager.GetActiveScene())) Need(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0, "Missing Script: " + t.name);
        }
        static void Capture(string name, Vector3 position, float size, bool runtimeCamera)
        {
            Camera original = Camera.main;
            var go = new GameObject("Level05 temporary capture");
            var cam = go.AddComponent<Camera>(); cam.CopyFrom(original);
            cam.enabled = false; cam.transform.position = position; cam.transform.rotation = Quaternion.identity;
            cam.orthographic = true; cam.orthographicSize = size;
            var rt = new RenderTexture(1600, 1000, 24); rt.Create(); cam.targetTexture = rt;
            var prior = RenderTexture.active;
            try
            {
                cam.Render(); RenderTexture.active = rt;
                var texture = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0); texture.Apply();
                File.WriteAllBytes(Path.Combine(SessionState.GetString(Key + "output", ""), name + ".png"), texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
            }
            finally { RenderTexture.active = prior; cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go); }
        }
        static void TestTick()
        {
            string stage = SessionState.GetString(Key + "stage", "");
            try
            {
                if (stage == "Stop")
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<Setup>(SessionState.GetString(Key + "setup", "")).scenes);
                    SessionState.SetString(Key + "stage", ""); return;
                }
                Need(EditorApplication.timeSinceStartup < SessionState.GetFloat(Key + "deadline", 0), "验收超时：" + stage);
                string errors = SessionState.GetString(Key + "error", ""); Need(errors == "", errors);
                if (stage == "Enter")
                {
                    if (!EditorApplication.isPlaying) return;
                    Application.runInBackground = true; Stage("Baseline"); return;
                }
                Need(EditorApplication.isPlaying, "Play 意外停止");
                var scene = SceneManager.GetActiveScene();
                if (stage == "Baseline")
                {
                    if (!Ready(5)) return; CheckBaseline();
                    Log("PASS direct Play: player/spawn/camera baseline, 3078 walls, one flow, one condition-gated final exit, no Missing Script.");
                    Capture("Level05_Play_Spawn", Camera.main.transform.position, Camera.main.orthographicSize, true);
                    var wall = All<Tilemap>(scene).Single(t => t.name == "Walls (1)");
                    var lower = wall.CellToWorld(new Vector3Int(811, -28, 0)); lower.z = -10;
                    Capture("Level05_LowerArea", lower, 16, false);
                    var upper = wall.CellToWorld(new Vector3Int(824, 269, 0)); upper.z = -10;
                    Capture("Level05_UpperArea", upper, 11, false);
                    var senses = One<SenseController>(); senses.TrySetEnabled(SenseKind.Vision, false); Stage("Hidden");
                }
                else if (stage == "Hidden")
                {
                    if (!Ready(5)) return;
                    var maps = All<Renderer>(scene).Where(r => r.name.StartsWith("Level05")).ToArray();
                    Need(maps.Length >= 2 && maps.All(r => r.forceRenderingOff), "闭眼后新瓦片仍可见");
                    Need(One<PlayerController>().GetComponent<Rigidbody2D>().simulated && All<Tilemap>(scene).Single(t => t.name == "Walls (1)").GetComponent<CompositeCollider2D>().enabled, "闭眼改变模拟/碰撞");
                    Capture("Level05_Play_VisionOff", Camera.main.transform.position, Camera.main.orthographicSize, true);
                    Log("PASS vision off: both new layers hidden; original physics still active.");
                    One<SenseController>().TrySetEnabled(SenseKind.Vision, true);
                    var player = One<PlayerController>(); var collider = player.GetComponents<Collider2D>().First(c => c.enabled && !c.isTrigger);
                    Vector2 direction = Vector2.zero; var hits = new RaycastHit2D[32];
                    foreach (var candidate in new[] {Vector2.right, Vector2.left, Vector2.up, Vector2.down})
                    { int count = collider.Cast(candidate, hits, .9f); if (!hits.Take(count).Any(h => h.collider != null && !h.collider.isTrigger)) { direction = candidate; break; } }
                    Need(direction != Vector2.zero, "出生周边未找到安全移动测试方向");
                    SessionState.SetString(Key + "start", JsonUtility.ToJson(player.transform.position));
                    SessionState.SetFloat(Key + "fixed", Time.fixedTime);
                    player.enabled = false; player.GetComponent<ActorMotor2D>().BeginMoving(direction); Stage("Move");
                }
                else if (stage == "Move")
                {
                    if (Time.fixedTime - SessionState.GetFloat(Key + "fixed", 0) < .16f) return;
                    var p = One<PlayerController>(); p.GetComponent<ActorMotor2D>().Stop(); p.enabled = true;
                    float delta = Vector3.Distance(p.transform.position, JsonUtility.FromJson<Vector3>(SessionState.GetString(Key + "start", "")));
                    Need(delta > .02f, "真实 FixedUpdate 没有移动"); Log("PASS actual motor movement: " + delta);
                    Stage("Death");
                }
                else if (stage == "Death")
                {
                    var health = One<PlayerController>().GetComponent<Health>(); if (health.IsInvulnerable) return;
                    Need(health.TryApplyDamage(health.MaxHealth) && One<PlayerRespawn>().IsRespawning, "未进入实际死亡"); Stage("Respawn");
                }
                else if (stage == "Respawn")
                {
                    var p = One<PlayerController>(); var respawn = One<PlayerRespawn>(); if (respawn.IsRespawning || p.GetComponent<Health>().IsDead) return;
                    Need(Vector3.Distance(p.transform.position, respawn.CurrentRespawnPoint.position) < .25f && p.GetComponent<SenseController>().Enabled == SenseKind.None, "死亡重生/关闭感官失败");
                    Log("PASS actual lethal damage and respawn; checkpoint preserved; senses off.");
                    Jump(5, true, "Preserved");
                }
                else if (stage == "Preserved")
                {
                    if (!Ready(5)) return;
                    Need(One<SenseController>().Enabled == SenseKind.None && One<SenseController>().Unlocked == (SenseKind.Vision | SenseKind.Hearing | SenseKind.Smell), "跳关保留会话失败");
                    Log("PASS PlayerSceneJumpTester ->5 preserve snapshot (vision remains off)."); Jump(5, false, "Clean");
                }
                else if (stage == "Clean")
                {
                    if (!Ready(5)) return; CheckBaseline(); Log("PASS PlayerSceneJumpTester ->5 clear snapshot baseline."); Jump(3, false, "Third");
                }
                else if (stage == "Third")
                {
                    if (!Ready(3)) return;
                    var senses = One<SenseController>(); SessionState.SetInt(Key + "unlocked", (int)senses.Unlocked); SessionState.SetInt(Key + "enabled", (int)senses.Enabled);
                    var exits = All<SceneExit>(scene);
                    var exit = exits.Single(e => { var so = new SerializedObject(e); return !so.FindProperty("_loadNextScene").boolValue && so.FindProperty("_targetScene").intValue == 5; });
                    var trigger = exit.GetComponent<Collider2D>(); var p = One<PlayerController>(); var body = p.GetComponent<Rigidbody2D>();
                    p.GetComponent<ActorMotor2D>().Stop(); body.position = trigger.bounds.center; p.transform.position = new Vector3(body.position.x, body.position.y, p.transform.position.z); body.velocity = Vector2.zero; Physics2D.SyncTransforms();
                    Need(p.GetComponents<Collider2D>().First(c => !c.isTrigger && c.enabled).Distance(trigger).isOverlapped, "第三关入口未形成实际碰撞重叠");
                    Log("Third->5 actual SceneExit trigger overlap: " + exit.name); Stage("Arrived");
                }
                else if (stage == "Arrived")
                {
                    if (!Ready(5)) return; var senses = One<SenseController>();
                    Need((int)senses.Unlocked == SessionState.GetInt(Key + "unlocked", -1) && (int)senses.Enabled == SessionState.GetInt(Key + "enabled", -1), "第三关实际入口没有保留会话");
                    Log("PASS actual third-level branch enters fifth with exact sense snapshot; no baseline overwrite.");
                    Log("Original gameplay regression passed; final exit is now password AND charge gated. Dedicated Level05PolishChecks validates its actual trigger.");
                    Finish(true, "");
                }
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }
        static void Finish(bool success, string error)
        {
            Log(success ? "PASS requested Play checks completed." : "FAIL " + error);
            File.WriteAllText(Path.Combine(SessionState.GetString(Key + "output", ""), success ? "play_PASS.txt" : "play_ERROR.txt"), success ? "PASS" : error);
            Application.runInBackground = SessionState.GetBool(Key + "background", false);
            Stage("Stop"); EditorApplication.ExitPlaymode();
        }
    }
}



