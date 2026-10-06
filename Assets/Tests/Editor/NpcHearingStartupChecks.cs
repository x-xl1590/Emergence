using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>使用主场景实际歌声素材检查首次听觉，不依赖交谈来启动音频。</summary>
    public static class NpcHearingStartupChecks
    {
        private static double _started;
        private static int _stage;
        private static float _until;
        private static SingingNpc _npc;
        private static AudioClip _clip;
        private static bool _firstPlayed;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程批处理使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("NPC 首次听觉检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var player = Object.FindObjectOfType<PlayerController>();
                var senses = player.GetComponent<SenseController>();
                switch (_stage)
                {
                    case 0:
                        AudioListener.volume = 0f;
                        player.GetComponent<PlayerInputReader>().enabled = false;
                        var npcs = Object.FindObjectsOfType<SingingNpc>();
                        Check(npcs.Length > 0, "主场景有歌唱 NPC");
                        _npc = npcs[0];
                        for (int i = 0; i < npcs.Length; i++) npcs[i].transform.position = new Vector3(1100 + i * 20, 1000);
                        _npc.transform.position = new Vector3(1001, 1000);
                        var body = player.GetComponent<Rigidbody2D>();
                        body.position = new Vector2(1000, 1000);
                        body.transform.position = new Vector3(1000, 1000);
                        Physics2D.SyncTransforms();
                        var song = _npc.GetComponent<SoundEmitter>();
                        _clip = (AudioClip)new SerializedObject(song).FindProperty("_clip").objectReferenceValue;
                        Check(_clip != null, "NPC 已配置真实素材");
                        Debug.Log("NPC_STARTUP_BEFORE：loop=" + song.IsLooping + " load=" + _clip.loadState + " length=" + _clip.length + " field=" + Object.FindObjectOfType<SoundField>().Events.Count);
                        senses.Unlock(SenseKind.Hearing);
                        senses.TrySetEnabled(SenseKind.Hearing, true);
                        _until = Time.time + 0.5f;
                        _stage++;
                        break;
                    case 1:
                        if (Time.time < _until) return;
                        _firstPlayed = IsPlaying(player);
                        Debug.Log("NPC_FIRST_HEARING：playing=" + _firstPlayed + " load=" + _clip.loadState + " length=" + _clip.length);
                        _npc.BeginConversation();
                        player.GetComponent<HearingPresenter>().SendMessage("LateUpdate");
                        Check(!IsPlaying(player), "交谈时停止歌声");
                        _npc.EndConversation();
                        _until = Time.time + 0.3f;
                        _stage++;
                        break;
                    case 2:
                        if (Time.time < _until) return;
                        Debug.Log("NPC_AFTER_TALK：playing=" + IsPlaying(player) + " load=" + _clip.loadState);
                        Check(_firstPlayed, "第一次开启听觉必须播放，不应依赖交谈");
                        Check(IsPlaying(player), "交谈结束恢复声音");
                        senses.TrySetEnabled(SenseKind.Hearing, false);
                        Check(!IsPlaying(player), "关闭听觉立即静音");
                        senses.TrySetEnabled(SenseKind.Hearing, true);
                        _until = Time.time + 0.2f;
                        _stage++;
                        break;
                    case 3:
                        if (Time.time < _until) return;
                        Check(IsPlaying(player), "再次开启听觉可以播放");
                        // 确定性重现 NPC 先启用、声场随后启用的生命周期顺序。
                        var field = Object.FindObjectOfType<SoundField>();
                        _npc.gameObject.SetActive(false);
                        field.enabled = false;
                        _npc.gameObject.SetActive(true);
                        field.enabled = true;
                        _until = Time.time + 0.2f;
                        _stage++;
                        break;
                    case 4:
                        if (Time.time < _until) return;
                        var delayedSong = _npc.GetComponent<SoundEmitter>();
                        var sounds = Object.FindObjectOfType<SoundField>();
                        bool registered = false;
                        foreach (var sound in sounds.Events) if (sound.SourceId == delayedSong.SourceId) registered = true;
                        Debug.Log("NPC_DELAYED_FIELD：loop=" + delayedSong.IsLooping + " registered=" + registered + " playing=" + IsPlaying(player));
                        Check(registered && IsPlaying(player), "声场稍后启用时，不交谈也必须自动恢复歌声");
                        var sensor = player.GetComponent<HearingSensor>();
                        var heard = new System.Collections.Generic.List<HeardSound>();
                        sensor.Collect(heard);
                        Check(heard.Count > 0, "声音恢复后方向提示有接收数据");
                        sounds.enabled = false;
                        player.GetComponent<HearingPresenter>().SendMessage("LateUpdate");
                        Check(!IsPlaying(player), "声场关闭后玩家停止播放");
                        sounds.enabled = true;
                        _until = Time.time + 0.2f;
                        _stage++;
                        break;
                    case 5:
                        if (Time.time < _until) return;
                        Check(IsPlaying(player), "声场重新启用也能恢复持续歌声");
                        Debug.Log("NPC_HEARING_STARTUP_PASS：真实音频首次开启、交谈停歌恢复、听觉切换、NPC 先于声场启用及声场重启通过。");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }
        private static bool IsPlaying(PlayerController player)
        {
            foreach (var source in player.GetComponentsInChildren<AudioSource>())
                if (source.clip == _clip && source.isPlaying && source.volume > 0f) return true;
            return false;
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("NPC 首次听觉验证失败：" + message);
        }
    }
}
