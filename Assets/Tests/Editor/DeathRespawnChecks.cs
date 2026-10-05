using System;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class DeathRespawnChecks
    {
        private static double _started;
        private static int _stage;
        private static int _deaths;
        private static Vector3 _spawn;
        private static Vector3 _cameraOffset;
        private static EnemyBrain[] _enemies;
        private static Vector3[] _enemyPositions;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离批处理工程使用。");
            RespawnSetup.InstallBatch();
            // 以下仅改变隔离工程的未保存场景：不把加速测试参数交付到主场景。
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            var respawn = new SerializedObject(Object.FindObjectOfType<PlayerRespawn>());
            respawn.FindProperty("_deathDelay").floatValue = 0.15f;
            respawn.FindProperty("_protectionSeconds").floatValue = 0.3f;
            respawn.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            _deaths = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("死亡重生检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var respawn = flow.GetComponent<PlayerRespawn>();
                var player = Object.FindObjectOfType<PlayerController>();
                var health = player.GetComponent<Health>();
                var senses = player.GetComponent<SenseController>();
                var playerBody = player.GetComponent<Rigidbody2D>();
                switch (_stage)
                {
                    case 0:
                        var settings = new SerializedObject(respawn);
                        _spawn = ((Transform)settings.FindProperty("_respawnPoint").objectReferenceValue).position;
                        _cameraOffset = Camera.main.transform.position - player.transform.position;
                        _enemies = Object.FindObjectsOfType<EnemyBrain>();
                        Check(_enemies.Length > 0, "场景具有怪物");
                        _enemyPositions = new Vector3[_enemies.Length];
                        for (int i = 0; i < _enemies.Length; i++) _enemyPositions[i] = _enemies[i].transform.position;
                        health.Died += CountDeath;
                        Check(!health.TryApplyDamage(0) && !health.TryApplyDamage(-1), "无效伤害不会杀死玩家");
                        player.GetComponent<PlayerInputReader>().enabled = false;
                        Move(playerBody, new Vector2(1001.2f, 1000));
                        Move(_enemies[0].GetComponent<Rigidbody2D>(), new Vector2(1000, 1000));
                        senses.Unlock(SenseKind.Vision);
                        senses.Unlock(SenseKind.Hearing);
                        senses.TrySetEnabled(SenseKind.Vision, true);
                        senses.TrySetEnabled(SenseKind.Hearing, true);
                        Physics2D.SyncTransforms();
                        _stage = 1;
                        break;
                    case 1:
                        if (!health.IsDead) return;
                        Check(_deaths == 1 && respawn.IsRespawning, "实际怪物接触只触发一次死亡");
                        Check(!player.enabled && !playerBody.simulated, "死亡期间停止输入与物理");
                        Check(senses.Enabled == SenseKind.None && senses.IsUnlocked(SenseKind.Vision) && senses.IsUnlocked(SenseKind.Hearing), "保留已获得感官并全部关闭");
                        Check(!health.TryApplyDamage(1) && _deaths == 1, "重复伤害不会重复启动重生");
                        foreach (var enemy in _enemies) Check(!enemy.enabled && !enemy.GetComponent<Rigidbody2D>().simulated, "死亡停顿期间冻结怪物");
                        _stage = 2;
                        break;
                    case 2:
                        if (respawn.IsRespawning) return;
                        Check(!health.IsDead && player.enabled && playerBody.simulated, "复活恢复生命、控制和物理");
                        Check(Vector3.Distance(player.transform.position, _spawn) < 0.03f, "玩家回到指定重生点");
                        Check(Vector3.Distance(Camera.main.transform.position, _spawn + _cameraOffset) < 0.05f, "镜头同步返回且保留构图偏移");
                        for (int i = 0; i < _enemies.Length; i++)
                        {
                            Check(Vector3.Distance(_enemies[i].transform.position, _enemyPositions[i]) < 0.03f, "怪物返回开局位置");
                            Check(_enemies[i].enabled && _enemies[i].CurrentState == EnemyBrain.State.Idle, "怪物清空追逐状态并恢复逻辑");
                        }
                        Check(health.IsInvulnerable && !health.TryApplyDamage(1), "复活保护有效");
                        Check(senses.Enabled == SenseKind.None && _deaths == 1, "复活没有重新播放开场或自动开启感官");
                        _stage = 3;
                        break;
                    case 3:
                        if (health.IsInvulnerable) return;
                        // 不开启任何感官，验证测试版的接触攻击不依赖视觉或触觉。
                        Move(playerBody, new Vector2(1000, 1000));
                        Move(_enemies[0].GetComponent<Rigidbody2D>(), new Vector2(1000.35f, 1000));
                        Physics2D.SyncTransforms();
                        _stage = 4;
                        break;
                    case 4:
                        if (!health.IsDead) return;
                        Check(_deaths == 2 && senses.Enabled == SenseKind.None, "保护结束后无视觉无触觉接触也会死亡");
                        _stage = 5;
                        break;
                    case 5:
                        if (respawn.IsRespawning) return;
                        Check(!health.IsDead && player.enabled && _deaths == 2, "连续死亡复活没有重复回调或失去控制");
                        health.Died -= CountDeath;
                        Debug.Log("DEATH_RESPAWN_PASS：真实接触致死、去重、感官保留关闭、玩家与怪物复位、镜头、保护时间和连续复活通过。");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static void CountDeath() => _deaths++;
        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.velocity = Vector2.zero;
            body.position = position;
            body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("死亡重生验证失败：" + message);
        }
    }
}
