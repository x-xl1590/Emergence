using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只从已保存的干净场景启动主场景 HUD 检查；所有临时修改和存档均隔离，不保存场景。</summary>
    [InitializeOnLoad]
    public static class MainSenseUiRuntimeDriver
    {
        private const string Main = "Assets/Scenes/GameScenes.unity";
        private const string Folder = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261017_UI可见性与手柄/Validation/";
        private const string Request = "Logs/UIInput20261017/main-request.txt";
        private const string Key = "Perception.MainSenseUiRuntimeDriver20261017.";
        [Serializable] private sealed class SceneRecord { public string path, hash; public bool loaded, active; }
        [Serializable] private sealed class ProbeStatus { public string status, failure, completedUtc; }
        [Serializable] private sealed class Report
        {
            public string status, startedUtc, completedUtc, failure, originalActiveScene, mainHashBefore, mainHashAfter;
            public SceneRecord[] originalSetup;
            public string previousSaveDirectory;
            public int disabledSaveControllers;
            public int slot;
            public bool noPendingLoad, isolatedSaveDirectory, probePassed, originalSetupRestored, originalDiskHashesUnchanged;
            public bool mainDiskHashUnchanged, noSceneSaved = true, noSaveButtonsInvoked = true;
            public string[] errors = new string[0];
        }
        static MainSenseUiRuntimeDriver()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += ModeChanged;
            Application.logMessageReceived += Log;
        }
        private static string Phase { get => SessionState.GetString(Key + "phase", ""); set => SessionState.SetString(Key + "phase", value); }
        private static Report Read() => JsonUtility.FromJson<Report>(SessionState.GetString(Key + "report", "{}"));
        private static void Store(Report report)
        {
            var latest = Read();
            if (!string.IsNullOrEmpty(report.startedUtc) && latest.startedUtc == report.startedUtc)
            {
                var errors = new List<string>(report.errors ?? new string[0]);
                foreach (string error in latest.errors ?? new string[0]) if (!errors.Contains(error) && errors.Count < 20) errors.Add(error);
                report.errors = errors.ToArray();
            }
            string json = JsonUtility.ToJson(report, true);
            SessionState.SetString(Key + "report", json);
            Directory.CreateDirectory(Folder); File.WriteAllText(Folder + "Main-sense-driver.json", json);
        }
        private static void Clock() => SessionState.SetString(Key + "time", EditorApplication.timeSinceStartup.ToString("R", CultureInfo.InvariantCulture));
        private static double Elapsed()
        {
            double.TryParse(SessionState.GetString(Key + "time", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out double start);
            return EditorApplication.timeSinceStartup - start;
        }
        private static void Poll()
        {
            try
            {
                if (Phase.Length == 0)
                {
                    if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                    string command = File.ReadAllText(Request).Trim(); File.Delete(Request);
                    if (command != "run") { Store(new Report { status = "rejected", failure = "未知主场景检查请求。" }); return; }
                    Begin();
                }
                else if (Phase == "entering" && EditorApplication.isPlaying) StartedPlaying();
                else if (Phase == "entering" && Elapsed() > 90d) Stop("主场景进入运行模式超时。90秒内未能开始检查。");
                else if (Phase == "waiting")
                {
                    if (!EditorApplication.isPlaying) { Stop("主场景检查尚未完成，运行已被外部结束。"); return; }
                    if (!IsSaveIsolationValid()) { Stop("运行时存档隔离失效，拒绝执行感官检查。"); return; }
                    var player = Object.FindObjectOfType<PlayerController>(true);
                    if (player != null && player.CanToggleSenses)
                    {
                        Phase = "probing";
                        MainSenseHudRuntimeProbe.Run();
                        var probe = JsonUtility.FromJson<ProbeStatus>(File.ReadAllText(Folder + "Main-sense-hud-runtime.json"));
                        var report = Read(); report.probePassed = probe != null && probe.status == "pass"; Store(report);
                        Stop(report.probePassed ? "" : "主场景 HUD Probe 未通过：" + (probe != null ? probe.failure : "没有有效报告"));
                    }
                    else if (Elapsed() > 10d) Stop("10秒内未交还 Player.CanToggleSenses，未改动感官状态。");
                }
                else if (Phase == "exiting" && !EditorApplication.isPlayingOrWillChangePlaymode) Restore();
            }
            catch (Exception error) { Stop(error.GetType().Name + ": " + error.Message); }
        }
        private static void Begin()
        {
            string rejection = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode) rejection = "Unity 已在运行或切换中，没有改动用户状态。";
            else if (EditorSettings.enterPlayModeOptionsEnabled &&
                (EditorSettings.enterPlayModeOptions & (EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload)) != 0)
                rejection = "本检查要求场景和 Domain Reload 均开启；未改动用户播放设置。";
            for (int i = 0; rejection == null && i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && (string.IsNullOrEmpty(scene.path) || scene.isDirty))
                    rejection = "存在未命名或未保存场景；没有打开主场景或保存任何内容。";
            }
            if (rejection != null) { Store(new Report { status = "rejected", failure = rejection }); return; }
            var setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0) { Store(new Report { status = "rejected", failure = "没有可恢复的已保存场景。" }); return; }
            var records = new List<SceneRecord>();
            foreach (var scene in setup)
            {
                if (string.IsNullOrEmpty(scene.path)) { Store(new Report { status = "rejected", failure = "场景设置包含未命名场景。" }); return; }
                records.Add(new SceneRecord { path = scene.path, hash = Hash(scene.path), loaded = scene.isLoaded, active = scene.isActive });
            }
            var report = new Report { status = "preparing", startedUtc = DateTime.UtcNow.ToString("O"), originalSetup = records.ToArray(),
                originalActiveScene = SceneManager.GetActiveScene().path, mainHashBefore = Hash(Main), previousSaveDirectory = SaveRepository.EditorTestDirectory };
            Phase = "preparing"; Store(report);
            EditorSceneManager.OpenScene(Main, OpenSceneMode.Single);
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            if (flow == null) throw new InvalidOperationException("主场景缺少 LevelFlow。");
            var data = new SerializedObject(flow); data.FindProperty("_skipOpening").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
            foreach (var save in Object.FindObjectsOfType<GameSaveController>(true))
            {
                var controller = new SerializedObject(save); controller.FindProperty("m_Enabled").boolValue = false;
                controller.ApplyModifiedPropertiesWithoutUndo(); report.disabledSaveControllers++;
            }
            if (report.disabledSaveControllers == 0) throw new InvalidOperationException("没有找到可禁用的主场景存档控制器。");
            Directory.CreateDirectory(Folder + "MainSenseSaveSandbox");
            SaveRepository.EditorTestDirectory = Folder + "MainSenseSaveSandbox";
            Phase = "entering"; report.status = "entering"; Clock(); Store(report);
            EditorApplication.EnterPlaymode();
        }
        private static void ModeChanged(PlayModeStateChange state)
        {
            if (Phase.Length == 0) return;
            try
            {
                if (state == PlayModeStateChange.EnteredPlayMode && Phase == "entering") StartedPlaying();
                else if (state == PlayModeStateChange.EnteredEditMode)
                {
                    if (Phase != "exiting") { var report = Read(); report.failure = "运行被外部提前结束。"; Store(report); Phase = "exiting"; }
                    Restore();
                }
            }
            catch (Exception error) { Stop(error.GetType().Name + ": " + error.Message); }
        }
        private static void StartedPlaying()
        {
            SaveRepository.EditorTestDirectory = Folder + "MainSenseSaveSandbox";
            var report = Read(); report.slot = SaveSession.Slot;
            report.noPendingLoad = SaveSession.PendingLoad == null && !SaveSession.HasLaunchRequest;
            report.isolatedSaveDirectory = IsSaveIsolationValid(); Store(report);
            if (SceneManager.GetActiveScene().path != Main || report.slot != 0 || !report.noPendingLoad || !report.isolatedSaveDirectory)
            { Stop("没有以无存档的新运行状态进入隔离主场景，拒绝执行 Probe。"); return; }
            Phase = "waiting"; report.status = "waiting"; Clock(); Store(report);
        }
        private static bool IsSaveIsolationValid()
        {
            if (SaveSession.Slot != 0 || SaveSession.PendingLoad != null || SaveRepository.EditorTestDirectory != Folder + "MainSenseSaveSandbox") return false;
            foreach (var save in Object.FindObjectsOfType<GameSaveController>(true)) if (save.enabled) return false;
            return true;
        }
        private static void Stop(string failure)
        {
            if (Phase.Length == 0) return;
            var report = Read(); if (!string.IsNullOrEmpty(failure)) report.failure = failure;
            Phase = "exiting"; report.status = "exiting"; Store(report);
            GamepadInput.ClearEditorSample();
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
            else Restore();
        }
        private static void Restore()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var report = Read();
            // 先创建干净的临时空场景作为接替，允许无保存地关闭唯一的 dirty 主场景。
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (scene.path == Main) EditorSceneManager.CloseScene(scene, true);
                }
                var setup = new SceneSetup[report.originalSetup.Length];
                for (int i = 0; i < setup.Length; i++) setup[i] = new SceneSetup { path = report.originalSetup[i].path,
                    isLoaded = report.originalSetup[i].loaded, isActive = report.originalSetup[i].active };
                EditorSceneManager.RestoreSceneManagerSetup(setup);
                var restored = EditorSceneManager.GetSceneManagerSetup();
                report.originalSetupRestored = restored.Length == setup.Length && SceneManager.GetActiveScene().path == report.originalActiveScene;
                report.originalDiskHashesUnchanged = true;
                for (int i = 0; i < setup.Length; i++)
                {
                    if (i >= restored.Length || restored[i].path != setup[i].path || restored[i].isLoaded != setup[i].isLoaded || restored[i].isActive != setup[i].isActive)
                        report.originalSetupRestored = false;
                    if (Hash(report.originalSetup[i].path) != report.originalSetup[i].hash) report.originalDiskHashesUnchanged = false;
                }
                report.mainHashAfter = Hash(Main); report.mainDiskHashUnchanged = report.mainHashBefore == report.mainHashAfter;
            }
            catch (Exception error) { report.failure = (report.failure ?? "") + " 恢复场景失败：" + error.Message; }
            finally
            {
                SaveRepository.EditorTestDirectory = string.IsNullOrEmpty(report.previousSaveDirectory) ? null : report.previousSaveDirectory;
                GamepadInput.ClearEditorSample();
                report.errors = Read().errors ?? new string[0];
                report.status = report.probePassed && string.IsNullOrEmpty(report.failure) && report.errors.Length == 0 &&
                    report.originalSetupRestored && report.originalDiskHashesUnchanged && report.mainDiskHashUnchanged ? "pass" : "fail";
                report.completedUtc = DateTime.UtcNow.ToString("O"); Phase = ""; Store(report);
            }
        }
        private static void Log(string message, string trace, LogType type)
        {
            if (Phase.Length == 0 || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
            var report = Read(); var errors = new List<string>(report.errors ?? new string[0]);
            if (errors.Count < 20) errors.Add(message.Length > 1500 ? message.Substring(0, 1500) : message);
            report.errors = errors.ToArray(); Store(report);
        }
        private static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
