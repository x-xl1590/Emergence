using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>从真实标题按钮采样加载和开场；隔离存档，不修改演出时间与场景资产。</summary>
    [InitializeOnLoad]
    public static class StartupLoadChecks
    {
        private const string Root = "Logs/StartupLoading";
        private const string Key = "Perception.StartupLoadChecks";
        private static readonly List<string> Report = new List<string>();
        private static int _stage, _frame, _loadingFrames;
        private static double _started, _clicked, _loaded, _lastFrame, _maxGap;
        private static bool _diagnostics, _narration, _hint, _loadingFeedback, _simulatedStruggle;
        private static string _lastPhase;
        private static object Field(object value, string name) => value.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(value);

        static StartupLoadChecks() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlaying)
            {
                if (_stage > 0) Tick();
                return;
            }
            string request = Root + "/request.txt";
            if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
            string mode;
            try { mode = File.ReadAllText(request).Trim(); File.Delete(request); }
            catch (IOException) { return; }
            try
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isDirty) throw new Exception("场景尚未保存，停止测试或修复。");
                if (mode == "cleanup-tiles") { CollisionTileCleanup.Run(); return; }
                if (mode == "repair-ui")
                {
                    var prelude = Object.FindObjectOfType<OpeningPrelude>(true);
                    if (prelude == null || prelude.transform.root.name != "50_UI 界面") throw new Exception("未找到原 UI 根，停止修复。");
                    Undo.RecordObject(prelude.transform.root.gameObject, "恢复开场与常驻 UI");
                    prelude.transform.root.gameObject.SetActive(true);
                    EditorSceneManager.MarkSceneDirty(prelude.gameObject.scene);
                    EditorSceneManager.SaveScene(prelude.gameObject.scene);
                    File.WriteAllText(Root + "/repair.txt", "PASS：仅恢复 50_UI 界面根为启用。");
                    return;
                }
                if (mode != "baseline" && mode != "verify") throw new Exception("未知启动检查命令。");
                if (string.IsNullOrEmpty(SessionState.GetString(Key + ".Restore", "")))
                    SessionState.SetString(Key + ".Restore", SceneManager.GetActiveScene().path);
                SessionState.SetString(Key, mode);
                EditorSceneManager.OpenScene(SaveSystemSetup.TitleScene);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception ex) { File.WriteAllText(Root + "/failure.txt", ex.ToString()); Debug.LogException(ex); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(Key, ""))) return;
            SaveRepository.EditorTestDirectory = Path.Combine(Application.temporaryCachePath, "StartupChecks-" + Guid.NewGuid().ToString("N"));
            Report.Clear(); _stage = 1; _started = EditorApplication.timeSinceStartup;
            _lastFrame = _started; _frame = -1; _maxGap = 0;
            _loadingFrames = 0; _loadingFeedback = false;
            _diagnostics = _narration = _hint = false; _lastPhase = null;
            _simulatedStruggle = false;
            Application.logMessageReceived += CaptureError;
        }

        private static void CaptureError(string text, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception) Report.Add("UNITY_ERROR " + text);
        }

        private static void Tick()
        {
            try
            {
                double now = EditorApplication.timeSinceStartup;
                if (now - _started > 180) throw new Exception("标题至开场检查超时。");
                if (Time.frameCount != _frame)
                {
                    if (_stage >= 2) _maxGap = Math.Max(_maxGap, now - _lastFrame);
                    _lastFrame = now; _frame = Time.frameCount;
                }
                if (_stage == 1)
                {
                    if (now - _started < 1) return;
                    var start = Object.FindObjectsOfType<Button>(true).Single(b => b.name == "StartButton");
                    _clicked = now; _lastFrame = now;
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    start.onClick.Invoke(); timer.Stop();
                    start.onClick.Invoke(); // 重复点击必须被菜单的忙碌状态拦截。
                    Report.Add("StartButton callback ms=" + timer.Elapsed.TotalMilliseconds.ToString("F1"));
                    _stage = 2; return;
                }
                if (SceneManager.GetActiveScene().path != SaveSystemSetup.GameScene)
                {
                    _loadingFrames++;
                    var menu = Object.FindObjectOfType<SaveMenuController>();
                    if (menu != null)
                    {
                        var status = (TMP_Text)Field(menu, "_status");
                        _loadingFeedback |= status != null && status.gameObject.activeInHierarchy && status.text.Contains("正在");
                    }
                    return;
                }
                var opening = Object.FindObjectOfType<OpeningSequenceController>(true);
                var prelude = Object.FindObjectOfType<OpeningPrelude>(true);
                if (opening == null || prelude == null || opening.State == null) return;
                if (_stage == 2)
                {
                    _loaded = now; _stage = 3;
                    Report.Add("GameScene initialized seconds=" + (now - _clicked).ToString("F3"));
                    Report.Add("Load max observed frame gap seconds=" + _maxGap.ToString("F3"));
                    Report.Add("Loading UI updates=" + _loadingFrames + " visible feedback=" + _loadingFeedback);
                    Report.Add("Prelude active=" + prelude.isActiveAndEnabled + " root active=" + prelude.transform.root.gameObject.activeSelf + " blocked=" + opening.PreludeBlocked);
                    if (SessionState.GetString(Key, "") == "verify")
                    {
                        if (!_loadingFeedback || _loadingFrames < 2) throw new Exception("异步加载时标题反馈未更新。");
                        if (!opening.PreludeBlocked) throw new Exception("新游戏前置字幕被意外跳过。");
                        var camera = (Camera)Field(opening, "_viewCamera");
                        if (Vector3.Distance(camera.transform.position, (Vector3)Field(opening, "_cameraStart")) > .01f)
                            throw new Exception("前置黑幕期间镜头未在开场起点。");
                    }
                }
                string phase = opening.PreludeBlocked ? "Prelude" : opening.State.CurrentPhase.ToString();
                if (_lastPhase != phase)
                {
                    Report.Add("Phase " + phase + " at " + (now - _clicked).ToString("F2")); _lastPhase = phase;
                    File.WriteAllLines(Root + "/progress.txt", Report);
                }
                if (SessionState.GetString(Key, "") == "baseline")
                {
                    if (now - _loaded > 3) Finish(null);
                    return;
                }
                if (!prelude.isActiveAndEnabled) throw new Exception("前置文字组件未启用。");
                var diagnostics = (ScreenTextPresenter)Field(prelude, "_diagnosticsPresenter");
                var narration = (ScreenTextPresenter)Field(prelude, "_narrationPresenter");
                _diagnostics |= diagnostics.IsShowing;
                _narration |= narration.IsShowing;
                var hint = (TMP_Text)Field(prelude, "_movementHint");
                _hint |= hint.gameObject.activeInHierarchy;
                if (_hint && !_diagnostics) throw new Exception("按键提示抢在前置文字之前。");
                // 无真实键盘时只快速模拟四次挣脱状态；随后的 52 秒飞行仍按真实时间推进。
                if (_hint && !_simulatedStruggle)
                {
                    _simulatedStruggle = true;
                    for (int i = 0; i < 2000 && opening.State.CurrentPhase != OpeningSequenceState.Phase.Ascending; i++)
                        opening.State.Step(.05f, !opening.State.AwaitingRelease);
                    if (opening.State.Attempts != 4) throw new Exception("四次挣脱未进入飞行。");
                }
                var flow = Object.FindObjectOfType<LevelFlow>(true);
                if (flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                if (!_diagnostics || !_narration || !_hint || opening.ReferenceTime < 51f)
                    throw new Exception("前置字幕、操作提示或完整飞行未正常完成。");
                if (!Object.FindObjectOfType<PlayerController>().CanToggleSenses || Time.timeScale != 1f)
                    throw new Exception("开场后玩家控制未恢复。");
                if (Report.Any(line => line.StartsWith("UNITY_ERROR"))) throw new Exception("运行期间有 Unity 错误，见报告。");
                Report.Add("PASS：诊断、独白、W 提示、挣脱、完整参考飞行和玩家交接。");
                Finish(null);
            }
            catch (Exception ex) { Finish(ex); }
        }

        private static void Finish(Exception error)
        {
            string mode = SessionState.GetString(Key, "");
            _stage = 0; SessionState.EraseString(Key);
            Application.logMessageReceived -= CaptureError;
            if (error != null) Report.Add("FAIL " + error);
            File.WriteAllLines(Root + "/" + mode + ".txt", Report);
            if (error != null) Debug.LogException(error); else Debug.Log("STARTUP_CHECKS_DONE " + mode);
            EditorApplication.playModeStateChanged += AfterExit;
            EditorApplication.ExitPlaymode();
        }

        private static void AfterExit(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= AfterExit;
            SaveRepository.EditorTestDirectory = null;
            string path = SessionState.GetString(Key + ".Restore", "");
            SessionState.EraseString(Key + ".Restore");
            if (!string.IsNullOrEmpty(path) && !SceneManager.GetActiveScene().isDirty) EditorSceneManager.OpenScene(path);
        }
    }
}
