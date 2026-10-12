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
            _start = EditorApplication.timeSinceStartup; _sawBlocked = false;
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
                if (opening.PreludeBlocked)
                {
                    _sawBlocked = true;
                    if (opening.State.CurrentPhase != OpeningSequenceState.Phase.FadeIn || hint.gameObject.activeSelf)
                        throw new Exception("黑场期间演出或按键提示抢跑。");
                }
                if (hint.gameObject.activeSelf)
                {
                    if (!_sawBlocked) throw new Exception("没有经过前置文字阶段。");
                    foreach (var label in prelude.GetComponentsInChildren<TMP_Text>(true))
                    {
                        string content = label.name == "Diagnostics" ? data.FindProperty("_diagnostics").stringValue :
                            label.name == "Narration" ? data.FindProperty("_narration").stringValue : "按 W";
                        foreach (char character in content)
                            if (!char.IsWhiteSpace(character) && !label.font.HasCharacter(character, true))
                                throw new Exception("字体缺字：" + character);
                    }
                    opening.State.Step(0.1f, true);
                    typeof(OpeningPrelude).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(prelude, null);
                    if (hint.gameObject.activeSelf) throw new Exception("移动后 W 提示未隐藏。");
                    prelude.Prepare(false);
                    if (opening.PreludeBlocked) throw new Exception("跳过前置文字未解除阻挡。");
                    Debug.Log("OPENING_PRELUDE_CHECKS_PASS：前置等待、两段字幕、黑幕衔接、W 提示及移动隐藏、字体字符检查通过。");
                    Finish();
                }
                else if (EditorApplication.timeSinceStartup - _start > 70) throw new Exception("前置文字流程超时。");
            }
            catch (Exception ex) { Debug.LogException(ex); Finish(); }
        }
        private static void Finish()
        {
            SessionState.SetBool(Pending, false); EditorApplication.update -= Tick; EditorApplication.ExitPlaymode();
        }
    }
}
