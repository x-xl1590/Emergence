#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTests
{
    // 只同步本任务已在磁盘修复的死亡字段；不打开、激活、重载或保存场景。
    [InitializeOnLoad]
    public static class DeathTextRestoreEditorBridge
    {
        private const string Formal = @"C:\Users\hecai65647\Documents\GitHub\Emergence";
        private const string Workspace = @"C:\Users\hecai65647\Desktop\5人聚光灯\output\DeathTextRestore_20261017";
        [Serializable] private sealed class Request { public string requestId; public SceneRequest[] scenes; }
        [Serializable] private sealed class SceneRequest { public string path, expectedSha256; public Entry[] entries; }
        [Serializable] private sealed class Entry { public string fileID, guid, property, value; public string[] oldValues; }
        [Serializable] private sealed class FieldReport { public string fileID, guid, property, before, after; }
        [Serializable] private sealed class SceneReport
        {
            public string path, status, diskBefore, diskAfter;
            public bool loaded, dirtyBefore, dirtyAfter, clearedOwnDirty;
            public List<FieldReport> fields = new List<FieldReport>();
        }
        [Serializable] private sealed class Report
        {
            public string requestId, utc, status, error, activeBefore, activeAfter;
            public bool clearDirtinessApiAvailable;
            public List<SceneReport> scenes = new List<SceneReport>();
        }
        private sealed class Pending
        {
            public Scene scene; public SceneRequest request; public SceneReport report;
            public SerializedObject serialized; public SerializedProperty property;
            public string before, value; public FieldReport field; public bool applied;
        }
        private static double _next;
        static DeathTextRestoreEditorBridge() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 1d;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!string.Equals(Path.GetFullPath(Application.dataPath), Path.Combine(Formal, "Assets"), StringComparison.OrdinalIgnoreCase)) return;
            string path = Path.Combine(Workspace, "refresh.request.json");
            if (!File.Exists(path)) return;
            Request request;
            try { request = JsonUtility.FromJson<Request>(File.ReadAllText(path)); } catch { return; }
            if (request == null || string.IsNullOrWhiteSpace(request.requestId) || request.scenes == null) return;
            string key = "DeathTextRestoreEditorBridge:" + request.requestId;
            if (SessionState.GetBool(key, false)) return;
            SessionState.SetBool(key, true);
            Apply(request);
        }
        private static string Sha(string path)
        {
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Apply(Request request)
        {
            var report = new Report { requestId = request.requestId, utc = DateTime.UtcNow.ToString("o"), activeBefore = SceneManager.GetActiveScene().path };
            var clear = typeof(EditorSceneManager).GetMethod("ClearSceneDirtiness", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(Scene) }, null);
            report.clearDirtinessApiAvailable = clear != null;
            var pending = new List<Pending>();
            var loaded = new List<Tuple<SceneRequest, Scene, SceneReport>>();
            try
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in request.scenes)
                {
                    Require(item != null && new[] { "Assets/Scenes/GameScenes.unity", "Assets/Scenes/Level05_Starfield_Prototype.unity", "Assets/Scenes/EndingScene.unity" }.Contains(item.path), "Unsupported scene path");
                    Require(seen.Add(item.path), "Duplicate scene: " + item.path);
                    string disk = Sha(Path.Combine(Formal, item.path));
                    Require(string.Equals(disk, item.expectedSha256, StringComparison.OrdinalIgnoreCase), "Disk SHA mismatch: " + item.path);
                    Scene scene = SceneManager.GetSceneByPath(item.path);
                    var sr = new SceneReport { path = item.path, diskBefore = disk, loaded = scene.IsValid() && scene.isLoaded, status = "skipped-unloaded" };
                    report.scenes.Add(sr);
                    if (!sr.loaded) { sr.diskAfter = disk; continue; }
                    sr.dirtyBefore = scene.isDirty;
                    loaded.Add(Tuple.Create(item, scene, sr));
                    var components = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<MonoBehaviour>(true)).Where(c => c != null).ToArray();
                    var fieldKeys = new HashSet<string>();
                    foreach (var entry in item.entries ?? Array.Empty<Entry>())
                    {
                        Require(entry != null && new[] { "_deathText", "_defaultDeathText", "_projectileDeathText" }.Contains(entry.property), "Unsupported death field");
                        Require(fieldKeys.Add(entry.fileID + ":" + entry.property), "Duplicate field");
                        var matches = components.Where(c => GlobalObjectId.GetGlobalObjectIdSlow(c).targetObjectId.ToString() == entry.fileID).ToArray();
                        Require(matches.Length == 1, "Missing/duplicate component: " + item.path + "#" + entry.fileID);
                        var script = MonoScript.FromMonoBehaviour(matches[0]);
                        Require(script != null && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(script)) == entry.guid, "Script GUID mismatch: " + entry.fileID);
                        var serialized = new SerializedObject(matches[0]);
                        var property = serialized.FindProperty(entry.property);
                        Require(property != null && property.propertyType == SerializedPropertyType.String, "Missing string field: " + entry.fileID + "." + entry.property);
                        string before = property.stringValue, value = entry.value ?? string.Empty;
                        Require(string.IsNullOrEmpty(before) || before == value || (entry.oldValues ?? Array.Empty<string>()).Contains(before), "Unexpected current text: " + entry.fileID + "." + entry.property);
                        var fr = new FieldReport { fileID = entry.fileID, guid = entry.guid, property = entry.property, before = before };
                        sr.fields.Add(fr);
                        pending.Add(new Pending { scene = scene, request = item, report = sr, serialized = serialized, property = property, before = before, value = value, field = fr });
                    }
                    sr.status = "preflight-passed";
                }
                // 所有已加载场景字段全部预检通过，才在一次同步回调中提交。
                foreach (var p in pending)
                {
                    p.serialized.Update();
                    p.property = p.serialized.FindProperty(p.field.property);
                    p.property.stringValue = p.value;
                    p.serialized.ApplyModifiedPropertiesWithoutUndo(); p.applied = true;
                    p.serialized.Update(); p.field.after = p.serialized.FindProperty(p.field.property).stringValue;
                    Require(p.field.after == p.value, "Readback mismatch: " + p.field.fileID);
                }
                Require(SceneManager.GetActiveScene().path == report.activeBefore, "Active scene changed");
                report.status = "passed";
            }
            catch (Exception ex)
            {
                report.status = "failed"; report.error = ex.ToString();
                foreach (var p in pending.Where(p => p.applied))
                    try { p.serialized.Update(); p.serialized.FindProperty(p.field.property).stringValue = p.before; p.serialized.ApplyModifiedPropertiesWithoutUndo(); p.field.after = p.before; }
                    catch (Exception rollback) { report.error += "\nRollback: " + rollback.Message; }
            }
            finally
            {
                foreach (var t in loaded)
                {
                    var item = t.Item1; var scene = t.Item2; var sr = t.Item3;
                    try
                    {
                        sr.diskAfter = Sha(Path.Combine(Formal, item.path));
                        bool unchanged = string.Equals(sr.diskAfter, item.expectedSha256, StringComparison.OrdinalIgnoreCase);
                        if (!unchanged) { report.status = "failed"; report.error += "\nDisk changed: " + item.path; }
                        if (!sr.dirtyBefore && unchanged && scene.isDirty && clear != null && pending.Any(p => p.scene == scene && p.applied))
                        { clear.Invoke(null, new object[] { scene }); sr.clearedOwnDirty = !scene.isDirty; }
                        sr.dirtyAfter = scene.isDirty;
                        sr.status = report.status == "passed" ? "applied-verified" : "failed-or-rolled-back";
                    }
                    catch (Exception ex) { report.status = "failed"; report.error += "\nFinal check: " + ex.Message; }
                }
                report.activeAfter = SceneManager.GetActiveScene().path;
                Directory.CreateDirectory(Workspace);
                File.WriteAllText(Path.Combine(Workspace, "refresh.report.json"), JsonUtility.ToJson(report, true));
            }
        }
    }
}
#endif
