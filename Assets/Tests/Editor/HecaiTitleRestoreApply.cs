#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTests
{
    /// <summary>仅应用已逐块核对的标题恢复补丁；不整场景回退，不改其它加载场景。</summary>
    [InitializeOnLoad]
    public static class HecaiTitleRestoreApply
    {
        private const string Target = "Assets/Scenes/Start Scene.unity";
        private const string Queue = "Logs/HecaiTitleRestore/apply.json";
        private static bool _running;
        [Serializable] private sealed class Request
        {
            public string preparedScenePath, expectedBeforeHash, outputDirectory;
            public string[] addedIds, changedIds;
        }
        [Serializable] private sealed class Report
        {
            public string status, error, hashBefore, hashAfter, activeBefore, activeAfter;
            public int addedBlocks, changedExistingBlocks;
            public bool targetWasLoaded, targetWasDirty, otherScenesPreserved;
        }
        static HecaiTitleRestoreApply()
        {
            EditorApplication.update += Poll;
            Directory.CreateDirectory(Path.GetDirectoryName(Queue));
            File.WriteAllText("Logs/HecaiTitleRestore/apply-compiled.json", "{\"utc\":\"" + DateTime.UtcNow.ToString("O") + "\"}");
        }
        private static void Poll()
        {
            if (_running || !File.Exists(Queue)) return;
            Scene target = SceneManager.GetSceneByPath(Target);
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                (target.IsValid() && target.isLoaded && target.isDirty)) return;
            _running = true;
            string running = Queue + ".running";
            try
            {
                if (File.Exists(running)) throw new InvalidOperationException("旧标题恢复请求尚未结束。");
                File.Move(Queue, running);
                Apply(JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8)));
            }
            finally
            {
                if (File.Exists(running)) File.Move(running, Queue + ".completed-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                _running = false;
            }
        }
        private static void Apply(Request request)
        {
            var report = new Report { status = "running" };
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            Scene target = SceneManager.GetSceneByPath(Target);
            report.targetWasLoaded = target.IsValid() && target.isLoaded;
            report.targetWasDirty = report.targetWasLoaded && target.isDirty;
            var others = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Where(s => s.path != Target).ToDictionary(s => s.handle, s => s.isDirty);
            bool closed = false;
            try
            {
                if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) throw new InvalidOperationException("缺少报告目录。");
                Directory.CreateDirectory(request.outputDirectory);
                if (report.targetWasDirty) throw new InvalidOperationException("标题有未保存修改，拒绝覆盖。");
                byte[] before = File.ReadAllBytes(Target), after = File.ReadAllBytes(request.preparedScenePath);
                report.hashBefore = Hash(before);
                if (!string.Equals(report.hashBefore, request.expectedBeforeHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("准备补丁后标题又被修改，拒绝覆盖，请重新核对。");
                Validate(Encoding.UTF8.GetString(before), Encoding.UTF8.GetString(after), request, report);
                File.WriteAllBytes(Path.Combine(request.outputDirectory, "Before-Start Scene.unity"), before);
                if (report.targetWasLoaded)
                {
                    if (!EditorSceneManager.CloseScene(target, true)) throw new InvalidOperationException("无法关闭干净的标题场景。");
                    closed = true;
                }
                if (Hash(File.ReadAllBytes(Target)) != report.hashBefore) throw new InvalidOperationException("标题在写入前发生外部变化，已停止。");
                File.WriteAllBytes(Target, after);
                AssetDatabase.ImportAsset(Target, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                report.hashAfter = Hash(File.ReadAllBytes(Target));
                if (report.hashAfter != Hash(after)) throw new InvalidOperationException("导入后标题与已验证补丁不同。");
                report.status = "passed";
            }
            catch (Exception error) { report.status = "failed"; report.error = error.ToString(); Debug.LogError("HECAI_TITLE_RESTORE_FAILED: " + error); }
            finally
            {
                if (closed)
                {
                    target = EditorSceneManager.OpenScene(Target, OpenSceneMode.Additive);
                    if (active.path == Target) SceneManager.SetActiveScene(target);
                }
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                report.activeAfter = SceneManager.GetActiveScene().path;
                report.otherScenesPreserved = others.All(p =>
                {
                    Scene scene = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).FirstOrDefault(s => s.handle == p.Key);
                    return scene.IsValid() && scene.isLoaded && scene.isDirty == p.Value;
                });
                if (!report.otherScenesPreserved) { report.status = "failed"; report.error += "其它加载场景状态发生变化。"; }
                if (request != null && !string.IsNullOrWhiteSpace(request.outputDirectory))
                    File.WriteAllText(Path.Combine(request.outputDirectory, "apply-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            }
        }
        private static void Validate(string before, string after, Request request, Report report)
        {
            var original = Blocks(before); var updated = Blocks(after);
            var additions = new HashSet<string>(request.addedIds ?? Array.Empty<string>());
            var changes = new HashSet<string>(request.changedIds ?? Array.Empty<string>());
            if (additions.Count != 53 || changes.Count != 9) throw new InvalidOperationException("恢复范围应为53个纯UI块及9个既有引用/显隐块。");
            if (!additions.SetEquals(updated.Keys.Except(original.Keys)) || original.Keys.Any(k => !updated.ContainsKey(k)))
                throw new InvalidOperationException("补丁增删对象超出确认的纯UI范围。");
            var actual = new HashSet<string>();
            foreach (var pair in original)
            {
                string next = updated[pair.Key]; if (pair.Value == next) continue;
                actual.Add(pair.Key);
                string strip = pair.Value.StartsWith("--- !u!224 ", StringComparison.Ordinal)
                    ? @"  m_Children:.*?(?=  m_Father:)" : @"  m_IsActive: [01]";
                if (!changes.Contains(pair.Key) || Regex.Replace(pair.Value, strip, "", RegexOptions.Singleline) != Regex.Replace(next, strip, "", RegexOptions.Singleline))
                    throw new InvalidOperationException("既有标题对象除子引用/旧TMP显隐外发生变化：" + pair.Key);
            }
            if (!changes.SetEquals(actual)) throw new InvalidOperationException("既有块修改集合不符合确认清单。");
            report.addedBlocks = additions.Count; report.changedExistingBlocks = actual.Count;
        }
        private static Dictionary<string, string> Blocks(string text)
        {
            var matches = Regex.Matches(text, @"^--- !u!\d+ &(-?\d+).*$", RegexOptions.Multiline);
            var result = new Dictionary<string, string>();
            for (int i = 0; i < matches.Count; i++)
            { int start = matches[i].Index, end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length; result.Add(matches[i].Groups[1].Value, text.Substring(start, end - start)); }
            return result;
        }
        private static string Hash(byte[] bytes)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
    }
}
#endif
