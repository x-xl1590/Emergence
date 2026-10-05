using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class LevelTransferChecks
    {
        private static double _started;
        private static int _stage;
        private static float _until;
        private static Transform _a, _b, _original;
        private static LevelEnd _forward, _back;
        private static PushableBox _box;
        private static PlayerController _player;
        private static Vector3 _cameraOffset;
        private static SenseKind _enabled, _unlocked;

        public static void RunBatch()
        {
            LevelTransferSetup.InstallBatch();
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            var respawn = new SerializedObject(Object.FindObjectOfType<PlayerRespawn>());
            respawn.FindProperty("_deathDelay").floatValue = 0.12f;
            respawn.FindProperty("_protectionSeconds").floatValue = 0.12f;
            respawn.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            _player = null;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("关卡传送超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                if (_player == null) _player = Object.FindObjectOfType<PlayerController>();
                var respawn = flow.GetComponent<PlayerRespawn>();
                var body = _player.GetComponent<Rigidbody2D>();
                var senses = _player.GetComponent<SenseController>();
                var health = _player.GetComponent<Health>();
                switch (_stage)
                {
                    case 0:
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        _cameraOffset = Camera.main.transform.position - _player.transform.position;
                        _original = respawn.CurrentRespawnPoint;
                        _forward = Object.FindObjectOfType<LevelEnd>();
                        Check(_forward != null && _forward.Trigger.isTrigger, "主场景出口接线");
                        _a = new GameObject("测试关卡 A 起点").transform;
                        _a.position = new Vector3(1000, 1000);
                        _b = new GameObject("测试关卡 B 起点").transform;
                        _b.position = new Vector3(1020, 1000);
                        _b.rotation = Quaternion.Euler(0, 0, 35);
                        _forward.transform.position = new Vector3(1002, 1000);
                        Set(_forward, "_destination", _b);
                        _back = Object.Instantiate(_forward.gameObject, _b.position, Quaternion.identity).GetComponent<LevelEnd>();
                        Set(_back, "_destination", _a);
                        Check(!respawn.TryTransfer(_player, null, _forward) && respawn.CurrentRespawnPoint == _original, "无目标时不破坏检查点");
                        Check(!respawn.TryTransfer(_player, _player.transform, _forward), "玩家自身不能充当重生点");
                        _player.enabled = false;
                        Check(!respawn.TryTransfer(_player, _b, _forward), "未接管或禁用控制时不传送");
                        _player.enabled = true;
                        Move(body, new Vector2(990, 1000));
                        _box = Object.FindObjectOfType<PushableBox>();
                        Move(_box.GetComponent<Rigidbody2D>(), _forward.transform.position);
                        _until = Time.time + 0.08f;
                        _stage++;
                        break;
                    case 1:
                        if (Time.time < _until) return;
                        Check(respawn.CurrentRespawnPoint == _original && body.position.x < 991, "箱子碰到出口不会传送玩家");
                        Move(_box.GetComponent<Rigidbody2D>(), new Vector2(990, 1010));
                        senses.Unlock(SenseKind.Vision);
                        senses.Unlock(SenseKind.Hearing);
                        senses.Unlock(SenseKind.Touch);
                        senses.TrySetEnabled(SenseKind.Vision, true);
                        senses.TrySetEnabled(SenseKind.Hearing, true);
                        senses.TrySetEnabled(SenseKind.Touch, true);
                        _enabled = senses.Enabled;
                        _unlocked = senses.Unlocked;
                        health.TryApplyDamage(1);
                        Check(health.CurrentHealth == 2, "保留非满血状态的测试前提");
                        Move(body, _forward.transform.position);
                        _stage++;
                        break;
                    case 2:
                        if (respawn.CurrentRespawnPoint != _b) return;
                        Check(Vector2.Distance(body.position, _b.position) < 0.01f && Mathf.Abs(body.rotation - 35) < 0.1f, "真实触发后位置旋转到 B 起点");
                        Check(body.velocity.sqrMagnitude < 0.001f && Mathf.Abs(body.angularVelocity) < 0.001f, "清除残余速度");
                        Check(Vector3.Distance(Camera.main.transform.position, _b.position + _cameraOffset) < 0.05f, "镜头立即同步并保留原构图");
                        Check(health.CurrentHealth == 2 && senses.Enabled == _enabled && senses.Unlocked == _unlocked, "过关保留生命和感官状态");
                        // 新碰撞体会再发 Enter，但不能使重叠的返回区把玩家立即送回去。
                        _player.gameObject.AddComponent<CircleCollider2D>().radius = 0.1f;
                        _until = Time.time + 0.12f;
                        _stage++;
                        break;
                    case 3:
                        if (Time.time < _until) return;
                        Check(respawn.CurrentRespawnPoint == _b && Vector2.Distance(body.position, _b.position) < 0.02f, "落点与返回出口重叠不会往返弹跳");
                        Move(body, new Vector2(1023, 1000));
                        _until = Time.time + 0.08f;
                        _stage++;
                        break;
                    case 4:
                        if (Time.time < _until) return;
                        Move(body, _back.transform.position);
                        _stage++;
                        break;
                    case 5:
                        if (respawn.CurrentRespawnPoint != _a) return;
                        Check(Vector2.Distance(body.position, _a.position) < 0.01f && health.CurrentHealth == 2, "再次进入返回出口传送到 A 并移交重生点");
                        Check(health.TryApplyDamage(health.CurrentHealth), "返回后触发死亡");
                        Check(!respawn.TryTransfer(_player, _b, _forward) && respawn.CurrentRespawnPoint == _a, "死亡过程中拒绝改写检查点");
                        _stage++;
                        break;
                    case 6:
                        if (respawn.IsRespawning) return;
                        Check(Vector2.Distance(body.position, _a.position) < 0.01f && health.CurrentHealth == 3 && senses.Enabled == SenseKind.None, "死亡回到最近到访起点，沿用满血关闭感官规则");
                        Move(body, _forward.transform.position);
                        _stage++;
                        break;
                    case 7:
                        if (respawn.CurrentRespawnPoint != _b || health.IsInvulnerable) return;
                        Check(health.TryApplyDamage(health.CurrentHealth), "再次前往 B 后死亡");
                        _stage++;
                        break;
                    case 8:
                        if (respawn.IsRespawning) return;
                        _until = Time.time + 0.12f;
                        _stage++;
                        break;
                    case 9:
                        if (Time.time < _until) return;
                        Check(respawn.CurrentRespawnPoint == _b && Vector2.Distance(body.position, _b.position) < 0.01f, "重生点落在返回触发区内也不会立即传送");
                        Debug.Log("LEVEL_TRANSFER_PASS：主场景接线、真实碰撞触发、双向重复使用、重生点移交、保留状态、镜头速度同步、非玩家过滤和落点防循环通过。");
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
        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Move(Rigidbody2D body, Vector2 point)
        {
            body.velocity = Vector2.zero;
            body.position = point;
            body.transform.position = new Vector3(point.x, point.y, body.transform.position.z);
            Physics2D.SyncTransforms();
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("关卡传送检查失败：" + message);
        }
    }
}
