using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Perception.AI;
using Perception.Audio;
using Perception.Flow;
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
    /// <summary>只供隔离工程的最终接线验收；Play Mode 临时位移不会保存回场景。</summary>
    public static class AudioSceneChecks
    {
        private const string MainScene = "Assets/Scenes/PerceptionWatcher.unity";
        private const string ManifestPath = "Assets/Data/Audio/ImportManifest.json";
        private const string MusicPath = "Assets/Audio/Libraries/MusicLibrary.asset";
        private const string SfxPath = "Assets/Audio/Libraries/SfxLibrary.asset";

        [Serializable] private sealed class Manifest
        {
            public AssetEntry[] assets;
            public AssetEntry[] existingAssets;
        }
        [Serializable] private sealed class AssetEntry
        {
            public string id;
            public string kind;
            public string unityPath;
            public string sha256;
        }
        [Serializable] private sealed class CheckRecord
        {
            public string description;
            public bool passed;
        }
        [Serializable] private sealed class Result
        {
            public bool success;
            public string timestamp;
            public string scene;
            public int importedAudioCount;
            public int musicCueCount;
            public int sfxCueCount;
            public int resolvedEmitterCount;
            public int npcCount;
            public int trapCount;
            public float measuredRespawnSeconds;
            public string error;
            public List<CheckRecord> checks = new List<CheckRecord>();
        }

        private static Result _result;
        private static double _started;
        private static double _until;
        private static int _stage;
        private static int _targetFrame;
        private static MusicManager _music;
        private static SfxManager _sfx;
        private static GameplayAudioDirector _director;
        private static PlayerController _player;
        private static SenseController _senses;
        private static Health _health;
        private static PlayerRespawn _respawn;
        private static TouchDamageReceiver _receiver;
        private static LevelFlow _flow;
        private static SoundField _field;
        private static SoundEmitter _npcEmitter;
        private static GameplayAudioDirector.RoomMusicBinding _firstRoom;
        private static long _npcSequence;
        private static int _afterHitHealth;
        private static float _deathAt;
        private static float _revivedAt = -1f;
        private static bool _revivalProtectionRejected;
        private static bool _runtimeBound;

        [Serializable] private sealed class CatalogResult
        {
            public bool success;
            public string timestamp;
            public int sceneCount;
            public bool originalSceneSetupPreserved;
            public string error;
            public List<CheckRecord> checks = new List<CheckRecord>();
        }

        private readonly struct OpenedCatalogScene
        {
            public readonly Scene Scene;
            public readonly bool WasPresent;
            public OpenedCatalogScene(Scene scene, bool wasPresent) { Scene = scene; WasPresent = wasPresent; }
        }

        /// <summary>独立静态验收七个正式场景；不重跑已通过的主场景 Play Mode 检查。</summary>
        public static void RunCatalogBatch()
        {
            if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("正式场景音频检查只供非 Play Mode 的隔离工程 batch 使用。");
            var result = new CatalogResult { timestamp = DateTimeOffset.Now.ToString("o") };
            var originalSetup = EditorSceneManager.GetSceneManagerSetup();
            var originalActive = SceneManager.GetActiveScene();
            var opened = new List<OpenedCatalogScene>();
            Exception failure = null;
            try
            {
                var musicLibrary = AssetDatabase.LoadAssetAtPath<MusicLibrary>(MusicPath);
                var sfxLibrary = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxPath);
                CatalogCheck(result, GameSceneCatalog.Count == 7, "GameSceneCatalog 维护七个正式场景");
                CatalogCheck(result, musicLibrary != null && sfxLibrary != null, "共享音乐库和音效库存在");
                for (int i = 0; i < GameSceneCatalog.Count; i++)
                {
                    var definition = GameSceneCatalog.GetAt(i);
                    CatalogCheck(result, AssetDatabase.LoadAssetAtPath<SceneAsset>(definition.Path) != null,
                        "正式场景资源存在：" + definition.Path);
                    var scene = SceneManager.GetSceneByPath(definition.Path);
                    if (!scene.IsValid() || !scene.isLoaded)
                    {
                        bool wasPresent = scene.IsValid();
                        scene = EditorSceneManager.OpenScene(definition.Path, OpenSceneMode.Additive);
                        opened.Add(new OpenedCatalogScene(scene, wasPresent));
                    }
                    var roots = scene.GetRootGameObjects();
                    CatalogCheck(result, roots.Count(root => root.name == "Audio Manager") == 1,
                        "唯一 Audio Manager 根对象：" + definition.Id);
                    var musicManagers = InScene<MusicManager>(scene);
                    var sfxManagers = InScene<SfxManager>(scene);
                    var directors = InScene<GameplayAudioDirector>(scene);
                    CatalogCheck(result, musicManagers.Length == 1 && sfxManagers.Length == 1 && directors.Length == 1,
                        "音乐、音效、声音编排组件各一个：" + definition.Id);
                    var music = musicManagers.Single();
                    var sfx = sfxManagers.Single();
                    var director = directors.Single();
                    CatalogCheck(result, music.Library == musicLibrary && sfx.Library == sfxLibrary,
                        "显式引用同一份共享音乐库和共享音效库：" + definition.Id);
                    CatalogCheck(result, Get<MusicManager>(director, "_music") == music && Get<SfxManager>(director, "_sfx") == sfx,
                        "场景声音编排显式引用本场景的两个管理器：" + definition.Id);
                    CatalogCheck(result, music.transform.parent == director.transform && sfx.transform.parent == director.transform &&
                        director.transform.parent == null && director.name == "Audio Manager",
                        "音乐与音效组件独立挂在场景 Audio Manager 下：" + definition.Id);
                    var primary = Get<AudioSource>(music, "_primarySource");
                    var secondary = Get<AudioSource>(music, "_secondarySource");
                    CatalogCheck(result, primary != null && secondary != null && primary != secondary &&
                        primary.gameObject.scene == scene && secondary.gameObject.scene == scene &&
                        primary.transform.IsChildOf(music.transform) && secondary.transform.IsChildOf(music.transform),
                        "显式引用本场景两个不同音乐 AudioSource：" + definition.Id);
                    CatalogCheck(result, !primary.playOnAwake && !secondary.playOnAwake &&
                        Mathf.Approximately(primary.spatialBlend, 0f) && Mathf.Approximately(secondary.spatialBlend, 0f),
                        "两路音乐无加载自动播放和额外空间衰减：" + definition.Id);
                    var flows = InScene<SceneFlowController>(scene);
                    CatalogCheck(result, flows.Length == 1 && flows[0].SceneId == definition.Id,
                        "保留正式场景自身流程入口与身份：" + definition.Id);
                    CatalogCheck(result, InScene<Transform>(scene).Sum(item =>
                        GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject)) == 0,
                        "正式场景没有缺失脚本：" + definition.Id);
                    result.sceneCount++;
                }
            }
            catch (Exception exception) { failure = exception; }
            finally
            {
                try
                {
                    if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
                    // 原先已加载的场景绝不关闭；原先只在层级中卸载的场景恢复卸载状态。
                    for (int i = opened.Count - 1; i >= 0; i--)
                    {
                        var entry = opened[i];
                        if (entry.Scene.IsValid() && entry.Scene.isLoaded && !EditorSceneManager.CloseScene(entry.Scene, !entry.WasPresent))
                            throw new InvalidOperationException("无法关闭检查自行加载的场景：" + entry.Scene.path);
                    }
                    if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
                    var after = EditorSceneManager.GetSceneManagerSetup();
                    result.originalSceneSetupPreserved = SameSceneSetup(originalSetup, after) &&
                        (!originalActive.IsValid() || SceneManager.GetActiveScene().handle == originalActive.handle);
                    CatalogCheck(result, result.originalSceneSetupPreserved, "原先 loaded/active 场景状态完整保留");
                }
                catch (Exception restoreException)
                {
                    failure = failure == null ? restoreException : new AggregateException(failure, restoreException);
                }
            }
            result.success = failure == null;
            result.error = failure?.ToString();
            string resultPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "AudioCatalogChecksResult.json"));
            File.WriteAllText(resultPath, JsonUtility.ToJson(result, true), new UTF8Encoding(false));
            if (failure == null) Debug.Log("AUDIO_CATALOG_CHECKS_PASS scenes=" + result.sceneCount + " assertions=" + result.checks.Count + " result=" + resultPath);
            else Debug.LogException(failure);
            EditorApplication.Exit(failure == null ? 0 : 1);
        }

        private static bool SameSceneSetup(SceneSetup[] before, SceneSetup[] after)
        {
            if (before.Length != after.Length) return false;
            for (int i = 0; i < before.Length; i++)
                if (before[i].path != after[i].path || before[i].isLoaded != after[i].isLoaded || before[i].isActive != after[i].isActive) return false;
            return true;
        }

        private static T[] InScene<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static void CatalogCheck(CatalogResult result, bool passed, string description)
        {
            result.checks.Add(new CheckRecord { description = description, passed = passed });
            if (!passed) throw new InvalidOperationException("正式场景音频检查失败：" + description);
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("最终音频场景检查仅供隔离工程 batch 使用。");
            _result = new Result { timestamp = DateTimeOffset.Now.ToString("o"), scene = MainScene };
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            _until = 0;
            _targetFrame = 0;
            _revivedAt = -1f;
            _runtimeBound = false;
            _revivalProtectionRejected = false;
            try
            {
                EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
                CheckEditorStructure();
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception) { Finish(exception); }
        }

        private static void CheckEditorStructure()
        {
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath, Encoding.UTF8));
            var library = AssetDatabase.LoadAssetAtPath<MusicLibrary>(MusicPath);
            var sfxLibrary = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxPath);
            Check(manifest != null && manifest.assets != null && manifest.assets.Length == 98, "导入清单恰好包含 98 份交接音频");
            Check(library != null && sfxLibrary != null, "两类 ScriptableObject 库均已创建");
            _result.importedAudioCount = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Imported" }).Length;
            _result.musicCueCount = library.Cues.Count;
            _result.sfxCueCount = sfxLibrary.Cues.Count;
            Check(_result.importedAudioCount == 98, "98 份新增导入素材均已被 Unity 识别为 AudioClip");
            Check(library.Cues.Count == 18 && sfxLibrary.Cues.Count == 84, "音乐 18 条、音效 84 条（包括原有 4 条）");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in manifest.assets)
            {
                var expected = AssetDatabase.LoadAssetAtPath<AudioClip>(entry.unityPath);
                var cue = entry.kind == "Music" ? library.Resolve(entry.id) : sfxLibrary.Resolve(entry.id);
                Check(ids.Add(entry.id) && expected != null && cue != null && cue.Clip == expected,
                    "可解析导入编号与实际素材：" + entry.id);
            }
            Check(manifest.existingAssets != null && manifest.existingAssets.Length == 4, "原有 4 份音效单独登记、不重复计入 98");
            foreach (var entry in manifest.existingAssets)
            {
                var expected = AssetDatabase.LoadAssetAtPath<AudioClip>(entry.unityPath);
                var cue = sfxLibrary.Resolve(entry.id);
                Check(ids.Add(entry.id) && expected != null && cue != null && cue.Clip == expected,
                    "原有素材仍按原路径引用：" + entry.id);
                using (var algorithm = SHA256.Create())
                using (var stream = File.OpenRead(entry.unityPath))
                {
                    var hash = BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    Check(hash == entry.sha256, "原有音频文件内容未改变：" + entry.id);
                }
            }
            Check(library.Cues.All(cue => cue != null && cue.Clip != null && library.Resolve(cue.Id) == cue) &&
                  sfxLibrary.Cues.All(cue => cue != null && cue.Clip != null && sfxLibrary.Resolve(cue.Id) == cue), "所有库条目均有有效且唯一的编号与素材");
            Check(library.Resolve("NEW_DEATH_BGM").Loop && !sfxLibrary.Resolve("DEATH_TEXT_APPEAR").Loop,
                "死亡背景循环，文字提示只播放一次");

            var scene = SceneManager.GetActiveScene();
            Check(scene.GetRootGameObjects().Count(root => root.name == "Audio Manager") == 1, "唯一主场景只有一个 Audio Manager 根对象");
            Check(All<MusicManager>().Length == 1 && All<SfxManager>().Length == 1 && All<GameplayAudioDirector>().Length == 1,
                "音乐、音效、玩法翻译组件各一个");
            _music = All<MusicManager>().Single();
            _sfx = All<SfxManager>().Single();
            _director = All<GameplayAudioDirector>().Single();
            var primary = Get<AudioSource>(_music, "_primarySource");
            var secondary = Get<AudioSource>(_music, "_secondarySource");
            Check(_music.Library == library && _sfx.Library == sfxLibrary && primary != null && secondary != null && primary != secondary,
                "音乐和音效显式引用独立库，音乐显式引用两个不同 AudioSource");
            Check(_music.transform.parent == _sfx.transform.parent && _music.transform.parent == _director.transform,
                "两个管理器挂在同一个场景 Audio Manager 下");
            Check(!primary.playOnAwake && !secondary.playOnAwake, "音乐 AudioSource 不在加载时自行播放");
            _player = All<PlayerController>().Single();
            _senses = _player.GetComponent<SenseController>();
            _health = _player.GetComponent<Health>();
            _receiver = _player.GetComponent<TouchDamageReceiver>();
            _respawn = All<PlayerRespawn>().Single();
            _flow = All<LevelFlow>().Single();
            _field = All<SoundField>().Single();
            Check(Get<MusicManager>(_director, "_music") == _music && Get<SfxManager>(_director, "_sfx") == _sfx &&
                  Get<SenseController>(_director, "_senses") == _senses && Get<Health>(_director, "_health") == _health &&
                  Get<PlayerRespawn>(_director, "_respawn") == _respawn && Get<TouchDamageReceiver>(_director, "_projectileReceiver") == _receiver,
                "玩法声音组件显式接线到原玩家、生命、感官和真实弹幕接收器");
            var rooms = Get<GameplayAudioDirector.RoomMusicBinding[]>(_director, "_rooms");
            Check(rooms != null && rooms.Length == 5 && rooms.All(room => room != null && room.Checkpoint != null), "五个房间音乐绑定均使用实际检查点");
            _firstRoom = rooms[0];
            var extraCheckpoint = All<Transform>().FirstOrDefault(item => item.name == "respawn (1)");
            Check(extraCheckpoint != null && rooms[1].Matches(extraCheckpoint) && !rooms[0].Matches(extraCheckpoint),
                "respawn (1) 额外检查点明确属于第二关，不误入第一关");
            foreach (var end in All<LevelEnd>())
            {
                var destination = Get<Transform>(end, "_destination");
                Check(destination != null && rooms.Any(room => room.Matches(destination)), "关卡出口目的地可解析音乐房间：" + Hierarchy(end.transform));
            }
            foreach (var trigger in All<RespawnPointTrigger>())
            {
                var destination = Get<Transform>(trigger, "_destination");
                Check(destination != null && rooms.Any(room => room.Matches(destination)), "复活检查点目的地可解析音乐房间：" + Hierarchy(trigger.transform));
            }
            Check(Get<bool>(rooms[1], "_requireHearingUnlock"), "第二关觉醒配乐明确要求实际获得听觉");
            Check(rooms[3].AmbientCue == "SEA_ROOM_AIR_LOOP" && rooms[3].SecondaryAmbientCue == "SEA_OUTSIDE_WATER_LOOP" &&
                  sfxLibrary.Resolve(rooms[3].AmbientCue)?.Loop == true && sfxLibrary.Resolve(rooms[3].SecondaryAmbientCue)?.Loop == true,
                "海底两层底噪按独立音效循环配置");
            CheckOpeningSettingPreserved();
            Check(Mathf.Approximately(Get<float>(_respawn, "_deathDelay"), 0.65f) &&
                  Mathf.Approximately(Get<float>(_respawn, "_protectionSeconds"), 1f) &&
                  Mathf.Approximately(Get<float>(_receiver, "_hitProtection"), 0.5f), "保留死亡延迟 0.65 秒、复活保护 1 秒、弹幕保护 0.5 秒");

            foreach (var emitter in All<SoundEmitter>())
            {
                var cueId = Get<string>(emitter, "_cueId");
                var direct = Get<AudioClip>(emitter, "_clip");
                var bound = Get<SfxLibrary>(emitter, "_library");
                Check(bound == sfxLibrary && (direct != null || string.IsNullOrEmpty(cueId) || bound.Resolve(cueId)?.Clip != null),
                    "SoundEmitter 显式音效库有效：" + Hierarchy(emitter.transform));
                if (direct != null || !string.IsNullOrEmpty(cueId)) _result.resolvedEmitterCount++;
            }
            foreach (var hearing in All<HearingPresenter>())
                Check(Get<SfxManager>(hearing, "_sfxManager") == _sfx, "现有空间听觉表现服从音效音量：" + hearing.name);
            foreach (var noise in All<HearingNoisePresenter>())
                Check(Get<SfxManager>(noise, "_sfxManager") == _sfx, "听觉危险音频服从音效音量：" + noise.name);
            var npcs = All<SingingNpc>();
            _result.npcCount = npcs.Length;
            Check(npcs.Length > 0 && npcs.All(npc => ResolveEmitter(npc.GetComponent<SoundEmitter>()) ==
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audioi/bg.ogg")), "原 NPC 持续歌声仍使用 bg.ogg");
            _npcEmitter = npcs.First().GetComponent<SoundEmitter>();
            var traps = All<HearingNoiseArea>();
            _result.trapCount = traps.Length;
            Check(traps.Length > 0 && traps.All(trap => Mathf.Approximately(Get<float>(trap, "_overloadSeconds"), 20f)), "保留现场听觉陷阱 20 秒满负荷");
            Check(traps.All(trap => trap.Clip == AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audioi/mao.wav")), "原听觉陷阱素材引用不变");
            Check(All<PasswordPanel>().Length == 1 && All<PasswordTerminal>().Length > 0, "原密码面板和终端仍在主场景中");
            Check(All<Button>().Where(button => button.GetComponentInParent<SenseToggleButton>(true) != null)
                  .All(button => button.GetComponent<UiAudioFeedback>() == null), "感官槽位下实际 Button 子对象没有额外点击反馈，避免重复声音");
            var missing = All<Transform>().Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            Check(missing == 0, "主场景没有缺失脚本");
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 90d) throw new TimeoutException("最终音频场景检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                if (!_runtimeBound) BindRuntime();
                if (_flow == null || _flow.CurrentPhase != LevelFlow.Phase.Playing ||
                    Time.frameCount < _targetFrame || Time.timeAsDouble < _until) return;
                switch (_stage)
                {
                    case 0:
                        // 只把测试玩家放到空处，防止原关卡危险干扰定时验证；Play Mode 结束会恢复原场景。
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        var body = _player.GetComponent<Rigidbody2D>();
                        body.position = new Vector2(1000f, 1000f);
                        body.transform.position = new Vector3(1000f, 1000f, body.transform.position.z);
                        _respawn.CurrentRespawnPoint.position = body.transform.position;
                        Physics2D.SyncTransforms();
                        Check(!_senses.IsUnlocked(SenseKind.Vision) && string.IsNullOrEmpty(_music.CurrentCueId), "实际开局未解锁视觉时没有 BGM");
                        Check(_health.MaxHealth == 3 && _health.CurrentHealth == 3, "保留主场景三点生命");
                        _senses.Unlock(SenseKind.Vision);
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        NextFrame();
                        break;
                    case 1:
                        Check(_music.CurrentCueId == _firstRoom.Resolve(_senses) && !string.IsNullOrEmpty(_music.CurrentCueId), "实际视觉解锁后选择第一关对应曲目");
                        float elapsed = Get<float>(_music, "_fadeElapsed");
                        Check(_music.Play(_music.CurrentCueId) && Mathf.Approximately(elapsed, Get<float>(_music, "_fadeElapsed")), "同编号音乐请求不重新开始淡化或换声部");
                        var rooms = Get<GameplayAudioDirector.RoomMusicBinding[]>(_director, "_rooms");
                        Check(!_senses.IsUnlocked(SenseKind.Hearing) && string.IsNullOrEmpty(rooms[1].Resolve(_senses)),
                            "即使已获得视觉，第二关听觉未解锁时仍没有觉醒配乐");
                        _senses.Unlock(SenseKind.Hearing);
                        _senses.TrySetEnabled(SenseKind.Hearing, true);
                        Check(CountVoices("SENSE_UNLOCK_HEARING") == 1, "实际获得并开启听觉只请求一条解锁反馈");
                        Check(!string.IsNullOrEmpty(rooms[1].Resolve(_senses)), "实际获得听觉后第二关觉醒配乐才可选择");
                        _sfx.StopAll();
                        _npcEmitter.StartLoop();
                        _npcSequence = _field.Events.First(sound => sound.SourceId == _npcEmitter.SourceId).Sequence;
                        _senses.TrySetEnabled(SenseKind.Hearing, false);
                        Check(_sfx.ActiveVoiceCount == 0 && CountVoices("UI_SENSE_OFF") == 0, "关闭听觉后没有补播 UI_SENSE_OFF");
                        NextFrame();
                        break;
                    case 2:
                        Check(_npcEmitter.IsLooping && _field.Events.Any(sound => sound.SourceId == _npcEmitter.SourceId && sound.Sequence == _npcSequence), "关闭听觉后 NPC 世界声场继续且不重新触发");
                        var heard = new List<HeardSound>();
                        _player.GetComponent<HearingSensor>().Collect(heard);
                        Check(heard.Count == 0, "关闭听觉只停止玩家接收");
                        CheckPasswordPause();
                        _senses.TrySetEnabled(SenseKind.Hearing, true);
                        Check(CountVoices("UI_SENSE_ON") == 1, "实际重新开启听觉只请求一条开启反馈");
                        _sfx.StopAll();
                        _senses.Unlock(SenseKind.Touch);
                        _senses.TrySetEnabled(SenseKind.Touch, true);
                        Check(CountVoices("SENSE_UNLOCK_TOUCH") == 1, "实际获得并开启触觉只请求一条解锁反馈");
                        _sfx.StopAll();
                        _senses.TrySetEnabled(SenseKind.Touch, false);
                        Check(CountVoices("UI_SENSE_OFF") == 1 && _sfx.ActiveVoiceCount == 1, "听觉开启时关闭触觉只产生一条对应反馈");
                        _senses.TrySetEnabled(SenseKind.Touch, false);
                        Check(CountVoices("UI_SENSE_OFF") == 1, "重复提交已关闭状态不再增加关闭反馈");
                        _sfx.StopAll();
                        _senses.TrySetEnabled(SenseKind.Touch, true);
                        Check(CountVoices("UI_SENSE_ON") == 1 && _sfx.ActiveVoiceCount == 1, "重新开启触觉只产生一条对应反馈");
                        _senses.TrySetEnabled(SenseKind.Touch, true);
                        Check(CountVoices("UI_SENSE_ON") == 1, "重复提交已开启状态不再增加开启反馈");
                        _sfx.StopAll();
                        Check(_receiver.ReceiveProjectile(1) && _health.CurrentHealth == 2 && CountVoices("BULLET_HIT") == 1,
                            "真实弹幕接收器实际接受非致命扣血后只请求一条受击声音");
                        _afterHitHealth = _health.CurrentHealth;
                        Check(_receiver.ReceiveProjectile(1) && _health.CurrentHealth == _afterHitHealth && CountVoices("BULLET_HIT") == 1,
                            "0.5 秒保护期挡弹、不重复扣血或叠加受击声");
                        _senses.TrySetEnabled(SenseKind.Touch, false);
                        _sfx.StopAll();
                        Check(!_receiver.ReceiveProjectile(1) && _health.CurrentHealth == _afterHitHealth && CountVoices("BULLET_HIT") == 0,
                            "关闭触觉的弹幕穿过状态不产生受击音");
                        _senses.TrySetEnabled(SenseKind.Touch, true);
                        _until = Time.timeAsDouble + 0.55d;
                        _stage++;
                        break;
                    case 3:
                        Check(!_health.IsInvulnerable, "原弹幕保护按 0.5 秒正常到期");
                        _sfx.StopAll();
                        _health.Revived += OnTestRevived;
                        _deathAt = Time.time;
                        Check(_receiver.ReceiveProjectile(_health.CurrentHealth) && _health.IsDead && _respawn.IsRespawning,
                            "致命弹幕沿用原死亡与自动重生流程");
                        Check(_music.CurrentCueId == Get<string>(_director, "_deathMusicId") && CountVoices("BULLET_HIT") == 0,
                            "Died 同步切换死亡音乐，致命命中不叠非致命受击音");
                        _stage++;
                        _until = 0;
                        break;
                    case 4:
                        if (_health.IsDead || _respawn.IsRespawning || _revivedAt < 0f) return;
                        _result.measuredRespawnSeconds = _revivedAt - _deathAt;
                        Check(_result.measuredRespawnSeconds >= 0.63f && _result.measuredRespawnSeconds < 1.5f,
                            "原 0.65 秒自动重生没有因音频被延长");
                        Check(_revivalProtectionRejected, "复活事件发生时仍有原 1 秒保护，立即伤害被拒绝");
                        Check(_senses.IsUnlocked(SenseKind.Vision) && _senses.IsUnlocked(SenseKind.Hearing) && _senses.IsUnlocked(SenseKind.Touch) &&
                              _senses.Enabled == SenseKind.None, "死亡仍保留已获感官并全部关闭");
                        NextFrame();
                        break;
                    case 5:
                        Check(_music.CurrentCueId != Get<string>(_director, "_deathMusicId") && _music.CurrentCueId == _firstRoom.Resolve(_senses),
                            "自动复活后退出死亡音乐并恢复当前房间与感官对应曲目");
                        // 正式睁眼流程可等到死亡字幕完全淡出再处理请求；测试不禁用它也不绕过许可。
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        NextFrame();
                        break;
                    case 6:
                        if (!_senses.IsEnabled(SenseKind.Vision)) return;
                        Check(_music.CurrentCueId != Get<string>(_director, "_deathMusicId"), "重生首次视觉请求按正式流程放行时不残留死亡音乐");
                        NextFrame();
                        break;
                    case 7:
                        string selected = _firstRoom.Resolve(_senses);
                        var selectedCue = _music.Library.Resolve(selected);
                        Check(selectedCue != null && (selectedCue.Loop ? _music.CurrentCueId == selected : string.IsNullOrEmpty(_music.CurrentCueId)),
                            "重生合法睁眼后遵循房间选曲，已消费的一次性短句不重播");
                        if (Time.timeAsDouble < _revivedAt + 1.05d) { _until = _revivedAt + 1.05d; return; }
                        Check(!_health.IsInvulnerable && _health.TryApplyDamage(1), "原 1 秒复活保护正常到期，不被音频延长");
                        Finish(null);
                        break;
                }
            }
            catch (Exception exception) { Finish(exception); }
        }

        private static void CheckPasswordPause()
        {
            var panel = _player.GetComponent<PasswordPanel>();
            var terminal = All<PasswordTerminal>().First(item => item.IsReady && !item.IsUnlocked);
            var beforePosition = terminal.transform.position;
            float oldScale = Time.timeScale;
            bool oldPause = AudioListener.pause;
            try
            {
                terminal.transform.position = _player.transform.position;
                Time.timeScale = 0.6f;
                AudioListener.pause = false;
                Check(panel.Open(terminal) && Time.timeScale == 0f && AudioListener.pause, "原密码面板打开时仍暂停世界与音频");
                panel.Close();
                Check(Mathf.Approximately(Time.timeScale, 0.6f) && !AudioListener.pause, "关闭密码面板恢复进入前时间和音频状态");
                AudioListener.pause = true;
                Check(panel.Open(terminal), "密码面板允许保留进入前已有音频暂停");
                panel.Close();
                Check(AudioListener.pause && Mathf.Approximately(Time.timeScale, 0.6f), "音频管理器不抢占密码面板已有暂停所有权");
            }
            finally
            {
                panel.Close();
                terminal.transform.position = beforePosition;
                Time.timeScale = oldScale;
                AudioListener.pause = oldPause;
            }
        }

        private static void BindRuntime()
        {
            // 关闭 Domain Reload 仍会重载场景；必须重新获取 Play Mode 中的实例。
            _music = All<MusicManager>().Single();
            _sfx = All<SfxManager>().Single();
            _director = All<GameplayAudioDirector>().Single();
            _player = All<PlayerController>().Single();
            _senses = _player.GetComponent<SenseController>();
            _health = _player.GetComponent<Health>();
            _receiver = _player.GetComponent<TouchDamageReceiver>();
            _respawn = All<PlayerRespawn>().Single();
            _flow = All<LevelFlow>().Single();
            _field = All<SoundField>().Single();
            _firstRoom = Get<GameplayAudioDirector.RoomMusicBinding[]>(_director, "_rooms")[0];
            _npcEmitter = All<SingingNpc>().First().GetComponent<SoundEmitter>();
            Check(string.IsNullOrEmpty(_music.CurrentCueId), "实际初始或开场阶段音乐保持静默");
            // 正式值已与安装前备份核对。仅 Play Mode 临时使用既有跳过入口，避免在音频检查里模拟长开场。
            typeof(LevelFlow).GetField("_skipOpening", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_flow, true);
            _runtimeBound = true;
        }

        private static void CheckOpeningSettingPreserved()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string backupRoot = Path.Combine(projectRoot, "AudioIntegrationBackups");
            string backup = Directory.Exists(backupRoot)
                ? Directory.GetFiles(backupRoot, "PerceptionWatcher_before_audio*.unity", SearchOption.AllDirectories)
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
                : null;
            Check(backup != null, "找到最近一次安装前主场景备份，以核对现场开场配置");
            var values = Regex.Matches(File.ReadAllText(backup, Encoding.UTF8), @"^\s*_skipOpening:\s*([01])\s*$", RegexOptions.Multiline);
            Check(values.Count == 1, "安装前备份中存在唯一的开场跳过配置");
            bool previousValue = values[0].Groups[1].Value == "1";
            Check(Get<bool>(_flow, "_skipOpening") == previousValue,
                "开场跳过配置保留安装前实际值：skipOpening=" + previousValue);
        }

        private static void OnTestRevived()
        {
            _revivedAt = Time.time;
            _revivalProtectionRejected = _health.IsInvulnerable && !_health.TryApplyDamage(1);
        }

        private static void NextFrame() { _stage++; _targetFrame = Time.frameCount + 1; }

        private static int CountVoices(string cueId)
        {
            int count = 0;
            foreach (var voice in Get<IEnumerable>(_sfx, "_voices"))
            {
                var cue = voice.GetType().GetField("Cue", BindingFlags.Instance | BindingFlags.Public).GetValue(voice) as AudioCue;
                if (cue != null && cue.Id == cueId) count++;
            }
            return count;
        }

        private static AudioClip ResolveEmitter(SoundEmitter emitter)
        {
            var direct = Get<AudioClip>(emitter, "_clip");
            if (direct != null) return direct;
            return Get<SfxLibrary>(emitter, "_library")?.Resolve(Get<string>(emitter, "_cueId"))?.Clip;
        }

        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            if (_health != null) _health.Revived -= OnTestRevived;
            _result.success = error == null;
            _result.error = error?.ToString();
            string resultPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "AudioSceneChecksResult.json"));
            File.WriteAllText(resultPath, JsonUtility.ToJson(_result, true), new UTF8Encoding(false));
            if (error == null) Debug.Log("AUDIO_SCENE_CHECKS_PASS assertions=" + _result.checks.Count + " result=" + resultPath);
            else Debug.LogException(error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        private static void Check(bool passed, string description)
        {
            _result.checks.Add(new CheckRecord { description = description, passed = passed });
            if (!passed) throw new InvalidOperationException("最终音频接线检查失败：" + description);
        }

        private static T[] All<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static T Get<T>(object owner, string field)
        {
            var info = owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info == null) throw new MissingFieldException(owner.GetType().Name, field);
            return (T)info.GetValue(owner);
        }
        private static string Hierarchy(Transform current)
        {
            string name = current.name;
            while (current.parent != null) { current = current.parent; name = current.name + "/" + name; }
            return name;
        }
    }
}
