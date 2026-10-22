using System;
using System.Collections;
using System.IO;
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
        private static bool _hintBatchStarted;

        public static void RunHintsBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许在隔离工程运行。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            _hintBatchStarted = false; _start = EditorApplication.timeSinceStartup;
            EditorApplication.update += HintBatchTick;
            EditorApplication.EnterPlaymode();
        }

        private static void HintBatchTick()
        {
            if (EditorApplication.timeSinceStartup - _start > 30d) { FinishHintBatch(new TimeoutException()); return; }
            if (!EditorApplication.isPlaying || _hintBatchStarted) return;
            _hintBatchStarted = true;
            try
            {
                var root = new GameObject("按键提示验证"); root.SetActive(false);
                var player = root.AddComponent<Perception.Player.PlayerController>();
                var senses = root.GetComponent<Perception.Senses.SenseController>();
                var label = new GameObject("提示", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.font = TMP_Settings.defaultFontAsset;
                var screen = root.AddComponent<Perception.UI.ScreenTextPresenter>();
                var prelude = root.AddComponent<OpeningPrelude>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(OpeningPrelude).GetField("_player", flags).SetValue(prelude, player);
                typeof(OpeningPrelude).GetField("_senses", flags).SetValue(prelude, senses);
                typeof(OpeningPrelude).GetField("_movementHint", flags).SetValue(prelude, label);
                typeof(OpeningPrelude).GetField("_screenText", flags).SetValue(prelude, screen);
                var subtitle = new GameObject("字幕", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                subtitle.font = TMP_Settings.defaultFontAsset;
                typeof(Perception.UI.ScreenTextPresenter).GetField("_label", flags).SetValue(screen, subtitle);
                root.SetActive(true);
                prelude.StartCoroutine(HintBatchChecks(prelude, label, screen));
            }
            catch (Exception error) { FinishHintBatch(error); }
        }

        private static IEnumerator HintBatchChecks(OpeningPrelude prelude, TMP_Text hint, Perception.UI.ScreenTextPresenter text)
        {
            yield return null;
            try
            {
                CheckVisionHints(prelude, hint, text, false);
                FinishHintBatch(null);
            }
            catch (Exception error) { FinishHintBatch(error); }
        }

        private static void FinishHintBatch(Exception error)
        {
            EditorApplication.update -= HintBatchTick;
            Time.timeScale = 1f;
            string report = error == null ? "SENSE_HINTS_PASS：四感官开关提示、字幕等待、暂停隐藏、超时不重复、完成后隐藏通过。" : error.ToString();
            Directory.CreateDirectory("Logs/SenseHints"); File.WriteAllText("Logs/SenseHints/checks.txt", report);
            if (error == null) Debug.Log(report); else Debug.LogException(error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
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
        private static void CheckVisionHints(OpeningPrelude prelude, TMP_Text hint, Perception.UI.ScreenTextPresenter text, bool visionOnly = true)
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
            if (visionOnly) return;
            var kinds = new[] { Perception.Senses.SenseKind.Hearing, Perception.Senses.SenseKind.Touch, Perception.Senses.SenseKind.Smell };
            var names = new[] { "听觉", "触觉", "嗅觉" };
            var visibleTimes = (float[])typeof(OpeningPrelude).GetField("_hintVisibleSeconds", flags).GetValue(prelude);
            for (int i = 0; i < kinds.Length; i++)
            {
                senses.Unlock(kinds[i]); senses.TrySetEnabled(kinds[i], true);
                tick.Invoke(prelude, null);
                if (hint.gameObject.activeSelf) throw new Exception("解锁后没有等待延迟。");
                showAfterDelay();
                if (!hint.gameObject.activeSelf || hint.text != $"按 {i + 2} 关闭{names[i]}") throw new Exception("关闭提示缺失：" + names[i]);
                float elapsed = visibleTimes[(i + 1) * 2];
                Time.timeScale = 0; tick.Invoke(prelude, null); Time.timeScale = 1;
                if (hint.gameObject.activeSelf || visibleTimes[(i + 1) * 2] != elapsed) throw new Exception("暂停仍计时/显示。");
                // 将已显示时间推到边界，验证超时标记不会被 HideHint 清掉。
                visibleTimes[(i + 1) * 2] = 6f;
                showAfterDelay(); showAfterDelay();
                if (hint.gameObject.activeSelf) throw new Exception("超时后重复显示：" + names[i]);
                senses.TrySetEnabled(kinds[i], false); showAfterDelay();
                if (!hint.gameObject.activeSelf || hint.text != $"按 {i + 2} 开启{names[i]}") throw new Exception("开启提示缺失：" + names[i]);
                visibleTimes[(i + 1) * 2 + 1] = 6f;
                showAfterDelay(); showAfterDelay();
                if (hint.gameObject.activeSelf) throw new Exception("开启提示超时后未隐藏。");
                senses.TrySetEnabled(kinds[i], true); showAfterDelay();
                if (hint.gameObject.activeSelf) throw new Exception("教学完成后再次显示。");
            }
        }
        private static void Finish()
        {
            SessionState.SetBool(Pending, false); EditorApplication.update -= Tick; EditorApplication.ExitPlaymode();
        }
    }
}
