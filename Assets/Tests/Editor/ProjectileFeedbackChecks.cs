using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离空场景验证弹幕实际扣血和反馈，不访问真实地图或存档。</summary>
    public static class ProjectileFeedbackChecks
    {
        private static double _started;
        private static bool _running;
        private static Fixture _fixture;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离批处理工程使用。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Logs/ProjectileFeedback");
            _started = EditorApplication.timeSinceStartup; _running = false;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _started > 30d) { Finish(new TimeoutException("受击反馈验证超时")); return; }
            if (!EditorApplication.isPlaying || _running) return;
            _running = true;
            try
            {
                _fixture = new Fixture();
                new GameObject("受击验证协程").AddComponent<ScreenTextPresenter>().StartCoroutine(Guard(Checks()));
            }
            catch (Exception error) { Finish(error); }
        }

        private static IEnumerator Guard(IEnumerator steps)
        {
            while (true)
            {
                bool next;
                try { next = steps.MoveNext(); }
                catch (Exception error) { Finish(error); yield break; }
                if (!next) break;
                yield return steps.Current;
            }
            Finish(null);
        }

        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            if (_fixture != null && _fixture.Respawn != null) _fixture.Respawn.enabled = false;
            Time.timeScale = 1f; AudioListener.pause = false;
            string report = error == null
                ? "PROJECTILE_FEEDBACK_PASS：触觉门控、无敌不重复报告、真实扣血值、视觉过滤/结局例外、暂停淡出、不拦截UI、致死事件顺序与来源、专用死亡提示、普通提示、重试/复活清来源、禁用清理。"
                : error.ToString();
            File.WriteAllText("Logs/ProjectileFeedback/checks.txt", report);
            if (error == null) Debug.Log(report); else Debug.LogException(error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        private static IEnumerator Checks()
        {
            Fixture f = _fixture;
            yield return null;
            int reports = 0, applied = 0;
            bool visionAtHit = false;
            Health.DamageSource deathSource = Health.DamageSource.Other;
            var order = new List<string>();
            f.Health.Damaged += (amount, source) => { reports++; applied = amount; visionAtHit = f.Senses.IsEnabled(SenseKind.Vision); order.Add("hit"); };
            f.Health.Died += () => { deathSource = f.Health.LastDamageSource; order.Add("dead"); };
            f.Senses.Unlock(SenseKind.Vision); f.Senses.Unlock(SenseKind.Touch);
            f.Senses.TrySetEnabled(SenseKind.Vision, true);
            Check(!f.Receiver.ReceiveProjectile(1) && f.Health.CurrentHealth == 3 && reports == 0, "无触觉仍扣血或报告受击");
            f.Senses.TrySetEnabled(SenseKind.Touch, true);
            Check(f.Receiver.ReceiveProjectile(2) && f.Health.CurrentHealth == 1 && applied == 2 && reports == 1 &&
                f.Health.LastDamageSource == Health.DamageSource.Projectile, "接收器未报告实际弹幕扣血");
            Check(f.Flash.enabled && !f.Damage.enabled && string.IsNullOrEmpty(f.Damage.text), "应保留轻闪但不显示伤害飘字");
            Check(!f.Flash.raycastTarget && !f.Damage.raycastTarget, "受击UI拦截点击");
            Check(f.Receiver.ReceiveProjectile(1) && f.Health.CurrentHealth == 1 && reports == 1, "无敌挡弹重复扣血或通知");
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(.2f);
            Check(!f.Flash.enabled && !f.Damage.enabled, "暂停时反馈没有按非缩放时间淡出");
            Time.timeScale = 1f;

            f.Health.Revive(0f);
            Check(f.Health.TryApplyDamage(1) && !f.Flash.enabled && !f.Damage.enabled, "普通伤害错误播放弹幕反馈");
            f.Health.Revive(0f); f.Senses.TrySetEnabled(SenseKind.Vision, false);
            Check(f.Receiver.ReceiveProjectile(1) && !f.Flash.enabled && !f.Damage.enabled, "主场景无视觉仍显示受击UI");
            f.Health.Revive(0f); f.Senses.TrySetEnabled(SenseKind.Touch, false);
            Set(f.Hit, "_requireVision", false);
            Check(f.Health.TryApplyDamage(1, 0f, Health.DamageSource.Projectile) && f.Flash.enabled && !f.Damage.enabled,
                "结局例外在无视觉/触觉时没有显示真实弹幕伤害");
            f.Health.Revive(0f);
            Check(f.Health.LastDamageSource == Health.DamageSource.Other && !f.Flash.enabled && !f.Damage.enabled, "复活没有清理来源与受击UI");
            f.Health.TryApplyDamage(1, 0f, Health.DamageSource.Projectile);
            f.Hit.enabled = false;
            Check(!f.Flash.enabled && !f.Damage.enabled, "禁用表现后留下轻闪或浮字");
            f.Hit.enabled = true; Set(f.Hit, "_requireVision", true); f.Health.Revive(0f);

            // 致死后重生逻辑会关闭视觉；受击通知必须先记录当时的视觉和实际剩余生命。
            f.Senses.TrySetEnabled(SenseKind.Vision, true); f.Senses.TrySetEnabled(SenseKind.Touch, true);
            order.Clear();
            Check(f.Receiver.ReceiveProjectile(99) && applied == 3 && visionAtHit && order.Count == 2 &&
                order[0] == "hit" && order[1] == "dead" && deathSource == Health.DamageSource.Projectile,
                "致死来源/实际伤害/通知顺序错误");
            Check((f.Senses.Enabled & (SenseKind.Touch | SenseKind.Smell)) == SenseKind.None && f.Flash.enabled && !f.Damage.enabled && string.IsNullOrEmpty(f.Damage.text), "致死关闭感官吞掉了当次受击反馈");
            Check(f.DeathLabel.text == "若你选择触碰，便要接受疼痛", "弹幕死亡没有覆盖检查点文案");
            f.ResetLife();
            Check(f.Health.LastDamageSource == Health.DamageSource.Other, "重生后残留弹幕来源");

            Check(f.Health.TryApplyDamage(99) && f.DeathLabel.text == "checkpoint", "普通死亡未恢复检查点文案");
            f.ResetLife(); Set(f.Hint, "_deathText", "");
            Check(f.Health.TryApplyDamage(99) && f.DeathLabel.text == "fallback", "普通死亡默认文案失效");
            f.ResetLife(); Set(f.Hint, "_deathText", "checkpoint");
            Check(f.Health.TryApplyDamage(99, source: Health.DamageSource.StoneAngel) && f.DeathLabel.text == "checkpoint", "石天使死亡没有使用当前检查点提示");
            f.ResetLife();

            f.Health.TryApplyDamage(1, 0f, Health.DamageSource.Projectile);
            int beforeEnd = reports;
            Check(f.Health.TryEndLife() && deathSource == Health.DamageSource.Other && reports == beforeEnd,
                "主动结束生命继承了弹幕来源或伪造受击通知");
            f.ResetLife();
            f.Health.TryApplyDamage(1, .5f, Health.DamageSource.Projectile);
            f.Text.Clear(); beforeEnd = reports;
            // 当前重试通过存档控制器重新载入房间；隔离夹具没有控制器，应安全拒绝，不能伪造死亡。
            int deathBeforeRetry = f.Health.DeathSequence;
            Check(!f.Respawn.TryRetry() && !f.Respawn.IsRespawning && !f.Text.IsShowing &&
                f.Health.DeathSequence == deathBeforeRetry && f.Health.LastDamageSource == Health.DamageSource.Projectile && reports == beforeEnd,
                "无房间控制器的重试不应制造死亡、改写来源或播放死亡字幕");
            f.ResetLife();
        }

        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("受击反馈失败：" + message); }
        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private sealed class Fixture
        {
            public readonly Health Health;
            public readonly SenseController Senses;
            public readonly TouchDamageReceiver Receiver;
            public readonly PlayerRespawn Respawn;
            public readonly RespawnHint Hint;
            public readonly ProjectileHitPresenter Hit;
            public readonly DeathTextRelay Relay;
            public readonly ScreenTextPresenter Text;
            public readonly TMP_Text Damage, DeathLabel;
            public readonly Image Flash;

            public Fixture()
            {
                Time.timeScale = 1f; AudioListener.pause = false;
                var root = new GameObject("Projectile feedback fixture"); root.SetActive(false);
                var hero = Child(root.transform, "Player");
                var body = hero.AddComponent<Rigidbody2D>(); body.gravityScale = 0f; body.freezeRotation = true;
                hero.AddComponent<CircleCollider2D>().radius = .2f;
                hero.AddComponent<PlayerInputReader>().enabled = false;
                var motor = hero.AddComponent<ActorMotor2D>();
                Senses = hero.AddComponent<SenseController>();
                var player = hero.AddComponent<PlayerController>();
                Health = hero.AddComponent<Health>(); Set(Health, "_maxHealth", 3);
                Receiver = hero.AddComponent<TouchDamageReceiver>();
                var camera = Child(root.transform, "Camera").AddComponent<Camera>();
                camera.orthographic = true; camera.transform.position = new Vector3(0f, 0f, -10f);
                var follow = camera.gameObject.AddComponent<PlayerCameraFollow>();
                Hint = Child(root.transform, "Respawn point").AddComponent<RespawnHint>(); Set(Hint, "_deathText", "checkpoint");
                Respawn = Child(root.transform, "Respawn").AddComponent<PlayerRespawn>();
                Set(Respawn, "_health", Health); Set(Respawn, "_player", player); Set(Respawn, "_motor", motor);
                Set(Respawn, "_body", body); Set(Respawn, "_senses", Senses); Set(Respawn, "_cameraFollow", follow);
                Set(Respawn, "_respawnPoint", Hint.transform); Set(Respawn, "_deathDelay", 100f); Set(Respawn, "_protectionSeconds", 0f);

                var canvas = Child(root.transform, "UGUI", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Flash = Child(canvas.transform, "Flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                Damage = Label(canvas.transform, "Damage"); DeathLabel = Label(canvas.transform, "Death");
                Hit = canvas.gameObject.AddComponent<ProjectileHitPresenter>();
                Set(Hit, "_health", Health); Set(Hit, "_senses", Senses); Set(Hit, "_player", hero.transform);
                Set(Hit, "_camera", camera); Set(Hit, "_canvas", canvas); Set(Hit, "_flash", Flash); Set(Hit, "_damageLabel", Damage);
                Set(Hit, "_flashSeconds", .05f); Set(Hit, "_numberSeconds", .1f);
                Text = canvas.gameObject.AddComponent<ScreenTextPresenter>(); Set(Text, "_label", DeathLabel);
                Relay = canvas.gameObject.AddComponent<DeathTextRelay>();
                Set(Relay, "_health", Health); Set(Relay, "_respawn", Respawn); Set(Relay, "_presenter", Text);
                Set(Relay, "_defaultDeathText", "fallback");
                root.SetActive(true); follow.BeginFollowing(hero.transform);
            }

            public void ResetLife()
            {
                // 取消测试中的长死亡停顿，走原 CompleteRespawn，避免留下待运行的复活协程。
                Respawn.enabled = false; Respawn.enabled = true; Text.Clear();
            }
            private static TMP_Text Label(Transform parent, string name)
            {
                var label = Child(parent, name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/fonts/NotoSansSC-Medium.asset");
                Check(label.font != null, "测试工程缺少主 TMP 字体");
                label.rectTransform.sizeDelta = new Vector2(800f, 200f);
                return label;
            }
            private static GameObject Child(Transform parent, string name, params Type[] components)
            {
                var child = new GameObject(name, components); child.transform.SetParent(parent, false); return child;
            }
        }
    }
}
