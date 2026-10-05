using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class TouchChecks
    {
        private static double _started;
        private static int _stage;
        private static float _waitUntil;
        private static Vector2 _savedBox;
        private static AmbientProjectile _survivor;
        private static AmbientProjectileEmitter _emitter;
        private static PlayerController _player;
        private static PushableBox _box;
        private static WorldVisualGroup _group;
        private static AmbientProjectile _prefab;

        public static void RunBatch()
        {
            TouchSetup.InstallBatch();
            var data = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            data.FindProperty("_skipOpening").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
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
                if (EditorApplication.timeSinceStartup - _started > 70) throw new Exception("触觉检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                if (_player == null) _player = Object.FindObjectOfType<PlayerController>();
                var senses = _player.GetComponent<SenseController>();
                var health = _player.GetComponent<Health>();
                var body = _player.GetComponent<Rigidbody2D>();
                switch (_stage)
                {
                    case 0:
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        _emitter = Object.FindObjectOfType<AmbientProjectileEmitter>();
                        _emitter.enabled = false;
                        _box = Object.FindObjectOfType<PushableBox>();
                        _group = Object.FindObjectOfType<WorldVisualGroup>();
                        _prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/AmbientProjectile.prefab").GetComponent<AmbientProjectile>();
                        Check(!senses.IsUnlocked(SenseKind.Touch) && !senses.TryToggle(SenseKind.Touch), "未获得不能开启触觉");
                        Check(health.MaxHealth == 3 && health.CurrentHealth == 3, "主场景三点生命");
                        Move(_box.GetComponent<Rigidbody2D>(), new Vector2(1002, 1000));
                        Move(body, new Vector2(1000, 1000));
                        var bullet = Fire(new Vector2(999, 1000), Vector2.right * 300);
                        bullet.SendMessage("FixedUpdate");
                        Check(!bullet.IsFlying && bullet.transform.position.x > 1001f && health.CurrentHealth == 3, "未解锁时跳过玩家并击中后方箱子");
                        foreach (var pickup in Object.FindObjectsOfType<SensePickup>())
                            if (new SerializedObject(pickup).FindProperty("_sense").intValue == (int)SenseKind.Touch) Move(body, pickup.transform.position);
                        _stage++;
                        break;
                    case 1:
                        if (!senses.IsEnabled(SenseKind.Touch)) return;
                        Check(senses.IsUnlocked(SenseKind.Touch), "真实碰撞拾取自动解锁并开启");
                        Physics2D.simulationMode = SimulationMode2D.Script;
                        CheckBoxes();
                        CheckProjectiles();
                        Move(body, new Vector2(1000, 1000));
                        Move(_box.GetComponent<Rigidbody2D>(), new Vector2(1004, 1001));
                        _savedBox = _box.transform.position;
                        senses.TrySetEnabled(SenseKind.Touch, true);
                        health.Revive(0);
                        SetFloat(_player.GetComponent<TouchDamageReceiver>(), "_hitProtection", 0.1f);
                        var first = Fire(new Vector2(999, 1000), Vector2.right * 100);
                        first.SendMessage("FixedUpdate");
                        Check(health.CurrentHealth == 2 && health.IsInvulnerable, "第一次有效弹丸命中扣一点并产生保护");
                        var second = Fire(new Vector2(999, 1000), Vector2.right * 100);
                        second.SendMessage("FixedUpdate");
                        Check(!second.IsFlying && health.CurrentHealth == 2, "重叠弹丸不瞬间扣完生命");
                        _waitUntil = Time.time + 0.14f;
                        _stage++;
                        break;
                    case 2:
                        if (Time.time < _waitUntil) return;
                        Fire(new Vector2(999, 1000), Vector2.right * 100).SendMessage("FixedUpdate");
                        Check(health.CurrentHealth == 1 && !health.IsDead, "第二次有效命中剩一点生命");
                        _waitUntil = Time.time + 0.14f;
                        _stage++;
                        break;
                    case 3:
                        if (Time.time < _waitUntil) return;
                        _survivor = Fire(new Vector2(1200, 1200), Vector2.right);
                        _emitter.transform.position = new Vector3(1100, 1100);
                        SetFloat(_emitter, "_lifetime", 100f);
                        _emitter.enabled = true;
                        _emitter.Emit();
                        Fire(new Vector2(999, 1000), Vector2.right * 100).SendMessage("FixedUpdate");
                        Check(health.IsDead && flow.GetComponent<PlayerRespawn>().IsRespawning, "第三次有效命中进入现有重生流程");
                        Check(senses.Enabled == SenseKind.None && senses.IsUnlocked(SenseKind.Touch), "死亡保留触觉解锁但关闭所有感官");
                        _stage++;
                        break;
                    case 4:
                        if (flow.GetComponent<PlayerRespawn>().IsRespawning) return;
                        Check(health.CurrentHealth == 3 && _player.enabled && !senses.IsEnabled(SenseKind.Touch), "复活恢复三点生命且触觉关闭");
                        Check(Vector2.Distance(_box.transform.position, _savedBox) < 0.001f && _survivor != null && _survivor.IsFlying && _emitter.enabled, "重生不复位箱子或清除弹幕");
                        Check(_survivor.transform.position.x > 1200f, "死亡过程中弹幕仍移动");
                        Debug.Log("TOUCH_PASS：真实拾取、虚化穿箱、玩家与怪物推箱、箱子压板防夹、多命中扫掠、墙门阻挡、显隐独立、三次受击、短暂无敌与不重置世界通过。");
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

        private static void CheckBoxes()
        {
            var playerBody = _player.GetComponent<Rigidbody2D>();
            var boxBody = _box.GetComponent<Rigidbody2D>();
            var senses = _player.GetComponent<SenseController>();
            var gate = _player.GetComponent<TouchInteractor>();
            var motor = _player.GetComponent<ActorMotor2D>();
            Move(playerBody, new Vector2(1000, 1000));
            Move(boxBody, new Vector2(1001, 1000));
            senses.TrySetEnabled(SenseKind.Touch, false);
            for (int i = 0; i < 70; i++) Step(Vector2.right);
            Check(playerBody.position.x > 1001.5f && Mathf.Abs(boxBody.position.x - 1001f) < 0.01f, "关闭触觉穿箱且不施加推力");
            Move(playerBody, boxBody.position);
            senses.TrySetEnabled(SenseKind.Touch, true);
            gate.Refresh();
            Check(Physics2D.GetIgnoreCollision(_player.GetComponent<Collider2D>(), _box.GetComponent<Collider2D>()), "箱内开启触觉延迟恢复碰撞");
            Move(playerBody, new Vector2(1000, 1000));
            gate.Refresh();
            Check(!Physics2D.GetIgnoreCollision(_player.GetComponent<Collider2D>(), _box.GetComponent<Collider2D>()), "离开重叠后恢复实体");
            for (int i = 0; i < 65; i++) Step(Vector2.right);
            Check(boxBody.position.x > 1001.4f, "开启触觉能用真实物理推动箱子");
            motor.Stop();
            Move(playerBody, new Vector2(1000, 1010));
            Move(boxBody, new Vector2(1001, 1000));
            var actor = new GameObject("测试怪物", typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(ActorMotor2D));
            actor.GetComponent<CircleCollider2D>().radius = 0.15f;
            Move(actor.GetComponent<Rigidbody2D>(), new Vector2(1000, 1000));
            for (int i = 0; i < 65; i++)
            {
                actor.GetComponent<ActorMotor2D>().SetMoveIntent(Vector2.right);
                actor.GetComponent<ActorMotor2D>().SendMessage("FixedUpdate");
                Physics2D.Simulate(0.02f);
            }
            Check(boxBody.position.x > 1001.4f, "怪物不依赖玩家触觉推动箱子");
            Object.DestroyImmediate(actor);
            var plate = Object.FindObjectOfType<PressurePlate>();
            var door = (Door)new SerializedObject(plate).FindProperty("_door").objectReferenceValue;
            Move(boxBody, plate.transform.position);
            plate.SendMessage("FixedUpdate");
            door.SendMessage("FixedUpdate");
            Check(plate.IsPressed && door.IsOpen, "箱子能独立压板开门");
            var clearance = (ActorOverlapArea)new SerializedObject(door).FindProperty("_clearance").objectReferenceValue;
            Move(boxBody, clearance.transform.position);
            plate.SendMessage("FixedUpdate");
            door.SendMessage("FixedUpdate");
            Check(!plate.IsPressed && door.IsOpen, "箱子在门洞中也有防夹保护");
            Move(boxBody, new Vector2(1004, 1001));
            door.SendMessage("FixedUpdate");
            Check(!door.IsOpen, "箱子离开门洞后关门");

            void Step(Vector2 direction)
            {
                gate.Refresh();
                motor.SetMoveIntent(direction);
                motor.SendMessage("FixedUpdate");
                Physics2D.Simulate(0.02f);
            }
        }

        private static void CheckProjectiles()
        {
            var senses = _player.GetComponent<SenseController>();
            var body = _player.GetComponent<Rigidbody2D>();
            Move(body, new Vector2(1000, 1000));
            Move(_box.GetComponent<Rigidbody2D>(), new Vector2(1002, 1000));
            senses.TrySetEnabled(SenseKind.Touch, false);
            // 超过初始列表容量的玩家子碰撞体，防止固定数组截断导致漏查后方箱子。
            var colliders = new Collider2D[24];
            for (int i = 0; i < colliders.Length; i++)
            {
                var item = new GameObject("测试多碰撞体", typeof(CircleCollider2D));
                item.transform.SetParent(_player.transform, false);
                item.transform.localPosition = new Vector3(i * 0.015f, 0);
                item.GetComponent<CircleCollider2D>().radius = 0.1f;
                colliders[i] = item.GetComponent<Collider2D>();
            }
            Physics2D.SyncTransforms();
            var bullet = Fire(new Vector2(999, 1000), Vector2.right * 300);
            bullet.SendMessage("FixedUpdate");
            Check(!bullet.IsFlying && bullet.transform.position.x > 1001.5f && bullet.transform.position.x < 1002f, "多命中不被虚化玩家或容量截断遮住箱子");
            foreach (var collider in colliders) Object.DestroyImmediate(collider.gameObject);
            var wall = new GameObject("测试薄墙", typeof(BoxCollider2D));
            wall.transform.position = new Vector3(1040, 1000);
            wall.GetComponent<BoxCollider2D>().size = new Vector2(0.02f, 2);
            Physics2D.SyncTransforms();
            var fast = Fire(new Vector2(1038, 1000), Vector2.right * 300);
            fast.SendMessage("FixedUpdate");
            Check(!fast.IsFlying && fast.transform.position.x < 1040f, "高速扫掠不会穿过薄墙");
            Object.DestroyImmediate(wall);
            var door = Object.Instantiate(Object.FindObjectOfType<Door>().gameObject, new Vector3(1040, 1000), Quaternion.identity).GetComponent<Door>();
            door.SendMessage("FixedUpdate");
            Physics2D.SyncTransforms();
            var blocked = Fire(new Vector2(1038, 1000), Vector2.right * 300);
            blocked.SendMessage("FixedUpdate");
            Check(!blocked.IsFlying, "关闭的门挡住弹丸");
            door.SetSignal(Object.FindObjectOfType<PressurePlate>(), true);
            door.SendMessage("FixedUpdate");
            Physics2D.SyncTransforms();
            var through = Fire(new Vector2(1038, 1000), Vector2.right * 300);
            through.SendMessage("FixedUpdate");
            Check(through.IsFlying && through.transform.position.x > 1040f, "打开的门允许弹丸穿过");
            Object.DestroyImmediate(door.gameObject);
            var steady = Fire(new Vector2(1060, 1000), Vector2.up);
            var image = steady.GetComponentInChildren<SpriteRenderer>();
            Color tint = image.color;
            senses.Unlock(SenseKind.Vision);
            senses.TrySetEnabled(SenseKind.Vision, true);
            Check(!image.forceRenderingOff, "视觉开启显示弹丸");
            senses.TrySetEnabled(SenseKind.Touch, true);
            Check(steady.Velocity == Vector2.up && image.color == tint && image.enabled, "触觉不改变外观与运动");
            senses.TrySetEnabled(SenseKind.Touch, false);
            Check(image.color == tint && steady.Velocity == Vector2.up, "触觉关闭同样不改变弹丸");
            senses.TrySetEnabled(SenseKind.Vision, false);
            foreach (var renderer in steady.GetComponentsInChildren<Renderer>()) Check(renderer.forceRenderingOff, "视觉关闭隐藏所有弹丸图形");
            steady.GetComponent<AmbientProjectileVisual>().BreakApart();
            foreach (var renderer in steady.GetComponentsInChildren<Renderer>()) Check(renderer.forceRenderingOff, "无视觉碎散也隐藏");
            var hidden = Fire(new Vector2(1062, 1000), Vector2.up);
            foreach (var renderer in hidden.GetComponentsInChildren<Renderer>()) Check(renderer.forceRenderingOff, "闭眼生成的弹丸也立即隐藏");
            var expired = Object.Instantiate(_prefab, new Vector3(1080, 1000), Quaternion.identity);
            expired.Launch(Vector2.right, 0.02f, _group, null, Color.white, 1, 0);
            expired.SendMessage("FixedUpdate");
            Check(!expired.IsFlying, "寿命结束停止弹丸");
        }

        private static AmbientProjectile Fire(Vector2 position, Vector2 velocity)
        {
            var bullet = Object.Instantiate(_prefab, position, Quaternion.identity);
            bullet.Launch(velocity, 100f, _group, null, new Color(1, 1, 1, 0.5f), 1, 10);
            return bullet;
        }
        private static void SetFloat(Object target, string field, float value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = position;
            body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
            Physics2D.SyncTransforms();
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("触觉验证失败：" + message);
        }
    }
}
