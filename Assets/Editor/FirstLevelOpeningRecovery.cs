using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Perception.Audio;
using Perception.Flow;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>只向现有第一关追加原演出和字幕，不复制地图、玩家或 Canvas。</summary>
    [InitializeOnLoad]
    public static class FirstLevelOpeningRecovery
    {
        private const string SourcePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string TargetPath = "Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity";
        private const string RequestPath = "FirstLevelOpeningRecovery.request.json";
        [Serializable] private sealed class Request { public string action; public string outputPath; }
        private static bool _busy;
        private static double _nextPoll;

        static FirstLevelOpeningRecovery() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (_busy || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(RequestPath)) return;
            _busy = true;
            Request request = null;
            try
            {
                request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath));
                File.Move(RequestPath, RequestPath + ".running");
                Directory.CreateDirectory(request.outputPath);
                if (request.action == "inspect") Inspect(request.outputPath);
                else if (request.action == "restore") Restore(request.outputPath);
                else if (request.action == "validate") FirstLevelOpeningChecks.Begin(Path.Combine(request.outputPath, "runtime_report.json"));
                else throw new InvalidOperationException("未知演出恢复动作：" + request.action);
                if (request.action != "validate") File.WriteAllText(Path.Combine(request.outputPath, request.action + "_PASS.txt"), DateTime.Now.ToString("O"));
            }
            catch (Exception error)
            {
                if (request != null && Directory.Exists(request.outputPath))
                    File.WriteAllText(Path.Combine(request.outputPath, request.action + "_ERROR.txt"), error.ToString());
                Debug.LogException(error);
            }
            finally { if (File.Exists(RequestPath + ".running")) File.Delete(RequestPath + ".running"); _busy = false; }
        }

        private static void Inspect(string output)
        {
            var report = new StringBuilder();
            report.AppendLine("Active=" + SceneManager.GetActiveScene().path + " runtimeCount=" + SceneManager.sceneCount + " editorCount=" + EditorSceneManager.sceneCount);
            foreach (var setup in EditorSceneManager.GetSceneManagerSetup())
                report.AppendLine("EDITOR " + setup.path + " loaded=" + setup.isLoaded + " active=" + setup.isActive);
            Scene previous = SceneManager.GetActiveScene();
            Scene source = Open(SourcePath, out bool closeSource);
            Scene target = Open(TargetPath, out bool closeTarget);
            try
            {
                foreach (Scene scene in new[] { source, target })
                {
                    report.AppendLine("SCENE " + scene.path + " dirty=" + scene.isDirty);
                    foreach (var component in All<MonoBehaviour>(scene).Where(c => c != null &&
                        (c is LevelFlow || c is OpeningSequenceController || c is OpeningSuspendedDiamond || c is OpeningTextCues || c is CourtyardLevelBootstrap || c is PlayerController || c is ScreenTextCue)))
                        report.AppendLine(PathOf(component.transform) + " | " + component.GetType().Name + " | pos=" + component.transform.position.ToString("R") + " | " + EditorJsonUtility.ToJson(component));
                }
                File.WriteAllText(Path.Combine(output, "opening_inventory.txt"), report.ToString());
            }
            finally
            {
                if (closeSource) EditorSceneManager.CloseScene(source, true);
                if (closeTarget) EditorSceneManager.CloseScene(target, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static void Restore(string output)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene target = Open(TargetPath, out bool closeTarget);
            Scene source = Open(SourcePath, out bool closeSource);
            string sourceHash = Hash(SourcePath);
            string targetHash = Hash(TargetPath);
            string backup = Path.Combine(output, "Backups_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff"));
            Directory.CreateDirectory(backup);
            var clones = new List<GameObject>();
            GameObject staging = null;
            LevelFlow level = null;
            OpeningTextCues textCues = null;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("恢复第一关原演出");
            try
            {
                Require(!All<OpeningSequenceController>(target).Any() && !All<LevelFlow>(target).Any(), "目标已有演出，停止重复追加；请检查现有接线。");
                File.Copy(TargetPath, Path.Combine(backup, "Level01_disk.unity"));
                File.Copy(SourcePath, Path.Combine(backup, "PerceptionWatcher_readonly_source.unity"));
                Require(EditorSceneManager.SaveScene(target, Path.Combine(backup, "Level01_current_editor.unity"), true), "第一关当前编辑状态备份失败。");
                string geometry = Geometry(target);
                var oldOpening = All<OpeningSequenceController>(source).Single();
                var oldLevel = All<LevelFlow>(source).Single();
                var oldText = All<OpeningTextCues>(source).Single();
                var player = All<PlayerController>(target).Single();
                var world = target.GetRootGameObjects().Single(g => g.name == "World");
                var follow = All<PlayerCameraFollow>(target).Single();
                var presenter = All<ScreenTextPresenter>(target).Single();
                var flowObject = All<PlayerRespawn>(target).Single().gameObject;
                var mapping = new Dictionary<Object, Object>();
                level = Undo.AddComponent<LevelFlow>(flowObject);
                EditorUtility.CopySerialized(oldLevel, level);
                textCues = Undo.AddComponent<OpeningTextCues>(flowObject);
                EditorUtility.CopySerialized(oldText, textCues);
                mapping[oldLevel] = level;
                mapping[oldText] = textCues;

                staging = new GameObject("Opening Recovery Staging");
                staging.SetActive(false);
                SceneManager.MoveGameObjectToScene(staging, target);
                var roots = new List<GameObject> { oldOpening.gameObject, Reference<OpeningSuspendedDiamond>(oldOpening, "_visuals").gameObject };
                var entries = new SerializedObject(oldText).FindProperty("_entries");
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var cue = entries.GetArrayElementAtIndex(i).FindPropertyRelative("Cue").objectReferenceValue as ScreenTextCue;
                    Require(cue != null, "原演出字幕引用缺失。");
                    roots.Add(cue.gameObject);
                }
                // 去重并保留最高层专属节点，绝不整根复制 Level Flow/World/Canvas。
                var selected = roots.Distinct().Where(go => !roots.Any(other => other != go && go.transform.IsChildOf(other.transform))).ToArray();
                foreach (var original in selected)
                {
                    Require(original != oldLevel.gameObject && original.GetComponent<Canvas>() == null && original.name != "World", "演出节点包含共享根，停止复制。");
                    var clone = Object.Instantiate(original, staging.transform, true);
                    clone.name = original.name;
                    foreach (Transform generated in clone.GetComponentsInChildren<Transform>(true).Where(t => t != clone.transform &&
                        (t.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0).ToArray())
                        if (generated != null) Object.DestroyImmediate(generated.gameObject);
                    MapTree(original, clone, mapping);
                    clones.Add(clone);
                    Undo.RegisterCreatedObjectUndo(clone, "恢复原演出节点");
                }
                // 同名既有对象只用于回接已保留的玩家/相机/UI，不让任何引用指回旧场景。
                foreach (var component in clones.SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)).Where(c => c != null)
                    .Concat(new MonoBehaviour[] { level, textCues })) Remap(component, source, target, mapping);
                var opening = (OpeningSequenceController)mapping[oldOpening];
                Set(level, "_opening", opening);
                Set(level, "_worldRoot", world.transform);
                Set(level, "_player", player);
                Set(level, "_diamond", player.GetComponent<DiamondVisual>());
                Set(level, "_motor", player.GetComponent<ActorMotor2D>());
                Set(level, "_probe", player.GetComponent<WallContactProbe>());
                Set(level, "_cameraFollow", follow);
                SetBool(level, "_skipOpening", false);
                SetBool(level, "_skipOpeningWithSession", true);
                Set(textCues, "_opening", opening);
                Set(textCues, "_flow", level);
                foreach (var cue in clones.SelectMany(g => g.GetComponentsInChildren<ScreenTextCue>(true))) Set(cue, "_presenter", presenter);
                foreach (var bootstrap in All<CourtyardLevelBootstrap>(target)) { Undo.RecordObject(bootstrap, "停止重复接管"); bootstrap.enabled = false; }
                foreach (var audio in All<GameplayAudioDirector>(target))
                {
                    Undo.RecordObject(audio, "恢复原开场音频接线");
                    Set(audio, "_flow", level);
                    Set(audio, "_opening", opening);
                    SetBool(audio, "_openingScene", false);
                }
                foreach (var clone in clones) { clone.transform.SetParent(null, true); clone.SetActive(true); }
                Object.DestroyImmediate(staging); staging = null;
                Physics2D.SyncTransforms();
                Vector2 direction = new SerializedObject(level).FindProperty("_approachDirection").vector2Value.normalized;
                WallOutline wall = Physics2D.RaycastAll(player.transform.position, direction, 25f)
                    .Where(hit => hit.collider != null && !hit.collider.isTrigger && hit.collider.gameObject.scene == target)
                    .OrderBy(hit => hit.distance).Select(hit => hit.collider.GetComponent<WallOutline>()).FirstOrDefault(outline => outline != null);
                Require(wall != null, "当前出生点前方没有真实碰撞墙，不擅自移动地图或玩家。");
                Set(level, "_arrivalWall", wall);
                // Remap 期间旧 ArrivalWall 可能已删除，明确以当前第一关实际物理命中重新接线。
                Require(Geometry(target) == geometry, "恢复改变了原地图、玩家或物理组件，停止保存。");
                ValidateReferences(target, clones, level, textCues);
                Require(Hash(TargetPath) == targetHash, "第一关磁盘出现并发修改，停止保存；当前恢复可 Undo。");
                Require(Hash(SourcePath) == sourceHash, "原源磁盘发生并发修改，停止保存。");
                EditorSceneManager.MarkSceneDirty(target);
                Require(EditorSceneManager.SaveScene(target), "第一关演出接回后保存失败。");
                Undo.CollapseUndoOperations(group);
                File.WriteAllText(Path.Combine(output, "restored_opening.txt"), "恢复原演出与 " + entries.arraySize + " 条字幕。\n" +
                    "ArrivalWall=" + PathOf(wall.transform) + "\nSpawn=" + player.transform.position.ToString("R") + "\n" +
                    "地图/玩家/碰撞签名保持不变；原源未保存，当前第一关美术保留。\n备份=" + backup);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                if (staging != null) Object.DestroyImmediate(staging);
                throw;
            }
            finally
            {
                if (closeSource) EditorSceneManager.CloseScene(source, true);
                if (closeTarget && !target.isDirty) EditorSceneManager.CloseScene(target, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static void MapTree(GameObject source, GameObject target, Dictionary<Object, Object> map)
        {
            map[source] = target; map[source.transform] = target.transform;
            foreach (Component component in source.GetComponents<Component>().Where(c => c != null))
            {
                Component[] peers = source.GetComponents(component.GetType());
                map[component] = target.GetComponents(component.GetType())[Array.IndexOf(peers, component)];
            }
            foreach (Transform child in source.transform)
            {
                if ((child.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                Transform[] peers = source.transform.Cast<Transform>().Where(t => t.name == child.name).ToArray();
                Transform[] copies = target.transform.Cast<Transform>().Where(t => t.name == child.name).ToArray();
                MapTree(child.gameObject, copies[Array.IndexOf(peers, child)].gameObject, map);
            }
        }

        private static void Remap(MonoBehaviour component, Scene source, Scene target, Dictionary<Object, Object> mapping)
        {
            var data = new SerializedObject(component);
            var property = data.GetIterator();
            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
                Object original = property.objectReferenceValue;
                Transform transform = original is GameObject go ? go.transform : (original as Component)?.transform;
                if (transform == null || transform.gameObject.scene != source) continue;
                if (mapping.TryGetValue(original, out Object clone)) { property.objectReferenceValue = clone; continue; }
                Transform found = Find(target, PathOf(transform));
                Object replacement = original is GameObject ? (Object)(found != null ? found.gameObject : null) :
                    original is Transform ? found : found != null ? found.GetComponent(original.GetType()) : null;
                // 原靠墙引用已经不属于独立第一关，稍后用真实射线解析，不做跨场景引用。
                Require(replacement != null || component is LevelFlow && property.propertyPath == "_arrivalWall",
                    "尚未处理的旧演出依赖：" + component.GetType().Name + "." + property.propertyPath + " -> " + PathOf(transform));
                property.objectReferenceValue = replacement;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ValidateReferences(Scene scene, IEnumerable<GameObject> clones, LevelFlow flow, OpeningTextCues cues)
        {
            foreach (var component in clones.SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)).Where(c => c != null)
                .Concat(new MonoBehaviour[] { flow, cues }))
            {
                var property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
                    Transform t = property.objectReferenceValue is GameObject go ? go.transform : (property.objectReferenceValue as Component)?.transform;
                    Require(t == null || t.gameObject.scene == scene, "演出仍有跨场景对象引用：" + component.GetType().Name + "." + property.propertyPath);
                }
            }
            Require(All<LevelFlow>(scene).Count() == 1 && All<OpeningSequenceController>(scene).Count() == 1 && All<OpeningTextCues>(scene).Count() == 1,
                "演出流程数量错误。");
            Require(All<CourtyardLevelBootstrap>(scene).All(c => !c.enabled), "直接接管组件仍启用。");
        }

        private static string Geometry(Scene scene)
        {
            var result = new StringBuilder();
            foreach (var map in All<Tilemap>(scene).OrderBy(c => PathOf(c.transform), StringComparer.Ordinal))
            {
                result.AppendLine(PathOf(map.transform) + "|" + map.transform.localToWorldMatrix + "|" + map.layoutGrid.cellSize.ToString("R"));
                foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
                    if (map.HasTile(cell)) result.AppendLine(cell + "|" + AssetDatabase.GetAssetPath(map.GetTile(cell)));
            }
            foreach (var component in All<Component>(scene).Where(c => c is Collider2D || c is Rigidbody2D).OrderBy(c => PathOf(c.transform), StringComparer.Ordinal))
                result.AppendLine(PathOf(component.transform) + "|" + component.transform.position.ToString("R") + "|" +
                    component.transform.lossyScale.ToString("R") + "|" + EditorJsonUtility.ToJson(component));
            return result.ToString();
        }

        private static T Reference<T>(Object owner, string field) where T : Object => new SerializedObject(owner).FindProperty(field).objectReferenceValue as T;
        private static void Set(Object owner, string field, Object value) { var data = new SerializedObject(owner); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static void SetBool(Object owner, string field, bool value) { var data = new SerializedObject(owner); data.FindProperty(field).boolValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static Scene Open(string path, out bool opened) { Scene scene = SceneManager.GetSceneByPath(path); opened = !scene.IsValid() || !scene.isLoaded; return opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : scene; }
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true));
        private static Transform Find(Scene scene, string path) { string[] parts = path.Split('/'); var root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == parts[0]); return root == null ? null : parts.Length == 1 ? root.transform : root.transform.Find(string.Join("/", parts.Skip(1))); }
        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        private static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))); }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
