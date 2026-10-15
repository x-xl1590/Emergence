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
    /// <summary>隔离空场景检查点过渡验证；不加载正式地图，不创建或改写玩家存档。</summary>
    public static class CheckpointTransitionChecks
    {
        private const string ReportPath = "Logs/CheckpointTransition/checks.txt";
        private static double _started;
        private static bool _running;
        private static Fixture _fixture;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离批处理工程使用。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Logs/CheckpointTransition");
            _started = EditorApplication.timeSinceStartup;
            _running = false;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _started > 45d)
            {
                Finish(new TimeoutException("检查点过渡验证超时。"));
                return;
            }
            if (!EditorApplication.isPlaying || _running) return;
            _running = true;
            try
            {
                _fixture = new Fixture();
                var host = new GameObject("检查点验证协程").AddComponent<ScreenTextPresenter>();
                host.StartCoroutine(Guard(Checks()));
            }
            catch (Exception error) { Finish(error); }
        }

        private static IEnumerator Guard(IEnumerator steps)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(steps);
            while (stack.Count > 0)
            {
                IEnumerator current = stack.Peek();
                bool next;
                try { next = current.MoveNext(); }
                catch (Exception error) { Finish(error); yield break; }
                if (!next) { stack.Pop(); continue; }
                if (current.Current is IEnumerator nested && !(nested is CustomYieldInstruction))
                    stack.Push(nested);
                else yield return current.Current;
            }
            Finish(null);
        }

        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            if (_fixture != null && _fixture.Respawn != null) _fixture.Respawn.enabled = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            string report = error == null
                ? "CHECKPOINT_TRANSITION_PASS：真实出口/一次性区域触发、遮幕后提交、黑底/背景图、非缩放打字、禁止重入、回调先于存档事件、提交前后取消恢复、暂停拒绝、无配置同步、死亡/重试/读档不播放。"
                : error.ToString();
            File.WriteAllText(ReportPath, report);
            if (error == null) Debug.Log(report); else Debug.LogException(error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        private static IEnumerator Checks()
        {
            Fixture f = _fixture;
            yield return null;
            Check(f.Respawn.isActiveAndEnabled && f.Presenter.IsReady, "最小场景引用不完整");
            Check(f.Respawn.CurrentRespawnPoint == f.Original && !f.Respawn.IsTransitioning && f.Cover.alpha == 0f,
                "初始化登记播放了过渡");

            // 无配置的旧出口仍立即传送；没有为旧地图强制增加等待。
            Check(f.Respawn.TryTransfer(f.Player, f.Plain, f.Exit), "无配置出口未接受传送");
            Check(!f.Respawn.IsTransitioning && Near(f.Body.position, f.Plain.position), "无配置出口未保持同步行为");
            yield return null;
            Check(f.Respawn.TrySetRespawnPoint(f.Player, f.Original), "测试初始重生点登记失败");
            f.Senses.Unlock(SenseKind.Vision); f.Senses.TrySetEnabled(SenseKind.Vision, true);
            f.Senses.Unlock(SenseKind.Touch); f.Senses.TrySetEnabled(SenseKind.Touch, true);
            Check(f.Health.TryApplyDamage(1), "非满血测试前提失败");
            int initialHealth = f.Health.CurrentHealth;
            SenseKind enabled = f.Senses.Enabled;
            int changes = f.Changes;
            var messages = new List<string>();
            f.Text.MessageBegan += (message, priority) => messages.Add(message);

            // 使用真实 Trigger，验证旧位置消息与多个 Collider 不会重复发起流程。
            Move(f.Body, new Vector2(-3f, 0f));
            yield return new WaitForFixedUpdate();
            Move(f.Body, f.Exit.transform.position);
            yield return WaitFor(() => f.Respawn.IsTransitioning, "出口未启动过渡");
            float pausedAt = Time.time;
            Vector2 worldAt = f.WorldBody.position;
            Check(Time.timeScale == 0f && AudioListener.pause && f.Player.enabled && f.Body.simulated,
                "过渡未暂停世界或错误禁用了提交所需的玩家组件");
            Check(f.Respawn.CurrentRespawnPoint == f.Original && f.Changes == changes, "黑幕盖满前提前提交检查点");
            Check(!f.Respawn.TryTransfer(f.Player, f.B.transform, f.Exit) &&
                !f.Respawn.TryActivateCheckpoint(f.Player, f.B.transform) &&
                !f.Respawn.TrySetRespawnPoint(f.Player, f.B.transform) &&
                !f.Respawn.TryRelocate(f.Player, Vector2.one) && !f.Respawn.TryRetry(), "过渡期间允许重复操作");
            yield return new WaitForSecondsRealtime(.06f);
            Check(Mathf.Approximately(Time.time, pausedAt) && Near(f.WorldBody.position, worldAt), "过渡期间世界物理仍推进");
            Check(f.Respawn.CurrentRespawnPoint == f.Original, "淡入尚未完成时检查点已改变");
            yield return WaitFor(() => f.Respawn.CurrentRespawnPoint == f.A.transform, "黑幕后未提交传送");
            Check(f.Cover.alpha >= .999f && f.LastCommitAlpha >= .999f && Near(f.Body.position, f.A.transform.position),
                "传送没有发生在完全遮住画面之后");
            Check(f.Changes == changes + 1 && f.Health.CurrentHealth == initialHealth && f.Senses.Enabled == enabled,
                "传送重复提交或改变了生命/感官");
            Check(f.Image.sprite == null && !f.Image.enabled && f.Black.color == Color.black,
                "图片留空未使用纯黑背景");
            yield return WaitFor(() => !f.Respawn.IsTransitioning, "出口过渡未结束");
            Check(messages.Count == 2 && messages[0] == "first" && messages[1] == "second", "暂停中字幕未按顺序完整播放");
            Check(Time.timeScale == 1f && !AudioListener.pause && f.Cover.alpha == 0f && !f.Cover.blocksRaycasts,
                "出口过渡结束没有恢复时间或清除遮罩");
            yield return null;

            // 一次性检查点只改点；在事件时已消耗触发器，帧末存档才会同时保存两项结果。
            bool activationSeenAtEvent = false;
            f.Respawn.CheckpointChanged += () =>
            {
                if (f.Respawn.CurrentRespawnPoint == f.B.transform) activationSeenAtEvent = f.Checkpoint.IsActivated;
            };
            Move(f.Body, f.Checkpoint.transform.position);
            Vector2 stayedAt = f.Body.position;
            yield return WaitFor(() => f.Respawn.IsTransitioning, "一次性检查点未启动过渡");
            Check(!f.Checkpoint.IsActivated && f.Respawn.CurrentRespawnPoint == f.A.transform,
                "接受异步请求时过早消耗一次性检查点");
            yield return WaitFor(() => f.Checkpoint.IsActivated, "一次性检查点未在实际提交时激活");
            Check(activationSeenAtEvent && f.Respawn.CurrentRespawnPoint == f.B.transform && Near(f.Body.position, stayedAt),
                "只改点发生了传送或激活标记落后于存档事件");
            Check(f.Image.sprite == f.Picture && f.Image.enabled && f.Image.preserveAspect, "配置的背景图没有正确显示");
            yield return WaitFor(() => !f.Respawn.IsTransitioning, "检查点过渡未结束");
            changes = f.Changes;
            Move(f.Body, stayedAt + Vector2.right * 3f); yield return new WaitForFixedUpdate();
            Move(f.Body, stayedAt); yield return new WaitForFixedUpdate(); yield return null;
            Check(!f.Respawn.IsTransitioning && f.Changes == changes, "已激活的一次性区域重复播放");

            Time.timeScale = 0f; AudioListener.pause = true;
            Check(!f.Respawn.TryTransfer(f.Player, f.C.transform, f.Exit) &&
                !f.Respawn.TryActivateCheckpoint(f.Player, f.C.transform), "已有暂停期间叠加了过渡暂停");
            Time.timeScale = 1f; AudioListener.pause = false;
            yield return null;

            // 取消淡入不能消费检查点；恢复保存的时间和音频值，而不是硬写默认值。
            int callbacks = 0;
            changes = f.Changes;
            Time.timeScale = .7f; AudioListener.pause = true;
            Check(f.Respawn.TryActivateCheckpoint(f.Player, f.C.transform, () => callbacks++), "提交前取消测试未开始");
            yield return new WaitForSecondsRealtime(.05f);
            f.Respawn.enabled = false;
            Check(callbacks == 0 && f.Changes == changes && f.Respawn.CurrentRespawnPoint == f.B.transform,
                "提交前取消改变了检查点或消耗状态");
            Check(!f.Respawn.IsTransitioning && Mathf.Approximately(Time.timeScale, .7f) && AudioListener.pause &&
                f.Cover.alpha == 0f && !f.Cover.blocksRaycasts, "取消未恢复先前时间、音频或遮罩");
            f.Respawn.enabled = true; Time.timeScale = 1f; AudioListener.pause = false;
            yield return null;

            // 已提交后取消只清理表现，不把自动保存过的进度回滚。
            Check(f.Respawn.TryTransfer(f.Player, f.D.transform, f.Exit), "提交后取消测试未开始");
            yield return WaitFor(() => f.Respawn.CurrentRespawnPoint == f.D.transform, "取消前目标未提交");
            changes = f.Changes;
            f.Respawn.enabled = false;
            Check(f.Respawn.CurrentRespawnPoint == f.D.transform && Near(f.Body.position, f.D.transform.position) &&
                f.Changes == changes && !f.Respawn.IsTransitioning && Time.timeScale == 1f && !AudioListener.pause,
                "提交后取消回滚进度或遗留暂停");
            f.Respawn.enabled = true;
            yield return null;

            // 表现被禁用同样需要解除流程暂停，不能在黑幕不存在时继续提交。
            Check(f.Respawn.TryActivateCheckpoint(f.Player, f.C.transform), "表现取消测试未开始");
            f.Presenter.enabled = false;
            yield return WaitFor(() => !f.Respawn.IsTransitioning, "表现禁用后流程仍暂停");
            Check(f.Respawn.CurrentRespawnPoint == f.D.transform && Time.timeScale == 1f && !AudioListener.pause,
                "表现禁用后仍提交或未恢复世界");
            f.Presenter.enabled = true;
            yield return null;

            int messageCount = messages.Count;
            Move(f.Body, new Vector2(50f, 20f));
            Check(f.Health.TryEndLife(), "普通死亡测试未开始");
            yield return WaitFor(() => !f.Respawn.IsRespawning, "普通死亡未复活");
            Check(!f.Respawn.IsTransitioning && Near(f.Body.position, f.D.transform.position) && messages.Count == messageCount,
                "普通死亡播放了检查点过渡");
            yield return null;
            Check(f.Respawn.TryRetry(), "主动重试测试未开始");
            yield return WaitFor(() => !f.Respawn.IsRespawning, "主动重试未复活");
            Check(!f.Respawn.IsTransitioning && messages.Count == messageCount, "主动重试播放了检查点过渡");
            yield return null;
            Check(f.Respawn.RestoreCheckpoint(f.A.transform), "读档定位测试未接受");
            Check(!f.Respawn.IsTransitioning && Near(f.Body.position, f.A.transform.position) && f.Cover.alpha == 0f,
                "读取配置了过渡的检查点时意外播放");
            yield return null;
            Check(f.Respawn.TrySetRespawnPoint(f.Player, f.B.transform) && !f.Respawn.IsTransitioning,
                "同步设置入口被强制播放过渡");
            Set(f.C, "_playTransition", false);
            yield return null;
            Check(f.Respawn.TryTransfer(f.Player, f.C.transform, f.Exit) && !f.Respawn.IsTransitioning &&
                Near(f.Body.position, f.C.transform.position), "关闭配置后仍播放过渡");
        }

        private static IEnumerator WaitFor(Func<bool> condition, string message)
        {
            float deadline = Time.realtimeSinceStartup + 4f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Check(condition(), message);
        }

        private static void Set(object target, string field, object value)
        {
            FieldInfo property = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            if (property == null) throw new MissingFieldException(target.GetType().Name, field);
            property.SetValue(target, value);
        }

        private static bool Near(Vector2 a, Vector2 b) => Vector2.Distance(a, b) < .02f;
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("检查点过渡失败：" + message);
        }
        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.velocity = Vector2.zero;
            body.position = position;
            body.transform.position = new Vector3(position.x, position.y, 0f);
            Physics2D.SyncTransforms();
        }

        private sealed class Fixture
        {
            public readonly PlayerController Player;
            public readonly PlayerRespawn Respawn;
            public readonly Rigidbody2D Body, WorldBody;
            public readonly Health Health;
            public readonly SenseController Senses;
            public readonly LevelEnd Exit;
            public readonly RespawnPointTrigger Checkpoint;
            public readonly Transform Original, Plain;
            public readonly RespawnTransition A, B, C, D;
            public readonly CheckpointTransitionPresenter Presenter;
            public readonly ScreenTextPresenter Text;
            public readonly CanvasGroup Cover;
            public readonly Image Image, Black;
            public readonly Sprite Picture;
            public int Changes;
            public float LastCommitAlpha;

            public Fixture()
            {
                Time.timeScale = 1f; AudioListener.pause = false;
                var root = new GameObject("Checkpoint transition fixture"); root.SetActive(false);
                Original = Child(root.transform, "初始点").transform;
                Configure(Original, new string[0]);
                Plain = Child(root.transform, "无演出旧点").transform; Plain.position = new Vector3(-8f, 0f);
                A = Point(root.transform, "传送目标", 10f, new[] { "first", "second" });
                B = Point(root.transform, "只改点目标", 20f, new string[0]);
                C = Point(root.transform, "取消目标", 40f, new string[0]);
                D = Point(root.transform, "提交后取消目标", 50f, new string[0]); Set(D, "_holdSeconds", 2f);
                Picture = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 2, 2), Vector2.one * .5f);
                Set(B, "_background", Picture);

                var hero = Child(root.transform, "测试玩家");
                Body = hero.AddComponent<Rigidbody2D>(); Body.gravityScale = 0f; Body.freezeRotation = true;
                hero.AddComponent<CircleCollider2D>().radius = .2f;
                hero.AddComponent<PlayerInputReader>().enabled = false;
                var motor = hero.AddComponent<ActorMotor2D>();
                Senses = hero.AddComponent<SenseController>();
                Player = hero.AddComponent<PlayerController>();
                Health = hero.AddComponent<Health>(); Set(Health, "_maxHealth", 3);
                var camera = Child(root.transform, "测试镜头"); camera.AddComponent<Camera>().orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                var follow = camera.AddComponent<PlayerCameraFollow>();

                var canvas = Child(root.transform, "过渡 UGUI", typeof(RectTransform), typeof(Canvas));
                canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                Presenter = canvas.AddComponent<CheckpointTransitionPresenter>();
                var cover = Child(canvas.transform, "遮罩", typeof(RectTransform), typeof(CanvasGroup));
                Cover = cover.GetComponent<CanvasGroup>();
                Black = Child(cover.transform, "黑色底图", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                Black.color = Color.black;
                Image = Child(cover.transform, "背景图片", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var label = Child(cover.transform, "字幕", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/fonts/NotoSansSC-Medium.asset") ?? TMP_Settings.defaultFontAsset;
                Check(label.font != null, "测试工程缺少 TMP 字体");
                label.rectTransform.sizeDelta = new Vector2(800f, 200f);
                Text = canvas.AddComponent<ScreenTextPresenter>(); Set(Text, "_label", label);
                Set(Presenter, "_cover", Cover); Set(Presenter, "_image", Image); Set(Presenter, "_text", Text);

                Respawn = Child(root.transform, "重生流程").AddComponent<PlayerRespawn>();
                Set(Respawn, "_health", Health); Set(Respawn, "_player", Player); Set(Respawn, "_motor", motor);
                Set(Respawn, "_body", Body); Set(Respawn, "_senses", Senses); Set(Respawn, "_cameraFollow", follow);
                Set(Respawn, "_respawnPoint", Original); Set(Respawn, "_transitionPresenter", Presenter);
                Set(Respawn, "_deathDelay", .03f); Set(Respawn, "_protectionSeconds", 0f);
                var exit = Child(root.transform, "出口"); exit.transform.position = new Vector3(2f, 0f);
                exit.AddComponent<BoxCollider2D>().isTrigger = true;
                Exit = exit.AddComponent<LevelEnd>(); Set(Exit, "_respawn", Respawn); Set(Exit, "_destination", A.transform);
                var checkpoint = Child(root.transform, "一次性检查点"); checkpoint.transform.position = new Vector3(30f, 0f);
                checkpoint.AddComponent<BoxCollider2D>().isTrigger = true;
                Checkpoint = checkpoint.AddComponent<RespawnPointTrigger>();
                Set(Checkpoint, "_respawn", Respawn); Set(Checkpoint, "_destination", B.transform);
                WorldBody = Child(root.transform, "世界物理计时探针").AddComponent<Rigidbody2D>();
                WorldBody.gravityScale = 0f; WorldBody.position = new Vector2(100f, 100f);
                root.SetActive(true);
                WorldBody.velocity = Vector2.right;
                follow.BeginFollowing(hero.transform);
                Respawn.CheckpointChanged += () => { Changes++; LastCommitAlpha = Cover.alpha; };
            }

            private static GameObject Child(Transform parent, string name, params Type[] components)
            {
                var child = new GameObject(name, components);
                child.transform.SetParent(parent, false);
                return child;
            }
            private static RespawnTransition Point(Transform parent, string name, float x, string[] messages)
            {
                var point = Child(parent, name).transform; point.position = new Vector3(x, 0f);
                return Configure(point, messages);
            }
            private static RespawnTransition Configure(Transform point, string[] messages)
            {
                var config = point.gameObject.AddComponent<RespawnTransition>();
                Set(config, "_playTransition", true);
                Set(config, "_fadeInSeconds", .25f); Set(config, "_fadeOutSeconds", .08f);
                Set(config, "_holdSeconds", .08f); Set(config, "_charactersPerSecond", 1000f);
                Set(config, "_messageGapSeconds", .03f); Set(config, "_messages", messages);
                return config;
            }
        }
    }
}
