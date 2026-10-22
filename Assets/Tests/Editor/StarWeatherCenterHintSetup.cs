#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在明确文件请求时给原星天气追加字幕组件；不修改机关、UI、移动或天气参数。</summary>
    [InitializeOnLoad]
    public static class StarWeatherCenterHintSetup
    {
        private const string ScenePath = "Assets/Scenes/GameScenes.unity";
        private const long WeatherId = 605175946;
        private const long PresenterId = 1414276847;
        private const string HintScriptGuid = "c4554bde39d94f1793358a1295775f0c";
        private const string HintText = "星光亮了。\n走进中央光框，开启触觉。";
        private static bool _running;
        private static string _lastWaiting;
        private static string RequestFile => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/StarCenterHint/setup.json"));

        [Serializable] public sealed class Request { public string outputDirectory; }
        [Serializable] private sealed class Report
        {
            public string status, error, scene = ScenePath, activeBefore, activeAfter, backupDirectory;
            public string diskHashBefore, diskHashBeforeSave, diskHashAfter, text, weatherPath, chargePath, presenterPath;
            public bool passed, idempotent, existingSceneBlocksPreserved, diskUnchangedBeforeSave, dirtySceneRefused, rollbackRemovedComponent;
            public bool reloadedVerifiedOfflineHint, reloadOnlyHintDifference, otherLoadedScenesPreserved;
            public string[] loadedScenesBefore, loadedScenesAfter;
            public int originalBlocks, addedBlocks, changedOriginalBlocks, memoryDiskDifferentBlocks;
            public long weatherId, weatherGameObjectId, hintId, chargeId, playerId, presenterId, chargeColliderId, chargeAreaVisualId;
            public float delaySeconds;
            public Vector3 chargeWorldCenter;
            public Vector2 chargeLocalSize, chargeLocalOffset;
            public string[] changes;
        }
        [Serializable] private sealed class JsonText { public string value; }
        private sealed class OtherSceneState { public Scene scene; public bool dirty; }

        static StarWeatherCenterHintSetup()
        {
            EditorApplication.update += Poll;
            Directory.CreateDirectory(Path.GetDirectoryName(RequestFile));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestFile), "setup-compiled.json"),
                "{\"utc\":\"" + DateTime.UtcNow.ToString("O") + "\"}", new UTF8Encoding(false));
        }

        private static void Poll()
        {
            if (_running || !File.Exists(RequestFile)) return;
            string waiting = EditorApplication.isPlayingOrWillChangePlaymode ? "waiting_for_edit_mode" :
                EditorApplication.isCompiling || EditorApplication.isUpdating ? "waiting_for_import" : null;
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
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
                if (File.Exists(running)) throw new InvalidOperationException("上一次星天气引导接线尚未完成。");
                File.Move(RequestFile, running);
                Apply(JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8)));
            }
            catch (Exception error) { Debug.LogError("STAR_CENTER_HINT_REQUEST_FAILED: " + error); }
            finally
            {
                if (File.Exists(running)) File.Move(running, RequestFile + ".completed-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                _running = false;
            }
        }

        public static void Apply(Request request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) throw new ArgumentException("缺少接线报告目录。");
            string output = Path.GetFullPath(request.outputDirectory); Directory.CreateDirectory(output);
            var report = new Report { status = "running", text = HintText, delaySeconds = .4f };
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = false, saved = false; StarWeatherCenterHint added = null;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("编辑器尚未就绪，不自动切换运行状态。");
                if (scene.IsValid() && scene.isLoaded && scene.isDirty)
                { report.dirtySceneRefused = true; throw new InvalidOperationException("GameScenes 有未保存修改，保留当前内容并等待用户保存。"); }
                report.diskHashBefore = Hash(ScenePath);
                if (!scene.IsValid() || !scene.isLoaded)
                { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
                var weather = All<PressurePlateWeather>(scene).Single();
                if (Id(weather) != WeatherId) throw new InvalidOperationException("唯一的原 PressurePlateWeather 身份不匹配。");
                var charge = ReadReference<DualPlateCharge>(weather, "_source");
                var player = ReadReference<PlayerController>(charge, "_player");
                var presenter = All<ScreenTextPresenter>(scene).Single(p => Id(p) == PresenterId);
                if (charge.gameObject.scene != scene || player.gameObject.scene != scene || presenter.gameObject.scene != scene)
                    throw new InvalidOperationException("引导引用不在同一原场景中。");
                RecordReferences(report, weather, charge, player, presenter);
                var existing = All<StarWeatherCenterHint>(scene);
                if (existing.Length != 0)
                {
                    if (existing.Length != 1 || existing[0].gameObject != weather.gameObject)
                        throw new InvalidOperationException("已有重复或其它对象上的星天气引导，保留用户配置并停止。");
                    Validate(existing[0], weather, charge, player, presenter);
                    report.hintId = Id(existing[0]); report.idempotent = true;
                    report.diskHashAfter = Hash(ScenePath);
                    if (report.diskHashBefore != report.diskHashAfter) throw new IOException("验证期间场景磁盘内容发生变化，不报告接线完成。");
                    report.diskUnchangedBeforeSave = true; report.existingSceneBlocksPreserved = true;
                    report.changes = new[] { "已有正确的星天气引导；只读验证，无重复添加、无场景保存。" };
                    report.passed = true; report.status = "passed"; return;
                }
                string backup = Path.Combine(output, "Backup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(backup); report.backupDirectory = backup;
                string disk = Path.Combine(backup, "Disk-GameScenes.unity"); File.Copy(ScenePath, disk);
                if (Hash(disk) != report.diskHashBefore) throw new IOException("备份期间场景磁盘内容发生变化，拒绝保存。");
                string before = Path.Combine(backup, "MemoryBefore-GameScenes.unity");
                if (!EditorSceneManager.SaveScene(scene, before, true)) throw new IOException("不能备份内存场景。");
                if (TryReloadVerifiedOfflineHint(ref scene, disk, before, report))
                {
                    weather = All<PressurePlateWeather>(scene).Single();
                    charge = ReadReference<DualPlateCharge>(weather, "_source");
                    player = ReadReference<PlayerController>(charge, "_player");
                    presenter = All<ScreenTextPresenter>(scene).Single(p => Id(p) == PresenterId);
                    existing = All<StarWeatherCenterHint>(scene);
                    if (existing.Length != 1 || existing[0].gameObject != weather.gameObject)
                        throw new InvalidOperationException("验证重载后没有唯一的原 Weather 引导组件。");
                    Validate(existing[0], weather, charge, player, presenter);
                    RecordReferences(report, weather, charge, player, presenter);
                    report.hintId = Id(existing[0]); report.idempotent = true;
                    report.diskHashAfter = Hash(ScenePath);
                    if (report.diskHashAfter != report.diskHashBefore) throw new IOException("只读重载期间场景磁盘内容发生变化。");
                    report.diskUnchangedBeforeSave = true; report.passed = true; report.status = "passed";
                    report.changes = new[] { "磁盘已包含本次唯一引导；严格证明相对干净旧内存仅多一个组件及一条原 Weather 引用，才重载该场景。",
                        "重载后只读验证引用及文案，不保存场景，不影响其它已加载场景或其脏状态。" };
                    return;
                }
                // 干净场景仍可能滞后于其它聊天刚保存的版本；必须逐块一致才允许写入原文件。
                VerifyBaseline(disk, before, report);
                if (Hash(ScenePath) != report.diskHashBefore) throw new IOException("内存备份期间原场景发生外部修改，拒绝保存。");
                added = weather.gameObject.AddComponent<StarWeatherCenterHint>();
                var data = new SerializedObject(added);
                Reference(data, "_weather", weather); Reference(data, "_charge", charge);
                Reference(data, "_player", player); Reference(data, "_presenter", presenter);
                data.FindProperty("_delaySeconds").floatValue = .4f; data.FindProperty("_text").stringValue = HintText;
                data.ApplyModifiedPropertiesWithoutUndo();
                Validate(added, weather, charge, player, presenter); report.hintId = Id(added);
                string after = Path.Combine(backup, "MemoryAfter-GameScenes.unity");
                if (!EditorSceneManager.SaveScene(scene, after, true)) throw new IOException("不能检查接线后的内存场景。");
                report.hintId = Id(added);
                VerifyBlocks(before, after, weather.gameObject, added, report);
                VerifyBlocks(disk, after, weather.gameObject, added, report);
                report.diskHashBeforeSave = Hash(ScenePath);
                if (report.diskHashBeforeSave != report.diskHashBefore)
                    throw new IOException("接线期间原场景发生外部修改，拒绝覆盖；请刷新后重试。");
                report.diskUnchangedBeforeSave = true;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("不能保存星天气引导接线。");
                saved = true; report.diskHashAfter = Hash(ScenePath);
                VerifyBlocks(disk, ScenePath, weather.gameObject, added, report);
                report.passed = true; report.status = "passed";
                report.changes = new[] { "原 Weather 对象只追加一个 StarWeatherCenterHint 组件，其它既有场景块完全一致。",
                    "复用原 Screen Text 普通字幕，不新增对话框、不锁移动、不修改天气、机关或中央区域。" };
            }
            catch (Exception error)
            {
                if (!saved && added != null) { Object.DestroyImmediate(added); report.rollbackRemovedComponent = true; }
                report.status = "failed"; report.error = error.ToString(); Debug.LogError("STAR_CENTER_HINT_SETUP_FAILED: " + error);
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (report.activeBefore == ScenePath && scene.IsValid() && scene.isLoaded) SceneManager.SetActiveScene(scene);
                else if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                report.activeAfter = SceneManager.GetActiveScene().path;
                File.WriteAllText(Path.Combine(output, "setup-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            }
        }

        private static bool TryReloadVerifiedOfflineHint(ref Scene scene, string disk, string memory, Report report)
        {
            var blocks = Blocks(disk);
            var matches = blocks.Where(pair => pair.Value.Contains("guid: " + HintScriptGuid + ",")).ToArray();
            if (matches.Length == 0) return false;
            if (matches.Length != 1) throw new InvalidOperationException("磁盘存在重复星天气引导，拒绝自动重载。");
            long hintId = matches[0].Key; string block = matches[0].Value;
            if (!block.StartsWith("--- !u!114 &", StringComparison.Ordinal)) throw new InvalidOperationException("磁盘引导不是 MonoBehaviour。");
            foreach (var pair in new[] { new KeyValuePair<string, long>("m_GameObject", report.weatherGameObjectId),
                new KeyValuePair<string, long>("_weather", WeatherId), new KeyValuePair<string, long>("_charge", report.chargeId),
                new KeyValuePair<string, long>("_player", report.playerId), new KeyValuePair<string, long>("_presenter", PresenterId) })
            {
                var field = Regex.Match(block, "^  " + Regex.Escape(pair.Key) + @": \{fileID: (-?\d+)\}$", RegexOptions.Multiline);
                if (!field.Success || long.Parse(field.Groups[1].Value, CultureInfo.InvariantCulture) != pair.Value)
                    throw new InvalidOperationException("磁盘引导引用不匹配，拒绝自动重载：" + pair.Key);
            }
            if (!Regex.IsMatch(block, @"^  m_Enabled: 1$", RegexOptions.Multiline)) throw new InvalidOperationException("磁盘引导未启用，保留用户配置。");
            var delay = Regex.Match(block, @"^  _delaySeconds: ([^\n]+)$", RegexOptions.Multiline);
            if (!delay.Success || !float.TryParse(delay.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) ||
                !Mathf.Approximately(seconds, .4f)) throw new InvalidOperationException("磁盘引导延时不匹配，拒绝自动重载。");
            var text = Regex.Match(block, @"^  _text: (.+)$", RegexOptions.Multiline);
            if (!text.Success || !text.Groups[1].Value.StartsWith("\"", StringComparison.Ordinal) ||
                JsonUtility.FromJson<JsonText>("{\"value\":" + text.Groups[1].Value + "}").value != HintText)
                throw new InvalidOperationException("磁盘引导文案不匹配，拒绝自动重载。");
            VerifyBlocks(memory, disk, report.weatherGameObjectId, hintId, report);
            report.memoryDiskDifferentBlocks = 2; report.reloadOnlyHintDifference = true;
            if (scene.isDirty || Hash(ScenePath) != report.diskHashBefore)
                throw new IOException("验证后场景变脏或磁盘发生外部改动，拒绝重载。");
            report.loadedScenesBefore = LoadedScenePaths();
            Scene originalScene = scene;
            var others = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Where(value => value != originalScene).Select(value => new OtherSceneState { scene = value, dirty = value.isDirty }).ToArray();
            Scene keepAlive = default;
            bool originalWasActive = SceneManager.GetActiveScene() == scene;
            try
            {
                // Unity 不允许关闭最后一张普通场景；临时空场景仅维持编辑器，随后立即移除。
                if (SceneManager.sceneCount == 1) keepAlive = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                if (scene.isDirty || Hash(ScenePath) != report.diskHashBefore) throw new IOException("重载前内容发生变化，保留当前场景。");
                if (!EditorSceneManager.CloseScene(scene, true)) throw new IOException("不能关闭经过验证的干净旧场景。");
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                if (!scene.IsValid() || !scene.isLoaded) throw new IOException("不能重载已有引导的 GameScenes。");
                if (originalWasActive) SceneManager.SetActiveScene(scene);
                foreach (var other in others)
                    if (!other.scene.IsValid() || !other.scene.isLoaded || other.scene.isDirty != other.dirty)
                        throw new InvalidOperationException("其它已加载场景或其脏状态发生变化，停止后续操作。");
                report.otherLoadedScenesPreserved = true; report.reloadedVerifiedOfflineHint = true;
            }
            finally
            {
                if (keepAlive.IsValid() && keepAlive.isLoaded && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(keepAlive, true);
                report.loadedScenesAfter = LoadedScenePaths();
            }
            return true;
        }

        private static string[] LoadedScenePaths() => Enumerable.Range(0, SceneManager.sceneCount)
            .Select(SceneManager.GetSceneAt).Select(scene => scene.path).ToArray();

        private static void RecordReferences(Report report, PressurePlateWeather weather, DualPlateCharge charge,
            PlayerController player, ScreenTextPresenter presenter)
        {
            report.weatherId = Id(weather); report.weatherGameObjectId = Id(weather.gameObject);
            report.chargeId = Id(charge); report.playerId = Id(player); report.presenterId = Id(presenter);
            report.weatherPath = Hierarchy(weather.transform); report.chargePath = Hierarchy(charge.transform);
            report.presenterPath = Hierarchy(presenter.transform);
            var collider = charge.GetComponent<BoxCollider2D>(); var visual = charge.GetComponent<ChargeAreaVisual>();
            if (collider == null || !collider.isTrigger || visual == null)
                throw new InvalidOperationException("原中央蓄力框的 Trigger 或金线表现缺失；不擅自添加或重建。");
            report.chargeColliderId = Id(collider); report.chargeAreaVisualId = Id(visual);
            report.chargeLocalSize = collider.size; report.chargeLocalOffset = collider.offset;
            report.chargeWorldCenter = charge.transform.TransformPoint(collider.offset);
        }

        private static void Validate(StarWeatherCenterHint hint, PressurePlateWeather weather, DualPlateCharge charge,
            PlayerController player, ScreenTextPresenter presenter)
        {
            if (!hint.enabled) throw new InvalidOperationException("已有引导组件停用，保留用户配置并停止。");
            var data = new SerializedObject(hint);
            foreach (var pair in new[] { new KeyValuePair<string, Object>("_weather", weather), new KeyValuePair<string, Object>("_charge", charge),
                new KeyValuePair<string, Object>("_player", player), new KeyValuePair<string, Object>("_presenter", presenter) })
                if (data.FindProperty(pair.Key).objectReferenceValue != pair.Value) throw new InvalidOperationException("星天气引导引用不匹配：" + pair.Key);
            if (!Mathf.Approximately(data.FindProperty("_delaySeconds").floatValue, .4f) || data.FindProperty("_text").stringValue != HintText)
                throw new InvalidOperationException("已有引导文本或延时与本次内容不一致，保留用户配置并停止。");
        }

        private static void VerifyBaseline(string disk, string memory, Report report)
        {
            var first = Blocks(disk); var second = Blocks(memory);
            var different = first.Keys.Union(second.Keys).Where(id => !first.TryGetValue(id, out string a) ||
                !second.TryGetValue(id, out string b) || a != b).ToArray();
            report.memoryDiskDifferentBlocks = different.Length;
            if (different.Length != 0)
                throw new InvalidOperationException("干净内存场景与磁盘有差异，拒绝覆盖外部内容；请重新加载 GameScenes 后重试。块：" + string.Join(",", different.Take(20)));
        }

        private static void VerifyBlocks(string before, string after, GameObject owner, StarWeatherCenterHint hint, Report report)
            => VerifyBlocks(before, after, Id(owner), Id(hint), report);

        private static void VerifyBlocks(string before, string after, long ownerId, long hintId, Report report)
        {
            var first = Blocks(before); var second = Blocks(after); report.originalBlocks = first.Count;
            int changed = 0;
            foreach (var pair in first)
            {
                if (!second.TryGetValue(pair.Key, out string next)) throw new InvalidOperationException("接线删除已有场景块：" + pair.Key);
                if (pair.Value == next) continue;
                if (pair.Key != ownerId || StripComponents(pair.Value) != StripComponents(next))
                    throw new InvalidOperationException("检测到原 Weather 组件列表以外的既有对象变化：" + pair.Key);
                var originalComponents = Components(pair.Value); originalComponents.Add(hintId);
                if (!originalComponents.SequenceEqual(Components(next))) throw new InvalidOperationException("原 Weather 组件顺序或引用被改动。");
                changed++;
            }
            var additions = second.Keys.Where(id => !first.ContainsKey(id)).ToArray();
            if (changed != 1 || additions.Length != 1 || additions[0] != hintId)
                throw new InvalidOperationException("预期只追加一个组件和一条 Weather 组件引用；实际改变原块 " + changed + "，新增 " + additions.Length);
            if (!second[hintId].StartsWith("--- !u!114 &", StringComparison.Ordinal)) throw new InvalidOperationException("新增块不是预期 MonoBehaviour。");
            report.changedOriginalBlocks = changed; report.addedBlocks = additions.Length; report.existingSceneBlocksPreserved = true;
        }

        private static Dictionary<long, string> Blocks(string path)
        {
            string source = File.ReadAllText(path).Replace("\r\n", "\n");
            var matches = Regex.Matches(source, @"^--- !u!\d+ &(-?\d+).*$", RegexOptions.Multiline);
            var result = new Dictionary<long, string>();
            for (int i = 0; i < matches.Count; i++)
            { int start = matches[i].Index, end = i + 1 < matches.Count ? matches[i + 1].Index : source.Length; result.Add(long.Parse(matches[i].Groups[1].Value), source.Substring(start, end - start)); }
            if (result.Count == 0) throw new InvalidDataException("场景没有 YAML 对象块。");
            return result;
        }
        private static List<long> Components(string block) => Regex.Matches(Regex.Match(block, @"  m_Component:.*?(?=  m_Layer:)", RegexOptions.Singleline).Value,
            @"fileID: (-?\d+)").Cast<Match>().Select(m => long.Parse(m.Groups[1].Value)).ToList();
        private static string StripComponents(string block) => Regex.Replace(block, @"  m_Component:.*?(?=  m_Layer:)", "", RegexOptions.Singleline);
        private static T ReadReference<T>(Object owner, string field) where T : Object
        {
            if (owner == null) throw new InvalidOperationException("接线源对象为空：" + field);
            var property = new SerializedObject(owner).FindProperty(field);
            var result = property == null ? null : property.objectReferenceValue as T;
            if (result == null) throw new InvalidOperationException("原对象缺少有效引用：" + field); return result;
        }
        private static void Reference(SerializedObject data, string field, Object value)
        { var property = data.FindProperty(field); if (property == null) throw new MissingFieldException(data.targetObject.GetType().Name, field); property.objectReferenceValue = value; }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static long Id(Object value) => unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(value).targetObjectId);
        private static string Hierarchy(Transform value) => value.parent == null ? value.name : Hierarchy(value.parent) + "/" + value.name;
        private static string Hash(string path)
        { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", ""); }
    }
}
#endif
