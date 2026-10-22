using System;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>独立目录验证三槽、备份、真实 UGUI 事件和跨场景继续；不覆盖用户存档。</summary>
    public static class SaveSystemChecks
    {
        private const string Pending = "Perception.SaveSystemChecks";
        private static int _stage;
        private static double _started;
        private static string _directory, _checkpointId, _doorId, _chargeId, _pickupId, _boxPath;
        private static Vector3 _boxStart;
        private static float _musicBefore, _effectsBefore;
        private static bool _capturedPreferences;

        // 独立检查提示生命周期，不读写任何真实存档。
        public static void RunStatusBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许在隔离工程检查存档提示。");
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            float previousScale = Time.timeScale;
            GameObject root = null;
            int exit = 0;
            var results = new System.Collections.Generic.List<string>();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                root = new GameObject("Save Status Checks", typeof(RectTransform), typeof(Canvas));
                var label = new GameObject("Status", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TextMeshProUGUI>();
                label.transform.SetParent(root.transform, false);
                var menu = root.AddComponent<SaveMenuController>();
                var pause = root.AddComponent<PauseMenuController>();
                var type = typeof(SaveMenuController);
                type.GetField("_status", flags).SetValue(menu, label);
                type.GetField("_statusSeconds", flags).SetValue(menu, .1f);
                typeof(PauseMenuController).GetField("_saveMenu", flags).SetValue(pause, menu);
                var show = type.GetMethod("ShowStatus", flags);
                var update = type.GetMethod("Update", flags);
                Time.timeScale = 0f;
                show.Invoke(menu, new object[] { "已保存到存档 2" });
                update.Invoke(menu, null);
                Check(label.text == "已保存到存档 2", "成功提示出现后保留阅读时间");
                System.Threading.Thread.Sleep(160);
                update.Invoke(menu, null);
                Check(label.text == "" && Time.timeScale == 0f, "暂停期间提示自动消失，且不恢复世界时间");
                results.Add("PASS 暂停中使用真实时间到期清除");

                type.GetField("_statusExpiresAt", flags).SetValue(menu, Time.realtimeSinceStartupAsDouble - 1d);
                show.Invoke(menu, new object[] { "已保存到存档 3" });
                update.Invoke(menu, null);
                Check(label.text == "已保存到存档 3", "新提示重新计时，不被旧到期状态清除");
                menu.ClosePanels();
                Check(label.text != "", "保存后关闭选槽面板不会立即吞掉成功反馈");
                pause.Resume();
                Check(label.text == "", "点击继续立即清除提示");
                results.Add("PASS 新提示续期、关闭选槽保留反馈、继续时清除");

                type.GetField("_busy", flags).SetValue(menu, true);
                show.Invoke(menu, new object[] { "正在载入游戏…" });
                type.GetField("_statusExpiresAt", flags).SetValue(menu, Time.realtimeSinceStartupAsDouble - 1d);
                update.Invoke(menu, null);
                Check(label.text != "", "加载中不会被提示超时清除");
                type.GetField("_busy", flags).SetValue(menu, false);
                show.Invoke(menu, new object[] { "载入失败，请重试。" });
                update.Invoke(menu, null);
                Check(label.text == "载入失败，请重试。", "加载失败反馈获得新的显示时间");
                type.GetMethod("OnDisable", flags).Invoke(menu, null);
                Check(label.text == "" && (double)type.GetField("_statusExpiresAt", flags).GetValue(menu) == 0d,
                    "禁用控制器清除文字和到期状态");
                results.Add("PASS 加载进度保留、失败反馈续期、禁用清理");
            }
            catch (Exception error) { exit = 1; results.Add(error.ToString()); Debug.LogException(error); }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                Time.timeScale = previousScale;
            }
            Directory.CreateDirectory("Logs/SaveStatus");
            File.WriteAllLines("Logs/SaveStatus/results.txt", results);
            Debug.Log(exit == 0 ? "SAVE_STATUS_PASS" : "SAVE_STATUS_FAIL");
            EditorApplication.Exit(exit);
        }

        [MenuItem("Perception/UI/验证未存档返回标题")]
        public static void RunReturnToTitle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("请先保存场景，再运行返回标题检查。");
            if (SceneManager.GetActiveScene().path != SaveSystemSetup.GameScene)
                throw new InvalidOperationException("请在 GameScenes 运行返回标题检查。");
            _capturedPreferences = false;
            SessionState.SetBool(Pending + ".ReturnOnly", true);
            SessionState.SetBool(Pending, true);
            Attach();
            EditorApplication.EnterPlaymode();
        }

        private static void CheckReturnToTitle()
        {
            if (_stage == 0)
            {
                _directory = Path.Combine(Application.temporaryCachePath, "ReturnTitleChecks-" + Guid.NewGuid().ToString("N"));
                SaveRepository.EditorTestDirectory = _directory;
                SaveSession.SelectSlot(0);
                var flow = Object.FindObjectOfType<LevelFlow>(true);
                var so = new SerializedObject(flow);
                so.FindProperty("_skipOpening").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                var prelude = Object.FindObjectOfType<OpeningPrelude>(true);
                if (prelude != null) prelude.enabled = false;
                _stage = 1;
                return;
            }
            if (_stage == 1)
            {
                var flow = Object.FindObjectOfType<LevelFlow>(true);
                if (flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var pause = Object.FindObjectOfType<PauseMenuController>(true);
                Check(pause != null, "场景保留暂停控制器");
                // 编辑时可能隐藏 HUD；仅在测试实例启用菜单层级，保留场景资产配置。
                for (var parent = pause.transform; parent != null; parent = parent.parent)
                    parent.gameObject.SetActive(true);
                _stage = 10;
                return;
            }
            if (_stage == 10)
            {
                var pause = Object.FindObjectOfType<PauseMenuController>();
                pause.Open();
                Check(pause.IsOpen, "能打开暂停菜单");
                var menu = Object.FindObjectOfType<SaveMenuController>();
                Button("Save Button").onClick.Invoke();
                Check(menu.transform.Find("Save Slots").gameObject.activeSelf, "存档按钮仍打开选槽");
                pause.HandleEscape();
                Check(pause.IsOpen && !menu.transform.Find("Save Slots").gameObject.activeSelf, "关闭选槽仍保持暂停");
                _stage = 2;
                Button("Title Button").onClick.Invoke();
                return;
            }
            Check(SceneManager.GetActiveScene().path == SaveSystemSetup.TitleScene, "未选槽点击返回标题应进入 Start Scene");
            Check(Time.timeScale == 1f && !AudioListener.pause, "返回标题恢复时间和音频");
            Check(SaveSession.Slot == 0 && !SaveSession.HasLaunchRequest, "未擅自绑定档位或保留加载请求");
            Check(!SaveRepository.Local.Exists(1) && !SaveRepository.Local.Exists(2) && !SaveRepository.Local.Exists(3), "直接返回不写任何槽位");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/ReturnTitleChecks.txt", "PASS：真实存档按钮与返回标题按钮、Start Scene 跳转、暂停释放、无隐式存档。");
            Debug.Log("RETURN_TITLE_CHECKS_PASS");
            Finish();
        }

        [MenuItem("Perception/UI/验证三存档与标题设置")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveOpenScenes()) return;
            EditorSceneManager.OpenScene(SaveSystemSetup.TitleScene);
            SessionState.SetBool(Pending, true);
            Attach();
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        private static void Restore() { if (SessionState.GetBool(Pending, false)) Attach(); }
        private static void Attach()
        {
            _stage = 0; _started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }
        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 120) throw new Exception("检查超时");
                if (SessionState.GetBool(Pending + ".ReturnOnly", false)) { CheckReturnToTitle(); return; }
                var menu = Object.FindObjectOfType<SaveMenuController>();
                if (menu == null) return;
                if (_stage == 0)
                {
                    _directory = Path.Combine(Application.temporaryCachePath, "SaveChecks-" + Guid.NewGuid().ToString("N"));
                    SaveRepository.EditorTestDirectory = _directory;
                    CheckRepository();
                    _musicBefore = AudioPreferences.Music; _effectsBefore = AudioPreferences.Effects; _capturedPreferences = true;
                    Button("SettingButton").onClick.Invoke();
                    var settings = Object.FindObjectOfType<AudioSettingsPanel>();
                    Check(settings.IsOpen, "标题设置按钮打开面板");
                    settings.transform.Find("SettingPanel/music").GetComponent<Slider>().value = 0.3f;
                    settings.transform.Find("SettingPanel/sound").GetComponent<Slider>().value = 0.4f;
                    Check(Mathf.Abs(AudioPreferences.Music - 0.3f) < 0.001f && Mathf.Abs(AudioPreferences.Effects - 0.4f) < 0.001f, "滑条写入两类独立音量");
                    Check(menu.HandleBack() && !settings.IsOpen, "标题 Esc 关闭设置");
                    _stage = 1;
                    // 模拟上局绑定过档位，确认新游戏不会沿用该档或弹出选槽。
                    SaveSession.SelectSlot(3);
                    Button("StartButton").onClick.Invoke();
                    return;
                }
                var flow = Object.FindObjectOfType<LevelFlow>(true);
                if (_stage == 1)
                {
                    if (SceneManager.GetActiveScene().path != SaveSystemSetup.GameScene || flow == null) return;
                    Check(SaveSession.HasLaunchRequest && SaveSession.Slot == 0 && SaveSession.PendingLoad == null,
                        "开始游戏异步载入后保留新游戏意图并解除旧槽位绑定");
                    Check(flow.CurrentPhase == LevelFlow.Phase.Opening && !new SerializedObject(flow).FindProperty("_skipOpening").boolValue, "新游戏强制完整开场");
                    // 已验证开场开关后，仅测试夹具跳过漫长演出，不修改场景资产。
                    var prelude = Object.FindObjectOfType<OpeningPrelude>();
                    var opening = Object.FindObjectOfType<OpeningSequenceController>();
                    prelude.enabled = false;
                    prelude.Prepare(true);
                    Check(!opening.PreludeBlocked && !opening.UseExternalPrompt, "禁用前置字幕不阻挡开场，并恢复原 W 提示");
                    var so = new SerializedObject(flow); so.FindProperty("_skipOpening").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo();
                    _stage = 2; return;
                }
                if (_stage == 2)
                {
                    if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                    Check(!SaveRepository.Local.Exists(1) && !SaveRepository.Local.Exists(2) && !SaveRepository.Local.Exists(3),
                        "新游戏首次手动保存前不写任何槽位");
                    var player = Object.FindObjectOfType<PlayerController>();
                    var respawn = Object.FindObjectOfType<PlayerRespawn>();
                    var senses = player.GetComponent<SenseController>();
                    var checkpoint = Object.FindObjectsOfType<LevelEnd>(true)
                        .Select(e => new SerializedObject(e).FindProperty("_destination").objectReferenceValue as Transform)
                        .FirstOrDefault(t => t != null && t != respawn.CurrentRespawnPoint) ?? respawn.CurrentRespawnPoint;
                    Check(respawn.TrySetRespawnPoint(player, checkpoint), "设置当前检查点");
                    _checkpointId = checkpoint.GetComponent<SaveIdentity>().Id;
                    senses.Unlock(SenseKind.Hearing); senses.TrySetEnabled(SenseKind.Hearing, true);
                    var door = Object.FindObjectsOfType<Door>(true).First(); _doorId = door.GetComponent<SaveIdentity>().Id; door.UnlockPermanently();
                    var charge = Object.FindObjectsOfType<DualPlateCharge>(true).First(); _chargeId = charge.GetComponent<SaveIdentity>().Id; charge.RestoreCompleted();
                    var pickup = Object.FindObjectsOfType<SensePickup>(true).First(p => p.Sense == SenseKind.Hearing);
                    _pickupId = pickup.GetComponent<SaveIdentity>().Id; pickup.RestoreCollected();
                    var box = Object.FindObjectsOfType<PushableBox>(true).First();
                    _boxPath = PathOf(box.transform); _boxStart = box.transform.position;
                    box.GetComponent<Rigidbody2D>().position += new Vector2(2, 1);
                    var pause = Object.FindObjectOfType<PauseMenuController>(); pause.Open();
                    Check(pause.IsOpen && Time.timeScale == 0 && AudioListener.pause, "暂停仍冻结世界与音频");
                    Button("Settings Button").onClick.Invoke();
                    pause.HandleEscape(); Check(pause.IsOpen, "Esc 只关闭设置，不解除暂停");
                    Button("Save Button").onClick.Invoke();
                    Check(menu.transform.Find("Save Slots").gameObject.activeSelf, "暂停存档打开三槽");
                    Button("Slot 2").onClick.Invoke();
                    Check(SaveSession.Slot == 2 && SaveRepository.Local.TryRead(2, out var saved, out _), "另存槽二并切换当前槽");
                    Button("Save Button").onClick.Invoke(); Button("Slot 2").onClick.Invoke();
                    Check(menu.transform.Find("Save Confirmation").gameObject.activeSelf, "覆盖需要确认");
                    Button("Cancel").onClick.Invoke(); Check(menu.transform.Find("Save Slots").gameObject.activeSelf, "取消覆盖保留槽选择");
                    pause.HandleEscape();
                    _stage = 3;
                    Button("Title Button").onClick.Invoke();
                    return;
                }
                if (_stage == 3)
                {
                    if (SceneManager.GetActiveScene().path != SaveSystemSetup.TitleScene) return;
                    Check(Time.timeScale == 1 && !AudioListener.pause, "返回标题解除暂停");
                    Check(Button("ContinueButton").gameObject.activeSelf, "有效档案显示继续游戏");
                    Button("ContinueButton").onClick.Invoke();
                    _stage = 4;
                    Button("Slot 2").onClick.Invoke();
                    return;
                }
                if (_stage == 4)
                {
                    if (SceneManager.GetActiveScene().path != SaveSystemSetup.GameScene || flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                    var respawn = Object.FindObjectOfType<PlayerRespawn>();
                    var player = Object.FindObjectOfType<PlayerController>(); var senses = player.GetComponent<SenseController>();
                    Check(respawn.CurrentRespawnPoint.GetComponent<SaveIdentity>().Id == _checkpointId && Vector2.Distance(player.transform.position, respawn.CurrentRespawnPoint.position) < 0.02f, "继续游戏跳过开场并定位检查点");
                    Check(player.GetComponent<Health>().CurrentHealth == player.GetComponent<Health>().MaxHealth, "继续满血");
                    Check(senses.IsUnlocked(SenseKind.Hearing) && senses.Enabled == SenseKind.None, "解锁保留且感官全关");
                    var identities = Object.FindObjectsOfType<SaveIdentity>(true).ToDictionary(i => i.Id);
                    Check(identities[_doorId].GetComponent<Door>().IsPermanentlyUnlocked, "永久门恢复");
                    Check(identities[_chargeId].GetComponent<DualPlateCharge>().IsCompleted, "蓄力完成结果恢复");
                    Check(!identities[_pickupId].gameObject.activeSelf, "拾取物保持已领取");
                    Check(Vector3.Distance(GameObject.Find(_boxPath).transform.position, _boxStart) < 0.02f, "退出后箱子回初始位置");
                    Check(Mathf.Abs(AudioPreferences.Music - 0.3f) < 0.001f && Mathf.Abs(AudioPreferences.Effects - 0.4f) < 0.001f, "跨场景保留音量");
                    Debug.Log("SAVE_CHECKS_PASS：三槽隔离/损坏恢复、UGUI 设置/覆盖确认/暂停、跨场景读档、满血/关闭感官、机关/拾取保留、箱子复位通过。");
                    Finish();
                }
            }
            catch (Exception error) { Debug.LogError("SAVE_CHECKS_FAIL：" + error); Finish(); }
        }
        private static void CheckRepository()
        {
            var repository = new SaveRepository(Path.Combine(_directory, "RepositoryOnly"));
            var data = new SaveData { Slot = 1, ScenePath = "test", CheckpointId = "point", SavedUtc = DateTime.UtcNow.ToString("O") };
            Check(repository.TryWrite(data, out _), "首次写入");
            data.CheckpointId = "point-2"; Check(repository.TryWrite(data, out _), "原子覆盖");
            File.WriteAllText(Path.Combine(_directory, "RepositoryOnly", "slot-1.json"), "broken-json");
            Check(repository.TryRead(1, out var recovered, out _) && recovered.CheckpointId == "point", "正式文件损坏时回退备份");
            Check(!repository.TryRead(2, out _, out _) && !repository.TryRead(4, out _, out _), "空槽与非法槽位被拒绝");
            data.Slot = 2; Check(repository.TryWrite(data, out _), "第二槽独立写入");
            data.Slot = 3; Check(repository.TryWrite(data, out _), "第三槽独立写入");
            Check(repository.TryRead(2, out _, out _) && repository.TryRead(3, out _, out _), "三槽独立读取");
        }
        private static Button Button(string name) => Object.FindObjectsOfType<Button>(true).First(b => b.name == name);
        private static string PathOf(Transform target) => target.parent == null ? target.name : PathOf(target.parent) + "/" + target.name;
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        private static void Finish()
        {
            EditorApplication.update -= Tick; SessionState.SetBool(Pending, false);
            SessionState.SetBool(Pending + ".ReturnOnly", false);
            if (_capturedPreferences) { AudioPreferences.SetMusic(_musicBefore); AudioPreferences.SetEffects(_effectsBefore); AudioPreferences.Flush(); }
            // 保留隔离目录直到编辑器完全退出 Play，避免 OnApplicationQuit 写入正式档位。
            EditorApplication.ExitPlaymode();
            EditorApplication.playModeStateChanged += AfterExit;
        }
        private static void AfterExit(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            SaveRepository.EditorTestDirectory = null;
            EditorApplication.playModeStateChanged -= AfterExit;
        }
    }
}
