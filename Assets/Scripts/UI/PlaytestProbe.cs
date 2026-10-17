using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Perception.UI
{
    /// <summary>仅显式命令行 -playtestProbe 启动的构建验收；正常试玩不创建此对象。</summary>
    public sealed class PlaytestProbe : MonoBehaviour
    {
        private string _output;
        private int _failures;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartProbe()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-playtestProbe");
            if (i < 0 || i + 1 >= args.Length) return;
            Application.runInBackground = true; // 仅显式验收入口使用，避免后台窗口暂停验收。
            var probe = new GameObject("Playtest probe").AddComponent<PlaytestProbe>();
            DontDestroyOnLoad(probe.gameObject);
            probe._output = args[i + 1]; Directory.CreateDirectory(probe._output);
            Application.logMessageReceived += probe.Log;
            probe.StartCoroutine(probe.Run());
        }
        private void Log(string message, string trace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            _failures++;
            File.AppendAllText(Path.Combine(_output, "errors.txt"), message + "\n" + trace + "\n");
        }
        private void Check(bool result, string name)
        {
            if (!result) _failures++;
            File.AppendAllText(Path.Combine(_output, "checks.txt"), (result ? "PASS " : "FAIL ") + name + "\n");
        }
        private IEnumerator Capture(string name)
        {
            yield return new WaitForSecondsRealtime(1);
            ScreenCapture.CaptureScreenshot(Path.Combine(_output, name + ".png"));
            yield return new WaitForSecondsRealtime(1);
        }
        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(3);
            Check(FindObjectOfType<MobileControls>() == null, "Title has no movement overlay");
            yield return Capture("Title");
            // 等待真正完成异步载入；下一帧不保证大地图已可查询。
            yield return SaveSession.Launch(0, null, "GameScenes");
            yield return null;
            // 验收直接进入玩法，不执行新建槽位，不改写现有存档。
            var prelude = FindObjectOfType<OpeningPrelude>(true);
            if (prelude != null) { prelude.enabled = false; prelude.Prepare(false); }
            var opening = FindObjectOfType<OpeningSequenceController>(true);
            float deadline = Time.realtimeSinceStartup + 12f;
            while ((opening.State == null || opening.State.CurrentPhase == OpeningSequenceState.Phase.FadeIn) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Check(opening.State != null && opening.State.CurrentPhase == OpeningSequenceState.Phase.Waiting, "New game waits for touch movement");
            yield return null;
            var openingStick = FindObjectOfType<MobileStick>();
            if (openingStick != null)
            {
                var openingRect = (RectTransform)openingStick.transform;
                var press = new PointerEventData(EventSystem.current) { pointerId = 17,
                    position = RectTransformUtility.WorldToScreenPoint(null, openingRect.TransformPoint(new Vector3(0,90,0))) };
                openingStick.OnPointerDown(press);
                yield return new WaitForSecondsRealtime(.4f);
                Check(MobileInput.Move.y > .35f && opening.State.CurrentPhase != OpeningSequenceState.Phase.Waiting,
                    "Opening accepts held upward joystick through phase change");
                openingStick.OnPointerUp(press);
            }
            else Check(false, "Opening movement control is visible");
            var flow = FindObjectOfType<LevelFlow>(true);
            typeof(LevelFlow).GetField("_skipOpening", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(flow, true);
            yield return new WaitForSecondsRealtime(4);
            var player = FindObjectOfType<PlayerController>();
            Check(player != null && player.isActiveAndEnabled, "Gameplay control handoff");
            var senses = player.GetComponent<SenseController>();
            foreach (var kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell }) senses.Unlock(kind);
            senses.TrySetEnabled(SenseKind.Vision, true);
            yield return null;
            var stick = FindObjectOfType<MobileStick>();
            Check(stick != null, "Mobile stick exists");
            var rect = (RectTransform)stick.transform;
            var position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(new Vector3(0, 90, 0)));
            var pointer = new PointerEventData(EventSystem.current) { pointerId = 41, position = position };
            stick.OnPointerDown(pointer);
            Check(MobileInput.Move.y > .8f && MobileInput.Move.magnitude <= 1.001f, "Up drag and movement clamp");
            stick.OnPointerUp(new PointerEventData(EventSystem.current) { pointerId = 42 });
            Check(MobileInput.Move.y > .8f, "Second finger cannot release movement");
            stick.OnPointerUp(pointer);
            Check(MobileInput.Move == Vector2.zero, "Pointer release clears movement");
            stick.OnPointerDown(pointer); stick.enabled = false;
            Check(MobileInput.Move == Vector2.zero, "Disable clears held movement");
            stick.enabled = true;
            MobileInput.Interact(); Check(MobileInput.ConsumeInteract() && !MobileInput.ConsumeInteract(), "Interaction consumed once");
            foreach (var size in new[] { new Vector2Int(1600,900), new Vector2Int(1920,864), new Vector2Int(1280,960) })
            {
                Screen.SetResolution(size.x,size.y,false);
                yield return new WaitForSecondsRealtime(2);
                yield return Capture("Game_" + size.x + "x" + size.y);
            }
            var pause = FindObjectOfType<PauseMenuController>();
            pause.Open(); yield return null;
            Check(Time.timeScale == 0f && FindObjectOfType<MobileStick>() == null, "Pause hides movement controls");
            yield return Capture("Pause"); pause.Resume(); yield return null;
            Check(FindObjectOfType<MobileStick>() != null, "Resume restores controls");
            yield return SceneManager.LoadSceneAsync("EndingScene");
            yield return new WaitForSecondsRealtime(3);
            Check(FindObjectsOfType<MobileControls>().Length == 1, "Ending has one mobile overlay");
            yield return Capture("EndingIntro");
            File.WriteAllText(Path.Combine(_output, "result.txt"), _failures == 0 ? "PASS" : "FAIL " + _failures);
            Application.Quit(_failures == 0 ? 0 : 1);
        }
    }
}
