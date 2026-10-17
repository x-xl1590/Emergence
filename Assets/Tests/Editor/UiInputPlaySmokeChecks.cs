using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Perception.Ending;
using Perception.Player;
using Perception.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>显式请求才短暂进入当前场景；只观察与安全采样，不切场景、不保存、不触发游戏按钮。</summary>
    [InitializeOnLoad]
    public static class UiInputPlaySmokeChecks
    {
        private const string RequestPath = "Logs/UIInput20261017/play-request.txt";
        private const string ReportPath = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261017_UI可见性与手柄/Validation/Play-smoke.json";
        private const string Key = "Perception.UIInputPlaySmoke20261017.";

        [Serializable] private sealed class SceneState
        {
            public string path;
            public string name;
            public bool dirty;
        }

        [Serializable] private sealed class ContinueState
        {
            public string objectPath;
            public string visualPath;
            public string borderPath;
            public string labelPath;
            public string labelTextureAsset;
        }

        [Serializable] private sealed class Report
        {
            public string status;
            public string startedUtc;
            public string finishedUtc;
            public string originalActiveScene;
            public SceneState[] scenesBefore;
            public SceneState[] scenesAfter;
            public bool originalScenesRestored;
            public bool domainReloadDisabled;
            public bool sceneReloadDisabled;
            public float secondsObserved;
            public int routerCount;
            public int activeSceneEventSystemCount;
            public int activeSceneEventSystemComponents;
            public bool nativeNavigationDisabled;
            public string[] axisNames;
            public float[] axisValues;
            public bool axisReadsCompleted;
            public int connectedHardwareCount;
            public bool hardwareVerified;
            public string hardwareNote;
            public int simulatedSamples;
            public bool deadZonePassed;
            public bool normalizedMovePassed;
            public bool confirmConsumedOnce;
            public bool disconnectedSampleCleared;
            public ContinueState[] continueBefore;
            public ContinueState[] continueDuringPlay;
            public bool assignedContinueReferencesPreserved;
            public bool productionButtonEventsInvoked;
            public string[] errorsDuringPlay = new string[0];
            public string failure;
        }

        static UiInputPlaySmokeChecks()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("Perception/检查/当前场景手柄启动 Smoke（不保存）")]
        public static void Run() => Begin();

        private static string Phase
        {
            get => SessionState.GetString(Key + "phase", "");
            set => SessionState.SetString(Key + "phase", value);
        }

        private static Report ReadReport()
        {
            string json = SessionState.GetString(Key + "report", "");
            return string.IsNullOrEmpty(json) ? new Report() : JsonUtility.FromJson<Report>(json);
        }

        private static void Store(Report report)
        {
            // Input.GetAxisRaw 等可能同步报错并触发 OnLog，保留刚收集的错误，防外层旧副本覆盖。
            string previousJson = SessionState.GetString(Key + "report", "");
            if (!string.IsNullOrEmpty(previousJson))
            {
                var previous = JsonUtility.FromJson<Report>(previousJson);
                if (!string.IsNullOrEmpty(report.startedUtc) && previous.startedUtc == report.startedUtc)
                {
                    var errors = new List<string>(report.errorsDuringPlay ?? new string[0]);
                    foreach (string error in previous.errorsDuringPlay ?? new string[0])
                        if (!errors.Contains(error) && errors.Count < 20) errors.Add(error);
                    report.errorsDuringPlay = errors.ToArray();
                }
            }
            string json = JsonUtility.ToJson(report, true);
            SessionState.SetString(Key + "report", json);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, json);
        }

        private static double ReadClock(string name)
        {
            double.TryParse(SessionState.GetString(Key + name, "0"), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double result);
            return result;
        }

        private static void StoreClock(string name) => SessionState.SetString(Key + name,
            EditorApplication.timeSinceStartup.ToString("R", CultureInfo.InvariantCulture));

        private static void Poll()
        {
            if (Phase.Length == 0)
            {
                if (!File.Exists(RequestPath) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                string command = File.ReadAllText(RequestPath).Trim();
                File.Delete(RequestPath);
                if (command == "run") Begin();
                else Store(new Report { status = "rejected", failure = "未知 Play Smoke 请求；没有改变运行状态。" });
                return;
            }
            if (Phase == "entering")
            {
                if (EditorApplication.isPlaying) StartObservation();
                else if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorApplication.timeSinceStartup - ReadClock("requestTime") > 3d)
                    FinishWithoutPlay("Unity 未进入运行模式；没有切换或保存场景。");
                else if (EditorApplication.timeSinceStartup - ReadClock("requestTime") > 90d)
                    FinishWithoutPlay("进入运行模式超过 90 秒，检查已停止等待。");
                return;
            }
            if (Phase == "observing")
            {
                if (!EditorApplication.isPlaying)
                {
                    FinishWithoutPlay("检查尚未完成，运行模式已被外部结束。");
                    return;
                }
                int sample = SessionState.GetInt(Key + "samples", 0);
                if (sample < 3) SampleSafely(sample);
                if (EditorApplication.timeSinceStartup - ReadClock("playTime") >= 2.25d) CompleteObservation();
                return;
            }
            if (Phase == "exiting" && !EditorApplication.isPlayingOrWillChangePlaymode) FinishInEditMode();
        }

        private static void Begin()
        {
            if (Phase.Length != 0) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Store(new Report { status = "rejected", failure = "请求开始时 Unity 已在运行或切换中；未覆盖用户运行状态。" });
                return;
            }
            var report = new Report
            {
                status = "entering",
                startedUtc = DateTime.UtcNow.ToString("O"),
                originalActiveScene = SceneManager.GetActiveScene().path,
                scenesBefore = CaptureScenes(),
                continueBefore = CaptureContinueReferences(),
                domainReloadDisabled = EditorSettings.enterPlayModeOptionsEnabled &&
                    (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) != 0,
                sceneReloadDisabled = EditorSettings.enterPlayModeOptionsEnabled &&
                    (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableSceneReload) != 0,
                axisNames = new[] { "Gamepad Move X", "Gamepad Move Y", "Gamepad DPad X", "Gamepad DPad Y" },
                hardwareVerified = false,
                hardwareNote = "只记录设备数量；本检查未验证真实手柄按键和拔插。",
                productionButtonEventsInvoked = false
            };
            Phase = "entering";
            SessionState.SetInt(Key + "samples", 0);
            StoreClock("requestTime");
            Store(report);
            try { EditorApplication.EnterPlaymode(); }
            catch (Exception error) { FinishWithoutPlay("无法进入运行模式：" + error.Message); }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (Phase.Length == 0) return;
            if (state == PlayModeStateChange.EnteredPlayMode && Phase == "entering") StartObservation();
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (Phase == "exiting") FinishInEditMode();
                else FinishWithoutPlay("检查未主动结束前已返回编辑模式。");
            }
        }

        private static void StartObservation()
        {
            if (Phase != "entering") return;
            Phase = "observing";
            StoreClock("playTime");
            var report = ReadReport(); report.status = "observing"; Store(report);
        }

        private static void SampleSafely(int sample)
        {
            var report = ReadReport();
            try
            {
                // 一次编辑器回调内采样、检查并清理，生产 Update 不会拿到模拟 A 或移动。
                if (sample == 0)
                {
                    GamepadInput.SetEditorSample(new Vector2(.1f, -.1f), Vector2.zero);
                    report.deadZonePassed = GamepadInput.Move == Vector2.zero;
                    GamepadInput.SetEditorSample(Vector2.one, Vector2.zero);
                    report.normalizedMovePassed = GamepadInput.Move.magnitude <= 1.0001f;
                }
                else if (sample == 1)
                {
                    GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, confirm: true);
                    report.confirmConsumedOnce = GamepadInput.ConsumeConfirm() && !GamepadInput.ConsumeConfirm();
                }
                else
                {
                    GamepadInput.SetEditorSample(Vector2.one, Vector2.one, confirm: true, connected: false);
                    report.disconnectedSampleCleared = !GamepadInput.Available && !GamepadInput.UsingGamepad &&
                        GamepadInput.Move == Vector2.zero && !GamepadInput.ConsumeConfirm();
                }
                report.simulatedSamples = sample + 1;
                SessionState.SetInt(Key + "samples", sample + 1);
            }
            catch (Exception error) { report.failure = "安全输入采样失败：" + error.Message; }
            finally { GamepadInput.ClearEditorSample(); Store(report); }
        }

        private static void CompleteObservation()
        {
            var report = ReadReport();
            try
            {
                report.secondsObserved = (float)(EditorApplication.timeSinceStartup - ReadClock("playTime"));
                report.routerCount = Object.FindObjectsOfType<GamepadUiNavigator>(true).Length;
                var scene = SceneManager.GetActiveScene();
                foreach (var events in Object.FindObjectsOfType<EventSystem>(true))
                {
                    if (events.gameObject.scene != scene) continue;
                    report.activeSceneEventSystemComponents++;
                    if (events.isActiveAndEnabled) report.activeSceneEventSystemCount++;
                }
                report.nativeNavigationDisabled = EventSystem.current != null && !EventSystem.current.sendNavigationEvents;
                report.axisValues = new float[report.axisNames.Length];
                for (int i = 0; i < report.axisNames.Length; i++) report.axisValues[i] = Input.GetAxisRaw(report.axisNames[i]);
                report.axisReadsCompleted = true;
                foreach (string name in Input.GetJoystickNames()) if (!string.IsNullOrEmpty(name)) report.connectedHardwareCount++;
                report.continueDuringPlay = CaptureContinueReferences();
                report.assignedContinueReferencesPreserved = ReferencesPreserved(report.continueBefore, report.continueDuringPlay);
            }
            catch (Exception error) { report.failure = "运行场景观测失败：" + error.Message; }
            finally
            {
                GamepadInput.ClearEditorSample();
                report.status = "exiting";
                Phase = "exiting";
                Store(report);
                // 只退出本工具显式发起的播放；不会关闭项目或退出编辑器。
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                else FinishInEditMode();
            }
        }

        private static void FinishWithoutPlay(string message)
        {
            var report = ReadReport(); report.failure = message;
            if (EditorApplication.isPlayingOrWillChangePlaymode && Phase.Length != 0)
            {
                report.status = "exiting";
                Phase = "exiting"; Store(report);
                EditorApplication.ExitPlaymode();
                return;
            }
            report.status = "fail"; report.finishedUtc = DateTime.UtcNow.ToString("O");
            report.scenesAfter = CaptureScenes();
            report.originalScenesRestored = ScenesMatch(report.scenesBefore, report.scenesAfter) &&
                SceneManager.GetActiveScene().path == report.originalActiveScene;
            GamepadInput.ClearEditorSample();
            Phase = ""; Store(report);
        }

        private static void FinishInEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var report = ReadReport();
            report.scenesAfter = CaptureScenes();
            report.originalScenesRestored = ScenesMatch(report.scenesBefore, report.scenesAfter) &&
                SceneManager.GetActiveScene().path == report.originalActiveScene;
            bool passed = string.IsNullOrEmpty(report.failure) && report.errorsDuringPlay.Length == 0 &&
                report.routerCount == 1 && report.activeSceneEventSystemCount == 1 && report.nativeNavigationDisabled &&
                report.axisReadsCompleted && report.simulatedSamples == 3 && report.deadZonePassed &&
                report.normalizedMovePassed && report.confirmConsumedOnce && report.disconnectedSampleCleared &&
                report.assignedContinueReferencesPreserved && report.originalScenesRestored;
            report.status = passed ? "pass" : "fail";
            report.finishedUtc = DateTime.UtcNow.ToString("O");
            Phase = ""; Store(report);
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (Phase.Length == 0 || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
            var report = ReadReport();
            var errors = new List<string>(report.errorsDuringPlay ?? new string[0]);
            if (errors.Count < 20) errors.Add(message.Length > 1500 ? message.Substring(0, 1500) : message);
            report.errorsDuringPlay = errors.ToArray();
            Store(report);
        }

        private static SceneState[] CaptureScenes()
        {
            var scenes = new List<SceneState>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded) scenes.Add(new SceneState { path = scene.path, name = scene.name, dirty = scene.isDirty });
            }
            return scenes.ToArray();
        }

        private static bool ScenesMatch(SceneState[] before, SceneState[] after)
        {
            if (before == null || after == null || before.Length != after.Length) return false;
            for (int i = 0; i < before.Length; i++)
                if (before[i].path != after[i].path || before[i].name != after[i].name || before[i].dirty != after[i].dirty) return false;
            return true;
        }

        private static ContinueState[] CaptureContinueReferences()
        {
            var values = new List<ContinueState>();
            foreach (var animation in Object.FindObjectsOfType<EndingContinueAnimation>(true))
            {
                var data = new SerializedObject(animation);
                var visual = data.FindProperty("_visual").objectReferenceValue as RectTransform;
                var border = data.FindProperty("_border").objectReferenceValue as RawImage;
                var label = data.FindProperty("_label").objectReferenceValue as RawImage;
                values.Add(new ContinueState { objectPath = HierarchyPath(animation.transform), visualPath = HierarchyPath(visual),
                    borderPath = border != null ? HierarchyPath(border.transform) : "", labelPath = label != null ? HierarchyPath(label.transform) : "",
                    labelTextureAsset = label != null && label.texture != null ? AssetDatabase.GetAssetPath(label.texture) : "" });
            }
            return values.ToArray();
        }

        private static bool ReferencesPreserved(ContinueState[] before, ContinueState[] during)
        {
            if (before == null || during == null || before.Length != during.Length) return false;
            foreach (var expected in before)
            {
                ContinueState actual = Array.Find(during, item => item.objectPath == expected.objectPath);
                if (actual == null || (!string.IsNullOrEmpty(expected.visualPath) && actual.visualPath != expected.visualPath) ||
                    (!string.IsNullOrEmpty(expected.borderPath) && actual.borderPath != expected.borderPath) ||
                    (!string.IsNullOrEmpty(expected.labelPath) && actual.labelPath != expected.labelPath) ||
                    (!string.IsNullOrEmpty(expected.labelTextureAsset) && actual.labelTextureAsset != expected.labelTextureAsset)) return false;
            }
            return true;
        }

        private static string HierarchyPath(Transform transform)
        {
            if (transform == null) return "";
            string path = transform.name;
            while (transform.parent != null) { transform = transform.parent; path = transform.name + "/" + path; }
            return path;
        }
    }
}
