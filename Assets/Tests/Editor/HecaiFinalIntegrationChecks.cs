using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.AI;
using Perception.Ending;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在隔离工程检查接入后的真实场景接线与字幕计时，不保存场景或玩家存档。</summary>
    public static class HecaiFinalIntegrationChecks
    {
        private static readonly List<string> Results = new List<string>();
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void RunOpeningTextBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许在隔离工程验证开场文字。");
            int exit = 0;
            Results.Clear();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                CheckTextClock();
            }
            catch (Exception error) { exit = 1; Results.Add(error.ToString()); Debug.LogException(error); }
            Directory.CreateDirectory("Logs/OpeningTypewriter");
            File.WriteAllLines("Logs/OpeningTypewriter/results.txt", Results);
            Debug.Log(exit == 0 ? "OPENING_TYPEWRITER_PASS" : "OPENING_TYPEWRITER_FAIL");
            EditorApplication.Exit(exit);
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许在隔离工程运行接入检查。");
            int exit = 0;
            try
            {
                foreach (var path in new[] { "Assets/Scenes/Start Scene.unity", "Assets/Scenes/GameScenes.unity", "Assets/Scenes/EndingScene.unity" })
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var nodes = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
                    int missing = nodes.Sum(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject));
                    Check(missing == 0, path + " 没有丢失脚本");
                    var identities = Find<SaveIdentity>(scene);
                    Check(identities.All(item => !string.IsNullOrWhiteSpace(item.Id)) && identities.Select(item => item.Id).Distinct().Count() == identities.Length,
                        path + " 存档身份非空且唯一");
                    if (path.EndsWith("GameScenes.unity")) CheckGameScene(scene);
                    if (path.EndsWith("EndingScene.unity"))
                    {
                        var view = Find<EndingView>(scene).Single();
                        Check(Ref(view, "_goodEndingCgPrefab") != null && Ref(view, "_badEndingCgPrefab") != null, "新版好/坏结局CG已绑定");
                        Check(Find<MobileControlsView>(scene).Length == 1, "结局手机操作层已接入");
                    }
                }
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                CheckTextClock();
                CheckDamageSources();
            }
            catch (Exception error) { exit = 1; Results.Add(error.ToString()); Debug.LogException(error); }
            Directory.CreateDirectory("Logs/HecaiFinalIntegration");
            File.WriteAllLines("Logs/HecaiFinalIntegration/checks.txt", Results);
            Debug.Log(exit == 0 ? "HECAI_FINAL_INTEGRATION_PASS " + Results.Count : "HECAI_FINAL_INTEGRATION_FAIL");
            EditorApplication.Exit(exit);
        }

        private static T[] Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static Object Ref(Object owner, string field) => new SerializedObject(owner).FindProperty(field).objectReferenceValue;

        private static void CheckGameScene(Scene scene)
        {
            var player = Find<PlayerController>(scene).Single();
            var sensor = player.GetComponent<VisionSensor>();
            Check(Ref(sensor, "_viewCamera") == Find<Camera>(scene).Single(camera => camera.CompareTag("MainCamera")), "视觉按主摄像机画面判定");
            var attacks = Find<ContactAttack>(scene);
            int tangibleTraps = attacks.Count(attack => !new SerializedObject(attack).FindProperty("_requiresVision").boolValue);
            // 原场景除八个陷阱外，门洞 Blocker 也使用无视觉接触攻击；两者都保持本地配置。
            Check(tangibleTraps == 9 && attacks.Count(attack => attack.name == "Blocker" &&
                !new SerializedObject(attack).FindProperty("_requiresVision").boolValue) == 1,
                "八个原固定陷阱及既有门洞Blocker保留无视觉实体伤害（当前" + tangibleTraps + "）");
            Check(attacks.Length > tangibleTraps, "普通和巡逻注视者保留视觉碰撞许可");
            var stone = Find<DarknessWatcher>(scene);
            Check(stone.Length == 2 && stone.All(item => Ref(item, "_observer") == sensor), "两个石天使读取同一玩家视觉");
            var prelude = Find<OpeningPrelude>(scene).Single();
            var data = new SerializedObject(prelude);
            Check(Mathf.Approximately(data.FindProperty("_senseHintSeconds").floatValue, 6f), "每条感官教学上限六秒");
            foreach (var field in new[] { "_visionOffHint", "_visionOnHint", "_hearingOffHint", "_hearingOnHint", "_touchOffHint", "_touchOnHint", "_smellOffHint", "_smellOnHint" })
                Check(!string.IsNullOrWhiteSpace(data.FindProperty(field).stringValue), "教学文案已绑定 " + field);
            Check(prelude.isActiveAndEnabled && prelude.transform.root.gameObject.activeSelf, "前置字幕所在UI根启用");
            var respawn = Find<PlayerRespawn>(scene).Single();
            var entrance = Find<EndingEntrance>(scene).Single();
            Check(Ref(entrance, "_respawn") == respawn && Ref(entrance, "_requiredCharge") != null, "结局入口绑定实际Level Flow及双板装置");
            var gate = Find<LevelProjectileActivation>(scene).Single();
            Check(gate.enabled, "重生点控制弹幕的组件保留启用");
            Check(Find<MobileControlsView>(scene).Length == 1, "主场景手机操作层已接入");
            Check(Mathf.Approximately(player.SprintMultiplier, 1.6f), "新版疾跑倍率为1.6");
        }

        private static void CheckTextClock()
        {
            var node = new GameObject("字幕计时验证", typeof(RectTransform), typeof(Canvas));
            node.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            node.SetActive(false);
            var text = node.AddComponent<ScreenTextPresenter>();
            var label = new GameObject("字幕", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(node.transform, false);
            label.rectTransform.sizeDelta = new Vector2(800f, 200f);
            label.font = TMP_Settings.defaultFontAsset;
            Set(text, "_label", label); node.SetActive(true);
            var update = typeof(ScreenTextPresenter).GetMethod("Update", Private);
            Check(text.Show("A readable sentence"), "实际字幕可以起播");
            Check(label.textInfo.characterCount > 0, "真实Canvas中的TMP成功生成字符");
            Check(label.maxVisibleCharacters == label.textInfo.characterCount, "新版默认整句显示保留");
            Check((double)Get(text, "_lastUpdateTime") > Time.realtimeSinceStartupAsDouble - .1, "每句从真实提交时刻计时");
            Set(text, "_lastUpdateTime", Time.realtimeSinceStartupAsDouble - 10d);
            update.Invoke(text, null);
            Check((float)Get(text, "_elapsed") <= .101f && text.IsShowing, "十秒卡顿单帧最多推进0.1秒，不吞整句");
            text.Clear(); Set(text, "_revealWholeMessage", false); text.Show("Type this sentence");
            Set(text, "_lastUpdateTime", Time.realtimeSinceStartupAsDouble - 10d); update.Invoke(text, null);
            Check(label.maxVisibleCharacters < label.textInfo.characterCount, "可选逐字模式同样受卡顿保护");
            text.Clear(); text.ConfigureWholeLineFade(.65f, 4f, .7f, .4f); text.Show("Fox verse");
            Set(text, "_lastUpdateTime", Time.realtimeSinceStartupAsDouble - 10d); update.Invoke(text, null);
            Check(text.IsShowing && label.alpha < 1f, "狐狸整句淡入也保留防跳帧保护");
            text.Clear(); text.ConfigureTiming(12f, 3f, .8f, .8f); Set(text, "_revealWholeMessage", true);
            int characters = 0;
            text.CharacterRevealed += (_, __) => characters++;
            text.Show("Ordinary first");
            text.ShowTypewriter("Opening queued text");
            text.Show("Ordinary after opening");
            // 推进当前句至结束，验证队列能同时记住不同来源的出现方式。
            Set(text, "_elapsed", 100f); update.Invoke(text, null);
            Set(text, "_gapRemaining", 0f); update.Invoke(text, null);
            Check(label.text == "Opening queued text" && label.maxVisibleCharacters == 0, "开场排队字幕从零字开始");
            Set(text, "_lastUpdateTime", Time.realtimeSinceStartupAsDouble - 10d); update.Invoke(text, null);
            Check(label.maxVisibleCharacters > 0 && label.maxVisibleCharacters < label.textInfo.characterCount && characters > 0,
                "开场逐字推进并发送字符事件，卡顿仍不会吞字");
            Set(text, "_elapsed", 100f); update.Invoke(text, null);
            Set(text, "_gapRemaining", 0f); update.Invoke(text, null);
            Check(label.text == "Ordinary after opening" && label.maxVisibleCharacters == label.textInfo.characterCount,
                "开场结束后普通字幕仍按原整句模式播放");
            text.Clear(); text.ConfigureWholeLineFade(.65f, 4f, .7f, .4f);
            text.ShowTypewriter("Opening override");
            Check(label.maxVisibleCharacters == 0 && label.alpha == 1f, "开场逐字模式独立覆盖淡入模式");
            text.Clear(); text.Show("Fox remains unchanged");
            Check(label.alpha == 0f && label.maxVisibleCharacters == label.textInfo.characterCount,
                "逐字播放不改写其它剧情的淡入配置");
            Object.DestroyImmediate(node);
        }

        private static void CheckDamageSources()
        {
            var node = new GameObject("死因兼容验证");
            node.SetActive(false);
            var health = node.AddComponent<Health>();
            var attack = node.AddComponent<ContactAttack>();
            node.SetActive(true);
            Set(attack, "_damageSource", Health.DamageSource.SnowGuard);
            typeof(ContactAttack).GetMethod("ApplyDamage", Private).Invoke(attack, new object[] { health });
            Check(health.IsDead && health.LastDamageSource == Health.DamageSource.SnowGuard, "本地接触攻击保留新版雪鸮死因");
            Object.DestroyImmediate(node);
        }

        private static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        private static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
            Results.Add("PASS " + message);
        }
    }
}
