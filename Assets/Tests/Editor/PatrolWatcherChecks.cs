using System;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>使用主场景实际怪物验证往返、追逐打断、失联恢复和禁用停止。</summary>
    public static class PatrolWatcherChecks
    {
        private static int _stage, _savedIndex;
        private static double _start;
        private static float _until;
        private static PatrolRoute _route;
        private static EnemyBrain _brain;
        private static Rigidbody2D _body, _player;
        private static SenseController _senses;
        private static Vector2 _before;
        private static Vector2 _spawn;
        private static GameObject _wall;
        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            // 故意清空手动列表，验证新摆放的怪物也会被开局自动登记；不保存场景。
            var respawnData = new SerializedObject(Object.FindObjectOfType<PlayerRespawn>());
            respawnData.FindProperty("_enemies").arraySize = 0;
            respawnData.ApplyModifiedPropertiesWithoutUndo();
            var data = new SerializedObject(Object.FindObjectOfType<Perception.World.LevelFlow>());
            data.FindProperty("_skipOpening").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            _stage = 0;
            _start = EditorApplication.timeSinceStartup;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _start > 60) throw new Exception("巡逻测试超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                if (Object.FindObjectOfType<Perception.World.LevelFlow>().CurrentPhase != Perception.World.LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        var player = Object.FindObjectOfType<PlayerController>();
                        player.GetComponent<PlayerInputReader>().enabled = false;
                        _senses = player.GetComponent<SenseController>();
                        // 只在测试运行中固定距离，不覆盖用户场景里的视觉范围。
                        var visionData = new SerializedObject(player.GetComponent<VisionSensor>());
                        visionData.FindProperty("_range").floatValue = 6f;
                        visionData.ApplyModifiedPropertiesWithoutUndo();
                        _player = player.GetComponent<Rigidbody2D>();
                        _route = Object.FindObjectOfType<PatrolRoute>();
                        _brain = _route.GetComponent<EnemyBrain>();
                        _body = _route.GetComponent<Rigidbody2D>();
                        _spawn = _body.position;
                        var routeData = new SerializedObject(_route).FindProperty("_points");
                        for (int i = 0; i < routeData.arraySize; i++)
                            ((Transform)routeData.GetArrayElementAtIndex(i).objectReferenceValue).position = new Vector3(1000 + i * 2, 1000);
                        Move(_body, new Vector2(1000, 1000));
                        Move(_player, new Vector2(1000, 1003));
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        _before = _body.position;
                        Wait(0.25f);
                        break;
                    case 1:
                        if (!Ready()) return;
                        Check(_brain.CurrentState == EnemyBrain.State.Patrol && _body.position.x > _before.x, "无视觉时仍向 B 巡逻");
                        Check(!_route.GetComponentInChildren<SpriteRenderer>().enabled, "关闭视觉怪物隐藏");
                        _savedIndex = _route.TargetIndex;
                        _senses.Unlock(SenseKind.Vision);
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        _before = _body.position;
                        Wait(0.2f);
                        break;
                    case 2:
                        if (!Ready()) return;
                        Check(_brain.CurrentState == EnemyBrain.State.Chase && _body.position.y > _before.y, "发现玩家优先追逐");
                        Check(_route.TargetIndex == _savedIndex, "追逐不推进巡逻索引");
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        Check(_body.velocity.sqrMagnitude < 0.0001f, "关闭视觉立即清除追逐速度");
                        Wait(0.2f);
                        break;
                    case 3:
                        if (!Ready()) return;
                        Check(_brain.CurrentState == EnemyBrain.State.Patrol && _route.TargetIndex == _savedIndex, "失联恢复追逐前的 B 点");
                        Move(_body, new Vector2(1002, 1000));
                        Wait(0.1f);
                        break;
                    case 4:
                        if (!Ready()) return;
                        Check(_route.TargetIndex == 0 && _body.velocity.x < 0f, "到达末端后折返 A");
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        _wall = new GameObject("Patrol Test Wall", typeof(BoxCollider2D));
                        _wall.layer = LayerMask.NameToLayer("VisionBlocker");
                        _wall.transform.position = new Vector3(1001, 1001.5f);
                        _wall.GetComponent<BoxCollider2D>().size = new Vector2(8, 0.2f);
                        Physics2D.SyncTransforms();
                        Wait(0.15f);
                        break;
                    case 5:
                        if (!Ready()) return;
                        Check(_brain.CurrentState == EnemyBrain.State.Patrol, "墙体遮挡后巡逻");
                        Object.DestroyImmediate(_wall);
                        Move(_player, new Vector2(1020, 1000));
                        Wait(0.15f);
                        break;
                    case 6:
                        if (!Ready()) return;
                        Check(_brain.CurrentState == EnemyBrain.State.Patrol, "超距后巡逻");
                        _brain.enabled = false;
                        Check(_body.velocity.sqrMagnitude < 0.0001f, "死亡冻结或禁用时立即停下");
                        _brain.enabled = true;
                        Check(_route.TargetIndex == 0, "重启决策时复位巡逻进度");
                        _route.enabled = false;
                        Wait(0.1f);
                        break;
                    case 7:
                        if (!Ready()) return;
                        Check(_brain.CurrentState == EnemyBrain.State.Idle, "无可用巡逻时保持旧怪物待机行为");
                        _route.enabled = true;
                        Move(_body, new Vector2(1000, 1000));
                        Wait(0.1f);
                        break;
                    case 8:
                        if (!Ready()) return;
                        Check(_route.TargetIndex == 1, "死亡前已前往 B 点");
                        var health = _player.GetComponent<Perception.World.Health>();
                        health.Revive(0f);
                        Check(health.TryApplyDamage(health.CurrentHealth), "触发现有死亡流程");
                        Check(!_brain.enabled && _body.velocity.sqrMagnitude < 0.0001f, "死亡流程冻结巡逻怪物");
                        _stage++;
                        break;
                    case 9:
                        if (Object.FindObjectOfType<PlayerRespawn>().IsRespawning) return;
                        Check(Vector2.Distance(_body.position, _spawn) < 0.15f && _route.TargetIndex == 0, "实际重生复位位置与巡逻进度");
                        Debug.Log("PATROL_WATCHER_PASS：往返、隐藏巡逻、追逐优先、失联恢复原点位、遮挡超距、禁用停止和实际死亡重生通过。");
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
        private static void Move(Rigidbody2D body, Vector2 point)
        {
            body.position = point;
            body.transform.position = point;
            body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static void Wait(float seconds) { _until = Time.time + seconds; _stage++; }
        private static bool Ready() => Time.time >= _until;
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    }
}
