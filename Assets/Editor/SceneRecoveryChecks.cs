using System;
using System.IO;
using System.Linq;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Editor
{
    /// <summary>在真实 Play Mode 中回归恢复场景；只改运行时对象，不保存编辑场景。</summary>
    [InitializeOnLoad]
    public static class SceneRecoveryChecks
    {
        private const string Prefix = "Perception.SceneRecoveryChecks.";
        private const string OutputKey = Prefix + "Output";
        private const string StageKey = Prefix + "Stage";
        private const string DeadlineKey = Prefix + "Deadline";
        private const string ErrorsKey = Prefix + "Errors";
        private const string ResultKey = Prefix + "Succeeded";
        private const string LevelKey = Prefix + "Level";
        private const string ReadyKey = Prefix + "ReadyAt";
        private const string UnlockedKey = Prefix + "Unlocked";
        private const string EnabledKey = Prefix + "Enabled";
        private const string HealthKey = Prefix + "CurrentHealth";
        private const string TargetKey = Prefix + "Target";
        private const string RouteKey = Prefix + "Route";
        private const string FailureKey = Prefix + "Failure";
        private const string GameReadyKey = Prefix + "GameReadyAt";
        private const string BackgroundKey = Prefix + "OriginalRunInBackground";
        private const string BackgroundSetKey = Prefix + "RunInBackgroundChanged";
        private static double _nextUpdate;
        private static Vector3 _moveStart;
        private static float _moveFixedStart;
        private static bool _finishing;
        // 同一目的地的三个出口分别按 Hierarchy 路径排序选取，逐个触发，不能以一个通过代替全部。
        private static readonly int[,] Routes =
        {
            { 2, 3, 0 },
            { 3, 4, 0 },
            { 3, 4, 1 },
            { 3, 4, 2 },
            { 3, 5, 0 },
            { 4, 3, 0 },
            { 1, 2, 0 }
        };

        static SceneRecoveryChecks()
        {
            EditorApplication.update += Update;
            Application.logMessageReceived += CaptureLog;
        }

        public static void Begin(string output)
        {
            Require(string.IsNullOrEmpty(SessionState.GetString(OutputKey, string.Empty)), "已有恢复验证正在运行。");
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "请在编辑模式启动恢复验证。");
            Require(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == GameSceneCatalog.GetPath(GameSceneId.Level01SunlitCourtyard),
                "验证从当前独立第一关启动，且只加载一个编辑场景；不会代为保存或关闭未保存工作。");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "playmode_report.txt"), "SceneRecoveryChecks: real Play Mode\n" + DateTime.Now.ToString("O") + "\n");
            SessionState.SetString(OutputKey, output);
            SessionState.SetString(ErrorsKey, string.Empty);
            SessionState.SetString(FailureKey, string.Empty);
            SessionState.SetBool(ResultKey, false);
            SessionState.SetBool(BackgroundSetKey, false);
            SessionState.SetInt(LevelKey, 2);
            SetStage("Entering", 90f);
            EditorApplication.EnterPlaymode();
        }

        private static void CaptureLog(string condition, string stackTrace, LogType type)
        {
            if (string.IsNullOrEmpty(SessionState.GetString(OutputKey, string.Empty))) return;
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string errors = SessionState.GetString(ErrorsKey, string.Empty);
            string addition = type + ": " + condition + "\n" + stackTrace + "\n";
            SessionState.SetString(ErrorsKey, (errors + addition).Substring(0, Math.Min(60000, errors.Length + addition.Length)));
        }

        private static void Update()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(OutputKey, string.Empty)) || _finishing) return;
            if (EditorApplication.timeSinceStartup < _nextUpdate) return;
            _nextUpdate = EditorApplication.timeSinceStartup + 0.035;
            try
            {
                string stage = SessionState.GetString(StageKey, string.Empty);
                if (stage == "Stopping")
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode) FinishFiles();
                    else if (TimedOut()) EditorApplication.ExitPlaymode();
                    return;
                }
                Require(!TimedOut(), "阶段超时：" + stage + "；当前场景：" + SceneManager.GetActiveScene().path);
                string errors = SessionState.GetString(ErrorsKey, string.Empty);
                Require(string.IsNullOrEmpty(errors), "测试期间出现 Error / Exception / Assert 日志。\n" + errors);
                if (stage == "Entering")
                {
                    if (!EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode && EditorApplication.isCompiling) return;
                    SessionState.SetBool(BackgroundKey, Application.runInBackground);
                    SessionState.SetBool(BackgroundSetKey, true);
                    Application.runInBackground = true;
                    SetReadyDelay(1f);
                    SetStage("Boot", 30f);
                    return;
                }
                Require(EditorApplication.isPlaying, "测试未完成时意外退出 Play Mode。");
                int level = SessionState.GetInt(LevelKey, 2);
                switch (stage)
                {
                    case "Boot":
                        if (!Ready()) return;
                        JumpClean(2, "BaselineLoad");
                        break;
                    case "BaselineLoad":
                        if (!LoadedAndSettled(level)) return;
                        ValidateScene(level);
                        BeginMovement(level);
                        break;
                    case "Movement":
                        // 编辑器更新仍可运行而游戏物理尚未推进，必须等真实固定时间，不能用墙钟伪装物理帧。
                        if (Time.fixedTime - _moveFixedStart < 0.15f) return;
                        CompleteMovement(level);
                        break;
                    case "DeathReady":
                        BeginDeath(level);
                        break;
                    case "Respawn":
                        CompleteRespawn(level);
                        break;
                    case "RouteLoad":
                        if (!LoadedAndSettled(SessionState.GetInt(TargetKey, 2))) return;
                        BeginRoute(SessionState.GetInt(RouteKey, 0));
                        break;
                    case "RouteArrival":
                        if (!LoadedAndSettled(SessionState.GetInt(TargetKey, 3))) return;
                        CompleteRoute(SessionState.GetInt(RouteKey, 0));
                        break;
                    default:
                        throw new InvalidOperationException("未知验证阶段：" + stage);
                }
            }
            catch (Exception error)
            {
                Stop(false, error.ToString());
            }
        }

        private static void ValidateScene(int level)
        {
            Scene scene = SceneManager.GetActiveScene();
            PlayerController player = One<PlayerController>();
            SceneFlowController flow = One<SceneFlowController>();
            PlayerSceneJumpTester tester = One<PlayerSceneJumpTester>();
            PlayerRespawn respawn = One<PlayerRespawn>();
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            Require(player.gameObject.activeInHierarchy && player.enabled && player.CanUseInput && body != null && body.simulated,
                "Player 没有完成活动、输入和刚体交接：" + level);
            Require((int)flow.SceneId == level && tester.IsReady && (int)tester.CurrentScene == level, "场景流程或跳关测试器未接线。");
            Require(Reference(tester, "_flow") == flow, "测试器指向了其他流程控制器。");
            Require(respawn.isActiveAndEnabled && respawn.CurrentRespawnPoint != null, "本关重生点没有接好。");
            Require(Vector3.Distance(player.transform.position, Spawn(level)) < 0.25f &&
                Vector3.Distance(respawn.CurrentRespawnPoint.position, Spawn(level)) < 0.01f,
                "出生位置或重生点不匹配旧地图：" + level + " player=" + player.transform.position.ToString("R") +
                " body=" + body.position.ToString("R") + " expectedSpawn=" + Spawn(level).ToString("R") +
                " checkpoint=" + respawn.CurrentRespawnPoint.position.ToString("R"));
            SenseController senses = player.GetComponent<SenseController>();
            SenseKind expected = Baseline(level);
            Require(senses.Unlocked == expected && senses.Enabled == SenseKind.Vision,
                "干净单关的初始感官错误：" + level + " unlocked=" + senses.Unlocked + " enabled=" + senses.Enabled);
            Tilemap wall = All<Tilemap>().Single(map => map.name == "Walls (1)");
            int tileCount = 0;
            foreach (Vector3Int cell in wall.cellBounds.allPositionsWithin) if (wall.HasTile(cell)) tileCount++;
            int[] counts = { 0, 0, 2194, 958, 9350, 3078 };
            Require(tileCount == counts[level], "本关墙格数变化：" + level + "=" + tileCount);
            foreach (Transform transform in All<Transform>())
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, "Missing Script：" + transform.name);
            WallContactPresenter wallFeedback = One<WallContactPresenter>();
            Require(Reference(wallFeedback, "_line") is LineRenderer && Reference(wallFeedback, "_probe") != null,
                "本关撞墙金线或玩家探针引用丢失。");
            CheckArrayReference(player.GetComponent<VisionPresenter>(), "_wallFeedback", wallFeedback);
            CheckArrayReference(respawn, "_wallFeedback", wallFeedback);
            Require(!All<PlayerWaterSplash>().Any(splash => splash.enabled), "后四关仍启用第一关专用 PlayerWaterSplash。");
            Report("LEVEL " + level + " PASS scene/inventory/spawn/input/feedback/baseline walls=" + tileCount + " senses=" + expected);
        }

        private static void BeginMovement(int level)
        {
            PlayerController player = One<PlayerController>();
            ActorMotor2D motor = player.GetComponent<ActorMotor2D>();
            Collider2D collider = player.GetComponents<Collider2D>().First(c => !c.isTrigger && c.enabled);
            float distance = motor.MoveSpeed * 0.18f + 0.05f;
            Vector2[] directions = { Vector2.right, Vector2.left, Vector2.up, Vector2.down };
            var hits = new RaycastHit2D[32];
            Vector2 direction = Vector2.zero;
            foreach (Vector2 candidate in directions)
            {
                int count = collider.Cast(candidate, hits, distance, true);
                bool blocked = false;
                for (int i = 0; i < count; i++)
                    if (hits[i].collider != null && !hits[i].collider.isTrigger && hits[i].distance < distance) blocked = true;
                if (!blocked) { direction = candidate; break; }
            }
            if (direction == Vector2.zero)
            {
                Report("LEVEL " + level + " SKIP motor movement: 出生点四个方向均有近距离实体阻挡；未声称移动测试通过。");
                SetStage("DeathReady", 10f);
                return;
            }
            _moveStart = player.transform.position;
            _moveFixedStart = Time.fixedTime;
            // Player.Update 会覆盖移动意图；临时停止输入驱动，仍使用真实 Motor.FixedUpdate 和物理模拟。
            player.enabled = false;
            motor.BeginMoving(direction);
            SetStage("Movement", 30f);
        }

        private static void CompleteMovement(int level)
        {
            PlayerController player = One<PlayerController>();
            ActorMotor2D motor = player.GetComponent<ActorMotor2D>();
            float movement = Vector3.Distance(player.transform.position, _moveStart);
            motor.Stop();
            player.enabled = true;
            Require(movement > 0.015f, "真实 Motor.FixedUpdate 未移动玩家：" + level + " delta=" + movement +
                " fixedSeconds=" + (Time.fixedTime - _moveFixedStart));
            TeleportTo(One<PlayerRespawn>().CurrentRespawnPoint.position);
            Report("LEVEL " + level + " PASS real motor movement distance=" + movement.ToString("F4") +
                " fixedSeconds=" + (Time.fixedTime - _moveFixedStart).ToString("F3"));
            SetStage("DeathReady", 10f);
        }

        private static void BeginDeath(int level)
        {
            PlayerController player = One<PlayerController>();
            Health health = player.GetComponent<Health>();
            Require(Time.timeScale > 0f && player.enabled, "致死测试开始时玩家被暂停或禁用。");
            if (health.IsInvulnerable) return;
            Require(!health.IsDead && !One<PlayerRespawn>().IsRespawning, "致死测试前玩家已意外死亡。");
            SessionState.SetInt(UnlockedKey, (int)player.GetComponent<SenseController>().Unlocked);
            Require(health.TryApplyDamage(health.MaxHealth), "Health 拒绝实际致死伤害：" + level);
            Require(health.IsDead && One<PlayerRespawn>().IsRespawning, "伤害未进入真实死亡重生流程。");
            SetStage("Respawn", 10f);
        }

        private static void CompleteRespawn(int level)
        {
            PlayerController player = One<PlayerController>();
            PlayerRespawn respawn = One<PlayerRespawn>();
            Health health = player.GetComponent<Health>();
            if (respawn.IsRespawning || health.IsDead) return;
            SenseController senses = player.GetComponent<SenseController>();
            Require(health.CurrentHealth == health.MaxHealth && player.enabled && player.GetComponent<Rigidbody2D>().simulated,
                "重生后生命、输入或刚体没有恢复。");
            Require(Vector3.Distance(player.transform.position, respawn.CurrentRespawnPoint.position) < 0.25f,
                "死亡未返回本关当前重生点：player=" + player.transform.position.ToString("R") +
                " checkpoint=" + respawn.CurrentRespawnPoint.position.ToString("R"));
            Require((int)senses.Unlocked == SessionState.GetInt(UnlockedKey, -1) && senses.Enabled == SenseKind.None,
                "死亡没有保留解锁并关闭感官。");
            Report("LEVEL " + level + " PASS actual lethal damage/respawn/max health/unlock preservation/senses disabled");
            if (level < 5)
            {
                SessionState.SetInt(LevelKey, level + 1);
                JumpClean(level + 1, "BaselineLoad");
            }
            else
            {
                SessionState.SetInt(RouteKey, 0);
                JumpClean(Routes[0, 0], "RouteLoad");
            }
        }

        private static void BeginRoute(int route)
        {
            Require(route >= 0 && route < Routes.GetLength(0), "出口测试索引越界。");
            int expectedFrom = Routes[route, 0];
            Require((int)One<SceneFlowController>().SceneId == expectedFrom, "出口测试来源关卡错误。");
            int target = Routes[route, 1];
            int exitIndex = Routes[route, 2];
            PlayerController player = One<PlayerController>();
            SenseController senses = player.GetComponent<SenseController>();
            // 模拟第二关已获得听觉的前置状态；出口本身仍由真实 Trigger 派发，不直接调用流程。
            if (expectedFrom == 2) senses.Unlock(SenseKind.Hearing);
            if (expectedFrom == 1) senses.Unlock(SenseKind.Vision);
            Require(!senses.IsUnlocked(SenseKind.Smell), "分支测试的来源意外已有嗅觉。");
            SessionState.SetInt(UnlockedKey, (int)senses.Unlocked);
            SessionState.SetInt(EnabledKey, (int)senses.Enabled);
            Health health = player.GetComponent<Health>();
            Require(!health.IsDead && !One<PlayerRespawn>().IsRespawning, "出口测试前玩家已死亡。");
            SessionState.SetInt(HealthKey, health.CurrentHealth);
            SceneExit[] exits = All<SceneExit>().Where(candidate =>
            {
                var data = new SerializedObject(candidate);
                if (!data.FindProperty("_loadNextScene").boolValue)
                    return data.FindProperty("_targetScene").intValue == target;
                return GameSceneCatalog.TryGetNext((GameSceneId)expectedFrom, out GameSceneId next) && (int)next == target;
            }).OrderBy(candidate => PathOf(candidate.transform), StringComparer.Ordinal).ToArray();
            Require(exits.Length > exitIndex, "缺少真实出口 " + expectedFrom + " -> " + target + " index=" + exitIndex);
            if (expectedFrom == 3 && target == 4) Require(exits.Length == 3, "第三关通往第四关的出口数量不是原来的三个。");
            SceneExit exit = exits[exitIndex];
            Require(exit.isActiveAndEnabled, "真实出口组件未启用：" + PathOf(exit.transform));
            BoxCollider2D trigger = exit.GetComponent<BoxCollider2D>();
            Require(trigger.enabled && trigger.isTrigger, "真实出口 Trigger 不可用。");
            // 相邻出口可能重叠；本次只让所选组件响应，下一条会重新干净加载来源恢复全部配置。
            foreach (SceneExit otherExit in All<SceneExit>()) if (otherExit != exit) otherExit.enabled = false;
            SessionState.SetInt(TargetKey, target);
            SessionState.SetFloat(ReadyKey, -1f);
            SessionState.SetFloat(GameReadyKey, -1f);
            SetStage("RouteArrival", 30f);
            TeleportTo(trigger.bounds.center);
            Collider2D playerCollider = One<PlayerController>().GetComponents<Collider2D>().First(c => !c.isTrigger && c.enabled);
            Require(playerCollider.Distance(trigger).isOverlapped, "实际玩家 Collider 未重叠出口。");
            Report("ROUTE " + route + " " + expectedFrom + " -> " + target + " exit[" + exitIndex + "]=" +
                PathOf(exit.transform) + " actual trigger overlap queued; health=" + health.CurrentHealth);
        }

        private static void CompleteRoute(int route)
        {
            SenseController senses = One<PlayerController>().GetComponent<SenseController>();
            Require((int)senses.Unlocked == SessionState.GetInt(UnlockedKey, -1) &&
                (int)senses.Enabled == SessionState.GetInt(EnabledKey, -1), "真实出口未完整保留感官快照。");
            Require(One<PlayerController>().GetComponent<Health>().CurrentHealth == SessionState.GetInt(HealthKey, -1),
                "真实出口未保留当前生命。");
            Require(!senses.IsUnlocked(SenseKind.Smell), "跨关时被单关初始配置错误补发嗅觉。");
            Report("ROUTE " + route + " " + Routes[route, 0] + " -> " + Routes[route, 1] + " exit[" + Routes[route, 2] +
                "] PASS actual scene transition/health and sense snapshot/no automatic smell grant");
            if (route + 1 < Routes.GetLength(0))
            {
                SessionState.SetInt(RouteKey, route + 1);
                JumpClean(Routes[route + 1, 0], "RouteLoad");
            }
            else Stop(true, string.Empty);
        }

        private static void JumpClean(int level, string stage)
        {
            PlayerSceneJumpTester tester = One<PlayerSceneJumpTester>();
            Require(tester.IsReady, "跳关测试器不可用。");
            var data = new SerializedObject(tester);
            data.FindProperty("_targetScene").intValue = level;
            data.FindProperty("_preservePlayerState").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            SessionState.SetInt(TargetKey, level);
            SessionState.SetFloat(ReadyKey, -1f);
            SessionState.SetFloat(GameReadyKey, -1f);
            SetStage(stage, 40f);
            tester.JumpToSelectedScene();
            Report("TESTER clean jump requested -> " + level);
        }

        private static bool LoadedAndSettled(int level)
        {
            if (SceneManager.GetActiveScene().path != GameSceneCatalog.GetPath((GameSceneId)level)) return false;
            // 等待实际游戏推进一秒，使 Start、物理与交接都已经运行；编辑器后台空转不计入。
            PlayerController player = One<PlayerController>();
            ActorMotor2D motor = player.GetComponent<ActorMotor2D>();
            if (SessionState.GetFloat(GameReadyKey, -1f) < 0f)
            {
                Require(player.gameObject.activeInHierarchy && player.enabled && motor != null && motor.isActiveAndEnabled,
                    "加载后的 Player 或 Motor 未启用，不能用测试隔离掩盖实际交接失败：" + level);
                // 只隔离真实键盘输入；世界、刚体、AI 与机关继续模拟，不改坐标或放宽出生点断言。
                player.enabled = false;
                motor.Stop();
                SessionState.SetFloat(GameReadyKey, Time.time + 1f);
            }
            if (Time.time < SessionState.GetFloat(GameReadyKey, -1f)) return false;
            // 调用者会在同一次 EditorApplication.update 中立即验收或触发出口，输入没有插入帧。
            player.enabled = true;
            return true;
        }

        private static void TeleportTo(Vector3 position)
        {
            PlayerController player = One<PlayerController>();
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            player.GetComponent<ActorMotor2D>().Stop();
            position.z = player.transform.position.z;
            body.position = position;
            player.transform.position = position;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            ScentTrailEmitter scent = player.GetComponent<ScentTrailEmitter>();
            if (scent != null) scent.BreakTrail();
            Physics2D.SyncTransforms();
        }

        private static void Stop(bool success, string failure)
        {
            if (SessionState.GetString(StageKey, string.Empty) == "Stopping") return;
            SessionState.SetBool(ResultKey, success);
            SessionState.SetString(FailureKey, failure);
            Report(success ? "All requested Play Mode checks completed; stopping Play Mode." : "FAIL " + failure);
            if (SessionState.GetBool(BackgroundSetKey, false))
                Application.runInBackground = SessionState.GetBool(BackgroundKey, false);
            SetStage("Stopping", 45f);
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
            else FinishFiles();
        }

        private static void FinishFiles()
        {
            _finishing = true;
            try
            {
                string output = SessionState.GetString(OutputKey, string.Empty);
                string errors = SessionState.GetString(ErrorsKey, string.Empty);
                string failure = SessionState.GetString(FailureKey, string.Empty);
                bool success = SessionState.GetBool(ResultKey, false) && string.IsNullOrEmpty(errors);
                string result = (success ? "PASS" : "ERROR") + " " + DateTime.Now.ToString("O") + "\n" + failure + "\n" + errors;
                File.WriteAllText(Path.Combine(output, success ? "validation_PASS.txt" : "validation_ERROR.txt"), result);
                File.AppendAllText(Path.Combine(output, "playmode_report.txt"), result + "\nEditor Play Mode exited; no scene was saved.\n");
            }
            finally
            {
                SessionState.EraseString(OutputKey);
                SessionState.EraseString(StageKey);
                SessionState.EraseString(ErrorsKey);
                SessionState.EraseString(FailureKey);
                SessionState.EraseBool(ResultKey);
                SessionState.EraseBool(BackgroundKey);
                SessionState.EraseBool(BackgroundSetKey);
                SessionState.EraseFloat(DeadlineKey);
                SessionState.EraseFloat(ReadyKey);
                SessionState.EraseFloat(GameReadyKey);
                SessionState.EraseInt(LevelKey);
                SessionState.EraseInt(UnlockedKey);
                SessionState.EraseInt(EnabledKey);
                SessionState.EraseInt(HealthKey);
                SessionState.EraseInt(TargetKey);
                SessionState.EraseInt(RouteKey);
                _finishing = false;
            }
        }

        private static void CheckArrayReference(UnityEngine.Object owner, string field, UnityEngine.Object expected)
        {
            Require(owner != null, "缺少反馈数组所属组件。");
            var array = new SerializedObject(owner).FindProperty(field);
            Require(array != null && array.isArray && array.arraySize > 0 &&
                Enumerable.Range(0, array.arraySize).Any(index => array.GetArrayElementAtIndex(index).objectReferenceValue == expected),
                owner.GetType().Name + "." + field + " 没有登记本关反馈组件。");
        }

        private static UnityEngine.Object Reference(UnityEngine.Object owner, string field)
            => new SerializedObject(owner).FindProperty(field).objectReferenceValue;
        private static T[] All<T>() where T : Component
            => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static T One<T>() where T : Component
            => All<T>().Single();
        private static string PathOf(Transform transform)
            => transform.parent == null ? transform.name : PathOf(transform.parent) + "/" + transform.name;
        private static Vector3 Spawn(int level)
            => level == 2 ? new Vector3(68.47f, 2.17f, 0f) : level == 3 ? new Vector3(69.48f, 55f, 0f) :
                level == 4 ? new Vector3(142.8f, -2.5f, 0f) : new Vector3(191.9f, -2.5f, 0f);
        private static SenseKind Baseline(int level)
            => level == 2 ? SenseKind.Vision : level == 5 ? SenseKind.Vision | SenseKind.Hearing | SenseKind.Smell : SenseKind.Vision | SenseKind.Hearing;
        private static bool Ready() => EditorApplication.timeSinceStartup >= SessionState.GetFloat(ReadyKey, 0f);
        private static void SetReadyDelay(float seconds) => SessionState.SetFloat(ReadyKey, (float)EditorApplication.timeSinceStartup + seconds);
        private static bool TimedOut() => EditorApplication.timeSinceStartup > SessionState.GetFloat(DeadlineKey, 0f);
        private static void SetStage(string stage, float timeout)
        {
            SessionState.SetString(StageKey, stage);
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + timeout);
        }
        private static void Report(string text)
            => File.AppendAllText(Path.Combine(SessionState.GetString(OutputKey, string.Empty), "playmode_report.txt"), text + "\n");
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
