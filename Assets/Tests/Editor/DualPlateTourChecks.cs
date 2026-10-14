using System;
using System.Collections;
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
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Perception.EditorTests
{
    /// <summary>隔离空场景验证双板巡看后对白、旧单目标流程与取消恢复，不读写正式存档。</summary>
    public static class DualPlateTourChecks
    {
        private static double _deadline;
        private static bool _running;
        private static DialogueFlow _flow;
        private static string _consoleError;

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许隔离工程运行。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Logs/DualPlateTour");
            _deadline = EditorApplication.timeSinceStartup + 70;
            _running = false; _consoleError = null;
            Application.logMessageReceived += OnLog;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup > _deadline) { Finish(new TimeoutException("双板演出验证超时")); return; }
            if (!EditorApplication.isPlaying || _running) return;
            _running = true;
            new GameObject("验证协程").AddComponent<ScreenTextPresenter>().StartCoroutine(Guard(Checks()));
        }

        private static IEnumerator Guard(IEnumerator steps)
        {
            while (true)
            {
                bool next;
                try { next = steps.MoveNext(); }
                catch (Exception e) { Finish(e); yield break; }
                if (!next) break;
                yield return steps.Current;
            }
            Finish(_consoleError == null ? null : new Exception(_consoleError));
        }

        private static IEnumerator Checks()
        {
            Time.timeScale = 1; AudioListener.pause = false;
            var root = new GameObject("测试夹具"); root.SetActive(false);
            var hero = Child(root.transform, "Player");
            var player = hero.AddComponent<PlayerController>();
            var health = hero.AddComponent<Health>();
            var senses = hero.GetComponent<SenseController>();
            var body = hero.GetComponent<Rigidbody2D>(); body.gravityScale = 0;
            var camera = Child(root.transform, "Camera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5;
            camera.transform.position = new Vector3(3, -4, -10);
            Vector3 origin = camera.transform.position;
            var follow = camera.gameObject.AddComponent<PlayerCameraFollow>();
            var left = Child(root.transform, "左板").transform; left.position = new Vector3(-12, 8, 0);
            var right = Child(root.transform, "右板").transform; right.position = new Vector3(14, 8, 0);
            var host = Child(root.transform, "双板镜头");
            var animator = host.AddComponent<Animator>();
            var director = host.AddComponent<PlayableDirector>(); director.playOnAwake = false;
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>("Assets/Data/Dialogue/L05DualPlates.playable");
            Check(timeline != null && Math.Abs(timeline.duration - 10) < .01, "双板 Timeline 时长/资源错误");
            Bind(director, animator, timeline);
            var sequence = host.AddComponent<DialogueCameraSequence>();
            Set(sequence, "_viewCamera", camera); Set(sequence, "_cameraFollow", follow); Set(sequence, "_director", director);
            Set(sequence, "_focus", left); Set(sequence, "_secondFocus", right); Set(sequence, "_focusSize", 2.6f);
            var region = Child(root.transform, "区域").AddComponent<DialogueTrigger>();
            region.GetComponent<BoxCollider2D>().isTrigger = true;
            region.transform.position = new Vector3(1000, 1000);
            var ui = Child(root.transform, "UI", typeof(RectTransform), typeof(Canvas));
            var view = ui.AddComponent<NpcDialogueView>(); _flow = ui.AddComponent<DialogueFlow>();
            var panel = Child(ui.transform, "对白", typeof(RectTransform), typeof(CanvasGroup));
            var label = Child(panel.transform, "正文", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/fonts/NotoSansSC-Medium.asset");
            Set(view, "_dialogueRoot", panel); Set(view, "_line", label); Set(view, "_flow", _flow);
            Set(view, "_panelGroup", panel.GetComponent<CanvasGroup>()); Set(view, "_fadeSeconds", .05f);
            Set(_flow, "_player", player); Set(_flow, "_senses", senses); Set(_flow, "_motor", hero.GetComponent<ActorMotor2D>());
            Set(_flow, "_health", health); Set(_flow, "_view", view); Set(region, "_flow", _flow);
            root.SetActive(true); follow.BeginFollowing(hero.transform);
            senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
            yield return null;
            var lines = new[] { new DialogueLine(DialogueSpeaker.Player, "先看完两块压力板。"), new DialogueLine(DialogueSpeaker.Player, "再开始对白。") };
            Time.timeScale = .75f;
            Check(_flow.TryBeginRegion(region, lines, sequence, true), "无法开始双板演出");
            _flow.Advance();
            Check(!_flow.IsReading && !view.IsVisible && Time.timeScale == 0 && !follow.enabled, "巡看提前显示对白或未暂停");
            yield return new WaitForSecondsRealtime(2.4f);
            CheckAt(camera, left, "首板停留");
            Check(!sequence.IsHolding && !_flow.IsReading && !view.IsVisible, "首板错误等待阅读");
            yield return new WaitForSecondsRealtime(.6f);
            CheckAt(camera, left, "首板持续停留");
            yield return new WaitForSecondsRealtime(3.4f);
            CheckAt(camera, right, "第二板停留");
            Check(!view.IsVisible && !_flow.IsReading, "第二板提前显示对白");
            yield return new WaitForSecondsRealtime(.6f);
            CheckAt(camera, right, "第二板持续停留");
            yield return new WaitForSecondsRealtime(3.3f);
            Check(sequence.IsComplete && _flow.IsReading && view.IsVisible && !region.IsCompleted, "返回后未打开对白或提前消耗区域");
            Check(Vector3.Distance(camera.transform.position, origin) < .01f && Mathf.Abs(camera.orthographicSize - 5) < .01f && follow.enabled, "返回位置/缩放/跟随未恢复");
            Check(Time.timeScale == 0 && AudioListener.pause && label.text == lines[0].Text, "对白期间未保持暂停或文字错误");
            view.CompleteLine(); yield return null; _flow.Advance();
            Check(label.text == lines[1].Text, "没有逐句推进");
            view.CompleteLine(); yield return null; _flow.Advance();
            yield return new WaitForSecondsRealtime(.2f);
            Check(!_flow.IsPlaying && region.IsCompleted && !view.IsVisible && Mathf.Approximately(Time.timeScale, .75f) && !AudioListener.pause, "读完没有恢复/标记完成");

            // 演出中途禁用镜头组件，必须释放暂停且不消耗区域。
            Set(region, "<IsCompleted>k__BackingField", false);
            Check(_flow.TryBeginRegion(region, lines, sequence, true), "无法重启取消测试");
            yield return new WaitForSecondsRealtime(.3f); sequence.enabled = false; yield return null;
            Check(!_flow.IsPlaying && !region.IsCompleted && follow.enabled && camera.transform.position == origin && Mathf.Approximately(Time.timeScale, .75f), "中断未完整归还状态");
            sequence.enabled = true;

            // 旧单目标必须仍在目标处读完，之后才返程。
            Set(sequence, "_secondFocus", null);
            Bind(director, animator, AssetDatabase.LoadAssetAtPath<TimelineAsset>(DialogueUpgradeSetup.TimelinePath));
            Check(_flow.TryBeginRegion(region, lines, sequence, true), "旧单目标无法启动");
            yield return new WaitForSecondsRealtime(2.3f);
            Check(sequence.IsHolding && _flow.IsReading, "旧单目标等待对白行为改变");
            CheckAt(camera, left, "旧单目标位置");
            view.CompleteLine(); yield return null; _flow.Advance();
            view.CompleteLine(); yield return null; _flow.Advance();
            yield return new WaitForSecondsRealtime(2.3f);
            Check(!_flow.IsPlaying && region.IsCompleted && camera.transform.position == origin, "旧单目标未完成返程");
        }

        private static void Bind(PlayableDirector director, Animator animator, TimelineAsset timeline)
        {
            Check(timeline != null, "缺少 Timeline");
            director.playableAsset = timeline;
            foreach (var track in timeline.GetOutputTracks()) director.SetGenericBinding(track, animator);
        }
        private static void CheckAt(Camera camera, Transform focus, string label)
        {
            var expected = focus.position; expected.z = -10;
            Check(Vector3.Distance(camera.transform.position, expected) < .02f && Mathf.Abs(camera.orthographicSize - 2.6f) < .01f, label);
        }
        private static GameObject Child(Transform parent, string name, params Type[] components)
        { var go = new GameObject(name, components); go.transform.SetParent(parent, false); return go; }
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception) _consoleError = message + "\n" + stack; }
        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
            if (_flow != null) _flow.Cancel();
            Time.timeScale = 1; AudioListener.pause = false;
            string report = error == null ? "DUAL_PLATE_TOUR_CHECKS_PASS：真实 Timeline 左/右停留、巡看期间不显示对白、返回后逐句对白、暂停恢复、完成标记、中断恢复、旧单目标回归。" : error.ToString();
            File.WriteAllText("Logs/DualPlateTour/checks.txt", report);
            if (error == null) Debug.Log(report); else Debug.LogError(report);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
