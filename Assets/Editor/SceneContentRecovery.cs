using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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

namespace Perception.Editor
{
    /// <summary>将旧整合场景中的原始关卡内容恢复到独立场景，所有写入先备份。</summary>
    [InitializeOnLoad]
    public static class SceneContentRecovery
    {
        private const string SourcePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string RequestPath = "SceneContentRecovery.request.json";
        [Serializable] private sealed class Request { public string action; public string outputPath; }
        private static bool _busy;
        private static double _nextPoll;
        private static readonly string[] InfrastructureRoots =
        {
            "World", "Level Flow", "Player", "Main Camera", "Sound Field", "Player Scent Trail",
            "Sense Unlock Presentation", "Screen Text", "Sense HUD", "UI EventSystem",
            "Level Tilemap Styles", "Respawn Eye Opening", "Audio Manager"
        };

        static SceneContentRecovery() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (_busy || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(RequestPath)) return;
            var request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath));
            File.Move(RequestPath, RequestPath + ".running");
            _busy = true;
            try
            {
                Directory.CreateDirectory(request.outputPath);
                if (request.action == "inspect") Inspect(request.outputPath);
                else if (request.action == "recover") Recover(request.outputPath);
                else if (request.action == "repair") RepairNestedContent(request.outputPath);
                else if (request.action == "validate") SceneRecoveryChecks.Begin(request.outputPath);
                else if (request.action == "status")
                {
                    var report = new StringBuilder("Active: " + SceneManager.GetActiveScene().path + "\n");
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        Scene scene = SceneManager.GetSceneAt(i);
                        report.AppendLine(scene.path + " | loaded=" + scene.isLoaded + " | dirty=" + scene.isDirty);
                    }
                    File.WriteAllText(Path.Combine(request.outputPath, "editor_status.txt"), report.ToString());
                }
                else throw new InvalidOperationException("未知恢复动作：" + request.action);
                if (request.action != "validate")
                    File.WriteAllText(Path.Combine(request.outputPath, request.action + "_PASS.txt"), "PASS " + DateTime.Now.ToString("O"));
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(request.outputPath, request.action + "_ERROR.txt"), error.ToString());
                Debug.LogException(error);
            }
            finally { File.Delete(RequestPath + ".running"); _busy = false; }
        }

        private static void Recover(string output)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene source = SceneManager.GetSceneByPath(SourcePath);
            bool opened = !source.IsValid() || !source.isLoaded;
            if (opened) source = EditorSceneManager.OpenScene(SourcePath, OpenSceneMode.Additive);
            string sourceHash = Hash(SourcePath);
            string firstPath = GameSceneCatalog.GetPath(GameSceneId.Level01SunlitCourtyard);
            string firstHash = Hash(firstPath);
            string backup = Path.Combine(output, "Backups_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff"));
            Directory.CreateDirectory(backup);
            try
            {
                File.Copy(SourcePath, Path.Combine(backup, "PerceptionWatcher_disk.unity"));
                Require(EditorSceneManager.SaveScene(source, Path.Combine(backup, "PerceptionWatcher_current.unity"), true), "备份旧源当前编辑状态失败。");
                File.Copy(firstPath, Path.Combine(backup, "Level01_disk.unity"));
                if (previous.isDirty)
                    Require(EditorSceneManager.SaveScene(previous, Path.Combine(backup, "ActiveScene_unsaved.unity"), true), "备份当前未保存工作失败。");
                // 先对全部目标做预检，避免只恢复了一部分才发现另一个场景已经有并发工作。
                for (int level = 2; level <= 5; level++)
                {
                    string path = GameSceneCatalog.GetPath((GameSceneId)level);
                    Require(File.Exists(path) && new FileInfo(path).Length < 100000, "目标已不是空骨架，停止覆盖：" + path);
                    Scene loaded = SceneManager.GetSceneByPath(path);
                    Require(!loaded.IsValid() || !loaded.isLoaded || !loaded.isDirty, "目标有未保存工作：" + path);
                    File.Copy(path, Path.Combine(backup, Path.GetFileName(path)));
                }

                var summary = new StringBuilder();
                for (int level = 2; level <= 5; level++)
                {
                    string path = GameSceneCatalog.GetPath((GameSceneId)level);
                    Scene alreadyLoaded = SceneManager.GetSceneByPath(path);
                    if (alreadyLoaded.IsValid() && alreadyLoaded.isLoaded) EditorSceneManager.CloseScene(alreadyLoaded, true);
                    Require(EditorSceneManager.SaveScene(source, path, true), "复制旧场景失败：" + path);
                    Scene target = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        SceneManager.SetActiveScene(target);
                        RecoverLevel(target, level, summary);
                        Require(EditorSceneManager.SaveScene(target), "恢复后保存失败：" + path);
                    }
                    catch
                    {
                        EditorSceneManager.SaveScene(target, Path.Combine(backup, "Failed_Level" + level + ".unity"), true);
                        EditorSceneManager.CloseScene(target, true);
                        File.Copy(Path.Combine(backup, Path.GetFileName(path)), path, true);
                        throw;
                    }
                    finally
                    {
                        if (target.IsValid() && target.isLoaded) EditorSceneManager.CloseScene(target, true);
                    }
                }
                Require(Hash(SourcePath) == sourceHash, "旧源磁盘意外改变。");
                Require(Hash(firstPath) == firstHash, "第一关磁盘意外改变。");
                File.WriteAllText(Path.Combine(output, "recovered_inventory.txt"), summary.ToString());
                Debug.Log("[SceneContentRecovery] 后四关原地图、玩家、机关、重生点与出口恢复完成。备份：" + backup);
            }
            finally
            {
                if (opened && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static void RecoverLevel(Scene scene, int level, StringBuilder summary)
        {
            var player = All<PlayerController>(scene).Single();
            var world = scene.GetRootGameObjects().Single(go => go.name == "World");
            var grid = world.transform.Find("Room Grid");
            var respawn = All<PlayerRespawn>(scene).Single();
            var spawnParent = respawn.transform.Find("respawn" + (level - 1));
            Require(spawnParent != null, "旧关卡出生点丢失：" + level);
            Transform spawn = spawnParent.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("Player Respawn Point"));
            Vector3 spawnPosition = spawn.position;
            var exits = All<LevelEnd>(scene).Where(end => Region(end.transform.position) == level)
                .Select(end => new { end, destination = new SerializedObject(end).FindProperty("_destination").objectReferenceValue as Transform }).ToArray();
            Require(exits.All(e => e.destination != null), "原出口目标缺失。");
            var routes = exits.Select(e => new { e.end, target = Region(e.destination.position) }).ToArray();

            var expectedTiles = new Dictionary<string, int>();
            foreach (Tilemap map in All<Tilemap>(scene))
                expectedTiles[PathOf(map.transform)] = Cells(map).Count(cell => Region(map.GetCellCenterWorld(cell)) == level);

            foreach (var opening in All<MonoBehaviour>(scene).Where(c => c != null &&
                (c is LevelFlow || c.GetType().Name == "OpeningTextCues" || c is CourtyardLevelBootstrap)).ToArray())
                UnityEngine.Object.DestroyImmediate(opening);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (InfrastructureRoots.Contains(root.name)) continue;
                if (!root.GetComponentsInChildren<Transform>(true).Any(t => Region(t.position) == level))
                    UnityEngine.Object.DestroyImmediate(root);
            }
            foreach (Transform child in world.transform.Cast<Transform>().ToArray())
            {
                if (child == grid) continue;
                if (!child.GetComponentsInChildren<Transform>(true).Any(t => Region(t.position) == level))
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            foreach (Transform child in grid.Cast<Transform>().ToArray())
                if (child.name != "Walls (1)" && child.name != "Floor") UnityEngine.Object.DestroyImmediate(child.gameObject);
            foreach (Transform child in respawn.transform.Cast<Transform>().ToArray())
                if (child != spawnParent && Region(child.position) != level) UnityEngine.Object.DestroyImmediate(child.gameObject);
            foreach (Tilemap map in All<Tilemap>(scene))
            {
                PruneMapChildren(map, level);
                foreach (Vector3Int cell in Cells(map).ToArray())
                    if (Region(map.GetCellCenterWorld(cell)) != level) map.SetTile(cell, null);
                map.CompressBounds();
                map.RefreshAllTiles();
                Require(Cells(map).Count() == expectedTiles[PathOf(map.transform)], "地图恢复占格不一致。");
            }
            var wallMap = grid.Find("Walls (1)").GetComponent<Tilemap>();
            int[] wallCounts = { 0, 0, 2194, 958, 9350, 3078 };
            Require(Cells(wallMap).Count() == wallCounts[level], "原墙格校验失败：" + level);
            // 不改变关卡坐标、Grid、玩家尺度或任何碰撞尺寸；只把玩家放回本关旧出生点。
            player.transform.position = spawnPosition;
            player.transform.rotation = spawn.rotation;
            player.gameObject.SetActive(true);
            player.enabled = true;
            world.SetActive(true);
            var follow = All<PlayerCameraFollow>(scene).Single();
            follow.transform.position = new Vector3(spawnPosition.x, spawnPosition.y, -10f);
            SetReference(respawn, "_respawnPoint", spawn);

            var senses = player.GetComponent<SenseController>();
            var senseData = new SerializedObject(senses);
            SenseKind baseline = SenseKind.Vision;
            if (level >= 3) baseline |= SenseKind.Hearing;
            if (level >= 5) baseline |= SenseKind.Smell;
            senseData.FindProperty("_initialUnlocked").intValue = (int)SenseKind.None;
            senseData.FindProperty("_initialEnabled").intValue = (int)SenseKind.None;
            senseData.ApplyModifiedPropertiesWithoutUndo();
            var flow = All<SceneFlowController>(scene).SingleOrDefault() ?? respawn.gameObject.AddComponent<SceneFlowController>();
            var flowData = new SerializedObject(flow);
            flowData.FindProperty("_sceneId").intValue = level;
            flowData.FindProperty("_resetSessionOnAwake").boolValue = false;
            flowData.FindProperty("_senses").objectReferenceValue = senses;
            flowData.FindProperty("_health").objectReferenceValue = player.GetComponent<Health>();
            flowData.ApplyModifiedPropertiesWithoutUndo();
            var bootstrap = flow.gameObject.AddComponent<LevelSceneBootstrap>();
            bootstrap.Configure(world, player, follow, baseline);
            var tester = player.GetComponent<PlayerSceneJumpTester>() ?? player.gameObject.AddComponent<PlayerSceneJumpTester>();
            SetReference(tester, "_flow", flow);
            var testData = new SerializedObject(tester);
            testData.FindProperty("_targetScene").intValue = level;
            testData.ApplyModifiedPropertiesWithoutUndo();

            foreach (var route in routes)
            {
                Require(route.end != null, "本关出口被错误裁剪。");
                var exit = route.end.gameObject.AddComponent<SceneExit>();
                var data = new SerializedObject(exit);
                data.FindProperty("_flow").objectReferenceValue = flow;
                data.FindProperty("_loadNextScene").boolValue = false;
                data.FindProperty("_targetScene").intValue = route.target;
                data.ApplyModifiedPropertiesWithoutUndo();
                summary.AppendLine("出口 " + PathOf(exit.transform) + " -> " + (GameSceneId)route.target);
                UnityEngine.Object.DestroyImmediate(route.end);
            }
            // 显式清掉已删除对象的旧引用，不让跨关空引用留在敌人、视觉和音频数组中。
            CleanMissingReferences(scene);
            ReconnectLevelServices(scene);
            foreach (var renderer in spawnParent.GetComponentsInChildren<SpriteRenderer>(true)) renderer.enabled = false;
            summary.AppendLine(scene.path + " | walls=" + Cells(wallMap).Count() + " | spawn=" + spawnPosition.ToString("R") +
                " | objects=" + All<Transform>(scene).Count() + " | exits=" + routes.Length +
                " | colliders=" + All<Collider2D>(scene).Count() + " | senses=" + baseline);
            Require(All<PlayerController>(scene).Count() == 1 && All<SceneFlowController>(scene).Count() == 1, "流程或玩家数量错误。");
            Require(All<LevelEnd>(scene).Count() == 0, "仍有未转换的跨区域旧出口。");
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void PruneMapChildren(Tilemap map, int level)
        {
            // 原 Walls(1) 既承载瓦片，也承载四关的 NPC/怪物/机关；必须按完整子树拆分。
            var feedback = map.GetComponent<WallContactPresenter>();
            var line = feedback != null
                ? new SerializedObject(feedback).FindProperty("_line").objectReferenceValue as LineRenderer : null;
            foreach (Transform child in map.transform.Cast<Transform>().ToArray())
            {
                // 金线是墙体服务对象，不是第一关实体，不能用其旧坐标划分归属。
                if (line != null && (line.transform == child || line.transform.IsChildOf(child))) continue;
                if (!child.GetComponentsInChildren<Transform>(true).Any(t => Region(t.position) == level))
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static void ReconnectLevelServices(Scene scene)
        {
            var feedback = All<WallContactPresenter>(scene).ToArray();
            foreach (MonoBehaviour component in All<MonoBehaviour>(scene))
            {
                if (!(component is VisionPresenter) && !(component is PlayerRespawn)) continue;
                var data = new SerializedObject(component);
                var walls = data.FindProperty("_wallFeedback");
                walls.arraySize = feedback.Length;
                for (int i = 0; i < feedback.Length; i++) walls.GetArrayElementAtIndex(i).objectReferenceValue = feedback[i];
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            // 水花仅属于第一关美术水面，后四关没有该水面，不保留失效的专属表现组件。
            foreach (var splash in All<PlayerWaterSplash>(scene).ToArray()) UnityEngine.Object.DestroyImmediate(splash);
            foreach (var wall in feedback)
                Require(new SerializedObject(wall).FindProperty("_line").objectReferenceValue != null, "撞墙金线引用丢失。");
        }

        private static void RepairNestedContent(string output)
        {
            Scene previous = SceneManager.GetActiveScene();
            string sourceHash = Hash(SourcePath);
            string firstPath = GameSceneCatalog.GetPath(GameSceneId.Level01SunlitCourtyard);
            string firstHash = Hash(firstPath);
            var summary = new StringBuilder();
            try
            {
                for (int level = 2; level <= 5; level++)
                {
                    string path = GameSceneCatalog.GetPath((GameSceneId)level);
                    File.Copy(path, Path.Combine(output, Path.GetFileName(path) + ".before_nested_cleanup"));
                    Scene target = SceneManager.GetSceneByPath(path);
                    bool opened = !target.IsValid() || !target.isLoaded;
                    if (opened) target = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    Require(!target.isDirty, "目标有未保存工作，停止清理：" + path);
                    try
                    {
                        foreach (Tilemap map in All<Tilemap>(target)) PruneMapChildren(map, level);
                        CleanMissingReferences(target);
                        ReconnectLevelServices(target);
                        // 只保留本关明确重生点匹配的音频组，避免空第一组充当后关回退配乐。
                        foreach (MonoBehaviour component in All<MonoBehaviour>(target))
                        {
                            if (component == null || component.GetType().Name != "GameplayAudioDirector") continue;
                            var audioData = new SerializedObject(component);
                            var rooms = audioData.FindProperty("_rooms");
                            for (int i = rooms.arraySize - 1; i >= 0; i--)
                            {
                                var checkpoint = rooms.GetArrayElementAtIndex(i).FindPropertyRelative("_checkpoint").objectReferenceValue as Transform;
                                if (checkpoint == null || Region(checkpoint.position) != level) rooms.DeleteArrayElementAtIndex(i);
                            }
                            audioData.ApplyModifiedPropertiesWithoutUndo();
                        }
                        Require(EditorSceneManager.SaveScene(target), "清理后保存失败：" + path);
                        summary.AppendLine(path + " objects=" + All<Transform>(target).Count() + " colliders=" + All<Collider2D>(target).Count());
                        foreach (MonoBehaviour component in All<MonoBehaviour>(target))
                        {
                            if (component == null || component.GetComponentInParent<Canvas>() != null) continue;
                            if (component is LevelSceneBootstrap || component is SceneFlowController || component is PlayerSceneJumpTester) continue;
                            if (component.GetComponentInParent<PlayerController>() != null) continue;
                            if (component.transform.parent != null && component.transform.IsChildOf(target.GetRootGameObjects().Single(g => g.name == "World").transform) &&
                                component.GetComponentInParent<Tilemap>() != null && component.GetComponent<Tilemap>() == null)
                                Require(Region(component.transform.position) == level, "地图子树仍残留其他关实体：" + PathOf(component.transform));
                        }
                    }
                    finally { if (opened) EditorSceneManager.CloseScene(target, true); }
                }
                File.WriteAllText(Path.Combine(output, "isolated_inventory.txt"), summary.ToString());
                Require(Hash(SourcePath) == sourceHash && Hash(firstPath) == firstHash, "旧源或第一关磁盘意外改变。");
            }
            finally { if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
        }

        private static void CleanMissingReferences(Scene scene)
        {
            foreach (MonoBehaviour component in All<MonoBehaviour>(scene))
            {
                if (component == null) continue;
                var data = new SerializedObject(component);
                var property = data.GetIterator();
                bool changed = false;
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                    { property.objectReferenceValue = null; changed = true; }
                if (changed) data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static int Region(Vector3 position)
        {
            if (position.x < 30f) return 1;
            if (position.x < 100f) return position.y < 40f ? 2 : 3;
            if (position.x < 170f) return 4;
            return 5;
        }

        private static void SetReference(UnityEngine.Object component, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(component);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        private static string Hash(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream));
        }

        private static void Inspect(string output)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene source = SceneManager.GetSceneByPath(SourcePath);
            bool opened = !source.IsValid() || !source.isLoaded;
            if (opened) source = EditorSceneManager.OpenScene(SourcePath, OpenSceneMode.Additive);
            try
            {
                var report = new StringBuilder();
                foreach (Transform t in All<Transform>(source))
                {
                    if (t.parent == null || t.parent.name == "World" || t.parent.name == "Room Grid" ||
                        t.name.StartsWith("respawn") || t.GetComponent<LevelEnd>() != null ||
                        t.GetComponent<PlayerController>() != null)
                        report.AppendLine(PathOf(t) + " | " + t.position.ToString("R") + " | active=" + t.gameObject.activeSelf);
                }
                foreach (LevelEnd end in All<LevelEnd>(source))
                {
                    var so = new SerializedObject(end);
                    var destination = so.FindProperty("_destination").objectReferenceValue as Transform;
                    report.AppendLine("EXIT " + PathOf(end.transform) + " " + end.transform.position.ToString("R") + " -> " +
                        (destination != null ? PathOf(destination) + " " + destination.position.ToString("R") : "NULL"));
                }
                foreach (Tilemap map in All<Tilemap>(source))
                {
                    var cells = Cells(map).ToArray();
                    report.AppendLine("MAP " + PathOf(map.transform) + " cells=" + cells.Length + " transform=" + map.transform.position.ToString("R") + " bounds=" + map.cellBounds);
                    var groups = cells.GroupBy(c => Mathf.FloorToInt(map.GetCellCenterWorld(c).x / 25f));
                    foreach (var group in groups.OrderBy(g => g.Key))
                        report.AppendLine("  x[" + group.Key * 25 + "," + (group.Key + 1) * 25 + ")=" + group.Count() +
                            " y=" + group.Min(c => map.GetCellCenterWorld(c).y) + ".." + group.Max(c => map.GetCellCenterWorld(c).y));
                }
                File.WriteAllText(Path.Combine(output, "source_inventory.txt"), report.ToString());
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(source, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static System.Collections.Generic.IEnumerable<T> All<T>(Scene scene) where T : Component
            => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        private static System.Collections.Generic.IEnumerable<Vector3Int> Cells(Tilemap map)
        {
            foreach (var cell in map.cellBounds.allPositionsWithin) if (map.HasTile(cell)) yield return cell;
        }
        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
