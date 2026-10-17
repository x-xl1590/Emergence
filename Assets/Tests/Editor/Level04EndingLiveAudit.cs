using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.Ending;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>明确请求驱动的只读检查；不自动接线、不保存场景、不切换工作场景。</summary>
    [InitializeOnLoad]
    public static class Level04EndingLiveAudit
    {
        private const string FormalProject = "C:/Users/hecai65647/Documents/GitHub/Emergence";
        private const string Workspace = "C:/Users/hecai65647/Desktop/5人聚光灯/output/Level04Ending_20261017";
        private const string ScenePath = "Assets/Scenes/GameScenes.unity";
        private const string EndingPath = "Assets/Scenes/EndingScene.unity";
        private const string RequestPath = Workspace + "/live-audit.request.json";
        private const string ResultPath = Workspace + "/live-audit.result.json";
        private const string SessionKey = "Perception.Level04EndingLiveAudit.LastRequest";
        private static double _nextPoll;

        [Serializable] private sealed class Request { public string requestId; public string action; }
        [Serializable] public sealed class SceneState { public int handle; public string path; public string name; public bool dirty; public bool active; }
        [Serializable] public sealed class Report
        {
            public string requestId;
            public string action;
            public string status;
            public string error;
            public string timestampUtc;
            public string project;
            public SceneState[] before;
            public SceneState[] after;
            public bool gameSceneInitiallyLoaded;
            public bool gameSceneInitiallyDirty;
            public bool openedAdditively;
            public bool closedOnlyAuditScene;
            public bool existingScenesPreserved;
            public bool activeScenePreserved;
            public string sceneHashBefore;
            public string sceneHashAfter;
            public bool diskSceneUnchanged;
            public string[] checks;
        }

        static Level04EndingLiveAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 1.5;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/');
            if (!string.Equals(project, FormalProject, StringComparison.OrdinalIgnoreCase) || !File.Exists(RequestPath)) return;
            Request request;
            try { request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath)); }
            catch { return; }
            if (request == null || string.IsNullOrWhiteSpace(request.requestId) || request.requestId.Length > 160 ||
                SessionState.GetBool(SessionKey + "." + request.requestId, false)) return;
            SessionState.SetBool(SessionKey + "." + request.requestId, true);
            var report = new Report { requestId = request.requestId, action = request.action, project = project,
                timestampUtc = DateTime.UtcNow.ToString("O"), before = Inventory() };
            try
            {
                if (request.action == "inventory") report.status = "passed";
                else if (request.action == "verify") Verify(report);
                else throw new InvalidOperationException("只接受 inventory 或 verify，只读工具未执行其他动作。");
            }
            catch (Exception exception) { report.status = "failed"; report.error = exception.ToString(); }
            finally
            {
                report.after = Inventory();
                report.existingScenesPreserved = SameScenes(report.before, report.after);
                report.activeScenePreserved = ActiveHandle(report.before) == ActiveHandle(report.after);
                if (!report.existingScenesPreserved || !report.activeScenePreserved)
                { report.status = "failed"; report.error = (report.error ?? "") + " 工作场景清单/dirty/active 状态变化。"; }
                Directory.CreateDirectory(Workspace);
                File.WriteAllText(ResultPath, JsonUtility.ToJson(report, true));
                Debug.Log("LEVEL04_ENDING_LIVE_AUDIT " + report.status + " " + request.action);
            }
        }

        private static void Verify(Report report)
        {
            Scene originalActive = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            report.gameSceneInitiallyLoaded = scene.IsValid() && scene.isLoaded;
            report.gameSceneInitiallyDirty = report.gameSceneInitiallyLoaded && scene.isDirty;
            if (report.gameSceneInitiallyDirty)
            {
                report.status = "refused-dirty-game-scene";
                report.error = "内存 GameScenes 有未保存编辑；只读工具未重新载入、接线或保存。";
                return;
            }
            report.sceneHashBefore = Hash(ScenePath);
            try
            {
                if (!report.gameSceneInitiallyLoaded)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                    report.openedAdditively = true;
                }
                Check(scene.IsValid() && scene.isLoaded, "GameScenes 未成功载入。");
                Check(!scene.isDirty, "检查前 GameScenes 已出现未保存变更，拒绝读取为正式已保存结果。");
                var checks = new List<string>();
                var exit = FindGo(scene, 674109126UL);
                Check(Hierarchy(exit.transform) == "World/20_Levels 关卡玩法/L04 第四关/60_Transfers 出口与检查点/end2 (1)/Level End (1)", "原第四关出口身份不匹配。");
                Check(Near(exit.transform.position, new Vector3(147, 16.82f, 0)) && Near(exit.transform.lossyScale, Vector3.one), "原出口位置或缩放变化。");
                var box = exit.GetComponent<BoxCollider2D>();
                Check(box != null && Id(box) == 674109129UL && box.enabled && box.isTrigger &&
                    Vector2.Distance(box.size, Vector2.one) < .001f && box.offset.sqrMagnitude < .000001f, "原出口 Collider 配置变化。");
                var old = exit.GetComponent<LevelEnd>();
                Check(old != null && Id(old) == 674109128UL && !old.enabled, "旧 LevelEnd 未停用，存在双回调风险。");
                var oldData = new SerializedObject(old);
                Check(Id(oldData.FindProperty("_destination").objectReferenceValue) == 334121949UL &&
                    Id(oldData.FindProperty("_respawn").objectReferenceValue) == 1508458338UL, "旧 LevelEnd 原字段被覆盖。");
                checks.Add("原出口坐标/Collider保留，旧同场景传送仅停用");
                var art = exit.transform.parent.GetComponent<SpriteRenderer>();
                Check(art != null && art.sprite != null && art.enabled, "原出口外观缺失。");
                Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(art.sprite, out string spriteGuid, out long spriteId) &&
                    spriteGuid == "a86470a33a6bf42c4b3595704624658b" && spriteId == -2413806693520163455L, "原出口图片变化。");
                checks.Add("原出口图片保留");
                var entrance = exit.GetComponent<EndingEntrance>();
                Check(entrance != null && entrance.enabled && exit.GetComponents<EndingEntrance>().Length == 1, "新结局入口缺失或重复。");
                var data = new SerializedObject(entrance);
                Check(data.FindProperty("_scenePath").stringValue == EndingPath, "结局目标错误。");
                Check(Id(data.FindProperty("_respawn").objectReferenceValue) == 1508458338UL,
                    "新入口未显式复用原 Level Flow 的 PlayerRespawn。");
                var checkpoint = data.FindProperty("_checkpoint").objectReferenceValue as Transform;
                Check(checkpoint != null && checkpoint.gameObject.scene == scene && checkpoint.parent == exit.transform &&
                    checkpoint.name == "Checkpoint 第四关结局前检查点" && Near(checkpoint.position, new Vector3(145.75f, 16.82f, 0)), "独立检查点位置或引用错误。");
                Vector3 localPoint = box.transform.InverseTransformPoint(checkpoint.position);
                Check(Mathf.Abs(localPoint.x - box.offset.x) > box.size.x * .5f + .35f, "检查点过于靠近触发区。");
                var identity = checkpoint.GetComponent<SaveIdentity>();
                Check(identity != null && !string.IsNullOrWhiteSpace(identity.Id) && All<SaveIdentity>(scene).Count(i => i.Id == identity.Id) == 1, "独立检查点存档身份无效。");
                checks.Add("新入口目标与独立安全侧检查点/SaveIdentity正确");
                var source = FindGo(scene, 1687930564UL).GetComponent<EndingEntrance>();
                Check(source != null && source.enabled && Id(source) == 1687930566UL &&
                    Near(source.transform.position, new Vector3(196.14f, 32.53f, -.057593215f)), "原第五关结局入口变化。");
                var sourceData = new SerializedObject(source);
                Check(sourceData.FindProperty("_scenePath").stringValue == EndingPath &&
                    Id(sourceData.FindProperty("_checkpoint").objectReferenceValue) == 1973909053UL, "原第五关目标/检查点变化。");
                string[] fields = { "_save", "_hints", "_fade" };
                ulong[] ids = { 1508458339UL, 1414276847UL, 1640388616UL };
                for (int i = 0; i < fields.Length; i++)
                {
                    Object reference = sourceData.FindProperty(fields[i]).objectReferenceValue;
                    Check(reference is Component component && component.gameObject.scene == scene && Id(reference) == ids[i] &&
                        data.FindProperty(fields[i]).objectReferenceValue == reference, "原结局引用不匹配或未复用：" + fields[i]);
                }
                Check(Mathf.Approximately(data.FindProperty("_fadeSeconds").floatValue, 1f) &&
                    Mathf.Approximately(sourceData.FindProperty("_fadeSeconds").floatValue, 1f), "原淡出参数变化。");
                checks.Add("复用同场景保存/字幕/淡出，原第五关入口保持");
                var guide = FindGo(scene, 1366710242UL);
                Check(Near(guide.transform.position, new Vector3(142.5f, 16, 0)), "原第四关引导位置变化。");
                var dialogue = guide.GetComponent<DialogueTrigger>();
                Check(dialogue != null && dialogue.enabled, "原第四关引导组件缺失。");
                var guideData = new SerializedObject(dialogue);
                var lines = guideData.FindProperty("_lines");
                Check(lines.arraySize == 1 && guideData.FindProperty("_requiresVision").boolValue &&
                    Id(guideData.FindProperty("_flow").objectReferenceValue) == 1703722153UL, "原第四关引导接线变化。");
                string text = lines.GetArrayElementAtIndex(0).FindPropertyRelative("_text").stringValue;
                Check(text.Contains("靠嗅觉") && text.Contains("摸索着出路"), "原嗅觉引导文案变化。");
                Check(guide.GetComponent<SaveIdentity>().Id == "f68324b1409b42739cd3eaf47784d78", "原引导存档身份变化。");
                checks.Add("第四关原嗅觉引导与存档身份保留");
                Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == EndingPath), "EndingScene 未启用构建。");
                Check(!scene.isDirty, "只读检查后目标场景出现未保存变化。");
                report.checks = checks.ToArray();
                report.status = "passed";
            }
            finally
            {
                if (report.openedAdditively && scene.IsValid() && scene.isLoaded)
                {
                    // 只移除本次读取打开的副本，不保存、不关闭用户原有场景。
                    report.closedOnlyAuditScene = EditorSceneManager.CloseScene(scene, true);
                    if (!report.closedOnlyAuditScene) throw new InvalidOperationException("无法关闭本次打开的只读场景。");
                }
                if (originalActive.IsValid() && originalActive.isLoaded && SceneManager.GetActiveScene() != originalActive)
                    SceneManager.SetActiveScene(originalActive);
                report.sceneHashAfter = Hash(ScenePath);
                report.diskSceneUnchanged = report.sceneHashBefore == report.sceneHashAfter;
                Check(report.diskSceneUnchanged, "检查期间目标磁盘场景发生变化。");
            }
        }

        private static SceneState[] Inventory()
        {
            var result = new List<SceneState>();
            Scene active = SceneManager.GetActiveScene();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s.isLoaded) result.Add(new SceneState { handle = s.handle, path = s.path, name = s.name, dirty = s.isDirty, active = s == active });
            }
            return result.ToArray();
        }
        private static bool SameScenes(SceneState[] a, SceneState[] b) => a.Length == b.Length && a.All(x =>
            b.Any(y => x.handle == y.handle && x.path == y.path && x.name == y.name && x.dirty == y.dirty));
        private static int ActiveHandle(SceneState[] states) => states.FirstOrDefault(s => s.active)?.handle ?? -1;
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        private static GameObject FindGo(Scene scene, ulong id) => All<Transform>(scene).Single(t => Id(t.gameObject) == id).gameObject;
        private static ulong Id(Object value) => value == null ? 0UL : GlobalObjectId.GetGlobalObjectIdSlow(value).targetObjectId;
        private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < .001f;
        private static string Hierarchy(Transform t) => t.parent == null ? t.name : Hierarchy(t.parent) + "/" + t.name;
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    }
}
