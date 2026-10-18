#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Perception.Audio;
using Perception.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>仅把获得演出音效接到已有对象；保留用户场景和音效库中的其他修改。</summary>
    [InitializeOnLoad]
    public static class SenseAcquireAudioSetup
    {
        private const string ScenePath = "Assets/Scenes/GameScenes.unity";
        private const string ChargePath = "Assets/Audio/SenseAcquire20261018/SenseAcquire_Charge.wav";
        private const string CompletePath = "Assets/Audio/SenseAcquire20261018/SenseAcquire_Complete.wav";
        private static bool _running;
        private static string _lastWaiting;
        private static string RequestFile => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/SenseAcquireAudio/setup.json"));

        [Serializable] public sealed class Request { public string outputDirectory; }
        [Serializable] private sealed class Report
        {
            public string status = "running", error, scene, library, activeBefore, activeAfter;
            public bool dirtySceneRefused, existingSceneBlocksPreserved, existingCuesPreserved;
            public int existingCues, finalCues;
            public float chargeSeconds, completeSeconds;
            public List<string> changes = new List<string>();
        }

        static SenseAcquireAudioSetup()
        {
            EditorApplication.update += Poll;
            Directory.CreateDirectory(Path.GetDirectoryName(RequestFile));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestFile), "setup-compiled.json"),
                "{\"utc\":\"" + DateTime.UtcNow.ToString("O") + "\"}");
        }

        private static void Poll()
        {
            if (_running || !File.Exists(RequestFile)) return;
            string waiting = EditorApplication.isPlayingOrWillChangePlaymode ? "waiting_for_edit_mode" :
                EditorApplication.isCompiling || EditorApplication.isUpdating ? "waiting_for_import" : null;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (waiting == null && scene.IsValid() && scene.isLoaded && scene.isDirty) waiting = "waiting_for_user_to_save_GameScenes";
            if (waiting != null)
            {
                if (_lastWaiting != waiting)
                {
                    _lastWaiting = waiting;
                    File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestFile), "setup-waiting.json"), "{\"status\":\"" + waiting + "\"}");
                }
                return;
            }
            _running = true;
            string running = RequestFile + ".running";
            try
            {
                if (File.Exists(running)) throw new InvalidOperationException("上一次获得音效接线尚未结束。");
                File.Move(RequestFile, running);
                Apply(JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8)));
            }
            finally
            {
                if (File.Exists(running)) File.Move(running, RequestFile + ".completed-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                _running = false;
            }
        }

        public static void Apply(Request request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) throw new ArgumentException("缺少报告目录。");
            string output = Path.GetFullPath(request.outputDirectory);
            Directory.CreateDirectory(output);
            var report = new Report { scene = ScenePath };
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = false, newFeedback = false, saved = false;
            SenseUnlockAudioFeedback feedback = null;
            GameplayAudioDirector director = null;
            SfxLibrary library = null;
            string originalDirector = null, originalFeedback = null, originalLibrary = null;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("编辑器尚未就绪；不自动切换运行状态。");
                if (scene.IsValid() && scene.isLoaded && scene.isDirty)
                {
                    report.dirtySceneRefused = true;
                    throw new InvalidOperationException("GameScenes 有未保存修改；请保存后重试，不自动覆盖或重载。");
                }
                if (!scene.IsValid() || !scene.isLoaded)
                { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
                string backup = Path.Combine(output, "Backup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(backup);
                File.Copy(ScenePath, Path.Combine(backup, "Disk-GameScenes.unity"));
                string before = Path.Combine(backup, "MemoryBefore-GameScenes.unity");
                if (!EditorSceneManager.SaveScene(scene, before, true)) throw new IOException("不能备份当前内存场景。");
                var presentation = All<SenseUnlockPresentation>(scene).Single();
                var sfx = All<SfxManager>(scene).Single();
                director = All<GameplayAudioDirector>(scene).Single();
                library = sfx.Library;
                if (library == null) throw new InvalidOperationException("已有 SfxManager 未配置音效库。");
                report.library = AssetDatabase.GetAssetPath(library);
                if (string.IsNullOrEmpty(report.library)) throw new InvalidOperationException("音效库不是项目资产。");
                File.Copy(report.library, Path.Combine(backup, "Disk-SfxLibrary.asset"));
                originalLibrary = EditorJsonUtility.ToJson(library, true);
                File.WriteAllText(Path.Combine(backup, "Memory-SfxLibrary.json"), originalLibrary, new UTF8Encoding(false));
                var originalCues = library.Cues.Select(c => JsonUtility.ToJson(c)).ToArray();
                report.existingCues = originalCues.Length;
                var charge = ImportAudio(ChargePath); var complete = ImportAudio(CompletePath);
                report.chargeSeconds = charge.length; report.completeSeconds = complete.length;
                if (Mathf.Abs(charge.length - 2.8f) > .03f || complete.length < .1f || complete.length > 2f)
                    throw new InvalidOperationException("音频时长与充能/完成分段不匹配。");
                AppendCue(library, "SENSE_ACQUIRE_CHARGE", charge, .55f, 32, report);
                AppendCue(library, "SENSE_ACQUIRE_COMPLETE", complete, .65f, 24, report);
                report.existingCuesPreserved = originalCues.Select((c, i) => c == JsonUtility.ToJson(library.Cues[i])).All(v => v);
                if (!report.existingCuesPreserved) throw new InvalidOperationException("已有音效条目被改动，拒绝保存。");
                originalDirector = EditorJsonUtility.ToJson(director);
                feedback = presentation.GetComponent<SenseUnlockAudioFeedback>();
                if (feedback == null) { feedback = presentation.gameObject.AddComponent<SenseUnlockAudioFeedback>(); newFeedback = true; }
                else originalFeedback = EditorJsonUtility.ToJson(feedback);
                Reference(feedback, "_presentation", presentation); Reference(feedback, "_sfx", sfx);
                String(feedback, "_chargeCue", "SENSE_ACQUIRE_CHARGE"); String(feedback, "_completeCue", "SENSE_ACQUIRE_COMPLETE");
                Reference(director, "_senseUnlockAudio", feedback);
                string after = Path.Combine(backup, "MemoryAfter-GameScenes.unity");
                if (!EditorSceneManager.SaveScene(scene, after, true)) throw new IOException("不能检查接线后的内存场景。");
                CheckSceneChanges(before, after, presentation.gameObject, director, feedback, newFeedback, report);
                report.existingSceneBlocksPreserved = true;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("不能保存获得音效接线。");
                EditorUtility.SetDirty(library); AssetDatabase.SaveAssetIfDirty(library);
                saved = true; report.finalCues = library.Cues.Count;
                var feedbackData = new SerializedObject(feedback);
                if (feedbackData.FindProperty("_presentation").objectReferenceValue != presentation ||
                    feedbackData.FindProperty("_sfx").objectReferenceValue != sfx ||
                    new SerializedObject(director).FindProperty("_senseUnlockAudio").objectReferenceValue != feedback)
                    throw new InvalidOperationException("保存后组件引用不匹配。");
                report.status = "passed";
            }
            catch (Exception error)
            {
                if (!saved)
                {
                    if (director != null && originalDirector != null) EditorJsonUtility.FromJsonOverwrite(originalDirector, director);
                    if (feedback != null && newFeedback) Object.DestroyImmediate(feedback);
                    else if (feedback != null && originalFeedback != null) EditorJsonUtility.FromJsonOverwrite(originalFeedback, feedback);
                    if (library != null && originalLibrary != null) EditorJsonUtility.FromJsonOverwrite(originalLibrary, library);
                }
                report.status = "failed"; report.error = error.ToString(); Debug.LogError("SENSE_ACQUIRE_AUDIO_SETUP_FAILED: " + error);
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && (!scene.isDirty || !saved)) EditorSceneManager.CloseScene(scene, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                report.activeAfter = SceneManager.GetActiveScene().path;
                File.WriteAllText(Path.Combine(output, "setup-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            }
        }

        private static AudioClip ImportAudio(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            if (!(AssetImporter.GetAtPath(path) is AudioImporter)) throw new InvalidOperationException("不是可导入的 WAV：" + path);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null || clip.samples <= 0 || clip.frequency <= 0) throw new InvalidOperationException("WAV 无法加载：" + path);
            return clip;
        }

        private static void AppendCue(SfxLibrary library, string id, AudioClip clip, float volume, int priority, Report report)
        {
            var existing = library.Resolve(id);
            if (existing != null)
            {
                if (existing.Clip != clip || existing.Loop || existing.MinimumInterval != 0 ||
                    Mathf.Abs(existing.Volume - volume) > .001f || existing.Priority != priority || existing.StartSeconds != 0 ||
                    Mathf.Abs(existing.EndSeconds - clip.length) > .001f)
                    throw new InvalidOperationException("同编号音效已存在且参数不同，保留用户设置并停止：" + id);
                report.changes.Add("已有正确音效条目：" + id); return;
            }
            var data = new SerializedObject(library); var cues = data.FindProperty("_cues");
            int index = cues.arraySize; cues.InsertArrayElementAtIndex(index); var item = cues.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("_id").stringValue = id;
            item.FindPropertyRelative("_clip").objectReferenceValue = clip;
            item.FindPropertyRelative("_volume").floatValue = volume;
            item.FindPropertyRelative("_loop").boolValue = false;
            item.FindPropertyRelative("_startSeconds").floatValue = 0;
            item.FindPropertyRelative("_endSeconds").floatValue = 0;
            item.FindPropertyRelative("_minimumInterval").floatValue = 0;
            item.FindPropertyRelative("_priority").intValue = priority;
            data.ApplyModifiedPropertiesWithoutUndo(); report.changes.Add("追加音效：" + id);
        }

        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static long Id(Object value) => unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(value).targetObjectId);
        private static void Reference(Object target, string field, Object value)
        { var data = new SerializedObject(target); var property = data.FindProperty(field); if (property == null) throw new MissingFieldException(target.GetType().Name, field); property.objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static void String(Object target, string field, string value)
        { var data = new SerializedObject(target); data.FindProperty(field).stringValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static Dictionary<long, string> Blocks(string path)
        {
            string source = File.ReadAllText(path);
            var matches = Regex.Matches(source, @"^--- !u!\d+ &(-?\d+).*$", RegexOptions.Multiline);
            var result = new Dictionary<long, string>();
            for (int i = 0; i < matches.Count; i++)
            { int start = matches[i].Index; int end = i + 1 < matches.Count ? matches[i + 1].Index : source.Length; result.Add(long.Parse(matches[i].Groups[1].Value), source.Substring(start, end - start)); }
            return result;
        }
        private static void CheckSceneChanges(string before, string after, GameObject presentation, GameplayAudioDirector director,
            SenseUnlockAudioFeedback feedback, bool newFeedback, Report report)
        {
            var original = Blocks(before); var updated = Blocks(after);
            long presentationId = Id(presentation), directorId = Id(director), feedbackId = Id(feedback);
            foreach (var pair in original)
            {
                if (!updated.TryGetValue(pair.Key, out string next)) throw new InvalidOperationException("接线删除了已有场景对象：" + pair.Key);
                if (pair.Value == next) continue;
                string previous = pair.Value;
                if (pair.Key == presentationId)
                {
                    var oldComponents = Regex.Matches(previous, @"^  - component: \{fileID: (-?\d+)\}", RegexOptions.Multiline).Cast<Match>().Select(m => long.Parse(m.Groups[1].Value)).ToList();
                    var nextComponents = Regex.Matches(next, @"^  - component: \{fileID: (-?\d+)\}", RegexOptions.Multiline).Cast<Match>().Select(m => long.Parse(m.Groups[1].Value)).ToList();
                    if (newFeedback) oldComponents.Add(feedbackId);
                    if (!oldComponents.SequenceEqual(nextComponents)) throw new InvalidOperationException("演出对象的原组件列表被改变。");
                    previous = Regex.Replace(previous, @"  m_Component:\r?\n(?:  - component:.*\r?\n)*", "");
                    next = Regex.Replace(next, @"  m_Component:\r?\n(?:  - component:.*\r?\n)*", "");
                }
                else if (pair.Key == directorId)
                { previous = Regex.Replace(previous, @"^  _senseUnlockAudio:.*\r?\n", "", RegexOptions.Multiline); next = Regex.Replace(next, @"^  _senseUnlockAudio:.*\r?\n", "", RegexOptions.Multiline); }
                else if (pair.Key == feedbackId)
                { previous = Regex.Replace(previous, @"^  _(presentation|sfx|chargeCue|completeCue):.*\r?\n", "", RegexOptions.Multiline); next = Regex.Replace(next, @"^  _(presentation|sfx|chargeCue|completeCue):.*\r?\n", "", RegexOptions.Multiline); }
                if (previous != next) throw new InvalidOperationException("检测到接线范围外的场景变化，拒绝保存：" + pair.Key);
                report.changes.Add("允许接线变化：" + pair.Key);
            }
            int additions = updated.Keys.Count(id => !original.ContainsKey(id));
            if (additions != (newFeedback ? 1 : 0) || (newFeedback && !updated.ContainsKey(feedbackId)))
                throw new InvalidOperationException("非预期的新场景对象数量或身份：" + additions);
        }
    }
}
#endif
