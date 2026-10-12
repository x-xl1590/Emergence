using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Perception.AI;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>保护正式玩法接线，并在临时 Play 中走真实拾取、视觉、压力板和出口流程。</summary>
    [InitializeOnLoad]
    public static class CartoonLevel01Validation
    {
        private const string MainPath = CartoonLevel01Migration.TargetPath;
        private const string ArtPath = "World/Room Grid/Sunlit Courtyard Level 01";
        private const string OldArtPath = "World/Room Grid/Poolcore Level 01";
        private const string Key = "CartoonLevel01Validation.";
        [Serializable] private sealed class Job { public string action = "validate-playable"; public string outputPath = ""; }
        [Serializable] private sealed class CurveData { public AnimationCurve curve; }
        private static string Phase { get => SessionState.GetString(Key + "Phase", ""); set => SessionState.SetString(Key + "Phase", value); }
        private static string Output => SessionState.GetString(Key + "Output", "");

        static CartoonLevel01Validation() { EditorApplication.update += Poll; }

        // 供外观安装器在同一份已加载主场景变更前后调用。只放行纯美术数据的明确例外。
        public static string CaptureGameplaySnapshot(Scene scene)
            => CaptureGameplaySnapshot(scene, false);

        internal static string CaptureGameplaySnapshot(Scene scene, bool omitWaterPropRuntime)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MainPath)
                throw new InvalidOperationException("玩法签名要求已加载的正式主场景。");
            var ids = new Dictionary<int, string>();
            Func<Object, string> identity = item =>
            {
                if (item == null) return "null";
                int key = item.GetInstanceID();
                if (!ids.TryGetValue(key, out string id)) ids.Add(key, id = StableIdentity(item));
                return id;
            };
            var text = new StringBuilder();
            var poses = new HashSet<Transform>();
            var components = All<Component>(scene).Where(component => component != null && !AtOrBelow(component.transform, ArtPath) &&
                !(omitWaterPropRuntime && IsWaterPropRuntime(component)) &&
                (component is MonoBehaviour || component is Collider2D || component is Rigidbody2D || component is Grid ||
                 component is Tilemap && component.name != "02 Shallow Water - Visual Only" || component is Renderer && !AtOrBelow(component.transform, OldArtPath)))
                .OrderBy(component => identity(component), StringComparer.Ordinal).ToArray();
            foreach (var component in components)
            {
                AddPose(component.transform, poses);
                string owner = identity(component) + "|" + component.GetType().FullName + "|" + PathOf(component.transform);
                var iterator = new SerializedObject(component).GetIterator();
                bool enterChildren = true;
                while (iterator.Next(enterChildren))
                {
                    enterChildren = true;
                    if (component is WorldVisualGroup && iterator.propertyPath == "_renderers") { enterChildren = false; continue; }
                    // 引用只比较对象身份；m_FileID/m_PathID 是重载时变化的内部句柄，不是玩法接线。
                    if (iterator.propertyType == SerializedPropertyType.ObjectReference || iterator.propertyType == SerializedPropertyType.ExposedReference)
                        enterChildren = false;
                    if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue != null)
                    {
                        Object reference = iterator.objectReferenceValue;
                        Transform transform = reference is GameObject go ? go.transform : (reference as Component)?.transform;
                        if (transform != null && transform.gameObject.scene == scene && !AtOrBelow(transform, ArtPath)) AddPose(transform, poses);
                    }
                    text.Append(owner).Append('|').Append(iterator.propertyPath).Append('|').Append(iterator.propertyType).Append('|')
                        .Append(PropertyValue(iterator, identity)).Append('\n');
                }
            }
            if (omitWaterPropRuntime)
                foreach (var prop in All<Transform>(scene).Where(IsWaterPropTransform)) AddPose(prop, poses);
            // CanvasScaler 会随 GameView 尺寸重算 RectTransform 的派生位置与缩放；UI 组件配置及引用仍逐项校验。
            foreach (var transform in poses.Where(transform => !(transform is RectTransform) && (!omitWaterPropRuntime || !IsWaterPropTransform(transform)))
                .OrderBy(transform => identity(transform), StringComparer.Ordinal))
            {
                text.Append(identity(transform)).Append("|POSE|").Append(PathOf(transform)).Append('|')
                    .Append(identity(transform.parent)).Append('|').Append(transform.localPosition.ToString("R")).Append('|')
                    .Append(transform.localRotation.ToString("R")).Append('|').Append(transform.localScale.ToString("R")).Append('|')
                    .Append(transform.gameObject.activeSelf).Append('|').Append(transform.gameObject.layer).Append('|').Append(transform.gameObject.tag).Append('\n');
            }
            text.Append("INVENTORY|").Append(Inventory(scene)).Append('\n');
            return text.ToString();
        }

        public static void AssertGameplayUnchanged(string before, string after)
        {
            if (string.Equals(before, after, StringComparison.Ordinal)) return;
            string[] left = (before ?? "").Split('\n'), right = (after ?? "").Split('\n');
            int line = 0;
            while (line < Math.Min(left.Length, right.Length) && left[line] == right[line]) line++;
            throw new InvalidOperationException("玩法接线或布局发生变化；首个差异行 " + (line + 1) + "\n原：" +
                (line < left.Length ? left[line] : "<结束>") + "\n现：" + (line < right.Length ? right[line] : "<结束>"));
        }

        private static string PropertyValue(SerializedProperty property, Func<Object, string> identity)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference: return identity(property.objectReferenceValue);
                case SerializedPropertyType.Integer: return property.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Enum: case SerializedPropertyType.LayerMask: case SerializedPropertyType.ArraySize:
                case SerializedPropertyType.Character: return property.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Float: return property.doubleValue.ToString("R", CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean: return property.boolValue ? "1" : "0";
                case SerializedPropertyType.String: return JsonUtility.ToJson(new StringValue { value = property.stringValue });
                case SerializedPropertyType.Color: return property.colorValue.ToString("R");
                case SerializedPropertyType.Vector2: return property.vector2Value.ToString("R");
                case SerializedPropertyType.Vector3: return property.vector3Value.ToString("R");
                case SerializedPropertyType.Vector4: return property.vector4Value.ToString("R");
                case SerializedPropertyType.Quaternion: return property.quaternionValue.ToString("R");
                case SerializedPropertyType.Rect: return property.rectValue.ToString("R");
                case SerializedPropertyType.Bounds: return property.boundsValue.ToString("R");
                case SerializedPropertyType.Vector2Int: return property.vector2IntValue.ToString();
                case SerializedPropertyType.Vector3Int: return property.vector3IntValue.ToString();
                case SerializedPropertyType.RectInt: return property.rectIntValue.ToString();
                case SerializedPropertyType.BoundsInt: return property.boundsIntValue.ToString();
                case SerializedPropertyType.AnimationCurve: return JsonUtility.ToJson(new CurveData { curve = property.animationCurveValue });
                case SerializedPropertyType.ExposedReference: return identity(property.exposedReferenceValue);
                case SerializedPropertyType.ManagedReference: return property.managedReferenceFullTypename;
                default: return property.type;
            }
        }
        [Serializable] private sealed class StringValue { public string value; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (Phase.Length == 0)
                {
                    string request = Path.GetFullPath(".CartoonLevel01ValidationRequest.json");
                    if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                    if (job == null || job.action != "validate-playable" && job.action != "play" && job.action != "preview-visible")
                        throw new InvalidOperationException("未知庭院正式试玩作业。");
                    SessionState.SetString(Key + "Output", Path.GetFullPath(job.outputPath));
                    Directory.CreateDirectory(Output);
                    File.Delete(request);
                    var scene = SceneManager.GetActiveScene();
                    if (SceneManager.sceneCount != 1 || scene.path != MainPath) throw new InvalidOperationException("请仅载入独立第一关场景。");
                    ValidateInventory(scene);
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
                    File.Copy(MainPath, Path.Combine(Output, "验收前_磁盘_" + stamp + ".unity"));
                    if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(Output, "验收前_未保存_" + stamp + ".unity"), true)) throw new IOException("未保存场景备份失败。");
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存正式场景失败。");
                    string snapshot = CaptureGameplaySnapshot(scene);
                    File.WriteAllText(Path.Combine(Output, "GameplaySnapshot_运行前.txt"), snapshot);
                    SessionState.SetString(Key + "Snapshot", snapshot);
                    SessionState.SetString(Key + "SceneHash", Hash(File.ReadAllBytes(MainPath)));
                    SessionState.SetString(Key + "Action", job.action);
                    SessionState.SetString(Key + "Error", "");
                    SessionState.SetString(Key + "Report", "STANDALONE_LEVEL01_RUNTIME_PASS\n" + Inventory(scene) + "\n");
                    var editorPlayer = RequirePlayer();
                    SessionState.SetFloat(Key + "SpawnX", editorPlayer.transform.position.x);
                    SessionState.SetFloat(Key + "SpawnY", editorPlayer.transform.position.y);
                    SessionState.SetInt(Key + "InitialUnlocked", new SerializedObject(editorPlayer.GetComponent<SenseController>()).FindProperty("_initialUnlocked").intValue);
                    SessionState.SetInt(Key + "InitialEnabled", new SerializedObject(editorPlayer.GetComponent<SenseController>()).FindProperty("_initialEnabled").intValue);
                    SessionState.SetString(Key + "Pickup", PathOf(VisionPickup(scene).transform));
                    SessionState.SetString(Key + "Plate", PathOf(FirstPlate(scene).transform));
                    SessionState.SetString(Key + "Exit", PathOf(FirstExit(scene).transform));
                    SessionState.SetBool(Key + "BackgroundCaptured", false);
                    SessionState.SetString(Key + "Started", DateTime.UtcNow.Ticks.ToString());
                    SetPhase("entering");
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Phase == "exiting")
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode) Finish();
                    return;
                }
                // 原演出需由玩家四次挣脱后飞行 52 秒；互动试玩不以验收时限打断演出。
                string actionNow = SessionState.GetString(Key + "Action", "");
                if (actionNow != "play" && actionNow != "preview-visible" && WallElapsed() > 180d)
                    throw new TimeoutException("正式玩法验收超过 180 秒（含原开场）。");
                if (!EditorApplication.isPlaying)
                {
                    if (Phase == "entering" || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    throw new InvalidOperationException("验收 Play 被提前结束。");
                }
                if (Phase == "entering")
                {
                    SessionState.SetBool(Key + "OldBackground", Application.runInBackground);
                    SessionState.SetBool(Key + "BackgroundCaptured", true);
                    Application.runInBackground = true;
                    SetPhase("flow");
                    return;
                }
                var sceneNow = SceneManager.GetActiveScene();
                var bootstrap = All<CourtyardLevelBootstrap>(sceneNow).Single();
                var openingFlow = All<LevelFlow>(sceneNow).SingleOrDefault();
                if (Phase == "flow")
                {
                    if (openingFlow != null ? openingFlow.CurrentPhase != LevelFlow.Phase.Playing : !bootstrap.IsReady) return;
                    var playerNow = RequirePlayer();
                    var sensesNow = playerNow.GetComponent<SenseController>();
                    Check((int)sensesNow.Unlocked == SessionState.GetInt(Key + "InitialUnlocked", 0) &&
                        (int)sensesNow.Enabled == SessionState.GetInt(Key + "InitialEnabled", 0), "独立关卡启动沿用原始感官配置，没有提前解锁。");
                    string previewAction = SessionState.GetString(Key + "Action", "");
                    if (previewAction == "play" || previewAction == "preview-visible")
                    {
                        bool visiblePreview = previewAction == "preview-visible";
                        if (visiblePreview)
                        {
                            // 只改变本次 Play 的运行状态；保存的初始无感配置不变。
                            sensesNow.Unlock(SenseKind.Vision);
                            sensesNow.TrySetEnabled(SenseKind.Vision, true);
                            Check(sensesNow.IsEnabled(SenseKind.Vision), "美术预览已通过原感官 API 开启视觉。");
                        }
                        Check(Hash(File.ReadAllBytes(MainPath)) == SessionState.GetString(Key + "SceneHash", ""), "进入试玩未改变正式场景磁盘 Hash。");
                        RestoreBackground();
                        string ready = visiblePreview ? "VISIBLE_COURTYARD_PREVIEW_READY\n真实主角、WASD、原墙碰撞、机关和四帧瓦片动画已进入正式Play；本次运行临时开启视觉。\n保存的初始无视觉配置与场景磁盘Hash保持不变；退出Play恢复保存的感官初始配置。\n" : "正式庭院试玩已就绪；独立关卡正常启动，保留原感官与出生点；退出 Play 恢复编辑期配置。\n";
                        File.WriteAllText(Path.Combine(Output, visiblePreview ? "Preview_READY.txt" : "Interactive_READY.txt"), ready);
                        Phase = "";
                        CloseOwnToolWindows();
                        var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                        if (gameView != null)
                        {
                            var window = EditorWindow.GetWindow(gameView);
                            window.Show();
                            window.Focus();
                        }
                        return;
                    }
                    playerNow.GetComponent<PlayerInputReader>().enabled = false;
                    playerNow.GetComponent<ActorMotor2D>().Stop();
                    var circle = playerNow.GetComponent<CircleCollider2D>();
                    var wallCollider = Find(sceneNow, "World/Room Grid/Walls").GetComponent<CompositeCollider2D>();
                    var hits = new RaycastHit2D[32];
                    int count = circle.Cast(Vector2.up, hits, 2f);
                    var hit = hits.Take(count).Where(item => item.collider == wallCollider).OrderBy(item => item.distance).FirstOrDefault();
                    Check(hit.collider != null && hit.distance > 0.25f && hit.distance < 1.5f, "出生点正上方存在可验证的原墙碰撞，且有安全移动距离。");
                    var body = playerNow.GetComponent<Rigidbody2D>();
                    SessionState.SetFloat(Key + "MoveX", body.position.x);
                    SessionState.SetFloat(Key + "MoveY", body.position.y);
                    SessionState.SetFloat(Key + "WallDistance", hit.distance);
                    SessionState.SetFloat(Key + "MoveDuration", hit.distance / playerNow.GetComponent<ActorMotor2D>().MoveSpeed + 0.25f);
                    // Controller.Update 会覆盖移动意图，先临时交出控制；保留原电机和刚体求解。
                    playerNow.enabled = false;
                    playerNow.GetComponent<ActorMotor2D>().BeginMoving(Vector2.up);
                    SetPhase("move-wall");
                    return;
                }
                var player = RequirePlayer();
                var senses = player.GetComponent<SenseController>();
                var respawn = All<PlayerRespawn>(sceneNow).Single();
                Check(!respawn.IsRespawning && !player.GetComponent<Health>().IsDead, "验收玩家没有死亡或进入重生。");
                if (Phase == "move-wall" && SimElapsed() >= SessionState.GetFloat(Key + "MoveDuration", 1f))
                {
                    var body = player.GetComponent<Rigidbody2D>();
                    float moved = body.position.y - SessionState.GetFloat(Key + "MoveY", 0f);
                    float expected = SessionState.GetFloat(Key + "WallDistance", 0f);
                    Check(moved > 0.1f && Mathf.Abs(moved - expected) < 0.08f && Mathf.Abs(body.position.x - SessionState.GetFloat(Key + "MoveX", 0f)) < 0.05f,
                        "原 ActorMotor2D 实际推进玩家，并在原墙碰撞前停止。");
                    SessionState.SetFloat(Key + "ContactY", body.position.y);
                    SetPhase("wall-hold");
                    return;
                }
                if (Phase == "wall-hold" && SimElapsed() >= 0.2d)
                {
                    Check(Mathf.Abs(player.GetComponent<Rigidbody2D>().position.y - SessionState.GetFloat(Key + "ContactY", 0f)) < 0.015f,
                        "持续朝墙输入时物理接触稳定，没有穿墙。");
                    Check(player.GetComponent<CircleCollider2D>().Distance(Find(sceneNow, "World/Room Grid/Walls").GetComponent<CompositeCollider2D>()).distance <= 0.03f, "真实玩家与首墙存在接触。");
                    player.GetComponent<ActorMotor2D>().Stop();
                    player.enabled = true;
                    Append("原电机与刚体真实向出生点上方移动，抵达原墙后持续推进仍稳定阻挡（未注入键盘事件）。");
                    CheckCourtyardPickupMarker(false);
                    var pickup = Runtime<SensePickup>("Pickup");
                    var trigger = pickup.GetComponentsInChildren<Collider2D>(true).First(collider => collider.isTrigger && collider.enabled);
                    MoveViaRespawn(trigger.bounds.center);
                    SetPhase("pickup");
                    return;
                }
                if (Phase == "pickup")
                {
                    if (Runtime<SensePickup>("Pickup").gameObject.activeSelf || !senses.IsUnlocked(SenseKind.Vision) || !senses.IsEnabled(SenseKind.Vision) ||
                        All<SenseUnlockFlow>(sceneNow).Any(unlock => unlock.IsPresenting) || Time.timeScale <= 0f) return;
                    var markerBridge = All<CartoonCourtyardMechanismVisual>(sceneNow).SingleOrDefault();
                    if (markerBridge != null && markerBridge.PickupMarker.gameObject.activeInHierarchy) return;
                    CheckCourtyardPickupMarker(true);
                    Append("真实玩家进入原 Vision Pickup Trigger，完成原解锁演出并自动开启视觉。");
                    CheckVisibility(false);
                    Capture("01_正式庭院_下庭.png", new Vector3(-1.3f, -6.4f, -10f), 7f);
                    Check(senses.TrySetEnabled(SenseKind.Vision, false), "能关闭已获得视觉。");
                    CheckVisibility(true);
                    CheckWalls();
                    Capture("02_正式庭院_闭眼.png", new Vector3(-1.3f, -6.4f, -10f), 7f);
                    Check(senses.TrySetEnabled(SenseKind.Vision, true), "能重新开启视觉。");
                    CheckVisibility(false);
                    Capture("03_正式庭院_上厅.png", new Vector3(3f, 13.3f, -10f), 7f);
                    Append("新庭院渲染层随视觉开关隐藏/显示；原墙体碰撞始终保留。");
                    var plate = Runtime<PressurePlate>("Plate");
                    MoveViaRespawn(plate.GetComponent<BoxCollider2D>().bounds.center);
                    SetPhase("plate");
                    return;
                }
                if (Phase == "plate" && SimElapsed() >= 0.2d)
                {
                    var plate = Runtime<PressurePlate>("Plate");
                    var door = PlateDoor(plate);
                    Check(plate.IsPressed && door.IsOpen && !DoorBlocker(door).enabled, "真实踩板使原门打开并关闭实体阻挡。");
                    Append("真实玩家压下原压力板，原 Door 信号链打开门与碰撞体。");
                    MoveViaRespawn(new Vector2(SessionState.GetFloat(Key + "SpawnX", 0f), SessionState.GetFloat(Key + "SpawnY", 0f)));
                    SetPhase("release");
                    return;
                }
                if (Phase == "release" && SimElapsed() >= 0.2d)
                {
                    var plate = Runtime<PressurePlate>("Plate");
                    var door = PlateDoor(plate);
                    Check(!plate.IsPressed && !door.IsOpen && DoorBlocker(door).enabled, "离开压力板后原门重新阻挡。");
                    Append("离板且门洞无占用时原门重新关闭。");
                    ValidateExit(sceneNow);
                    Append("独立 SceneExit 引用、触发区域和第二关路由配置通过；此验收不加载下一关。");
                    End("");
                }
            }
            catch (Exception exception)
            {
                string error = exception + "\nphase=" + Phase + ", time=" + Time.timeAsDouble + ", fixedTime=" + Time.fixedTimeAsDouble + ", frame=" + Time.frameCount + ", timeScale=" + Time.timeScale;
                Debug.LogException(exception);
                if (Phase.Length != 0 && Phase != "exiting") End(error);
                else { if (Output.Length != 0) File.WriteAllText(Path.Combine(Output, "Validation_ERROR.txt"), error); Phase = ""; }
            }
        }

        private static void Finish()
        {
            string error = SessionState.GetString(Key + "Error", "");
            try
            {
                Check(Hash(File.ReadAllBytes(MainPath)) == SessionState.GetString(Key + "SceneHash", ""), "Play 未写入正式场景磁盘。");
                AssertGameplayUnchanged(SessionState.GetString(Key + "Snapshot", ""), CaptureGameplaySnapshot(SceneManager.GetActiveScene()));
            }
            catch (Exception exception) { error += "\n" + exception; }
            File.WriteAllText(Path.Combine(Output, error.Length == 0 ? "Validation_PASS.txt" : "Validation_ERROR.txt"), error.Length == 0 ?
                SessionState.GetString(Key + "Report", "") + "退出工具启动的 Play；正式场景磁盘 Hash、玩法签名、原出生点、感官初始值全部恢复。\n" : error);
            Phase = "";
        }

        private static void End(string error)
        {
            try { if (EditorApplication.isPlaying) RequirePlayer().GetComponent<ActorMotor2D>().Stop(); } catch { }
            RestoreBackground();
            SessionState.SetString(Key + "Error", error);
            SetPhase("exiting");
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }
        private static void RestoreBackground()
        {
            if (!SessionState.GetBool(Key + "BackgroundCaptured", false)) return;
            if (EditorApplication.isPlaying) Application.runInBackground = SessionState.GetBool(Key + "OldBackground", false);
            SessionState.SetBool(Key + "BackgroundCaptured", false);
        }

        public static void ValidateInventory(Scene scene)
        {
            Check(All<PlayerController>(scene).Count() == 1, "正式玩家恰有一个。");
            Check(All<EnemyBrain>(scene).Count(enemy => InFirstLevel(enemy.transform.position) && enemy.GetComponent<DarknessWatcher>() == null) == 8, "第一关八个普通敌人保留。");
            var player = All<PlayerController>(scene).Single();
            Check(player.GetComponent<Rigidbody2D>() != null && player.GetComponent<SenseController>() != null && player.GetComponent<Health>() != null, "正式玩家移动、感官和生命组件保留。");
            VisionPickup(scene);
            var plate = FirstPlate(scene);
            Check(PlateDoor(plate) != null && DoorBlocker(PlateDoor(plate)) != null, "第一关压力板与原 Door/阻挡引用保留。");
            Check(All<LevelEnd>(scene).Count() == 0, "独立第一关没有旧跨区域出口组件。");
            var openingFlow = All<LevelFlow>(scene).ToArray();
            var bootstraps = All<CourtyardLevelBootstrap>(scene).ToArray();
            if (openingFlow.Length == 1)
            {
                Check(openingFlow[0].enabled && All<OpeningSequenceController>(scene).Count() == 1 &&
                    All<OpeningTextCues>(scene).Count() == 1, "第一关原演出与字幕已接回。");
                Check(bootstraps.All(bootstrap => !bootstrap.enabled), "直接开局启动器已停用，不抢原演出的控制权。");
            }
            else Check(openingFlow.Length == 0 && bootstraps.Length == 1 && bootstraps[0].enabled, "独立第一关启动器唯一。");
            ValidateExit(scene);
            CheckWalls(scene);
        }
        private static void ValidateExit(Scene scene)
        {
            var flow = All<SceneFlowController>(scene).Single();
            Check(flow.SceneId == GameSceneId.Level01SunlitCourtyard, "流程控制器标识为第一关。");
            var exit = All<SceneExit>(scene).Single();
            var data = new SerializedObject(exit);
            Check(data.FindProperty("_flow").objectReferenceValue == flow && data.FindProperty("_loadNextScene").boolValue,
                "唯一出口连接本关流程控制器，并按正式顺序切换。");
            Check(GameSceneCatalog.TryGetNext(flow.SceneId, out var next) && next == GameSceneId.Level02Snowfield,
                "第一关出口路由到第二关雪地。");
            string nextPath = GameSceneCatalog.GetPath(next);
            Check(EditorBuildSettings.scenes.Any(entry => entry.enabled && entry.path == nextPath), "第二关已加入启用的 Build Settings。");
            var trigger = exit.GetComponent<BoxCollider2D>();
            Check(exit.enabled && exit.gameObject.activeInHierarchy && trigger != null && trigger.enabled && trigger.isTrigger,
                "出口触发器已启用并保留 Trigger 属性。");
        }
        private static string Inventory(Scene scene) => "Player=" + All<PlayerController>(scene).Count() + ";Enemy01=" +
            All<EnemyBrain>(scene).Count(enemy => InFirstLevel(enemy.transform.position) && enemy.GetComponent<DarknessWatcher>() == null) +
            ";Pickups=" + All<SensePickup>(scene).Count() + ";Plates=" + All<PressurePlate>(scene).Count() + ";Doors=" + All<Door>(scene).Count() + ";Exits=" + All<SceneExit>(scene).Count();
        private static SensePickup VisionPickup(Scene scene) => All<SensePickup>(scene).Where(pickup => InFirstLevel(pickup.transform.position) &&
            new SerializedObject(pickup).FindProperty("_sense").intValue == (int)SenseKind.Vision).OrderBy(pickup => Vector2.Distance(pickup.transform.position, new Vector2(-2.1f, -5.88f))).First();
        private static PressurePlate FirstPlate(Scene scene) => All<PressurePlate>(scene).Where(plate => InFirstLevel(plate.transform.position) && PlateDoor(plate) != null)
            .OrderBy(plate => Vector2.Distance(plate.transform.position, new Vector2(6.45f, 16.47f))).First();
        private static SceneExit FirstExit(Scene scene) => All<SceneExit>(scene).Where(exit => InFirstLevel(exit.transform.position))
            .OrderBy(exit => Vector2.Distance(exit.transform.position, new Vector2(10.3f, 18.82f))).First();
        private static Door PlateDoor(PressurePlate plate) => (Door)new SerializedObject(plate).FindProperty("_door").objectReferenceValue;
        private static Collider2D DoorBlocker(Door door) => (Collider2D)new SerializedObject(door).FindProperty("_blocker").objectReferenceValue;
        private static bool InFirstLevel(Vector3 point) => point.x > -12f && point.x < 13f && point.y > -25f && point.y < 20f;
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        private static PlayerController RequirePlayer() => All<PlayerController>(SceneManager.GetActiveScene()).Single();
        private static T Runtime<T>(string field) where T : Component => Find(SceneManager.GetActiveScene(), SessionState.GetString(Key + field, "")).GetComponent<T>();

        private static void MoveViaRespawn(Vector2 point)
        {
            var player = RequirePlayer();
            player.GetComponent<ActorMotor2D>().Stop();
            Check(All<PlayerRespawn>(SceneManager.GetActiveScene()).Single().TryRelocate(player, point), "原 PlayerRespawn API 接受临时验收位移。");
        }
        private static void CheckVisibility(bool hidden)
        {
            var art = Find(SceneManager.GetActiveScene(), ArtPath);
            var necessaryMarkers = new HashSet<Renderer>(All<CartoonCourtyardMechanismVisual>(SceneManager.GetActiveScene()).Select(visual => (Renderer)visual.PickupMarker).Where(marker => marker != null));
            var renderers = art.GetComponentsInChildren<Renderer>(true).Where(renderer => !necessaryMarkers.Contains(renderer)).ToArray();
            Check(renderers.Length > 0 && renderers.All(renderer => renderer.forceRenderingOff == hidden), "新庭院图层遵循真实视觉状态。");
        }
        private static void CheckCourtyardPickupMarker(bool collected)
        {
            var bridge = All<CartoonCourtyardMechanismVisual>(SceneManager.GetActiveScene()).SingleOrDefault();
            if (bridge == null) return;
            Check(bridge.PickupSource == VisionPickup(SceneManager.GetActiveScene()) && bridge.PickupMarker != null,
                "必要标记例外只引用第一关原 Vision Pickup 与它的新晶体。");
            Check(bridge.PickupSource.gameObject.activeInHierarchy == !collected && bridge.PickupMarker.gameObject.activeInHierarchy == !collected,
                collected ? "收集后原拾取与新晶体一起隐藏。" : "收集前必要晶体保持激活。");
            if (!collected) Check(bridge.PickupMarker.enabled && !bridge.PickupMarker.forceRenderingOff,
                "未取得视觉时仍能看到必要的晶体拾取标记。");
        }
        private static void CheckWalls() => CheckWalls(SceneManager.GetActiveScene());
        private static void CheckWalls(Scene scene)
        {
            var walls = Find(scene, "World/Room Grid/Walls");
            Check(walls.GetComponent<CompositeCollider2D>() != null && walls.GetComponent<CompositeCollider2D>().enabled &&
                walls.GetComponent<TilemapCollider2D>() != null && walls.GetComponent<TilemapCollider2D>().enabled, "原 Walls Tilemap/Composite 碰撞保留。");
        }
        private static Transform Find(Scene scene, string path)
        {
            string[] parts = path.Split('/');
            var root = scene.GetRootGameObjects().Single(item => item.name == parts[0]).transform;
            return parts.Length == 1 ? root : root.Find(string.Join("/", parts.Skip(1))) ?? throw new InvalidOperationException("找不到场景物体：" + path);
        }
        private static string PathOf(Transform transform) => transform.parent == null ? transform.name : PathOf(transform.parent) + "/" + transform.name;
        private static string StableIdentity(Object item)
        {
            var global = GlobalObjectId.GetGlobalObjectIdSlow(item);
            if (global.identifierType != 0) return global.ToString();
            // ExecuteAlways 开场表现会在域重载后重新生成 DontSave 对象，以稳定的场景角色识别。
            if (item is GameObject gameObject)
                return "generated-go|" + gameObject.scene.path + "|" + StableGeneratedPath(gameObject.transform);
            if (item is Component component)
            {
                var peers = component.gameObject.GetComponents(component.GetType());
                int index = Array.IndexOf(peers, component);
                return "generated-component|" + component.gameObject.scene.path + "|" + StableGeneratedPath(component.transform) + "|" + component.GetType().FullName + "|" + index;
            }
            if (item is Material material)
                return "generated-material|" + material.name + "|shader=" + (material.shader == null ? "null" : GlobalObjectId.GetGlobalObjectIdSlow(material.shader).ToString() + "|" + material.shader.name);
            return "generated-object|" + item.GetType().FullName + "|" + item.name;
        }
        private static string StableGeneratedPath(Transform transform)
        {
            var siblings = transform.parent == null ? transform.gameObject.scene.GetRootGameObjects().Select(go => go.transform) : transform.parent.Cast<Transform>();
            var sameName = siblings.Where(sibling => sibling.name == transform.name).ToArray();
            string segment = JsonUtility.ToJson(new StringValue { value = transform.name }) + "[" + Array.IndexOf(sameName, transform) + "]";
            return transform.parent == null ? segment : StableGeneratedPath(transform.parent) + "/" + segment;
        }
        private static void CloseOwnToolWindows()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>().Where(window =>
                window.GetType().FullName == "Perception.Editor.SunlitCourtyardBuilder" || window.GetType().FullName == "Perception.Editor.SunlitPlayableLevel01").ToArray())
                window.Close();
        }
        private static bool AtOrBelow(Transform transform, string path) { string actual = PathOf(transform); return actual == path || actual.StartsWith(path + "/", StringComparison.Ordinal); }
        // 外置水景调整时仅放行两件原装饰的临时物理组件与位置；物件删除后不要求仍能找到它们。
        private static bool IsWaterPropTransform(Transform transform) =>
            (transform.name == "07 Duck - Decoration" || transform.name == "06 Ring - Decoration") && AtOrBelow(transform, OldArtPath);
        private static bool IsWaterPropRuntime(Component component) => IsWaterPropTransform(component.transform) &&
            (component is Rigidbody2D || component is CircleCollider2D || component is FloatingWaterProp || component is WaterPropSplash);
        private static void AddPose(Transform transform, HashSet<Transform> poses) { for (var current = transform; current != null; current = current.parent) poses.Add(current); }
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Append(string line) => SessionState.SetString(Key + "Report", SessionState.GetString(Key + "Report", "") + line + "\n");
        private static void SetPhase(string phase) { Phase = phase; SessionState.SetString(Key + "SimStarted", Time.timeAsDouble.ToString("R", CultureInfo.InvariantCulture)); }
        private static double SimElapsed() => Time.timeAsDouble - double.Parse(SessionState.GetString(Key + "SimStarted", Time.timeAsDouble.ToString("R", CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
        private static double WallElapsed() => (DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Key + "Started", DateTime.UtcNow.Ticks.ToString()))) / (double)TimeSpan.TicksPerSecond;
        private static string Hash(byte[] data) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", ""); }

        private static void Capture(string name, Vector3 position, float size)
        {
            var camera = Camera.main;
            Check(camera != null, "正式主摄像机保留。");
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Vector3 previousPosition = camera.transform.position;
            Quaternion previousRotation = camera.transform.rotation;
            float previousSize = camera.orthographicSize, previousAspect = camera.aspect;
            var target = new RenderTexture(1600, 1100, 24);
            var pixels = new Texture2D(1600, 1100, TextureFormat.RGB24, false);
            try
            {
                camera.transform.SetPositionAndRotation(position, Quaternion.identity);
                camera.orthographicSize = size;
                camera.aspect = 1600f / 1100f;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1600, 1100), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(Output, name), pixels.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                camera.orthographicSize = previousSize;
                camera.aspect = previousAspect;
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
