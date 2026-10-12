using System;
using System.Collections;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Editor
{
    /// <summary>仅在临时 Play 会话运行真实死亡与感官入口；调用方完成后退出 Play，不保存运行时状态。</summary>
    public static class RespawnEyeOpeningChecks
    {
        public static IEnumerator Run(Scene scene, Action<string> report)
        {
            Require(EditorApplication.isPlaying, "睁眼检查只能在临时 Play 中执行。");
            var player = FindOne<PlayerController>(scene);
            var senses = player.GetComponent<SenseController>();
            var health = player.GetComponent<Health>();
            var presentation = FindOne<RespawnEyeOpening>(scene);
            var relay = FindOne<DeathTextRelay>(scene);
            var relayReferences = new SerializedObject(relay);
            var respawn = (PlayerRespawn)relayReferences.FindProperty("_respawn").objectReferenceValue;
            var presenter = (ScreenTextPresenter)relayReferences.FindProperty("_presenter").objectReferenceValue;
            Require(respawn != null, "死亡字幕没有连接原重生流程。");
            Require(presentation.enabled && player.CanUseInput, "请先等待开场或原拾取演出结束。");
            Require(!presentation.Pending && !presentation.IsPlaying, "验收需要全新的 Play 会话。");

            // 只改临时会话中的计时与回退文案，真实走金字的打字、停留和淡出，不绕过事件。
            var relayData = new SerializedObject(relay);
            relayData.FindProperty("_defaultDeathText").stringValue = "睁开眼睛，回到阳光里。";
            relayData.ApplyModifiedPropertiesWithoutUndo();
            var presenterData = new SerializedObject(presenter);
            presenterData.FindProperty("_charactersPerSecond").floatValue = 100f;
            presenterData.FindProperty("_holdSeconds").floatValue = 2f;
            presenterData.FindProperty("_fadeSeconds").floatValue = 0.25f;
            presenterData.ApplyModifiedPropertiesWithoutUndo();

            int playCount = presentation.PlayCount;
            if (!senses.IsUnlocked(SenseKind.Vision))
            {
                Require(!player.TryToggleSense(SenseKind.Vision), "未获得视觉时意外开启。");
                Require(!senses.IsUnlocked(SenseKind.Vision) && presentation.PlayCount == playCount,
                    "睁眼表现意外解锁了视觉。");
            }
            else senses.TrySetEnabled(SenseKind.Vision, true);
            Require(presentation.PlayCount == playCount, "普通首次获得视觉不应播放死亡动画。");

            float deadline = Time.unscaledTime + 6f;
            while (health.IsInvulnerable && Time.unscaledTime < deadline) yield return null;
            Require(health.TryApplyDamage(health.MaxHealth), "真实死亡请求被拒绝。");
            Require(presentation.Pending && !presentation.IsPlaying && presentation.WaitingForDeathHint,
                "死亡时没有登记等待金字的首次睁眼。");
            int generation = presentation.DeathGeneration;
            int messageId = presenter.CurrentMessageId;
            bool naturalEnd = false;
            Action<int, bool> ended = (id, completed) => { if (id == messageId) naturalEnd = completed; };
            presenter.MessageEnded += ended;

            deadline = Time.unscaledTime + 8f;
            while (respawn.IsRespawning && Time.unscaledTime < deadline) yield return null;
            Require(!respawn.IsRespawning && player.CanUseInput && Time.timeScale > 0f,
                "死亡金字阻塞了原重生或移动许可。");
            Require(presenter.IsShowing && !naturalEnd, "验收未赶上金字播放期间。");
            if (!senses.IsUnlocked(SenseKind.Vision))
            {
                Require(!player.TryToggleSense(SenseKind.Vision) && !presentation.HasQueuedOpening &&
                    !senses.IsUnlocked(SenseKind.Vision), "死亡后的待睁眼状态不能绕过视觉未解锁限制。");
                senses.Unlock(SenseKind.Vision);
            }
            Require(!player.TryToggleSense(SenseKind.Vision), "金字结束前视觉不应立即开启。");
            Require(presentation.HasQueuedOpening && !senses.IsEnabled(SenseKind.Vision) && !presentation.IsPlaying,
                "提前睁眼应只排队，不能提前显示地图或眼睑。");

            deadline = Time.unscaledTime + 20f;
            while (!presentation.IsPlaying && Time.unscaledTime < deadline)
            {
                Require(player.CanUseInput && Time.timeScale > 0f, "等待提示期间改变了玩家行动或世界时间。");
                yield return null;
            }
            presenter.MessageEnded -= ended;
            Require(naturalEnd && presentation.IsPlaying && !presentation.Pending && senses.IsEnabled(SenseKind.Vision),
                "睁眼没有在完整金字淡出之后开启。");
            Require(presentation.PlayCount == playCount + 1, "一次死亡必须只开始一次动画。");
            AssertOriginalFrame(presentation);
            report?.Invoke("PASS：真实死亡 → 金字完整淡出 → 排队首次睁眼；移动和世界时间未被提示锁定。");

            deadline = Time.unscaledTime + presentation.AnimationDuration + 3f;
            while (presentation.IsPlaying && Time.unscaledTime < deadline)
            {
                AssertOriginalFrame(presentation);
                yield return null;
            }
            Require(!presentation.IsPlaying, "原本循环的动画未在一遍后结束。");
            Require(player.TryToggleSense(SenseKind.Vision) && player.TryToggleSense(SenseKind.Vision),
                "动画后普通视觉开关失效。");
            Require(presentation.PlayCount == playCount + 1 && !presentation.IsPlaying, "普通开关重复播放了死亡动画。");
            report?.Invoke("PASS：使用原片段单次播放，之后反复开关不会重播。");

            deadline = Time.unscaledTime + 6f;
            while (health.IsInvulnerable && Time.unscaledTime < deadline) yield return null;
            Require(health.TryApplyDamage(health.MaxHealth), "第二次死亡请求被拒绝。");
            Require(presentation.DeathGeneration == generation + 1 && presentation.Pending, "第二次死亡没有重新登记。");
            deadline = Time.unscaledTime + 20f;
            while ((respawn.IsRespawning || presentation.WaitingForDeathHint) && Time.unscaledTime < deadline) yield return null;
            Require(!respawn.IsRespawning && !presentation.WaitingForDeathHint && presentation.Pending &&
                !presentation.IsPlaying && !senses.IsEnabled(SenseKind.Vision), "没有请求睁眼时不应自动打开视觉。");
            float originalTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                Require(!senses.TrySetEnabled(SenseKind.Vision, true) && !presentation.IsPlaying &&
                    presentation.HasQueuedOpening, "暂停中应排队首次开启，不能播放眼睑。");
                yield return null;
                Require(!presentation.IsPlaying && !senses.IsEnabled(SenseKind.Vision), "暂停期间错误消费了待睁眼状态。");
            }
            finally { Time.timeScale = originalTimeScale; }
            deadline = Time.unscaledTime + 3f;
            while (!presentation.IsPlaying && Time.unscaledTime < deadline) yield return null;
            Require(presentation.IsPlaying && presentation.PlayCount == playCount + 2,
                "恢复暂停后第二次死亡的首次睁眼没有播放。");
            AssertOriginalFrame(presentation);
            var eyeImage = presentation.GetComponentsInChildren<Image>(true).Single();
            float pausedFrameTime = presentation.AnimationElapsed;
            try
            {
                Time.timeScale = 0f;
                yield return null;
                yield return null;
                Require(!eyeImage.enabled && presentation.IsPlaying && presentation.AnimationElapsed == pausedFrameTime,
                    "暂停时眼睑没有收起让出菜单，或帧时间仍在推进。");
            }
            finally { Time.timeScale = originalTimeScale; }
            yield return null;
            yield return null;
            Require(eyeImage.enabled && presentation.IsPlaying, "解除暂停后没有继续眼睑动画。");
            report?.Invoke("PASS：暂停中不会消费首次睁眼；播放中暂停会让出菜单，恢复后续播原帧。");

            // 上一次眼睑仍在播放时真正再次致死，验证旧动画和旧请求被当前死亡取代。
            deadline = Time.unscaledTime + 6f;
            while (health.IsInvulnerable && Time.unscaledTime < deadline) yield return null;
            Require(presentation.IsPlaying, "未能在眼睑播放期间覆盖新死亡场景。");
            Require(health.TryApplyDamage(health.MaxHealth), "动画中的新死亡请求被拒绝。");
            Require(!presentation.IsPlaying && presentation.Pending && !presentation.HasQueuedOpening &&
                presentation.DeathGeneration == generation + 2, "新死亡没有作废上次眼睑或排队请求。");
            report?.Invoke("PASS：新的死亡重新登记，并中断上一轮动画；未请求时不会自动开启视觉。");
        }

        /// <summary>在统一验收第一次 Unlock 之前调用，真实验证初始未解锁视觉时的死亡；结束后视觉已正常解锁并完成一次眼睑。</summary>
        public static IEnumerator CheckLockedVisionDeath(Scene scene, Action<string> report)
        {
            Require(EditorApplication.isPlaying, "未解锁死亡检查只能在临时 Play 中执行。");
            var player = FindOne<PlayerController>(scene);
            var senses = player.GetComponent<SenseController>();
            var health = player.GetComponent<Health>();
            var presentation = FindOne<RespawnEyeOpening>(scene);
            var relay = FindOne<DeathTextRelay>(scene);
            var relayData = new SerializedObject(relay);
            var respawn = (PlayerRespawn)relayData.FindProperty("_respawn").objectReferenceValue;
            var presenter = (ScreenTextPresenter)relayData.FindProperty("_presenter").objectReferenceValue;
            Require(player.CanUseInput && !senses.IsUnlocked(SenseKind.Vision) && !presentation.Pending,
                "未解锁分支必须在全新 Play、任何 Vision.Unlock 之前执行。");
            int playCount = presentation.PlayCount;
            relayData.FindProperty("_defaultDeathText").stringValue = "睁开眼睛，回到阳光里。";
            relayData.ApplyModifiedPropertiesWithoutUndo();
            var presenterData = new SerializedObject(presenter);
            presenterData.FindProperty("_charactersPerSecond").floatValue = 100f;
            presenterData.FindProperty("_holdSeconds").floatValue = 2f;
            presenterData.FindProperty("_fadeSeconds").floatValue = 0.25f;
            presenterData.ApplyModifiedPropertiesWithoutUndo();

            float deadline = Time.unscaledTime + 6f;
            while (health.IsInvulnerable && Time.unscaledTime < deadline) yield return null;
            Require(health.TryApplyDamage(health.MaxHealth), "未解锁分支的真实死亡被拒绝。");
            deadline = Time.unscaledTime + 8f;
            while (respawn.IsRespawning && Time.unscaledTime < deadline) yield return null;
            Require(!respawn.IsRespawning && player.CanUseInput && presentation.Pending, "原复活未完成或未登记首次睁眼。");
            Require(!player.TryToggleSense(SenseKind.Vision) && !senses.TrySetEnabled(SenseKind.Vision, true),
                "未解锁时，玩家或直接感官入口绕过了限制。");
            Require(!senses.IsUnlocked(SenseKind.Vision) && !senses.IsEnabled(SenseKind.Vision) &&
                presentation.Pending && !presentation.HasQueuedOpening && !presentation.IsPlaying && presentation.PlayCount == playCount,
                "未解锁时意外排队、播放、开启或解锁了视觉。");
            deadline = Time.unscaledTime + 20f;
            while (presentation.WaitingForDeathHint && Time.unscaledTime < deadline) yield return null;
            Require(!presentation.WaitingForDeathHint && !senses.IsUnlocked(SenseKind.Vision) &&
                presentation.Pending && !presentation.IsPlaying && presentation.PlayCount == playCount,
                "金字结束后不应自动解锁或消费待睁眼。");
            Require(senses.Unlock(SenseKind.Vision) && player.TryToggleSense(SenseKind.Vision) && presentation.IsPlaying &&
                presentation.PlayCount == playCount + 1, "真正获得视觉后的首次开启没有消费该次死亡的眼睑。");
            deadline = Time.unscaledTime + presentation.AnimationDuration + 3f;
            while (presentation.IsPlaying && Time.unscaledTime < deadline)
            {
                AssertOriginalFrame(presentation);
                yield return null;
            }
            Require(!presentation.Pending && !presentation.IsPlaying && senses.IsEnabled(SenseKind.Vision),
                "未解锁死亡分支没有完整结束。");
            report?.Invoke("PASS：初始未解锁时真实死亡，两个开启入口均不放行、不排队、不解锁；真正获得视觉后首次开启才播放一次。");
        }

        public static void AssertOriginalFrame(RespawnEyeOpening presentation)
        {
            Require(presentation.IsPlaying, "只在正在播放时检查原始眼睑帧。");
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RespawnEyeOpeningSetup.ClipPath);
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single(item =>
                item.type == typeof(SpriteRenderer) && item.propertyName == "m_Sprite" && item.path == "");
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            int frame = 0;
            while (frame + 1 < keys.Length && presentation.AnimationElapsed >= keys[frame + 1].time) frame++;
            var expected = keys[frame].value as Sprite;
            var image = presentation.GetComponentsInChildren<Image>(true).Single();
            Require(expected != null && presentation.CurrentSprite != null && image.sprite != null,
                "睁眼动画当前帧为空，会显示 UGUI 默认白色方块。");
            Require(image.sprite == expected && presentation.CurrentSprite == expected &&
                AssetDatabase.GetAssetPath(expected).StartsWith("Assets/Art.v4/Eye/open/", StringComparison.Ordinal),
                "当前眼睑不是原 clip 对应时间的用户 Sprite。");
            Require(image.enabled && image.color == Color.white && !image.raycastTarget,
                "原眼睑未正常显示，或遮挡了操作输入。");
        }

        private static T FindOne<T>(Scene scene) where T : Component
            => scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<T>(true)).Single();

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
