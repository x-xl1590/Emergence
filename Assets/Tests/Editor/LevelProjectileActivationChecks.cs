using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>显式接线与真实检查点事件回归；只保存接线，不保存 Play 状态。</summary>
    [InitializeOnLoad]
    public static class LevelProjectileActivationChecks
    {
        private const string Output = "Logs/LevelProjectiles";
        private const string Pending = "Perception.LevelProjectileActivationChecks";
        private const string Systems = "00_Systems 系统配置/Level Flow/";
        private const string Extras = "00_Systems 系统配置/Checkpoints 额外重生点/";
        private static readonly string[] Entries =
        {
            Systems + "respawn/Player Respawn Point",
            Systems + "respawn1/Player Respawn Point (1)",
            Systems + "respawn2/Player Respawn Point (2)",
            Systems + "respawn3/Player Respawn Point (2)",
            Systems + "respawn4/Player Respawn Point (2)"
        };
        private static readonly string[] WeatherNames = { "Weather 花瓣", "Weather 雪", "Weather 雪", null, "Weather 双板天气" };
        private static readonly string[] LevelNames = { "L01 第一关", "L02 第二关", "L03 第三关", "L04 第四关", "L05 第五关" };
        private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static IEnumerator _routine;
        private static double _started;
        private static int _lastFrame;

        static LevelProjectileActivationChecks() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = Output + "/request.txt";
            if (!File.Exists(request)) return;
            string mode = File.ReadAllText(request).Trim();
            File.Delete(request);
            try
            {
                if (mode == "install") Install();
                else if (mode == "verify") Run();
                else throw new Exception("未知关卡弹幕检查命令。");
            }
            catch (Exception e) { File.WriteAllText(Output + "/failure.txt", e.ToString()); Debug.LogException(e); }
        }

        private static void RequireCleanScene()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "请先退出运行模式。");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Check(!SceneManager.GetSceneAt(i).isDirty, "存在未保存场景，停止操作以保留当前编辑。");
            Check(SceneManager.GetActiveScene().path == "Assets/Scenes/GameScenes.unity", "请先打开 GameScenes。");
        }

        [MenuItem("Perception/接线/按关卡重生点启停弹幕")]
        public static void Install()
        {
            RequireCleanScene();
            Directory.CreateDirectory(Output);
            Check(Object.FindObjectOfType<LevelProjectileActivation>(true) == null, "已有接线，请直接运行验证，不重复覆盖配置。");
            var respawn = Object.FindObjectOfType<PlayerRespawn>();
            Check(respawn != null, "缺少原重生控制器。");
            foreach (string point in Entries) Find(point);
            Find(Extras + "respawn (2)/Player Respawn Point");
            var roots = Enumerable.Range(0, 5).Select(Weather).Where(w => w != null).ToArray();
            int[] expected = { 6, 6, 3, 12 };
            for (int i = 0; i < roots.Length; i++)
                Check(roots[i].GetComponentsInChildren<AmbientProjectileEmitter>(true).Length == expected[i], "发射带数量与审查不一致。");
            var assigned = roots.SelectMany(w => w.GetComponentsInChildren<AmbientProjectileEmitter>(true)).ToArray();
            Check(Object.FindObjectsOfType<AmbientProjectileEmitter>(true).All(e => !e.enabled || assigned.Contains(e)),
                "存在未归属且启用的弹幕发射器。");
            string scenePath = SceneManager.GetActiveScene().path;
            File.Copy(scenePath, Output + "/GameScenes.before.unity", false);
            var component = Undo.AddComponent<LevelProjectileActivation>(respawn.gameObject);
            var data = new SerializedObject(component);
            data.FindProperty("_respawn").objectReferenceValue = respawn;
            var levels = data.FindProperty("_levels"); levels.arraySize = 5;
            for (int i = 0; i < 5; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("_name").stringValue = LevelNames[i];
                SetArray(level.FindPropertyRelative("_entryPoints"), i == 2
                    ? new Object[] { Find(Entries[i]), Find(Extras + "respawn (2)/Player Respawn Point") }
                    : new Object[] { Find(Entries[i]) });
                Object[] resume = i == 1 ? new Object[] { Find(Extras + "respawn (1)"), Find(Extras + "respawn (1)/Player Respawn Point") }
                    : i == 4 ? new Object[] { Find("40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_EndingEntrance 结局入口/Checkpoint 结局前检查点") }
                    : new Object[0];
                SetArray(level.FindPropertyRelative("_resumePoints"), resume);
                SetArray(level.FindPropertyRelative("_weatherRoots"), Weather(i) == null ? new Object[0] : new Object[] { Weather(i).gameObject });
            }
            data.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
            Check(EditorSceneManager.SaveScene(component.gameObject.scene), "接线场景保存失败。");
            File.WriteAllText(Output + "/install.txt", "PASS：五关主起点、第三关返回例外、第二关及结局前检查点读档归属，27 条发射带已接线。原场景已备份。");
        }

        [MenuItem("Perception/验证/关卡弹幕启停")]
        public static void Run()
        {
            RequireCleanScene();
            Check(Object.FindObjectOfType<LevelProjectileActivation>(true) != null, "先完成关卡弹幕接线。");
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        public static void RunBatch()
        {
            Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/Logs/"), "仅允许在隔离工程批处理验证。");
            Directory.CreateDirectory(Output);
            EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            SessionState.SetBool(Pending + ".Batch", true);
            Run();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            foreach (var save in Object.FindObjectsOfType<GameSaveController>(true)) save.enabled = false;
            Set(Object.FindObjectOfType<LevelFlow>(true), "_skipOpening", true);
            var prelude = Object.FindObjectOfType<OpeningPrelude>(true);
            if (prelude != null) prelude.enabled = false;
            _started = EditorApplication.timeSinceStartup;
            _lastFrame = -1;
            _routine = Verify();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || _lastFrame == Time.frameCount) return;
            _lastFrame = Time.frameCount;
            try
            {
                Check(EditorApplication.timeSinceStartup - _started < 90, "关卡弹幕验证超时。");
                if (_routine.MoveNext()) return;
                File.WriteAllText(Output + "/verify.txt", "PASS：L01→L02→额外点→L03→L04→额外返回L03→L05、原弹丸保留、第四关零发射、双板天气0/1/2、重复检查点不重置、禁用/恢复、普通额外点不切换、从额外检查点恢复所属关卡。");
                Finish(true);
            }
            catch (Exception e) { File.WriteAllText(Output + "/failure.txt", e.ToString()); Debug.LogException(e); Finish(false); }
        }

        private static IEnumerator Verify()
        {
            var flow = Object.FindObjectOfType<LevelFlow>();
            while (flow.CurrentPhase != LevelFlow.Phase.Playing) yield return null;
            var gate = Object.FindObjectOfType<LevelProjectileActivation>();
            var respawn = Object.FindObjectOfType<PlayerRespawn>();
            var player = Object.FindObjectOfType<PlayerController>();
            player.GetComponent<PlayerInputReader>().enabled = false;
            player.GetComponent<Health>().Revive(120f);
            player.GetComponent<Rigidbody2D>().position = new Vector2(-1000, -1000);
            AssertLevel(gate, 0, 6);
            var oldEmitter = Weather(0).GetComponentInChildren<AmbientProjectileEmitter>();
            var oldProjectile = oldEmitter.Emit();
            Check(oldProjectile != null, "第一关能生成真实弹丸。");
            Check(respawn.TrySetRespawnPoint(player, Find(Entries[1])), "第二关起点提交失败。");
            AssertLevel(gate, 1, 6);
            Check(oldProjectile != null && oldProjectile.gameObject.activeInHierarchy, "切关不能清除已发射弹丸。");
            Check(oldEmitter.Emit() == null, "上一关必须停止生成。");
            yield return null;
            Check(respawn.TrySetRespawnPoint(player, Find(Extras + "respawn (1)")), "第二关额外点提交失败。");
            AssertLevel(gate, 1, 6);
            Check(respawn.TrySetRespawnPoint(player, Find(Entries[2])), "第三关起点提交失败。");
            AssertLevel(gate, 2, 3);
            Check(respawn.TrySetRespawnPoint(player, Find(Entries[3])), "第四关起点提交失败。");
            AssertLevel(gate, 3, 0);
            var returnPoint = Find(Extras + "respawn (2)/Player Respawn Point");
            var exit = Object.FindObjectsOfType<LevelEnd>(true).Single(e =>
                (Transform)typeof(LevelEnd).GetField("_destination", Private).GetValue(e) == returnPoint);
            // 移除测试实例的转场表现，只验真实传送提交与事件，不重复测试字幕时长。
            Set(respawn, "_transitionPresenter", null);
            Check(respawn.TryTransfer(player, returnPoint, exit), "第四关返回额外点的真实传送失败。");
            AssertLevel(gate, 2, 3);
            yield return null;
            Check(respawn.TrySetRespawnPoint(player, Find(Entries[4])), "第五关起点提交失败。");
            AssertLevel(gate, 4, 4);
            var weather = Weather(4).GetComponent<PressurePlateWeather>();
            var charge = (DualPlateCharge)typeof(PressurePlateWeather).GetField("_source", Private).GetValue(weather);
            var a = (PressurePlate)typeof(DualPlateCharge).GetField("_plateA", Private).GetValue(charge);
            var b = (PressurePlate)typeof(DualPlateCharge).GetField("_plateB", Private).GetValue(charge);
            for (int count = 0; count <= 2; count++)
            {
                Set(a, "<IsPressed>k__BackingField", count >= 1);
                Set(b, "<IsPressed>k__BackingField", count >= 2);
                typeof(PressurePlateWeather).GetMethod("Refresh", Private).Invoke(weather, null);
                Check(weather.CurrentWeather == count, "双板天气选择改变。");
                AssertLevel(gate, 4, 4);
            }
            var fifth = Weather(4).GetComponentInChildren<AmbientProjectileEmitter>();
            float timer = (float)typeof(AmbientProjectileEmitter).GetField("_nextEmission", Private).GetValue(fifth);
            Check(respawn.TrySetRespawnPoint(player, Find(Entries[4])), "重复检查点提交失败。");
            Check((float)typeof(AmbientProjectileEmitter).GetField("_nextEmission", Private).GetValue(fifth) == timer, "同关重复提交不能重置发射计时。");
            gate.enabled = false;
            Check(!Object.FindObjectsOfType<AmbientProjectileEmitter>().Any(e => e.enabled), "禁用控制器后应停止生成。");
            gate.enabled = true;
            AssertLevel(gate, 4, 4);
            Check(respawn.TrySetRespawnPoint(player, Find(Extras + "respawn (1)")), "普通额外点提交失败。");
            AssertLevel(gate, 4, 4);
            // 模拟 GameSaveController 恢复期间的加载意图，复用实际 RestoreCheckpoint。
            typeof(SaveSession).GetField("<HasLaunchRequest>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, true);
            typeof(SaveSession).GetField("<PendingLoad>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, new SaveData());
            Check(respawn.RestoreCheckpoint(Find(Extras + "respawn (1)")), "额外点读档定位失败。");
            AssertLevel(gate, 1, 6);
            SaveSession.FinishLaunch();
        }

        private static void AssertLevel(LevelProjectileActivation gate, int index, int emitters)
        {
            Check(gate.ActiveLevelIndex == index, "当前弹幕关卡不正确：" + index);
            Check(Object.FindObjectsOfType<AmbientProjectileEmitter>().Count(e => e.enabled) == emitters, "活动发射带数量不正确：" + index);
            for (int i = 0; i < 5; i++)
                if (Weather(i) != null) Check(Weather(i).gameObject.activeSelf == (i == index), "存在跨关发射组。");
        }

        private static Transform Weather(int index) => WeatherNames[index] == null ? null : Find("World/20_Levels 关卡玩法/" + LevelNames[index] + "/70_Areas 区域与弹幕/" + WeatherNames[index]);
        private static Transform Find(string path)
        {
            string[] parts = path.Split('/');
            var root = SceneManager.GetActiveScene().GetRootGameObjects().SingleOrDefault(g => g.name == parts[0]);
            var result = root == null ? null : root.transform.Find(string.Join("/", parts.Skip(1)));
            Check(result != null, "未找到场景对象：" + path);
            return result;
        }
        private static void SetArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        private static void Finish(bool passed)
        {
            SessionState.SetBool(Pending, false);
            SaveSession.FinishLaunch();
            EditorApplication.update -= Tick;
            if (SessionState.GetBool(Pending + ".Batch", false))
            {
                SessionState.SetBool(Pending + ".Batch", false);
                EditorApplication.Exit(passed ? 0 : 1);
            }
            else EditorApplication.ExitPlaymode();
        }
    }
}
