using System;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class PlayerFoundationChecks
    {
        [MenuItem("Perception/验证玩家基础")]
        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请先退出播放模式再运行基础验证。");
            SenseKind[] kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
            for (int unlocked = 0; unlocked <= 15; unlocked++)
            {
                for (int enabled = 0; enabled <= 15; enabled++)
                {
                    var state = new SenseState((SenseKind)unlocked, (SenseKind)enabled);
                    Check(state.Enabled == (SenseKind)(unlocked & enabled), "所有初始组合必须满足开启集合属于解锁集合");
                }
            }
            var invalid = new SenseState((SenseKind)(-1), (SenseKind)(-1));
            Check(invalid.Unlocked == SenseKind.All && invalid.Enabled == SenseKind.All, "未知位应被移除");
            ExpectInvalid(() => invalid.IsEnabled(SenseKind.None));
            ExpectInvalid(() => invalid.IsUnlocked(SenseKind.All));
            ExpectInvalid(() => invalid.IsEnabled((SenseKind)16));

            var actor = new GameObject("基础验证临时对象");
            try
            {
                var senses = actor.AddComponent<SenseController>();
                int notifications = 0;
                SenseChange last = default;
                senses.Changed += change =>
                {
                    notifications++;
                    last = change;
                    Check(senses.IsUnlocked(change.Kind) == change.IsUnlocked, "事件发出前解锁状态已更新");
                    Check(senses.IsEnabled(change.Kind) == change.IsEnabled, "事件发出前开启状态已更新");
                };
                foreach (SenseKind kind in kinds)
                {
                    int before = notifications;
                    Check(!senses.TryToggle(kind), "不能切换未解锁感官");
                    Check(notifications == before, "拒绝请求不产生通知");
                    Check(senses.Unlock(kind) && !senses.IsEnabled(kind), "解锁不强制开启");
                    Check(!last.WasUnlocked && last.IsUnlocked && !last.IsEnabled, "解锁事件保留旧新状态");
                    Check(!senses.Unlock(kind) && notifications == before + 1, "重复解锁无额外通知");
                    Check(senses.TrySetEnabled(kind, true), "可以开启已解锁感官");
                    Check(!last.WasEnabled && last.IsEnabled, "开启事件旧新值准确");
                    Check(senses.TrySetEnabled(kind, true) && notifications == before + 2, "重复开启有效但无额外通知");
                    for (int i = 0; i < 100; i++) senses.TryToggle(kind);
                    Check(senses.IsEnabled(kind), "偶数次快速切换恢复状态");
                }
                senses.TrySetEnabled(SenseKind.Vision, false);
                Check(senses.Enabled == (SenseKind.Hearing | SenseKind.Touch | SenseKind.Smell), "关闭视觉不影响其他感官");
                senses.enabled = false;
                senses.enabled = true;
                Check(senses.IsEnabled(SenseKind.Smell), "临时禁用不重置状态");
                ExpectInvalid(() => senses.TryToggle(SenseKind.All));

                var frame = new PlayerInputFrame(Vector2.one, SenseKind.All);
                Check(Mathf.Abs(frame.Move.magnitude - 1f) < 0.0001f, "斜向移动不得加速");
                Check(frame.ToggleSenses == SenseKind.All, "同帧允许切换多个不同感官");
                Check(new PlayerInputFrame(Vector2.right * 0.5f, SenseKind.None).Move.x == 0.5f, "模拟输入幅度不能强制归一化");

                var motor = actor.AddComponent<ActorMotor2D>();
                var body = actor.GetComponent<Rigidbody2D>();
                InvokeLifecycle(motor, "Awake");
                motor.SetMoveIntent(Vector2.right);
                InvokeLifecycle(motor, "FixedUpdate");
                float speed = body.velocity.magnitude;
                motor.SetMoveIntent(Vector2.one);
                InvokeLifecycle(motor, "FixedUpdate");
                Check(speed > 0f && Mathf.Abs(body.velocity.magnitude - speed) < 0.0001f, "直向与斜向实际速度一致");
                Check(body.gravityScale == 0f && body.freezeRotation, "俯视角刚体配置正确");
                motor.Stop();
                InvokeLifecycle(motor, "FixedUpdate");
                Check(body.velocity == Vector2.zero, "停止同时清除速度和移动意图");
                motor.enabled = false;
                motor.SetMoveIntent(Vector2.one);
                motor.enabled = true;
                InvokeLifecycle(motor, "FixedUpdate");
                Check(body.velocity == Vector2.zero, "禁用期间的输入不能在重新启用时残留");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actor);
            }
            Debug.Log("玩家基础验证通过：256 种初始状态、非法感官、解锁与事件幂等、快速切换、组合隔离、输入幅度和刚体速度。物理接触与真实按键仍需 Play Mode 验证。");
        }

        // 编辑模式只验证方法逻辑，不通过 Unity 消息系统假冒播放循环。
        private static void InvokeLifecycle(ActorMotor2D motor, string method)
        {
            typeof(ActorMotor2D).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motor, null);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("玩家基础验证失败：" + message);
        }

        private static void ExpectInvalid(Action action)
        {
            try { action(); }
            catch (ArgumentOutOfRangeException) { return; }
            throw new InvalidOperationException("应拒绝空、组合或未知感官。");
        }
    }
}
