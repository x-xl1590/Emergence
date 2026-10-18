#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Audio;
using Perception.Senses;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>仅隔离 batch 工程运行空场景 Play 检查，不进入正式关卡或写游戏存档。</summary>
    public static class SenseAcquireAudioChecks
    {
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static string _output;
        private static double _started;
        private static bool _ran;
        private static readonly List<string> Results = new List<string>();
        [Serializable] private sealed class Report { public bool passed; public string error; public string[] checks; public bool gameScenesLoaded, saveApiUsed; }

        // 命令行：-executeMethod Perception.EditorTests.SenseAcquireAudioChecks.RunBatch
        // 加 -senseAudioChecksIsolated -senseAudioChecksOutput <报告目录>；普通编辑器拒绝执行。
        public static void RunBatch()
        {
            var args = Environment.GetCommandLineArgs();
            if (!Application.isBatchMode || !args.Contains("-senseAudioChecksIsolated"))
                throw new InvalidOperationException("获得音效 Play 检查只允许显式的隔离 batch 工程运行。");
            int index = Array.IndexOf(args, "-senseAudioChecksOutput");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("缺少隔离检查报告目录。");
            _output = Path.GetFullPath(args[index + 1]); Directory.CreateDirectory(_output);
            Results.Clear(); _ran = false; _started = EditorApplication.timeSinceStartup;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _started > 90) { Finish(new TimeoutException("隔离音效检查超时。")); return; }
            if (!EditorApplication.isPlaying || _ran) return;
            _ran = true;
            try { Run(); Finish(null); }
            catch (Exception error) { Finish(error); }
        }

        private static void Run()
        {
            float oldTime = Time.timeScale; bool oldPause = AudioListener.pause;
            var preferenceLoaded = typeof(AudioPreferences).GetField("_loaded", BindingFlags.NonPublic | BindingFlags.Static);
            var preferenceEffects = typeof(AudioPreferences).GetField("_effects", BindingFlags.NonPublic | BindingFlags.Static);
            object oldLoaded = preferenceLoaded.GetValue(null), oldEffects = preferenceEffects.GetValue(null);
            GameObject root = null; SfxLibrary library = null; Sprite sprite = null;
            try
            {
                Check(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().path.Contains("GameScenes"), "空隔离场景，未载入正式关卡");
                Time.timeScale = 0; AudioListener.pause = true;
                // 仅替换静态内存缓存；绝不调用会写 PlayerPrefs 的音量 Setter。
                preferenceLoaded.SetValue(null, true); preferenceEffects.SetValue(null, 1f);
                var charge = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SenseAcquire20261018/SenseAcquire_Charge.wav");
                var complete = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SenseAcquire20261018/SenseAcquire_Complete.wav");
                Check(charge != null && complete != null, "真实充能和完成 WAV 已导入");
                library = ScriptableObject.CreateInstance<SfxLibrary>();
                var cues = new List<AudioCue> { new AudioCue("SENSE_ACQUIRE_CHARGE", charge, false, .55f, priority: 32), new AudioCue("SENSE_ACQUIRE_COMPLETE", complete, false, .65f, priority: 24) };
                foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Smell, SenseKind.Touch })
                    cues.Add(new AudioCue("SENSE_UNLOCK_" + kind.ToString().ToUpperInvariant(), complete));
                cues.Add(new AudioCue("UI_SENSE_ON", complete));
                Set(library, "_cues", cues);
                root = new GameObject("Isolated Sense Acquire Audio Checks"); root.SetActive(false);
                var camera = Child(root, "Isolated Camera").AddComponent<Camera>(); camera.orthographic = true;
                camera.gameObject.AddComponent<AudioListener>();
                var sfx = Child(root, "SFX").AddComponent<SfxManager>(); Set(sfx, "_library", library);
                var senses = Child(root, "Sense State").AddComponent<SenseController>();
                var presenterObject = Child(root, "Unlock Presentation");
                var presentation = presenterObject.AddComponent<SenseUnlockPresentation>();
                var symbols = new SymbolStrokeReveal[4];
                sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), Vector2.one * .5f);
                for (int i = 0; i < symbols.Length; i++)
                { symbols[i] = Child(root, "Symbol " + i).AddComponent<SymbolStrokeReveal>(); symbols[i].Configure(sprite, null, null); }
                Set(presentation, "_viewCamera", camera); Set(presentation, "_symbols", symbols);
                Set(presentation, "_gameplayCanvases", new Canvas[0]); Set(presentation, "_gameplayOverlays", new Behaviour[0]);
                var labelObject = new GameObject("Test Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                labelObject.transform.SetParent(root.transform, false);
                var label = labelObject.GetComponent<TextMeshProUGUI>(); label.font = TMP_Settings.defaultFontAsset;
                var text = Child(root, "Test Text Presenter").AddComponent<ScreenTextPresenter>(); Set(text, "_label", label);
                text.ConfigureTiming(1, 1000, 1, 0); Set(presentation, "_textPresenter", text);
                var feedback = presenterObject.AddComponent<SenseUnlockAudioFeedback>(); Set(feedback, "_presentation", presentation); Set(feedback, "_sfx", sfx);
                var director = Child(root, "Original Director").AddComponent<GameplayAudioDirector>();
                Set(director, "_sfx", sfx); Set(director, "_senses", senses); Set(director, "_senseUnlockAudio", feedback);
                root.SetActive(true);
                int starts = 0, completes = 0;
                presentation.SymbolDrawingStarted += (i, duration) => { starts++; Check(Mathf.Abs(duration - 2.8f) < .001f, "事件报告真实 2.8 秒绘制时长"); };
                presentation.SymbolDrawingCompleted += i => completes++;
                for (int i = 0; i < 4; i++)
                {
                    starts = completes = 0; presentation.Cancel(); sfx.StopAll();
                    Check(presentation.Play(i, new[] { "test message" }), "感官 " + i + " 正向开始");
                    Advance(presentation, 0);
                    Check(presentation.CurrentStep == SenseUnlockPresentation.Step.Text && text.HasPendingMessages && starts == 0 && sfx.ActiveVoiceCount == 0,
                        "感官 " + i + " 文字阶段不提前充能");
                    Advance(presentation, 1);
                    Check(starts == 0 && sfx.ActiveVoiceCount == 0, "文字未结束仍保持静默");
                    text.Clear(); Advance(presentation, 0);
                    Check(starts == 1 && completes == 0 && feedback.ChargeRequestSucceeded && feedback.CurrentSenseIndex == i,
                        "符号实际开始时只请求一次充能");
                    Check(!senses.IsEnabled(SenseKind.Hearing) && sfx.GetComponentsInChildren<AudioSource>().Any(a => a.clip == charge && a.ignoreListenerPause && !a.loop && a.spatialBlend == 0),
                        "世界暂停且无听觉时仍请求非空间充能，源忽略 Listener 暂停");
                    Advance(presentation, 2.79f); Check(completes == 0 && CueCount(sfx, "SENSE_ACQUIRE_COMPLETE") == 0, "2.8 秒边界前不播放完成音");
                    Advance(presentation, 2.801f);
                    Check(completes == 1 && feedback.CompletionRequestSucceeded && CueCount(sfx, "SENSE_ACQUIRE_CHARGE") == 0 && CueCount(sfx, "SENSE_ACQUIRE_COMPLETE") == 1,
                        "符号刚好画完时停止充能并叮一次");
                    Advance(presentation, 3.2f); Advance(presentation, 3.8f);
                    Check(completes == 1 && starts == 1, "停留与淡出不会重复叮");
                    presentation.Cancel(); Check(sfx.ActiveVoiceCount == 0, "取消会清理该演出声部");
                }

                presentation.Play(1); Advance(presentation, 0); Advance(presentation, 0);
                Check(feedback.ChargeRequestSucceeded, "禁用清理测试已经开始充能");
                feedback.enabled = false; Check(sfx.ActiveVoiceCount == 0, "禁用反馈立即停声并退订");
                feedback.enabled = true; presentation.Cancel(); StartSymbol(presentation, 1);
                presentation.enabled = false; Check(sfx.ActiveVoiceCount == 0 && !presentation.IsPlaying, "禁用演出也会通过取消完成清理声音");
                presentation.enabled = true; starts = completes = 0;
                Check(presentation.PlayReverse(2), "结局倒放成功启动"); Advance(presentation, 3f); Advance(presentation, 7f);
                Check(starts == 0 && completes == 0 && sfx.ActiveVoiceCount == 0, "结局倒放不充能、不叮");
                presentation.Evaluate(0, 3f); presentation.Evaluate(3, 5f);
                Check(starts == 0 && completes == 0 && sfx.ActiveVoiceCount == 0, "静态 Evaluate 预览不发声");

                Set(sfx, "_muted", true); StartSymbol(presentation, 1);
                Check(feedback.ChargeRequestSucceeded && sfx.GetComponentsInChildren<AudioSource>().Where(a => a.clip != null).All(a => a.mute), "仍服从音效管理器静音");
                presentation.Cancel(); Set(sfx, "_muted", false); preferenceEffects.SetValue(null, 0f); StartSymbol(presentation, 1);
                Check(feedback.ChargeRequestSucceeded && sfx.GetComponentsInChildren<AudioSource>().Where(a => a.clip != null).All(a => a.volume == 0), "仍服从用户音效音量为零");
                presentation.Cancel(); preferenceEffects.SetValue(null, 1f);

                // 实际 SenseController 事件验证原 Director 只跳过本次已接管的目标获得音。
                senses.RestoreUnlocked(SenseKind.Hearing); senses.TrySetEnabled(SenseKind.Hearing, true); sfx.StopAll();
                StartSymbol(presentation, 0); Advance(presentation, 2.801f);
                senses.Unlock(SenseKind.Touch); senses.TrySetEnabled(SenseKind.Touch, true);
                Check(CueCount(sfx, "SENSE_UNLOCK_TOUCH") == 1, "其他感官仍保留原获得音，不能被本次视觉演出吞掉");
                senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
                Check(CueCount(sfx, "SENSE_UNLOCK_VISION") == 0, "只消费本次已接管视觉获得音，避免结尾再次叮");
                presentation.Cancel(); senses.RestoreUnlocked(SenseKind.Hearing); senses.TrySetEnabled(SenseKind.Hearing, true); sfx.StopAll();
                StartSymbol(presentation, 0); Advance(presentation, 2.801f); Advance(presentation, 5f); Advance(presentation, 2.9f);
                Check(!presentation.IsPlaying && presentation.FinishedNormally, "隔离的自然结束已到达原 Completed 边界");
                senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
                Check(CueCount(sfx, "SENSE_UNLOCK_VISION") == 0, "自然完成后提交也只消费本次目标获得音");
                presentation.Cancel(); senses.RestoreUnlocked(SenseKind.Hearing); senses.TrySetEnabled(SenseKind.Hearing, true); sfx.StopAll();
                StartSymbol(presentation, 0); presentation.Cancel();
                senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
                Check(CueCount(sfx, "SENSE_UNLOCK_VISION") == 1, "取消后不再吞掉后续独立获得音");
                presentation.Cancel(); sfx.StopAll();
                Set(feedback, "_chargeCue", "MISSING_TEST_CHARGE"); Set(feedback, "_completeCue", "MISSING_TEST_COMPLETE");
                senses.RestoreUnlocked(SenseKind.Hearing); senses.TrySetEnabled(SenseKind.Hearing, true); sfx.StopAll();
                StartSymbol(presentation, 0); Advance(presentation, 2.801f);
                Check(!feedback.HandledCurrentAcquisition, "配置缺失不会虚报音效接管成功");
                senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
                Check(CueCount(sfx, "SENSE_UNLOCK_VISION") == 1, "配置缺失保留 Director 原获得音回退");
                Check(Time.timeScale == 0 && AudioListener.pause, "音效反馈不改变外部暂停状态");
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                if (library != null) Object.DestroyImmediate(library);
                if (sprite != null) Object.DestroyImmediate(sprite);
                Time.timeScale = oldTime; AudioListener.pause = oldPause;
                preferenceLoaded.SetValue(null, oldLoaded); preferenceEffects.SetValue(null, oldEffects);
            }
        }

        private static void StartSymbol(SenseUnlockPresentation presentation, int index)
        { Check(presentation.Play(index), "重新开始符号测试"); Advance(presentation, 0); Advance(presentation, 0); }
        private static void Advance(SenseUnlockPresentation presentation, float elapsed)
        {
            // Play 模式中精确覆盖边界，不靠机器帧率猜测；不修改生产的计时 API。
            Set(presentation, "_elapsed", elapsed - Time.unscaledDeltaTime);
            typeof(SenseUnlockPresentation).GetMethod("Update", Private).Invoke(presentation, null);
        }
        private static GameObject Child(GameObject parent, string name)
        { var child = new GameObject(name); child.transform.SetParent(parent.transform, false); return child; }
        private static void Set(object target, string field, object value)
        { var info = target.GetType().GetField(field, Private); if (info == null) throw new MissingFieldException(target.GetType().Name, field); info.SetValue(target, value); }
        private static int CueCount(SfxManager sfx, string cue)
        {
            int count = 0; var voices = (IEnumerable)typeof(SfxManager).GetField("_voices", Private).GetValue(sfx);
            foreach (object voice in voices) if ((voice.GetType().GetField("Cue").GetValue(voice) as AudioCue)?.Id == cue) count++;
            return count;
        }
        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); Results.Add(message); }
        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            if (error != null) Debug.LogException(error);
            var report = new Report { passed = error == null, error = error?.ToString(), checks = Results.ToArray(), gameScenesLoaded = false, saveApiUsed = false };
            File.WriteAllText(Path.Combine(_output, "play-checks.json"), JsonUtility.ToJson(report, true));
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
#endif
