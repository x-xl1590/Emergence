using System;
using System.Reflection;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class OpeningPreludeChecks
    {
        private const string Pending = "Perception.PreludeChecks";
        private static double _start;
        private static bool _sawBlocked;
        private static double _quietSince;
        [MenuItem("Perception/屏幕文字/验证前置文字流程")]
        private static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var prelude = Object.FindObjectOfType<OpeningPrelude>(true);
            ((CanvasGroup)new SerializedObject(prelude).FindProperty("_blackout").objectReferenceValue).gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(prelude.gameObject.scene);
            EditorSceneManager.SaveOpenScenes();
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LaunchNewGame()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            // 测试新游戏入口，不改场景 Skip Opening 配置、不写入任何槽位。
            typeof(SaveSession).GetProperty("HasLaunchRequest").GetSetMethod(true).Invoke(null, new object[] { true });
            _start = EditorApplication.timeSinceStartup; _sawBlocked = false; _quietSince = -1;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }
        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                var prelude = Object.FindObjectOfType<OpeningPrelude>();
                var opening = Object.FindObjectOfType<OpeningSequenceController>();
                if (prelude == null || opening == null || opening.State == null) return;
                var data = new SerializedObject(prelude);
                var hint = (TMP_Text)data.FindProperty("_movementHint").objectReferenceValue;
                var text = (Perception.UI.ScreenTextPresenter)data.FindProperty("_screenText").objectReferenceValue;
                if (text.HasPendingMessages || opening.PreludeBlocked) _quietSince = -1;
                else if (_quietSince < 0) _quietSince = EditorApplication.timeSinceStartup;
                if (text.HasPendingMessages && hint.gameObject.activeSelf) throw new Exception("字幕未播完时提示抢跑。");
                if (opening.PreludeBlocked)
                {
                    _sawBlocked = true;
                    if (text.HasPendingMessages) throw new Exception("黑幕退完前原开场字幕抢跑。");
                    if (opening.State.CurrentPhase != OpeningSequenceState.Phase.FadeIn || hint.gameObject.activeSelf)
                        throw new Exception("黑场期间演出或按键提示抢跑。");
                }
                if (hint.gameObject.activeSelf)
                {
                    if (!_sawBlocked) throw new Exception("没有经过前置文字阶段。");
                    if (_quietSince < 0 || EditorApplication.timeSinceStartup - _quietSince < 1.8) throw new Exception("字幕结束后未等待两秒。");
                    foreach (var label in prelude.GetComponentsInChildren<TMP_Text>(true))
                    {
                        string content = label.name == "Diagnostics" ? data.FindProperty("_diagnostics").stringValue :
                            label.name == "Narration" ? data.FindProperty("_narration").stringValue : "按 W按 1 关闭视觉开启视觉";
                        foreach (char character in content)
                            if (!char.IsWhiteSpace(character) && !label.font.HasCharacter(character, true))
                                throw new Exception("字体缺字：" + character);
                    }
                    opening.State.Step(0.1f, true);
                    typeof(OpeningPrelude).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(prelude, null);
                    if (hint.gameObject.activeSelf) throw new Exception("移动后 W 提示未隐藏。");
                    prelude.Prepare(false);
                    if (opening.PreludeBlocked) throw new Exception("跳过前置文字未解除阻挡。");
                    CheckVisionHints(prelude, hint, text);
                    Debug.Log("OPENING_PRELUDE_CHECKS_PASS：黑幕退完再字幕、队列结束后延迟W、移动隐藏、视觉关闭/开启首次教学、暂停与字体检查通过。");
                    Finish();
                }
                else if (EditorApplication.timeSinceStartup - _start > 110) throw new Exception("前置文字流程超时。");
            }
            catch (Exception ex) { Debug.LogException(ex); Finish(); }
        }
        private static void CheckVisionHints(OpeningPrelude prelude, TMP_Text hint, Perception.UI.ScreenTextPresenter text)
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var data = new SerializedObject(prelude);
            var player = (Perception.Player.PlayerController)data.FindProperty("_player").objectReferenceValue;
            var senses = (Perception.Senses.SenseController)data.FindProperty("_senses").objectReferenceValue;
            // 跳过剩余演出后，补上 LevelFlow 正常交接时启用玩家对象的步骤。
            player.gameObject.SetActive(true);
            player.enabled = true;
            var tick = typeof(OpeningPrelude).GetMethod("LateUpdate", flags);
            Action showAfterDelay = () => { typeof(OpeningPrelude).GetField("_idleTime", flags).SetValue(prelude, 2f); tick.Invoke(prelude, null); };
            senses.Unlock(Perception.Senses.SenseKind.Vision); senses.TrySetEnabled(Perception.Senses.SenseKind.Vision, true);
            text.Show("CHECK"); text.Show("QUEUED"); showAfterDelay();
            if (hint.gameObject.activeSelf) throw new Exception("视觉教学没有等待字幕。");
            // 模拟前句消失但后句仍在队列中的句间空隙。
            typeof(Perception.UI.ScreenTextPresenter).GetMethod("HideCurrent", flags).Invoke(text, new object[] { true });
            showAfterDelay();
            if (hint.gameObject.activeSelf || !text.HasPendingMessages) throw new Exception("字幕句间空隙误触发提示。");
            text.Clear(); showAfterDelay();
            if (!hint.gameObject.activeSelf || hint.text != "按 1 关闭视觉") throw new Exception("关闭视觉提示缺失。");
            Time.timeScale = 0; tick.Invoke(prelude, null); Time.timeScale = 1;
            if (hint.gameObject.activeSelf) throw new Exception("暂停中提示未隐藏。");
            senses.TrySetEnabled(Perception.Senses.SenseKind.Vision, false); showAfterDelay();
            if (!hint.gameObject.activeSelf || hint.text != "按 1 开启视觉") throw new Exception("开启视觉提示缺失。");
            senses.TrySetEnabled(Perception.Senses.SenseKind.Vision, true); showAfterDelay();
            if (hint.gameObject.activeSelf) throw new Exception("视觉教学重复出现。");
        }
        private static void Finish()
        {
            SessionState.SetBool(Pending, false); EditorApplication.update -= Tick; EditorApplication.ExitPlaymode();
        }
    }
}
