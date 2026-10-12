using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Perception.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只在隔离工程运行，不修改主场景和正式素材。验证状态而非依赖声卡听审。</summary>
    public static class AudioRuntimeChecks
    {
        private static int _assertions;

        [Serializable]
        private sealed class BatchResult
        {
            public bool success;
            public int assertions;
            public string error;
            public string timestamp;
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("批量音频检查仅供隔离工程使用。");
            _assertions = 0;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception) { FinishBatch(exception); }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            try
            {
                RunInPlayMode();
                FinishBatch(null);
            }
            catch (Exception exception)
            {
                FinishBatch(exception);
            }
        }

        private static void FinishBatch(Exception exception)
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            string resultPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "AudioRuntimeChecksResult.json"));
            var result = new BatchResult
            {
                success = exception == null, assertions = _assertions,
                error = exception?.ToString(), timestamp = DateTimeOffset.Now.ToString("o")
            };
            File.WriteAllText(resultPath, JsonUtility.ToJson(result, true), new UTF8Encoding(false));
            if (exception == null) Debug.Log("AUDIO_RUNTIME_CHECKS_PASS assertions=" + _assertions + " result=" + resultPath);
            else Debug.LogException(exception);
            EditorApplication.Exit(exception == null ? 0 : 1);
        }

        [MenuItem("Perception/检查/检查音频管理器状态（需 Play Mode）")]
        public static void RunInPlayMode()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("请先进入 Play Mode；检查只创建并销毁临时对象。");
            _assertions = 0;
            var wasPaused = AudioListener.pause;
            var root = new GameObject("Audio Runtime Check Temporary");
            root.SetActive(false);
            var sourceA = root.AddComponent<AudioSource>();
            var sourceB = root.AddComponent<AudioSource>();
            var clip = AudioClip.Create("Audio Runtime Check Silence", 48000, 1, 48000, false);
            var musicLibrary = ScriptableObject.CreateInstance<MusicLibrary>();
            var sfxLibrary = ScriptableObject.CreateInstance<SfxLibrary>();
            try
            {
                Set(musicLibrary, "_cues", new List<AudioCue>
                {
                    new AudioCue("music.once", clip), new AudioCue("music.loop", clip, true)
                });
                Set(sfxLibrary, "_cues", new List<AudioCue>
                {
                    new AudioCue("loop", clip, true),
                    new AudioCue("text", clip, false, 1f, 0f, 0f, 1f),
                    new AudioCue("critical", clip, true, 1f, 0f, 0f, 0f, 0),
                    new AudioCue("medium", clip, true, 1f, 0f, 0f, 0f, 64),
                    new AudioCue("low", clip, true, 1f, 0f, 0f, 0f, 200),
                    new AudioCue("urgent", clip, true, 1f, 0f, 0f, 0f, 0),
                    new AudioCue("ui", clip)
                });
                var music = root.AddComponent<MusicManager>();
                Set(music, "_library", musicLibrary);
                Set(music, "_primarySource", sourceA);
                Set(music, "_secondarySource", sourceB);
                var sfx = root.AddComponent<SfxManager>();
                Set(sfx, "_library", sfxLibrary);
                Set(sfx, "_maxVoices", 2);
                var ownerA = new GameObject("Audio Check Owner A");
                var ownerB = new GameObject("Audio Check Owner B");
                var ownerC = new GameObject("Audio Check Owner C");
                ownerA.transform.SetParent(root.transform);
                ownerB.transform.SetParent(root.transform);
                ownerC.transform.SetParent(root.transform);
                AudioListener.pause = false;
                root.SetActive(true);

                Check(!sfx.PlayOneShot("text", ownerA, false) && sfx.ActiveVoiceCount == 0, "关闭听觉的短音不分配声部");
                Check(sfx.PlayLoop("loop", ownerA), "开启第一个 owner 循环");
                Check(sfx.PlayLoop("loop", ownerA) && sfx.ActiveVoiceCount == 1, "重复请求同一 owner 与编号不会叠播");
                Check(sfx.PlayLoop("loop", ownerB) && sfx.ActiveVoiceCount == 2, "不同 owner 可独立循环");
                sfx.StopLoop("loop", ownerA);
                Check(sfx.ActiveVoiceCount == 1 && sfx.IsLoopPlaying("loop", ownerB), "只停止指定循环");
                Check(!sfx.PlayLoop("loop", ownerB, false) && sfx.ActiveVoiceCount == 0, "听觉关闭请求清理既有循环");
                Check(!sfx.PlayLoop("text", ownerA), "未勾循环的素材不能被 PlayLoop 强制循环");
                Check(sfx.PlayOneShot("text", ownerA) && !sfx.PlayOneShot("text", ownerA), "字音按 owner 与编号节流");
                sfx.StopOwner(ownerA);
                Check(sfx.ActiveVoiceCount == 0 && sfx.PlayOneShot("text", ownerA), "owner 清理同时清除重试节流记录");
                sfx.StopAll();

                Check(sfx.PlayLoop("critical", ownerA) && sfx.PlayLoop("medium", ownerB), "填满两个有界声部");
                Check(!sfx.PlayLoop("low", ownerC) && sfx.ActiveVoiceCount == 2, "低优先级不能挤掉重要声部");
                Check(sfx.PlayLoop("urgent", ownerC) && sfx.ActiveVoiceCount == 2, "高优先级进入时仍保持声部上限");
                Check(sfx.IsLoopPlaying("critical", ownerA) && !sfx.IsLoopPlaying("medium", ownerB), "只替换最低优先级的声音");
                sfx.StopOneShots();
                Check(sfx.ActiveVoiceCount == 2, "只清短音不会停止循环");
                sfx.StopAll();

                Check(music.Play("music.once", 0f) && !sourceA.loop, "未勾循环的音乐只播放一次");
                sourceA.time = 0.25f;
                Check(music.Play("music.once", 0f) && Mathf.Abs(sourceA.time - 0.25f) < 0.01f, "同编号请求不会重启音乐");
                Check(!music.Play("missing", 0f) && music.CurrentCueId == "music.once", "缺失素材不打断当前音乐");
                music.Volume = 0.6f;
                sfx.Volume = 0.3f;
                music.MixGain = 0.5f;
                Check(Mathf.Approximately(sourceA.volume, 0.3f) && Mathf.Approximately(music.Volume, 0.6f), "对话压低不覆盖用户音乐音量");
                Check(music.Play("music.loop", 0f) && sourceB.loop, "只有勾选循环的音乐启用循环");
                music.Muted = true;
                Check(sourceA.mute && sourceB.mute && !sfx.Muted, "音乐静音不影响音效静音");
                AudioListener.pause = true;
                Check(sfx.PlayOneShot("ui", ownerA, true, true), "暂停 UI 可明确请求忽略 Listener 暂停");
                AudioSource uiSource = null;
                foreach (var source in root.GetComponentsInChildren<AudioSource>())
                    if (source != sourceA && source != sourceB && source.clip == clip) uiSource = source;
                Check(uiSource != null && uiSource.ignoreListenerPause && Mathf.Approximately(uiSource.volume, 0.3f), "暂停 UI 使用独立音效音量");
                music.Stop(0f);
                sfx.StopAll();
                Check(music.CurrentCueId == null && !sourceA.isPlaying && !sourceB.isPlaying && sfx.ActiveVoiceCount == 0, "立即停止清理音乐与音效状态");
            }
            finally
            {
                AudioListener.pause = wasPaused;
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(musicLibrary);
                Object.DestroyImmediate(sfxLibrary);
                Object.DestroyImmediate(clip);
            }
        }

        private static void Set(Object target, string field, object value)
            => target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static void Check(bool passed, string description)
        {
            if (!passed) throw new Exception("音频状态检查失败：" + description);
            _assertions++;
        }
    }
}
