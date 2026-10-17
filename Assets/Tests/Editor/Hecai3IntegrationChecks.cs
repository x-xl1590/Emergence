using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Audio;
using Perception.Level01;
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
    /// <summary>按需检查本轮表现接入；不自动修改场景，不写存档。</summary>
    [InitializeOnLoad]
    public static class Hecai3IntegrationChecks
    {
        private const string Report = "Logs/Hecai3Integration";
        private const string Pending = "Perception.Hecai3IntegrationChecks";
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly List<string> Results = new List<string>();

        static Hecai3IntegrationChecks() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            string request = Report + "/request.txt";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            string command;
            // 外部工具可能还在写入请求；等待下一帧，不能把短暂文件占用写成 Console 异常。
            try
            {
                command = File.ReadAllText(request).Trim();
                if (string.IsNullOrEmpty(command)) return;
                File.Delete(request);
            }
            catch (IOException) { return; }
            try
            {
                if (command == "reload-verify") ReloadAndVerify();
                else if (command == "runtime") Run();
                else throw new ArgumentException("未知检查命令：" + command);
            }
            catch (Exception ex) { File.WriteAllText(Report + "/failure.txt", ex.ToString()); Debug.LogException(ex); }
        }

        private static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static T[] All<T>() where T : Component => All<T>(SceneManager.GetActiveScene());
        private static void Check(bool success, string message)
        {
            if (!success) throw new Exception(message);
            Results.Add("PASS " + message);
        }
        private static void RequireCleanScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("场景有未保存修改，停止重新加载：" + SceneManager.GetSceneAt(i).path);
        }

        [MenuItem("Perception/检查/hecai3 接入引用（重新读取已保存场景）")]
        public static void ReloadAndVerify()
        {
            RequireCleanScenes();
            Results.Clear();
            Directory.CreateDirectory(Report);
            var game = EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity", OpenSceneMode.Single);
            foreach (var path in new[] { "Assets/Scenes/GameScenes.unity", "Assets/Scenes/Start Scene.unity", "Assets/Scenes/EndingScene.unity" })
            {
                var scene = path == game.path ? game : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    Check(All<Transform>(scene).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0), path + " 无丢失脚本");
                    Check(All<TMP_Text>(scene).All(t => t.font == null || !AssetDatabase.GetAssetPath(t.font).Contains("LXGW")), path + " 未换成对方圆体");
                    foreach (var component in All<MonoBehaviour>(scene).Where(c => c != null &&
                        (c is RegionalVisionMask || c is Level01VisionCgSequence || c is SingingNpcPromptView || c.GetType().Namespace == "Perception.Audio")))
                    {
                        var property = new SerializedObject(component).GetIterator();
                        while (property.NextVisible(true))
                            if (property.propertyType == SerializedPropertyType.ObjectReference)
                                Check(property.objectReferenceValue != null || property.objectReferenceInstanceIDValue == 0,
                                    component.GetType().Name + "." + property.propertyPath + " 无失效引用");
                    }
                    if (path.EndsWith("EndingScene.unity"))
                        Check(All<EndingAudioDirector>(scene).Length == 1, "独立结局音频已接线");
                }
                finally { if (scene != game) EditorSceneManager.CloseScene(scene, true); }
            }
            SceneManager.SetActiveScene(game);
            var mask = All<RegionalVisionMask>().Single();
            Check(mask.name == "L04_浅色地面", "遮罩只挂第四关地面");
            Check(mask.Contains(new Vector3(142.8f, -2.5f)) && mask.Contains(new Vector3(134.2f, 8.93f)), "第四关入口与截图区域包含在遮罩范围");
            Check(!mask.Contains(new Vector3(69.48f, 55f)) && !mask.Contains(new Vector3(192.13f, -1.42f)) && !mask.Contains(new Vector3(-1.87f, -7.92f)), "一三五关不受遮罩影响");
            var cg = All<Level01VisionCgSequence>().Single();
            foreach (string field in new[] { "_image", "_group", "_text", "_material" }) Check(Get(cg, field) != null, "视觉 CG 必填引用 " + field);
            Check(Get(All<SenseUnlockPresentation>().Single(), "_visionCg") == cg, "视觉 CG 接入原感官演出");
            Check(((Material)Get(cg, "_material")).shader.isSupported, "视觉 CG Shader 支持当前渲染设备");
            var music = AssetDatabase.LoadAssetAtPath<MusicLibrary>("Assets/Audio/Libraries/MusicLibrary.asset");
            var sfx = AssetDatabase.LoadAssetAtPath<SfxLibrary>("Assets/Audio/Libraries/SfxLibrary.asset");
            Check(music.Cues.All(c => c != null && c.Clip != null), "音乐库素材完整");
            Check(sfx.Cues.All(c => c != null && c.Clip != null), "音效库素材完整");
            Check(music.Cues.Select(c => c.Id).Distinct().Count() == music.Cues.Count && sfx.Cues.Select(c => c.Id).Distinct().Count() == sfx.Cues.Count, "两库 ID 无重复");
            Check(sfx.Resolve("DEATH_FRACTURE_SHORT") != null && !sfx.Resolve("DEATH_FRACTURE_SHORT").Loop && music.Resolve("NEW_DEATH_BGM") == null, "死亡采用短碎裂且无死亡 BGM");
            File.WriteAllLines(Report + "/references.txt", Results);
            Debug.Log("HECAI3_REFERENCES_PASS " + Results.Count);
        }

        [MenuItem("Perception/检查/hecai3 演出与区域边界（Play）")]
        public static void Run()
        {
            RequireCleanScenes();
            if (SceneManager.GetActiveScene().path != "Assets/Scenes/GameScenes.unity") throw new InvalidOperationException("请先打开 GameScenes。");
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            Results.Clear();
            foreach (var save in All<GameSaveController>()) save.enabled = false;
            Set(All<LevelFlow>().Single(), "_skipOpening", true);
            All<OpeningPrelude>().Single().enabled = false;
            All<SenseUnlockPresentation>().Single().StartCoroutine(Guard(RuntimeChecks()));
        }

        private static IEnumerator Guard(IEnumerator checks)
        {
            Exception failure = null;
            while (true)
            {
                bool more;
                try { more = checks.MoveNext(); }
                catch (Exception ex) { failure = ex; break; }
                if (!more) break;
                yield return checks.Current;
            }
            SessionState.SetBool(Pending, false);
            var presentation = All<SenseUnlockPresentation>().SingleOrDefault();
            if (presentation != null) presentation.Cancel();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (failure != null) Results.Add("FAIL " + failure);
            File.WriteAllLines(Report + "/runtime.txt", Results);
            if (failure == null) Debug.Log("HECAI3_RUNTIME_PASS " + Results.Count); else Debug.LogException(failure);
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator RuntimeChecks()
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (All<LevelFlow>().Single().CurrentPhase != LevelFlow.Phase.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            Check(All<LevelFlow>().Single().CurrentPhase == LevelFlow.Phase.Playing, "进入原游玩流程");
            var player = All<PlayerController>().Single();
            player.GetComponent<PlayerInputReader>().enabled = false;
            player.GetComponent<ActorMotor2D>().Stop();
            var body = player.GetComponent<Rigidbody2D>();
            body.simulated = false;
            var senses = player.GetComponent<SenseController>();
            var mask = All<RegionalVisionMask>().Single();
            // 测试直接搬动运行实例，镜头也直接对齐；实际游戏传送仍走原 PlayerRespawn。
            var camera = Camera.main;
            camera.GetComponent<PlayerCameraFollow>().enabled = false;
            camera.transform.position = new Vector3(142.8f, -2.5f, -10f);
            camera.orthographicSize = 4.5f;
            senses.RestoreUnlocked(SenseKind.None);
            player.transform.position = new Vector3(142.8f, -2.5f, 0f);
            yield return new WaitForEndOfFrame();
            Check(!mask.IsDark && !senses.TrySetEnabled(SenseKind.Vision, true), "未解锁视觉不启用区域遮罩");
            senses.Unlock(SenseKind.Vision);
            senses.TrySetEnabled(SenseKind.Vision, true);
            yield return new WaitForEndOfFrame();
            Check(mask.IsDark, "第四关开视觉启用局部视野");
            ScreenCapture.CaptureScreenshot(Report + "/l04-mask.png");
            yield return new WaitForEndOfFrame();
            for (int i = 0; i < 3; i++)
            {
                senses.TrySetEnabled(SenseKind.Vision, false); yield return new WaitForEndOfFrame();
                Check(!mask.IsDark, "关视觉释放遮罩 " + i);
                senses.TrySetEnabled(SenseKind.Vision, true); yield return new WaitForEndOfFrame();
                Check(mask.IsDark, "重新开视觉恢复遮罩 " + i);
            }
            player.transform.position = new Vector3(69.48f, 55f, 0f);
            yield return new WaitForEndOfFrame();
            Check(!mask.IsDark, "传送离开第四关后立即释放遮罩");
            player.transform.position = new Vector3(1000f, 1000f, 0f);
            var health = player.GetComponent<Health>(); health.Revive(0f);
            senses.RestoreUnlocked(SenseKind.None);
            var presentation = All<SenseUnlockPresentation>().Single();
            var cg = All<Level01VisionCgSequence>().Single();
            foreach (string field in new[] { "_backdropFadeIn", "_drawDuration", "_holdDuration", "_fadeDuration" }) Set(presentation, field, .05f);
            foreach (string field in new[] { "_portraitFadeIn", "_handsFadeIn", "_handsHold", "_handsLightDuration", "_gardenRevealDuration" }) Set(cg, field, .08f);
            ((ScreenTextPresenter)Get(cg, "_text")).ConfigureTiming(250f, .05f, .05f, .05f);
            var flow = player.GetComponent<SenseUnlockFlow>();
            var pickup = All<SensePickup>().First(p => p.Sense == SenseKind.Vision);
            var canvases = (Canvas[])Get(presentation, "_gameplayCanvases");
            var states = canvases.Select(c => c.enabled).ToArray();
            Vector3 scale = player.transform.localScale;
            Check(flow.TryBegin(pickup, SenseKind.Vision, true), "真实解锁流程接受视觉 CG");
            Check(Time.timeScale == 0f && AudioListener.pause && !senses.IsUnlocked(SenseKind.Vision), "CG 前暂停且尚未提交视觉");
            bool sawCg = false, sawHands = false, capturedPortrait = false, capturedHands = false;
            deadline = Time.realtimeSinceStartup + 10f;
            while (flow.IsPresenting && Time.realtimeSinceStartup < deadline)
            {
                if (presentation.CurrentStep == SenseUnlockPresentation.Step.VisionCg)
                {
                    sawCg = true;
                    Check(Time.timeScale == 0f && canvases.All(c => !c.enabled), "CG 阶段保留世界暂停与 HUD 隐藏");
                    if (!capturedPortrait && cg.CurrentStage == Level01VisionCgSequence.Stage.BurstText)
                    {
                        capturedPortrait = true;
                        ScreenCapture.CaptureScreenshot(Report + "/vision-cg-portrait.png");
                    }
                    if (!capturedHands && cg.CurrentStage == Level01VisionCgSequence.Stage.HandsLight)
                    {
                        capturedHands = true;
                        ScreenCapture.CaptureScreenshot(Report + "/vision-cg-hands.png");
                    }
                    if (cg.CurrentStage == Level01VisionCgSequence.Stage.HandsLight) sawHands = true;
                }
                yield return null;
            }
            Check(sawCg && sawHands && !flow.IsPresenting && presentation.FinishedNormally, "CG 完整走过人物、双手及庭院揭幕");
            Check(senses.Enabled == SenseKind.Vision && Time.timeScale == 1f && !AudioListener.pause, "只开启视觉并恢复世界");
            Check(canvases.Select(c => c.enabled).SequenceEqual(states) && player.transform.localScale == scale, "HUD 与玩家尺度恢复");
            Check(flow.TryBegin(pickup, SenseKind.Vision, true) && !flow.IsPresenting, "已获得视觉不会重播 CG");
            senses.RestoreUnlocked(SenseKind.None);
            Check(flow.TryBegin(pickup, SenseKind.Vision, true), "取消测试开始");
            presentation.Cancel(); yield return null;
            Check(!flow.IsPresenting && !senses.IsUnlocked(SenseKind.Vision) && Time.timeScale == 1f && !AudioListener.pause, "提交前取消不解锁且恢复暂停");
            var dialogue = All<DialogueFlow>().Single();
            var view = All<NpcDialogueView>().Single();
            // 对话入口要求玩家输入组件启用；此前只为自动测试位移临时关闭。
            player.GetComponent<PlayerInputReader>().enabled = true;
            var npc = All<SingingNpc>().First(n => n.isActiveAndEnabled);
            Check(dialogue.TryBeginNpc(npc), "换皮后的对话仍能通过原流程开启");
            view.CompleteLine();
            yield return new WaitForEndOfFrame();
            Check(view.IsVisible && Time.timeScale == 0f && dialogue.CurrentLineText == SingingNpc.UnheardDialogue,
                "未开听觉保留省略号及对话暂停规则");
            dialogue.Cancel();
            senses.Unlock(SenseKind.Hearing); senses.TrySetEnabled(SenseKind.Hearing, true);
            Check(dialogue.TryBeginNpc(npc), "开听觉读取原 NPC 台词");
            view.CompleteLine();
            float showUntil = Time.realtimeSinceStartup + .3f;
            while (Time.realtimeSinceStartup < showUntil) yield return null;
            var label = (TMP_Text)Get(view, "_line");
            label.ForceMeshUpdate();
            Check(view.IsVisible && label.text == dialogue.CurrentLineText && !label.isTextOverflowing,
                "PNG 面板显示原台词且正文无溢出");
            ScreenCapture.CaptureScreenshot(Report + "/npc-dialogue.png");
            yield return new WaitForEndOfFrame();
            dialogue.Cancel();
            Check(Time.timeScale == 1f && !AudioListener.pause, "关闭对话恢复原暂停状态");
            var director = All<GameplayAudioDirector>().Single();
            var music = All<MusicManager>().Single();
            var sfx = All<SfxManager>().Single();
            senses.Unlock(SenseKind.Hearing); senses.TrySetEnabled(SenseKind.Hearing, true);
            yield return null;
            typeof(GameplayAudioDirector).GetMethod("OnDied", Private).Invoke(director, null);
            Check(music.CurrentCueId == null, "死亡音频分支立即停止音乐");
            var voices = ((IEnumerable)Get(sfx, "_voices")).Cast<object>().ToArray();
            Check(voices.Count(v => (v.GetType().GetField("Cue").GetValue(v) as AudioCue)?.Id == "DEATH_FRACTURE_SHORT") == 1, "死亡仅触发一个短碎裂声部");
        }
    }
}
