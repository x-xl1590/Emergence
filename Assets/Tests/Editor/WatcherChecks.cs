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
    /// <summary>仅在隔离批处理工程运行；包含实际拾取、追逐、停止及遮挡检查。</summary>
    public static class WatcherChecks
    {
        private static double _started;
        private static float _stageTime;
        private static int _stage;
        private static Vector2 _previousPosition;
        private static Vector2 _spawnOffset;
        private static GameObject _testBlocker;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("请在隔离批处理工程运行。");
            WatcherSceneBuilder.Build();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 90) throw new Exception("注视者检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var player = Object.FindObjectOfType<PlayerController>();
                var brain = Object.FindObjectOfType<EnemyBrain>();
                Check(player != null && brain != null, "场景引用完整");
                var senses = player.GetComponent<SenseController>();
                var body = brain.GetComponent<Rigidbody2D>();
                var playerBody = player.GetComponent<Rigidbody2D>();
                var image = brain.GetComponentInChildren<SpriteRenderer>();
                Vector2 origin = brain.transform.parent.position;
                switch (_stage)
                {
                    case 0:
                        CheckGeometry();
                        _spawnOffset = body.position - origin;
                        Check(brain.CurrentState == EnemyBrain.State.Idle, "未解锁时待机");
                        Check(image.forceRenderingOff, "无视觉时隐藏怪物");
                        Check(brain.enabled && brain.GetComponent<Collider2D>().enabled, "隐藏不关闭 AI 或碰撞");
                        player.GetComponent<PlayerInputReader>().enabled = false;
                        playerBody.position = Object.FindObjectOfType<SensePickup>().transform.position;
                        Next();
                        break;
                    case 1:
                        if (!senses.IsEnabled(SenseKind.Vision)) return;
                        playerBody.position = origin;
                        body.position = origin + _spawnOffset;
                        Physics2D.SyncTransforms();
                        _previousPosition = body.position;
                        Next();
                        break;
                    case 2:
                        if (Time.time - _stageTime < 0.4f) return;
                        Check(brain.CurrentState == EnemyBrain.State.Chase, "无遮挡时追逐，玩家=" + playerBody.position + " 怪物=" + body.position);
                        Check(Vector2.Distance(body.position, playerBody.position) < Vector2.Distance(_previousPosition, playerBody.position) - 0.2f, "复用移动组件产生真实位移");
                        Check(!image.forceRenderingOff, "视觉开启显示怪物");
                        senses.TrySetEnabled(SenseKind.Vision, false);
                        Check(brain.CurrentState == EnemyBrain.State.Idle && body.velocity == Vector2.zero, "关闭视觉在事件内立即停止");
                        Check(image.forceRenderingOff && brain.GetComponent<Collider2D>().enabled, "关闭视觉仍保留实体");
                        _previousPosition = body.position;
                        Next();
                        break;
                    case 3:
                        if (Time.time - _stageTime < 0.2f) return;
                        Check(Vector2.Distance(_previousPosition, body.position) < 0.01f, "丢失联系后不继续追踪隐藏玩家");
                        body.position = origin + _spawnOffset;
                        _testBlocker = new GameObject("临时遮挡", typeof(BoxCollider2D));
                        _testBlocker.layer = LayerMask.NameToLayer("VisionBlocker");
                        _testBlocker.transform.position = origin + _spawnOffset * 0.5f;
                        _testBlocker.GetComponent<BoxCollider2D>().size = new Vector2(0.15f, 1);
                        Physics2D.SyncTransforms();
                        senses.TrySetEnabled(SenseKind.Vision, true);
                        Next();
                        break;
                    case 4:
                        if (Time.time - _stageTime < 0.1f) return;
                        Check(brain.CurrentState == EnemyBrain.State.Idle && body.velocity == Vector2.zero, "开启视觉也不能隔墙追踪");
                        _testBlocker.SetActive(false);
                        Physics2D.SyncTransforms();
                        Next();
                        break;
                    case 5:
                        if (Time.time - _stageTime < 0.1f) return;
                        Check(brain.CurrentState == EnemyBrain.State.Chase, "移除遮挡恢复追逐");
                        // 用实际瓦片房间的上边界验证 CompositeCollider2D 遮挡。
                        playerBody.position = origin;
                        var room = Object.FindObjectOfType<UnityEngine.Tilemaps.TilemapCollider2D>();
                        body.position = new Vector2(origin.x, room.bounds.max.y + 0.5f);
                        Physics2D.SyncTransforms();
                        Next();
                        break;
                    case 6:
                        if (Time.time - _stageTime < 0.1f) return;
                        Check(brain.CurrentState == EnemyBrain.State.Idle, "实际瓦片合并墙体能够遮挡视觉");
                        playerBody.position = origin;
                        body.position = origin + _spawnOffset.normalized * 0.6f;
                        Physics2D.SyncTransforms();
                        Next();
                        break;
                    case 7:
                        if (Time.time - _stageTime < 0.1f) return;
                        Check(brain.CurrentState == EnemyBrain.State.Chase && body.velocity == Vector2.zero, "停止距离内保留联系但不挤压玩家");
                        for (int i = 0; i < 3; i++)
                        {
                            senses.TrySetEnabled(SenseKind.Vision, false);
                            Check(brain.CurrentState == EnemyBrain.State.Idle, "反复关闭立即清理目标");
                            senses.TrySetEnabled(SenseKind.Vision, true);
                        }
                        player.GetComponent<VisionSensor>().enabled = false;
                        Check(brain.CurrentState == EnemyBrain.State.Idle && body.velocity == Vector2.zero, "传感器禁用立即清理联系");
                        player.GetComponent<VisionSensor>().enabled = true;
                        brain.gameObject.SetActive(false);
                        brain.gameObject.SetActive(true);
                        Next();
                        break;
                    case 8:
                        if (Time.time - _stageTime < 0.1f) return;
                        Check(brain.CurrentState == EnemyBrain.State.Chase, "重新启用恢复正确订阅");
                        senses.TrySetEnabled(SenseKind.Vision, false);
                        Check(brain.CurrentState == EnemyBrain.State.Idle, "重新启用后仍可立即停止");
                        Debug.Log("WATCHER_INTEGRATION_PASS：拾取、追逐、立即停止、Box 与瓦片遮挡、恢复联系、停止距离、显隐与生命周期通过。");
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

        private static void CheckGeometry()
        {
            var observer = new GameObject("视觉判定测试");
            var target = new GameObject("视觉判定目标");
            var wall = new GameObject("视觉判定阻挡", typeof(BoxCollider2D));
            try
            {
                observer.transform.position = new Vector2(1000, 1000);
                var senses = observer.AddComponent<SenseController>();
                var sensor = observer.AddComponent<VisionSensor>();
                var data = new SerializedObject(sensor);
                data.FindProperty("_blockerMask").intValue = 1 << LayerMask.NameToLayer("VisionBlocker");
                data.ApplyModifiedPropertiesWithoutUndo();
                target.transform.position = new Vector2(1003, 1000);
                wall.transform.position = new Vector2(1001.5f, 1000);
                wall.layer = LayerMask.NameToLayer("VisionBlocker");
                var collider = wall.GetComponent<BoxCollider2D>();
                collider.isTrigger = true;
                Physics2D.SyncTransforms();
                Check(!sensor.CanSee(target.transform), "未获得不能建立视觉联系");
                senses.Unlock(SenseKind.Vision);
                Check(!sensor.CanSee(target.transform), "已获得但关闭仍不能看见");
                senses.TrySetEnabled(SenseKind.Vision, true);
                Check(sensor.CanSee(target.transform), "触发器不遮挡");
                collider.isTrigger = false;
                Physics2D.SyncTransforms();
                Check(!sensor.CanSee(target.transform), "实体阻挡层遮挡");
                wall.SetActive(false);
                target.transform.position = new Vector2(1006, 1000);
                Check(sensor.CanSee(target.transform), "距离边界包含在范围内");
                target.transform.position = new Vector2(1006.1f, 1000);
                Check(!sensor.CanSee(target.transform), "超出范围失去联系");
                target.transform.position = new Vector2(997, 1000);
                Check(sensor.CanSee(target.transform), "全周视觉不依赖角色朝向");
                target.SetActive(false);
                Check(!sensor.CanSee(target.transform), "禁用目标不可见");
                Debug.Log("WATCHER_GEOMETRY_PASS：感官门控、范围、全周、触发器与实体遮挡通过。");
            }
            finally
            {
                Object.DestroyImmediate(observer);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(wall);
            }
        }

        private static void Next() { _stage++; _stageTime = Time.time; }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("注视者验证失败：" + message);
        }
    }
}
