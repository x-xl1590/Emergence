using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在隔离目录验证真实 JSON 写入和检查点事件，不接触玩家正式槽位。</summary>
    public static class CheckpointAutoSaveChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly List<string> Results = new List<string>();

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许在隔离工程检查自动存档。");
            int exit = 0;
            int oldSlot = SaveSession.Slot;
            string oldDirectory = SaveRepository.EditorTestDirectory;
            GameObject root = null;
            GameSaveController saves = null;
            bool subscribed = false;
            string directory = Path.GetFullPath("Logs/CheckpointAutoSave/" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            SaveRepository.EditorTestDirectory = directory;
            try
            {
                // 编辑态打开现有场景只提供合法 ScenePath，不运行标题、不保存场景。
                EditorSceneManager.OpenScene("Assets/Scenes/Start Scene.unity", OpenSceneMode.Single);
                root = new GameObject("Checkpoint Auto Save Fixture"); root.SetActive(false);
                var flow = root.AddComponent<LevelFlow>();
                var respawn = root.AddComponent<PlayerRespawn>();
                var senses = root.AddComponent<SenseController>();
                var points = new List<Transform>();
                for (int i = 0; i < 6; i++)
                {
                    var point = new GameObject("Point " + i); point.transform.SetParent(root.transform);
                    Set(point.AddComponent<SaveIdentity>(), "_id", "checkpoint-" + i);
                    points.Add(point.transform);
                }
                points[2].gameObject.AddComponent<BoxCollider2D>().isTrigger = true;
                var trigger = points[2].gameObject.AddComponent<RespawnPointTrigger>();
                Set(respawn, "_respawnPoint", points[0]);
                saves = root.AddComponent<GameSaveController>();
                Set(saves, "_flow", flow); Set(saves, "_respawn", respawn); Set(saves, "_senses", senses);
                Invoke(saves, "Awake"); Invoke(saves, "OnEnable"); subscribed = true;
                SaveSession.SelectSlot(0);
                Commit(respawn, points[1]); Invoke(saves, "LateUpdate");
                Check(!SaveRepository.Local.Exists(1), "初始化/读档恢复阶段的检查点事件不覆盖第一槽");
                Invoke(saves, "OnGameplayStarted");
                Check(!SaveRepository.Local.Exists(1), "启动游戏本身不创建新增检查点快照");

                Commit(respawn, points[2], () => { trigger.RestoreActivated(); senses.Unlock(SenseKind.Vision); });
                Check(!SaveRepository.Local.Exists(1), "检查点事件先排队，等待同帧状态更新完整");
                Invoke(saves, "LateUpdate");
                var data = Read(1);
                Check(data.CheckpointId == "checkpoint-2" && data.UnlockedSenses == (int)SenseKind.Vision &&
                    data.Objects.Any(item => item.Id == "checkpoint-2" && item.CheckpointActivated), "第一槽包含新落点、感官与一次性触发状态");
                Check(SaveSession.Slot == 0 && !SaveRepository.Local.Exists(2) && !SaveRepository.Local.Exists(3),
                    "未手动保存也能自动写第一槽，不抢占当前槽、不碰其它槽");
                string first = File.ReadAllText(Path.Combine(directory, "slot-1.json"));
                Commit(respawn, points[2]); Invoke(saves, "LateUpdate");
                Check(File.ReadAllText(Path.Combine(directory, "slot-1.json")) == first, "重复登记同一点不产生新增快照");

                Check(saves.SaveToSlot(3), "第三槽仍可手动保存");
                string third = File.ReadAllText(Path.Combine(directory, "slot-3.json"));
                Check(saves.SaveToSlot(2) && SaveSession.Slot == 2, "手动保存仍按原规则绑定第二槽");
                Commit(respawn, points[3]); Invoke(saves, "LateUpdate");
                Check(Read(1).CheckpointId == "checkpoint-3" && Read(2).CheckpointId == "checkpoint-3" && SaveSession.Slot == 2,
                    "新检查点额外写第一槽，同时保留当前第二槽原自动保存规则");
                Check(File.ReadAllText(Path.Combine(directory, "slot-3.json")) == third, "未选中的第三槽不变");
                first = File.ReadAllText(Path.Combine(directory, "slot-1.json"));
                senses.Unlock(SenseKind.Hearing); Invoke(saves, "LateUpdate");
                Check((Read(2).UnlockedSenses & (int)SenseKind.Hearing) != 0 &&
                    File.ReadAllText(Path.Combine(directory, "slot-1.json")) == first, "解锁感官仍只触发原当前槽保存规则");

                Check(saves.SaveToSlot(1), "第一槽手动保存规则保留");
                first = File.ReadAllText(Path.Combine(directory, "slot-1.json"));
                Commit(respawn, points[4]); Invoke(saves, "LateUpdate");
                Check(Read(1).CheckpointId == "checkpoint-4" && File.ReadAllText(Path.Combine(directory, "slot-1.json.bak")) == first,
                    "当前槽为第一槽时只写一次，备份仍是前一个检查点");
                Commit(respawn, points[1]); Invoke(saves, "LateUpdate");
                Check(Read(1).CheckpointId == "checkpoint-1", "返回之前到过的不同重生点仍保存当前落点");
                Commit(respawn, points[5]); Invoke(saves, "OnApplicationQuit");
                Check(Read(1).CheckpointId == "checkpoint-5", "到达后同帧退出仍写入待保存检查点");
            }
            catch (Exception error) { exit = 1; Results.Add(error.ToString()); Debug.LogException(error); }
            finally
            {
                if (subscribed) Invoke(saves, "OnDisable");
                if (root != null) Object.DestroyImmediate(root);
                SaveSession.SelectSlot(oldSlot);
                SaveRepository.EditorTestDirectory = oldDirectory;
            }
            File.WriteAllLines(Path.Combine(directory, "results.txt"), Results);
            Debug.Log(exit == 0 ? "CHECKPOINT_AUTO_SAVE_PASS " + directory : "CHECKPOINT_AUTO_SAVE_FAIL");
            EditorApplication.Exit(exit);
        }

        private static SaveData Read(int slot)
        {
            if (!SaveRepository.Local.TryRead(slot, out var data, out string message)) throw new Exception(message);
            return data;
        }
        private static void Commit(PlayerRespawn respawn, Transform point, Action committed = null) =>
            typeof(PlayerRespawn).GetMethod("CommitCheckpoint", Private).Invoke(respawn, new object[] { point, committed });
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
        private static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
            Results.Add("PASS " + message);
        }
    }
}
