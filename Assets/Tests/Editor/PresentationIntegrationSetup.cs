using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>仅在编辑器迁移表现，原场景的机关、碰撞与存档身份保持原对象。</summary>
    [InitializeOnLoad]
    public static partial class PresentationIntegrationSetup
    {
        private const string ReportDir = "Logs/PresentationIntegration";
        static PresentationIntegrationSetup()
        {
            EditorApplication.update += Poll;
            Application.logMessageReceived += CaptureCheckLog;
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(ReportDir + "/compiled.txt", DateTime.Now.ToString("o"));
        }
        private static void CaptureCheckLog(string message, string stack, LogType type)
        {
            if (message.Contains("_CHECKS_") || message.Contains("_PASS") || message.Contains("_FAIL") || type == LogType.Error || type == LogType.Exception)
                File.AppendAllText(ReportDir + "/checks.log", DateTime.Now.ToString("HH:mm:ss") + " " + type + " " + message + "\n" + stack + "\n");
        }
        private static void Poll()
        {
            const string request = ReportDir + "/request.txt";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string command;
            try { command = File.ReadAllText(request).Trim(); }
            catch (IOException) { return; }
            File.Delete(request);
            try
            {
                if (command == "inspect") Inspect();
                if (command == "hierarchy") SceneHierarchyOrganizer.Organize();
                if (command == "hierarchy-audit") ProjectAuditReport.Export();
                if (command == "enemy-size") MatchMovingEnemyHeight();
                if (command == "tilemap-inspect") TilemapLayerOrganizer.Inspect();
                if (command == "tilemap-organize") TilemapLayerOrganizer.Organize();
                if (command == "level-palettes") LevelTilePaletteBuilder.Build();
                if (command == "l02-plate") WireSecondLevelPlate();
                if (command == "mechanism-organize") MechanismVisualOrganizer.Organize();
                if (command == "geometry") InspectGeometry();
                if (command == "install") Install();
                if (command == "walk") PlayerWalkChecks.Run();
                if (command == "ui") InteractionUiChecks.Run();
                if (command == "save") SaveSystemChecks.Run();
                if (command == "return-title") SaveSystemChecks.RunReturnToTitle();
                if (command == "verify") Verify();
                if (command == "death-feedback") VerifyDeathFeedback();
                if (command == "runtime") PresentationRuntimeChecks.Run();
                if (command == "game")
                {
                    if (EditorSceneManager.SaveOpenScenes()) EditorSceneManager.OpenScene(SaveSystemSetup.GameScene);
                }
                if (command == "title")
                {
                    if (EditorSceneManager.SaveOpenScenes()) EditorSceneManager.OpenScene(SaveSystemSetup.TitleScene);
                }
                File.WriteAllText(ReportDir + "/result.txt", "PASS " + command);
            }
            catch (Exception ex) { File.WriteAllText(ReportDir + "/result.txt", ex.ToString()); Debug.LogException(ex); }
        }
        private static T GetOrAdd<T>(GameObject owner) where T : Component
        {
            // Unity 的已销毁原生对象仍可能有托管包装；不能用 ?? 判断组件有效性。
            var component = owner.GetComponent<T>();
            if (component == null) { owner.AddComponent<T>(); component = owner.GetComponent<T>(); }
            if (component == null) throw new Exception("无法添加组件 " + typeof(T).Name + "：" + PathOf(owner.transform));
            return component;
        }
        public static void InspectGeometry()
        {
            var local = SceneManager.GetSceneByPath(SaveSystemSetup.GameScene);
            var localWalls = All<Tilemap>(local).Where(t => t.GetComponent<TilemapCollider2D>() != null).ToArray();
            var report = new StringBuilder();
            foreach (var path in Directory.GetFiles("Assets/_IntegrationSources", "*.unity"))
            {
                var scene = EditorSceneManager.OpenScene(path.Replace('\\', '/'), OpenSceneMode.Additive);
                foreach (var map in All<Tilemap>(scene).Where(t => t.GetComponent<TilemapCollider2D>() != null))
                {
                    int count = 0, missing = 0, extra = 0;
                    var bounds = new Bounds(); bool first = true;
                    foreach (var cell in map.cellBounds.allPositionsWithin)
                    {
                        if (!map.HasTile(cell)) continue;
                        count++; Vector3 point = map.GetCellCenterWorld(cell);
                        if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
                        if (!localWalls.Any(w => w.HasTile(w.WorldToCell(point)))) missing++;
                    }
                    foreach (var w in localWalls)
                        foreach (var cell in w.cellBounds.allPositionsWithin)
                        {
                            Vector3 point = w.GetCellCenterWorld(cell);
                            if (w.HasTile(cell) && bounds.Contains(point) && !map.HasTile(map.WorldToCell(point))) extra++;
                        }
                    report.AppendLine(Path.GetFileName(path) + " " + map.name + " count=" + count + " sourceOnly=" + missing + " localOnlyInBounds=" + extra + " bounds=" + bounds);
                }
                EditorSceneManager.CloseScene(scene, true);
            }
            File.WriteAllText(ReportDir + "/geometry.txt", report.ToString());
        }
        public static void Inspect()
        {
            Directory.CreateDirectory(ReportDir);
            var report = new StringBuilder();
            Scene original = SceneManager.GetActiveScene();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var loaded = SceneManager.GetSceneAt(i);
                report.AppendLine("OPEN " + loaded.path + " dirty=" + loaded.isDirty);
            }
            foreach (string path in new[] { SaveSystemSetup.GameScene, SaveSystemSetup.TitleScene }
                .Concat(Directory.GetFiles("Assets/_IntegrationSources", "*.unity")))
            {
                string normalized = path.Replace('\\', '/');
                var scene = SceneManager.GetSceneByPath(normalized);
                bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                if (!alreadyOpen) scene = EditorSceneManager.OpenScene(normalized, OpenSceneMode.Additive);
                report.AppendLine("SCENE " + path);
                foreach (var t in All<Transform>(scene))
                {
                    var components = t.GetComponents<Component>().Where(c => c != null).ToArray();
                    if (components.Length == 1 && t.parent != null) continue;
                    report.AppendLine(PathOf(t) + " pos=" + t.position + " scale=" + t.lossyScale + " active=" + t.gameObject.activeInHierarchy +
                        " : " + string.Join(",", components.Select(c => c.GetType().Name)));
                    var map = t.GetComponent<Tilemap>();
                    if (map != null) report.AppendLine("  cells=" + map.cellBounds + " tiles=" + map.GetUsedTilesCount());
                }
                if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
            }
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            File.WriteAllText(ReportDir + "/scene-inventory.txt", report.ToString());
            Debug.Log("PRESENTATION_INSPECT_PASS");
        }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
