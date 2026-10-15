using System;
using System.Collections;
using System.IO;
using System.Linq;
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
    /// <summary>沿用当前场景接线；检查仅修改 Play 实例，不保存运行时进度。</summary>
    public static class SenseUnlockChecks
    {
        private const string Pending = "Perception.SenseUnlockChecks";
        private const string Report = "Logs/SenseUnlock";
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static T[] All<T>() where T : Component => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        private static void Reference(Object target, string field, Object value)
        {
            var data = new SerializedObject(target); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedProperties();
        }

        [MenuItem("Perception/演出/接入感官觉醒文字与收尾")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var presentation = All<SenseUnlockPresentation>().Single();
            var player = All<PlayerController>().Single();
            var prelude = All<OpeningPrelude>().Single();
            if (!EditorSceneManager.SaveOpenScenes()) return;
            Directory.CreateDirectory(Report);
            if (!File.Exists(Report + "/before-unlock.unity")) File.Copy(presentation.gameObject.scene.path, Report + "/before-unlock.unity");
            var source = (ScreenTextPresenter)Get(prelude, "_narrationPresenter");
            var sourceLabel = (TMP_Text)Get(source, "_label");
            var presenter = (ScreenTextPresenter)Get(presentation, "_textPresenter");
            if (presenter == null)
            {
                var root = new GameObject("Unlock Text 解锁文字", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                Undo.RegisterCreatedObjectUndo(root, "添加解锁文字");
                root.transform.SetParent(presentation.transform, false);
                var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 210;
                var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
                var label = Object.Instantiate(sourceLabel, root.transform);
                label.name = "Centered Gold Text 中央金色文字";
                label.gameObject.SetActive(true);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
                label.rectTransform.pivot = new Vector2(.5f, .5f); label.rectTransform.anchoredPosition = Vector2.zero;
                label.rectTransform.sizeDelta = new Vector2(1500, 400);
                label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.text = "";
                presenter = label.GetComponent<ScreenTextPresenter>();
                if (presenter == null) presenter = label.gameObject.AddComponent<ScreenTextPresenter>();
                EditorUtility.CopySerialized(source, presenter);
                Reference(presenter, "_label", label);
                Reference(presentation, "_textPresenter", presenter);
            }
            Reference(presentation, "_hearing", player.GetComponent<HearingPresenter>());
            Reference(presentation, "_smell", player.GetComponent<SmellPresenter>());
            Reference(presentation, "_playerVisual", player.GetComponent<PlayerAppearance>());
            var hidden = All<Canvas>().Where(c => c.name == "Game HUD" || c.name == "Screen Text" || c.GetComponent<OpeningPrelude>() != null).ToArray();
            var data = new SerializedObject(presentation);
            var array = data.FindProperty("_gameplayCanvases"); array.arraySize = hidden.Length;
            for (int i = 0; i < hidden.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = hidden[i];
            var overlays = All<MonoBehaviour>().Where(c => c is PlayerHealthPresenter || c is SmellHintPresenter || c is HearingNoisePresenter || c is ChargeProgressPresenter).ToArray();
            array = data.FindProperty("_gameplayOverlays"); array.arraySize = overlays.Length;
            for (int i = 0; i < overlays.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = overlays[i];
            data.ApplyModifiedProperties();
            foreach (var pickup in All<SensePickup>())
                Check(Get(pickup, "_unlockFlow") != null, "感官拾取物未接入原解锁流程：" + pickup.name);
            EditorSceneManager.MarkSceneDirty(presentation.gameObject.scene);
            EditorSceneManager.SaveScene(presentation.gameObject.scene);
            Selection.activeGameObject = presentation.gameObject;
            File.WriteAllText(Report + "/setup.txt", "UNLOCK_SETUP_PASS，拾取物=" + All<SensePickup>().Length + "，隐藏 Canvas=" + string.Join(", ", hidden.Select(c => c.name)));
        }

        [MenuItem("Perception/验证/感官觉醒演出")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveOpenScenes()) return;
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            Set(All<LevelFlow>().Single(), "_skipOpening", true);
            All<OpeningPrelude>().Single().enabled = false;
            foreach (var save in All<GameSaveController>()) save.enabled = false;
            All<SenseUnlockPresentation>().Single().StartCoroutine(Guard(Checks()));
        }
        private static IEnumerator Guard(IEnumerator steps)
        {
            Exception failure = null;
            while (true)
            {
                bool next;
                try { next = steps.MoveNext(); }
                catch (Exception ex) { failure = ex; break; }
                if (!next) break;
                yield return steps.Current;
            }
            SessionState.SetBool(Pending, false);
            var p = All<SenseUnlockPresentation>().SingleOrDefault(); if (p != null) p.Cancel();
            Time.timeScale = 1f; AudioListener.pause = false;
            string report = failure == null ? "SENSE_UNLOCK_CHECKS_PASS：四感官顺序、空文字跳过、文字队列等待、暂停保护、真实听觉淡入与气味渐显、前后阶段取消、重复拾取与存档恢复不重播、HUD和视觉尺度恢复。" : failure.ToString();
            File.WriteAllText(Report + "/checks.txt", report);
            if (failure == null) Debug.Log(report); else Debug.LogException(failure);
            EditorApplication.ExitPlaymode();
        }
        private static void Check(bool success, string message) { if (!success) throw new Exception(message); }
        private static IEnumerator Checks()
        {
            var flow = All<LevelFlow>().Single();
            float deadline = Time.realtimeSinceStartup + 20f;
            while (flow.CurrentPhase != LevelFlow.Phase.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            Check(flow.CurrentPhase == LevelFlow.Phase.Playing, "未进入游玩阶段");
            var player = All<PlayerController>().Single();
            player.GetComponent<PlayerInputReader>().enabled = false;
            player.GetComponent<Rigidbody2D>().position = new Vector2(1000, 1000);
            player.transform.position = new Vector3(1000,1000,0); Physics2D.SyncTransforms();
            player.GetComponent<ScentTrailEmitter>().enabled = false;
            player.GetComponent<ActorMotor2D>().Stop();
            var senses = player.GetComponent<SenseController>();
            var health = player.GetComponent<Health>(); health.Revive(0f);
            var unlock = player.GetComponent<SenseUnlockFlow>();
            var presentation = All<SenseUnlockPresentation>().Single();
            var text = (ScreenTextPresenter)Get(presentation, "_textPresenter");
            var hearing = player.GetComponent<HearingPresenter>();
            var smell = player.GetComponent<SmellPresenter>();
            Set(presentation, "_backdropFadeIn", .05f); Set(presentation, "_drawDuration", .1f);
            Set(presentation, "_holdDuration", .03f); Set(presentation, "_fadeDuration", .1f);
            Set(presentation, "_awakeningDuration", .6f);
            Set(text, "_charactersPerSecond", 60f); Set(text, "_holdSeconds", .1f);
            Set(text, "_fadeSeconds", .1f); Set(text, "_messageGapSeconds", .12f);
            var camera = Camera.main; camera.GetComponent<PlayerCameraFollow>().enabled = false;
            camera.transform.position = new Vector3(1000, 1000, -10); camera.orthographicSize = 5f;
            var trail = (ScentTrail)Get(smell, "_trail");
            trail.Record(new Vector2(1000, 1000), Vector2.right);
            trail.Record(new Vector2(1003, 1000), Vector2.right);
            int scentCount = trail.Samples.Count;
            var soundField = All<SoundField>().Single();
            var silentClip = AudioClip.Create("解锁测试静音声源", 44100, 1, 44100, false);
            soundField.Emit(987654, new Vector2(1002,1000), 20f, 1f, 100f, true, silentClip);
            var originalScale = player.transform.localScale;
            var ui = (Canvas[])Get(presentation, "_gameplayCanvases");
            var originalUi = ui.Select(c => c.enabled).ToArray();
            var overlays = (Behaviour[])Get(presentation,"_gameplayOverlays");
            var originalOverlays = overlays.Select(c => c.enabled).ToArray();
            foreach (var kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Smell, SenseKind.Touch })
            {
                senses.RestoreUnlocked(SenseKind.None);
                var pickup = All<SensePickup>().First(p => p.Sense == kind);
                Set(pickup, "_unlockMessages", kind == SenseKind.Vision ? new[] { "测试文字一", "测试文字二" } : new string[0]);
                // 真实拾取入口，确认拾取物隐藏、完成与取消的提交边界。
                pickup.RestoreAfterCanceledUnlock();
                pickup.SendMessage("OnTriggerEnter2D", player.GetComponent<Collider2D>());
                Check(unlock.IsPresenting && pickup.IsCollected && !pickup.gameObject.activeSelf, "拾取入口未开始演出");
                Check(!senses.IsUnlocked(kind) && Time.timeScale == 0f && AudioListener.pause, "符号前不应提交感官/恢复世界");
                Check(!health.TryApplyDamage(1), "演出期间仍然受到伤害");
                Check(ui.All(c => !c.enabled) && overlays.All(c => !c.enabled), "演出 HUD 未隐藏");
                bool textSeen = false, awakeningSeen = false, actualFeedbackSeen = false;
                deadline = Time.realtimeSinceStartup + 8f;
                while (presentation.IsPlaying && Time.realtimeSinceStartup < deadline)
                {
                    if (text.HasPendingMessages)
                    {
                        textSeen = true;
                        Check(presentation.CurrentStep == SenseUnlockPresentation.Step.Text && !senses.IsUnlocked(kind), "字幕未消失便开始符号或开启感官");
                    }
                    if (presentation.CurrentStep == SenseUnlockPresentation.Step.Awakening)
                    {
                        awakeningSeen = true;
                        Check(senses.IsEnabled(kind), "收尾阶段未提交感官");
                        if (kind != SenseKind.Vision) Check(!senses.IsEnabled(SenseKind.Vision), "其他演出擅自开启视觉");
                        if (kind == SenseKind.Hearing) Check((float)Get(hearing, "_unlockProgress") >= 0f, "听觉表现未进入暂停淡入");
                        if (kind == SenseKind.Smell)
                        {
                            Check((float)Get(smell, "_unlockRadius") >= 0f, "气味未进入渐显");
                            if ((int)Get(smell, "_count") > 0) actualFeedbackSeen = true;
                            Check(trail.Samples.Count == scentCount, "演出修改了真实气味记录");
                        }
                        if (kind == SenseKind.Hearing)
                        {
                            foreach (object voice in (Array)Get(hearing, "_voices"))
                            {
                                var type = voice.GetType();
                                if ((int)type.GetField("SourceId").GetValue(voice) != 987654) continue;
                                var audio = (AudioSource)type.GetField("Audio").GetValue(voice);
                                var line = (LineRenderer)type.GetField("Line").GetValue(voice);
                                if (audio.ignoreListenerPause && audio.panStereo > .9f && line.enabled && line.startColor.a > .05f) actualFeedbackSeen = true;
                            }
                        }
                    }
                    yield return null;
                }
                Check(!presentation.IsPlaying && awakeningSeen && textSeen == (kind == SenseKind.Vision), "演出未完成或空文字没有跳过");
                if (kind == SenseKind.Hearing || kind == SenseKind.Smell) Check(actualFeedbackSeen, "没有呈现真实声源或真实气味：" + kind + " player=" + player.transform.position + " voices=" + player.GetComponentsInChildren<AudioSource>().Length + " scent=" + Get(smell, "_count"));
                Check(Time.timeScale == 1f && !AudioListener.pause && !unlock.IsPresenting, "未恢复暂停状态");
                Check(player.transform.localScale == originalScale && player.GetComponent<DiamondVisual>().PresentationScale == Vector2.one, "视觉缩放残留");
                Check((float)Get(hearing, "_unlockProgress") < 0f && (float)Get(smell, "_unlockRadius") < 0f, "收尾参数未恢复");
                for (int i = 0; i < ui.Length; i++) Check(ui[i].enabled == originalUi[i], "HUD状态未恢复");
                for (int i = 0; i < overlays.Length; i++) Check(overlays[i].enabled == originalOverlays[i], "旧提示状态未恢复");
                Check(unlock.TryBegin(pickup, kind, true) && !unlock.IsPresenting, "重复拾取重播");
            }
            soundField.Stop(987654); Object.Destroy(silentClip);
            var canceled = All<SensePickup>().First(p => p.Sense == SenseKind.Vision);
            senses.RestoreUnlocked(SenseKind.None); canceled.RestoreAfterCanceledUnlock();
            Set(canceled, "_unlockMessages", new[] { "中断测试" });
            canceled.SendMessage("OnTriggerEnter2D", player.GetComponent<Collider2D>());
            presentation.Cancel();
            Check(canceled.gameObject.activeSelf && !canceled.IsCollected && !senses.IsUnlocked(SenseKind.Vision), "提交前取消没有恢复拾取物");
            Check(Time.timeScale == 1f && !AudioListener.pause, "取消未解除暂停");
            Set(canceled, "_unlockMessages", new string[0]);
            canceled.SendMessage("OnTriggerEnter2D", player.GetComponent<Collider2D>());
            deadline = Time.realtimeSinceStartup + 5f;
            while (presentation.CurrentStep != SenseUnlockPresentation.Step.Awakening && Time.realtimeSinceStartup < deadline) yield return null;
            Check(presentation.CurrentStep == SenseUnlockPresentation.Step.Awakening, "没有进入收尾");
            presentation.Cancel();
            Check(senses.IsUnlocked(SenseKind.Vision) && canceled.IsCollected && !canceled.gameObject.activeSelf, "提交后中断重复生成拾取物");
            senses.RestoreUnlocked(SenseKind.All);
            Check(!presentation.IsPlaying && senses.Enabled == SenseKind.None, "继续存档意外补播");
        }
    }
}
