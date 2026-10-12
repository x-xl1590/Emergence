using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
    /// <summary>只向独立第一关复制既有布局；旧五关整合场景始终作为只读迁移源。</summary>
    public static class CartoonLevel01Migration
    {
        public const string SourcePath = "Assets/Scenes/PerceptionWatcher.unity";
        public const string TargetPath = "Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity";
        public const string EmptyTargetHash = "B47C2AB97E07965AD7E1ABFFA3994F9CF8825F1FA305802E991ABBCEDC61CB2E";
        public const string AudioSkeletonHash = "EBACF47697CFA39F310E9A8E9CBDB69C0341C0D6EB85F901EBC3D7F6C06F125B";
        private static readonly string[] OpeningNames = { "Opening Suspended Diamond", "Opening Sequence", "OpeningStarted", "FlightStarted", "Breaking", "ReferenceFlightTime", "Waiting", "GameplayStarted" };

        public static void Migrate(string output, bool installCharacter)
        {
            var source = SceneManager.GetActiveScene();
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.sceneCount == 1,
                "迁移须在编辑模式且只加载一个场景。");
            Require((new FileInfo(TargetPath).Length == 7996 && Hash(TargetPath) == EmptyTargetHash) ||
                (new FileInfo(TargetPath).Length == 18769 && Hash(TargetPath) == AudioSkeletonHash),
                "独立第一关已不是确认过的空骨架；为保护并发编辑，不覆盖。已有迁移请使用 apply。");
            // 上次回滚停在确认过的空骨架；仅它未被继续编辑时，允许安全恢复来源并重试。
            if (source.path == TargetPath && !source.isDirty)
                source = EditorSceneManager.OpenScene(SourcePath, OpenSceneMode.Single);
            Require(source.path == SourcePath,
                "请打开 PerceptionWatcher 来源，或保持回滚后的第一关空骨架未编辑，再提交迁移。");
            var sourceFlows = All<SceneFlowController>(source).ToArray();
            Require(sourceFlows.Length <= 1,
                "来源存在多个 SceneFlowController，需先明确保留哪一个：" + string.Join("; ", sourceFlows.Select(flow => PathOf(flow.transform))));
            using (var audio = CartoonLevel01AudioPreservation.Capture(source))
            {
                string sourceHash = Hash(SourcePath);
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmssfff");
                Directory.CreateDirectory(output);
                File.Copy(SourcePath, Path.Combine(output, "迁移前_旧整合场景_磁盘_" + stamp + ".unity"));
                string targetBackup = Path.Combine(output, "迁移前_第一关空骨架_" + stamp + ".unity");
                File.Copy(TargetPath, targetBackup);
                // Save-as-copy 同时保留尚未保存的编辑状态，不写回旧整合场景。
                Require(EditorSceneManager.SaveScene(source, Path.Combine(output, "迁移前_旧整合场景_当前编辑_" + stamp + ".unity"), true), "当前编辑状态备份失败。");
                string geometry = Geometry(source);
                File.WriteAllText(Path.Combine(output, "迁移前_第一关布局签名.txt"), geometry);
                Prune(source, output, false, audio.HasAudio); // 先只读预检删除依赖，未通过时目标骨架也不落盘。
                bool targetWritten = false;
                try
                {
                    Require(EditorSceneManager.SaveScene(source, TargetPath, true), "复制到独立第一关失败。");
                    targetWritten = true;
                    var scene = EditorSceneManager.OpenScene(TargetPath, OpenSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                    // 显式关闭来源，保留音频临时PreviewScene；不让Single开场景路径影响其生命周期。
                    Require(EditorSceneManager.CloseScene(source, true), "关闭已完整备份的来源场景失败。");
                    Require(Hash(SourcePath) == sourceHash, "迁移源磁盘意外改变。");
                    audio.Merge(scene, output);
                    Prune(scene, output);
                    Require(Geometry(scene) == geometry, "迁移改变了首关原始占格、角色/敌人/机关坐标或碰撞尺寸。");
                    ConfigureScene(scene);
                    CartoonLevel01Validation.ValidateInventory(scene);
                    Require(EditorSceneManager.SaveScene(scene), "独立第一关保存失败。");
                    CartoonCourtyardApply.Apply(output, installCharacter);
                    Require(Hash(SourcePath) == sourceHash, "美术接入意外写入旧整合场景。");
                    File.WriteAllText(Path.Combine(output, "Migration_PASS.txt"),
                        "LEVEL01_STANDALONE_MIGRATION_PASS\n旧整合场景磁盘保持 SHA256=" + sourceHash +
                        "\n来源磁盘与当前未保存编辑状态均已备份。独立第一关保留原地图、8名注视者、玩家尺度、压板与门；新出口引用第二关 SceneExit，未执行空第二关通关测试。\n没有修改 Build Settings。\n");
                }
                catch (Exception migrationError)
                {
                    // 只回滚本次负责的第一关目标；来源磁盘及其未保存工作备份始终保留。
                    if (targetWritten)
                    {
                        try
                        {
                            var failed = SceneManager.GetActiveScene();
                            if (failed.path == TargetPath)
                            {
                                EditorSceneManager.SaveScene(failed, Path.Combine(output, "迁移失败_保留编辑现场_" + stamp + ".unity"), true);
                                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                            }
                            File.Copy(targetBackup, TargetPath, true);
                            AssetDatabase.ImportAsset(TargetPath, ImportAssetOptions.ForceSynchronousImport);
                            EditorSceneManager.OpenScene(TargetPath, OpenSceneMode.Single);
                            File.WriteAllText(Path.Combine(output, "Migration_ROLLED_BACK.txt"), "独立第一关恢复本次迁移前空骨架。旧整合场景未写回；当前编辑备份与失败现场已保留。重新打开来源场景后可重试 migrate。\n" + migrationError);
                        }
                        catch (Exception restoreError)
                        {
                            File.WriteAllText(Path.Combine(output, "Migration_RESTORE_ERROR.txt"), restoreError + "\n原迁移异常：" + migrationError + "\n空骨架备份：" + targetBackup);
                        }
                    }
                    throw;
                }
            }
        }

        private static void Prune(Scene scene, string output, bool apply = true, bool replacingSourceAudio = false)
        {
            var remove = new HashSet<GameObject>();
            var roots = scene.GetRootGameObjects();
            var world = roots.Single(g => g.name == "World");
            foreach (var root in roots)
            {
                if (root.GetComponent<Canvas>() != null || root.name == "Main Camera" || root == world) continue;
                if (OpeningNames.Contains(root.name) || Far(root.transform.position)) remove.Add(root);
            }
            // 后四关实体及预制体都在首关以东至少30世界单位；不按 UI 像素坐标删除。
            foreach (Transform child in world.transform)
                if (child.name != "Room Grid" && Far(child.position)) remove.Add(child.gameObject);
            var grid = world.transform.Find("Room Grid");
            var otherWalls = grid.Find("Walls (1)");
            if (otherWalls != null) remove.Add(otherWalls.gameObject);
            foreach (Transform child in grid)
                if (child.name != "Walls" && child.name != "Floor" && child.name != "Poolcore Level 01" && child.name != "Sunlit Courtyard Level 01" && Far(child.position)) remove.Add(child.gameObject);
            var respawn = All<PlayerRespawn>(scene).Single();
            foreach (Transform child in respawn.transform)
                if (child.name != "respawn" && Far(child.position)) remove.Add(child.gameObject);
            foreach (var transform in All<Transform>(scene))
                if (OpeningNames.Contains(transform.name) && transform.GetComponent<Canvas>() == null) remove.Add(transform.gameObject);
            // 处理嵌在低坐标组织容器内、实体实际在后关的预制体，避免遗漏怪物/NPC/箱子。
            foreach (var component in All<MonoBehaviour>(scene))
            {
                if (component == null || component.GetComponentInParent<Canvas>() != null || !Far(component.transform.position)) continue;
                if (component.transform.IsChildOf(grid.Find("Sunlit Courtyard Level 01")) || component.transform.IsChildOf(grid.Find("Poolcore Level 01"))) continue;
                var prefab = PrefabUtility.GetOutermostPrefabInstanceRoot(component.gameObject);
                if (prefab != null) remove.Add(prefab);
            }
            var components = All<MonoBehaviour>(scene).Where(c => c != null && (c is LevelFlow || c.GetType().Name == "OpeningTextCues" || c is LevelEnd)).ToArray();
            var removedObjects = new HashSet<Object>(remove.SelectMany(go => go.GetComponentsInChildren<Component>(true)).Where(component => component != null).Cast<Object>());
            foreach (var go in remove.SelectMany(go => go.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject)) removedObjects.Add(go);
            foreach (var component in components) removedObjects.Add(component);
            var dependencies = new List<string>();
            foreach (var component in All<MonoBehaviour>(scene))
            {
                if (component == null || removedObjects.Contains(component) || replacingSourceAudio && component.GetType().Name == "GameplayAudioDirector") continue;
                var property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null || !removedObjects.Contains(property.objectReferenceValue)) continue;
                    string line = PathOf(component.transform) + "/" + component.GetType().Name + "." + property.propertyPath;
                    dependencies.Add(line);
                    Require(component is WorldVisualGroup || component is PlayerRespawn && property.propertyPath.StartsWith("_enemies", StringComparison.Ordinal) || component.GetType().Name == "LevelTilemapStyleRegistry",
                        "发现尚未处理的跨区域硬引用：" + line);
                }
            }
            File.WriteAllLines(Path.Combine(output, "迁移_删除范围.txt"), remove.Where(go => go != null).Select(go => PathOf(go.transform)).OrderBy(p => p).Concat(components.Select(c => PathOf(c.transform) + " [component " + c.GetType().Name + "]")));
            File.WriteAllLines(Path.Combine(output, "迁移_清理引用.txt"), dependencies);
            if (!apply) return;
            foreach (var component in components) if (component != null) Object.DestroyImmediate(component);
            foreach (var go in remove.OrderByDescending(go => PathOf(go.transform).Count(c => c == '/')).ToArray()) if (go != null) Object.DestroyImmediate(go);
            var floor = grid.Find("Floor").GetComponent<Tilemap>();
            foreach (var cell in Cells(floor).ToArray()) if (!FirstRegion(floor.GetCellCenterWorld(cell))) floor.SetTile(cell, null);
            floor.CompressBounds();
            var enemies = All<EnemyBrain>(scene).ToArray();
            var respawnData = new SerializedObject(respawn);
            var enemyRefs = respawnData.FindProperty("_enemies"); enemyRefs.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++) enemyRefs.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
            respawnData.ApplyModifiedPropertiesWithoutUndo();
            var visualData = new SerializedObject(world.GetComponent<WorldVisualGroup>());
            var visuals = visualData.FindProperty("_renderers");
            var kept = Enumerable.Range(0, visuals.arraySize).Select(i => visuals.GetArrayElementAtIndex(i).objectReferenceValue).Where(r => r != null).Distinct().ToArray();
            visuals.arraySize = kept.Length;
            for (int i = 0; i < kept.Length; i++) visuals.GetArrayElementAtIndex(i).objectReferenceValue = kept[i];
            visualData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureScene(Scene scene)
        {
            var player = All<PlayerController>(scene).Single();
            var world = scene.GetRootGameObjects().Single(g => g.name == "World");
            player.gameObject.SetActive(true); player.enabled = true; world.SetActive(true);
            var cameraFollow = All<PlayerCameraFollow>(scene).Single();
            cameraFollow.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, cameraFollow.transform.position.z);
            // 来源可能并发新增了跳关测试器；复用其唯一流程控制器，保留 PlayerSceneJumpTester 的原引用。
            var existingFlows = All<SceneFlowController>(scene).ToArray();
            Require(existingFlows.Length <= 1, "独立第一关发现多个流程控制器，拒绝再创建。");
            var flow = existingFlows.SingleOrDefault();
            if (flow == null) flow = new GameObject("Scene Flow").AddComponent<SceneFlowController>();
            var flowObject = flow.gameObject;
            var data = new SerializedObject(flow);
            data.FindProperty("_sceneId").intValue = (int)GameSceneId.Level01SunlitCourtyard;
            data.FindProperty("_resetSessionOnAwake").boolValue = false;
            data.FindProperty("_senses").objectReferenceValue = player.GetComponent<SenseController>();
            data.FindProperty("_health").objectReferenceValue = player.GetComponent<Health>();
            data.ApplyModifiedPropertiesWithoutUndo();
            var bootstrap = All<CourtyardLevelBootstrap>(scene).SingleOrDefault();
            if (bootstrap == null) bootstrap = flowObject.AddComponent<CourtyardLevelBootstrap>();
            bootstrap.Configure(world, player, cameraFollow);
            var trigger = world.transform.Find("end1/Level End").GetComponent<BoxCollider2D>();
            Require(trigger != null && trigger.isTrigger, "原出口 Trigger 丢失。");
            var exit = trigger.GetComponent<SceneExit>() ?? trigger.gameObject.AddComponent<SceneExit>();
            var exitData = new SerializedObject(exit);
            exitData.FindProperty("_flow").objectReferenceValue = flow;
            exitData.FindProperty("_loadNextScene").boolValue = true;
            exitData.FindProperty("_targetScene").intValue = (int)GameSceneId.Level02Snowfield;
            exitData.ApplyModifiedPropertiesWithoutUndo();
            if (!scene.GetRootGameObjects().Any(g => g.name == "Level Content")) new GameObject("Level Content");
        }

        private static string Geometry(Scene scene)
        {
            string[] paths = { "World/Room Grid/Walls", "World/Room Grid/Sunlit Courtyard Level 01/00 Garden Grass", "World/Room Grid/Sunlit Courtyard Level 01/01 Garden Floor", "World/Room Grid/Poolcore Level 01/02 Shallow Water - Visual Only" };
            int[] expected = { 2647, 17888, 4114, 167 };
            var lines = new List<string>();
            for (int i = 0; i < paths.Length; i++)
            {
                var map = Find(scene, paths[i]).GetComponent<Tilemap>(); var cells = Cells(map).OrderBy(c => c.x).ThenBy(c => c.y).ToArray();
                Require(cells.Length == expected[i], "源地图占格已变，请复核：" + paths[i] + "=" + cells.Length);
                lines.Add(paths[i] + "|" + map.transform.position.ToString("R") + "|" + map.layoutGrid.cellSize.ToString("R") + "|" + string.Join(";", cells.Select(c => c.ToString())));
            }
            var actors = All<EnemyBrain>(scene).Where(c => FirstRegion(c.transform.position)).Cast<Component>()
                .Concat(All<PlayerController>(scene)).Concat(All<SensePickup>(scene).Where(c => FirstRegion(c.transform.position)))
                .Concat(All<PressurePlate>(scene).Where(c => FirstRegion(c.transform.position))).Concat(All<Door>(scene).Where(c => FirstRegion(c.transform.position)));
            foreach (var actor in actors.OrderBy(c => PathOf(c.transform)))
            {
                lines.Add(actor.GetType().Name + "|" + PathOf(actor.transform) + "|" + actor.transform.position.ToString("R") + "|" + actor.transform.lossyScale.ToString("R"));
                foreach (var collider in actor.GetComponents<Collider2D>())
                    lines.Add(collider.GetType().Name + "|" + collider.offset.ToString("R") + "|" + collider.isTrigger + "|" + (collider is CircleCollider2D circle ? circle.radius.ToString("R") : collider is BoxCollider2D box ? box.size.ToString("R") : ""));
            }
            var exit = Find(scene, "World/end1/Level End").GetComponent<BoxCollider2D>();
            lines.Add("Exit|" + exit.transform.position.ToString("R") + "|" + exit.size.ToString("R") + "|" + exit.offset.ToString("R") + "|" + exit.isTrigger);
            return string.Join("\n", lines);
        }
        internal static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true));
        internal static Transform Find(Scene scene, string path) { var parts = path.Split('/'); var root = scene.GetRootGameObjects().Single(go => go.name == parts[0]).transform; return parts.Length == 1 ? root : root.Find(string.Join("/", parts.Skip(1))); }
        internal static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        private static IEnumerable<Vector3Int> Cells(Tilemap map) { foreach (var c in map.cellBounds.allPositionsWithin) if (map.HasTile(c)) yield return c; }
        private static bool Far(Vector3 p) => p.x > 30f || p.x < -30f || p.y > 30f || p.y < -30f;
        private static bool FirstRegion(Vector3 p) => p.x > -13f && p.x < 14f && p.y > -25f && p.y < 22f;
        internal static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
