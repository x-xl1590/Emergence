using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.Ending;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只复用第四关已有出口和结局入口组件；不生成地图、玩家或新运行时流程。</summary>
    public static class Level04EndingSetup
    {
        public const string ScenePath = "Assets/Scenes/GameScenes.unity";
        public const string EndingPath = "Assets/Scenes/EndingScene.unity";
        public const string CheckpointName = "Checkpoint 第四关结局前检查点";
        public static readonly Vector3 CheckpointPosition = new Vector3(145.75f, 16.82f, 0f);
        private static readonly Vector3 ExitPosition = new Vector3(147f, 16.82f, 0f);
        private const string ExitHierarchy = "World/20_Levels 关卡玩法/L04 第四关/60_Transfers 出口与检查点/end2 (1)/Level End (1)";

        [Serializable]
        public sealed class Report
        {
            public string status;
            public string scene;
            public string destination;
            public string exitPath;
            public Vector3 exitPosition;
            public Vector3 checkpointPosition;
            public string checkpointId;
            public bool previousLevelEndDisabled;
            public bool originalColliderUnchanged;
            public bool originalExitArtworkUnchanged;
            public bool sourceEndingEntranceUnchanged;
            public bool sourceReferencesReused;
            public bool checkpointOutsideTrigger;
            public bool continuousFloorAndNoWallCells;
            public string beforeSceneHash;
            public string afterSceneHash;
        }

        public static void Install()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            Check(scene.IsValid() && scene.isLoaded, "请先打开 GameScenes；工具不会切换当前工作场景。");
            InstallInScene(scene);
            Debug.Log("第四关原出口已复用结局切换流程；菜单不自动保存，可撤销并核对后保存。");
        }

        public static void ApplyBatch()
        {
            Check(Application.isBatchMode, "ApplyBatch 仅允许隔离批处理工程，正式编辑器使用明确菜单。");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var report = InstallInScene(scene);
            string reportPath = Argument("-level04EndingReport", "Logs/Level04Ending/setup.json");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            string backup = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(reportPath)), "GameScenes.before-Level04Ending.unity");
            Check(!File.Exists(backup), "接线备份已存在；请指定新的报告目录以保留原备份。");
            File.Copy(ScenePath, backup);
            report.beforeSceneHash = Hash(ScenePath);
            Check(EditorSceneManager.SaveScene(scene), "接线场景保存失败。");
            report.afterSceneHash = Hash(ScenePath);
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("LEVEL04_ENDING_SETUP_PASS " + reportPath);
        }

        public static Report InstallInScene(Scene scene)
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode && scene.IsValid() && scene.isLoaded,
                "仅在编辑模式的已加载场景中接线。");
            Check(false, "旧接线已停用：这里是嗅觉迷宫出口，不能改成结局入口。请保留 LevelEnd 的 Smell 门槛和原目的地。");
            Check(scene.path == ScenePath, "只允许修改正式 GameScenes 副本。");
            var exit = FindGo(scene, 674109126UL);
            Check(Hierarchy(exit.transform) == ExitHierarchy, "第四关出口身份或路径已改变，未猜测替代对象。");
            Check(Vector3.Distance(exit.transform.position, ExitPosition) < .001f, "第四关出口坐标已改变。");
            Check(Vector3.Distance(exit.transform.lossyScale, Vector3.one) < .001f, "第四关出口尺寸已改变。");
            var trigger = exit.GetComponent<BoxCollider2D>();
            var oldEnd = exit.GetComponent<LevelEnd>();
            Check(trigger != null && oldEnd != null && trigger.isTrigger && trigger.enabled,
                "缺少原第四关出口触发器或 LevelEnd。");
            Check(Vector2.Distance(trigger.size, Vector2.one) < .001f && trigger.offset.sqrMagnitude < .000001f,
                "原出口触发范围已改变。");
            var originalData = new SerializedObject(oldEnd);
            Check(originalData.FindProperty("_destination").objectReferenceValue == FindGo(scene, 334121948UL).transform,
                "原出口目的地已改变，拒绝覆盖已有新接线。");
            Check(originalData.FindProperty("_respawn").objectReferenceValue != null, "原出口重生控制器缺失。");
            var source = FindGo(scene, 1687930564UL).GetComponent<EndingEntrance>();
            Check(source != null && source.enabled, "原第五关结局入口缺失。");
            var sourceData = new SerializedObject(source);
            Check(sourceData.FindProperty("_scenePath").stringValue == EndingPath, "原结局场景路径已改变。");
            Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == EndingPath), "EndingScene 未启用构建。");
            foreach (string name in new[] { "_save", "_hints", "_fade" })
            {
                var value = sourceData.FindProperty(name).objectReferenceValue as Component;
                Check(value != null && value.gameObject.scene == scene, "结局入口引用缺失或跨场景：" + name);
            }
            // 使用原出口左侧可达地面；静态地形验证不代替随后真实碰撞试玩。
            var floor = FindGo(scene, 876615551UL).GetComponent<Tilemap>();
            var walls = FindGo(scene, 686127331UL).GetComponent<Tilemap>();
            for (int i = 0; i <= 10; i++)
            {
                Vector3 position = Vector3.Lerp(CheckpointPosition, ExitPosition, i / 10f);
                Check(floor.HasTile(floor.WorldToCell(position)), "检查点至出口路径缺少第四关地面。");
                Check(!walls.HasTile(walls.WorldToCell(position)), "检查点至出口路径存在共享墙格。");
            }
            Check(!trigger.OverlapPoint(CheckpointPosition), "结局前检查点必须在触发区外。");
            string colliderJson = EditorJsonUtility.ToJson(trigger);
            var artwork = exit.transform.parent.GetComponent<SpriteRenderer>();
            Check(artwork != null, "原出口外观缺失。");
            string artworkJson = EditorJsonUtility.ToJson(artwork);
            string sourceJson = EditorJsonUtility.ToJson(source);

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("第四关原出口接入结局");
            Undo.RecordObject(oldEnd, "停用旧同场景传送，避免双触发");
            oldEnd.enabled = false;
            var entrance = exit.GetComponent<EndingEntrance>() ?? Undo.AddComponent<EndingEntrance>(exit);
            var checkpoint = exit.transform.Find(CheckpointName);
            if (checkpoint == null)
            {
                var point = new GameObject(CheckpointName);
                Undo.RegisterCreatedObjectUndo(point, "创建第四关结局前检查点");
                point.transform.SetParent(exit.transform, false);
                point.transform.position = CheckpointPosition;
                checkpoint = point.transform;
            }
            Check(Vector3.Distance(checkpoint.position, CheckpointPosition) < .001f, "已有检查点被移动，拒绝覆盖。");
            var identity = checkpoint.GetComponent<SaveIdentity>() ?? Undo.AddComponent<SaveIdentity>(checkpoint.gameObject);
            if (string.IsNullOrWhiteSpace(identity.Id))
            {
                var id = new SerializedObject(identity);
                id.FindProperty("_id").stringValue = Guid.NewGuid().ToString("N");
                id.ApplyModifiedProperties();
            }
            Check(All<SaveIdentity>(scene).Count(id => id.Id == identity.Id) == 1, "检查点存档身份重复。");
            var target = new SerializedObject(entrance);
            target.FindProperty("_scenePath").stringValue = EndingPath;
            target.FindProperty("_checkpoint").objectReferenceValue = checkpoint;
            target.FindProperty("_respawn").objectReferenceValue = originalData.FindProperty("_respawn").objectReferenceValue;
            foreach (string name in new[] { "_save", "_hints", "_fade" })
                target.FindProperty(name).objectReferenceValue = sourceData.FindProperty(name).objectReferenceValue;
            target.FindProperty("_fadeSeconds").floatValue = sourceData.FindProperty("_fadeSeconds").floatValue;
            foreach (string name in new[] { "_missingMessage", "_unavailableMessage" })
                target.FindProperty(name).stringValue = sourceData.FindProperty(name).stringValue;
            target.ApplyModifiedProperties();
            entrance.enabled = true;
            Check(EditorJsonUtility.ToJson(trigger) == colliderJson, "原触发器发生额外变化。");
            Check(EditorJsonUtility.ToJson(artwork) == artworkJson, "原出口外观发生额外变化。");
            Check(EditorJsonUtility.ToJson(source) == sourceJson, "第五关结局入口发生额外变化。");
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undo);
            return new Report
            {
                status = "passed", scene = scene.path, destination = EndingPath, exitPath = ExitHierarchy,
                exitPosition = exit.transform.position, checkpointPosition = checkpoint.position, checkpointId = identity.Id,
                previousLevelEndDisabled = !oldEnd.enabled, originalColliderUnchanged = true,
                originalExitArtworkUnchanged = true, sourceEndingEntranceUnchanged = true,
                sourceReferencesReused = true, checkpointOutsideTrigger = true, continuousFloorAndNoWallCells = true
            };
        }

        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static GameObject FindGo(Scene scene, ulong id) => All<Transform>(scene)
            .Single(t => GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject).targetObjectId == id).gameObject;
        private static string Hierarchy(Transform t) => t.parent == null ? t.name : Hierarchy(t.parent) + "/" + t.name;
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        private static string Argument(string key, string fallback)
        { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        private static string Hash(string path)
        { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    }
}
