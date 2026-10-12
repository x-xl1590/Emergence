using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    /// <summary>只在隔离 batch 工程中读取场景接线；不保存、不补引用、不修改玩法。</summary>
    public static class AudioRequirementSceneChecks
    {
        private const string MainScene = "Assets/Scenes/PerceptionWatcher.unity";
        private const string MusicPath = "Assets/Audio/Libraries/MusicLibrary.asset";
        private const string SfxPath = "Assets/Audio/Libraries/SfxLibrary.asset";
        private const string OutputDirectory = @"C:\Users\hecai65647\Desktop\5人聚光灯\output\音频补齐_20261012";

        private static readonly string[] RequirementIds = {
            "AUD-02", "AUD-02", "AUD-05", "AUD-05", "AUD-05", "AUD-06", "AUD-06",
            "AUD-07", "AUD-07", "AUD-07", "AUD-10", "AUD-10", "AUD-11", "AUD-15",
            "AUD-16", "AUD-16", "AUD-16", "AUD-26", "AUD-31", "AUD-31", "AUD-31",
            "AUD-32", "AUD-32", "AUD-32", "AUD-35", "AUD-35", "AUD-35", "AUD-36", "AUD-36" };
        private static readonly string[] CueIds = {
            "LIE_VEIL_A", "LIE_VEIL_B", "ATTACK_PREPARE", "ATTACK_WARNING", "ATTACK_STRIKE", "DIRECTION_BEACON_MONO", "DIRECTION_DROP_MONO",
            "BULLET_LOCK", "BULLET_PREVIEW_TICK", "BULLET_CANCEL", "RAIN_VEIL_LOOP", "RAIN_HEAVY_LOOP", "SHADOW_LAST_POSITION", "RETRY_RESET",
            "INNERWORLD_FALL", "INNERWORLD_RETURN", "INNERWORLD_AMBIENCE_LOOP", "UI_SENSE_SELECT", "PIPE_KNOCK_A", "PIPE_KNOCK_B", "PIPE_KNOCK_C",
            "RADIO_ON", "RADIO_OFF", "RADIO_STATIC_LOOP", "WORLD_WIND_LOOP", "WORLD_CHIME_TICK", "WORLD_DOOR_RATTLE", "WEATHER_SHIFT_SNOW", "WEATHER_SHIFT_PETALS" };

        [Serializable] private sealed class CheckRecord
        {
            public string scene;
            public string description;
            public bool passed;
        }

        [Serializable] private sealed class SceneRecord
        {
            public string path;
            public int triggerCount;
            public int playerCount;
            public int npcCount;
            public int passwordPanelCount;
            public int soundFieldCount;
            public int roomCount;
            public bool hadPlayer;
        }

        [Serializable] private sealed class Result
        {
            public bool success;
            public string timestamp;
            public int sceneCount;
            public int assertions;
            public int musicCueCount;
            public int sfxCueCount;
            public bool originalSceneSetupPreserved;
            public string originalActiveScene;
            public string restoredActiveScene;
            public string error;
            public string scope = "仅静态引用、资源与候选标记核对；不证明待玩法入口已连接事件或空骨架拥有玩法。";
            public List<SceneRecord> scenes = new List<SceneRecord>();
            public List<CheckRecord> checks = new List<CheckRecord>();
        }

        private readonly struct OpenedScene
        {
            public readonly Scene Scene;
            public readonly bool WasPresent;
            public OpenedScene(Scene scene, bool wasPresent) { Scene = scene; WasPresent = wasPresent; }
        }

        private static Result _result;
        private static string _scene;

        public static void RunBatch()
        {
            if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("需求表场景检查仅允许非 Play Mode 的隔离 batch 工程运行。");
            _result = new Result { timestamp = DateTimeOffset.Now.ToString("o") };
            // Batch 启动的未命名空场景不允许 Additive。先建立已保存场景夹具，再记录并验证加载状态。
            if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            var originalSetup = EditorSceneManager.GetSceneManagerSetup();
            var originalActive = SceneManager.GetActiveScene();
            _result.originalActiveScene = originalActive.IsValid() ? originalActive.path : string.Empty;
            var opened = new List<OpenedScene>();
            Scene empty = default;
            Exception failure = null;
            try
            {
                // 复用原活动场景作为检查基座，其余项目场景以 Additive 读取。
                _scene = "共享资源";
                var musicLibrary = AssetDatabase.LoadAssetAtPath<MusicLibrary>(MusicPath);
                var sfxLibrary = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxPath);
                Check(musicLibrary != null && sfxLibrary != null, "音乐库与音效库资源存在");
                if (musicLibrary == null || sfxLibrary == null) throw new InvalidOperationException("无法读取音频库，停止场景检查。");
                _result.musicCueCount = musicLibrary.Cues.Count;
                _result.sfxCueCount = sfxLibrary.Cues.Count;
                Check(musicLibrary.Cues.Count == 18, "音乐库保持18项");
                Check(sfxLibrary.Cues.Count == 89, "音效库为原84项加5条占位，共89项");
                CheckLibrary(musicLibrary.Cues, "音乐");
                CheckLibrary(sfxLibrary.Cues, "音效");
                foreach (string id in new[] { "HEARING_DANGER_WARNING", "HEARING_RECOVERY", "SNOW_AIR_LOOP", "INNERWORLD_AMBIENCE_LOOP", "STAR_NIGHT_AIR_LOOP" })
                {
                    var cue = sfxLibrary.Resolve(id);
                    Check(cue != null && cue.Clip != null && cue.Clip.frequency == 48000, "新增音频可解析并保持48k采样率：" + id);
                    if (cue != null) Check(cue.Loop == id.EndsWith("_LOOP", StringComparison.Ordinal), "新增音频的循环状态符合素材用途：" + id);
                }
                Check(GameSceneCatalog.Count == 7, "正式场景清单为七个场景");
                var paths = new List<string> { MainScene };
                for (int i = 0; i < GameSceneCatalog.Count; i++) paths.Add(GameSceneCatalog.GetAt(i).Path);
                foreach (string path in paths)
                {
                    _scene = path;
                    Check(AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null, "待核对场景资源存在");
                    var scene = SceneManager.GetSceneByPath(path);
                    if (!scene.IsValid() || !scene.isLoaded)
                    {
                        bool wasPresent = scene.IsValid();
                        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                        opened.Add(new OpenedScene(scene, wasPresent));
                    }
                    CheckScene(scene, musicLibrary, sfxLibrary);
                    _result.sceneCount++;
                }
                _scene = "汇总";
                Check(_result.sceneCount == 8, "旧整合场景与七个正式场景均完成核对");
            }
            catch (Exception exception) { failure = exception; }
            finally
            {
                try
                {
                    // 只关闭本次自行打开的场景，原先加载或卸载状态和活动场景均保留。
                    if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
                    for (int i = opened.Count - 1; i >= 0; i--)
                    {
                        var entry = opened[i];
                        if (entry.Scene.IsValid() && entry.Scene.isLoaded && !EditorSceneManager.CloseScene(entry.Scene, !entry.WasPresent))
                            throw new InvalidOperationException("无法还原检查加载的场景：" + entry.Scene.path);
                    }
                    if (empty.IsValid() && empty.isLoaded && !EditorSceneManager.CloseScene(empty, true))
                        throw new InvalidOperationException("无法关闭检查用空场景。");
                    if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
                    _result.restoredActiveScene = SceneManager.GetActiveScene().path;
                    _result.originalSceneSetupPreserved = SameSceneSetup(originalSetup, EditorSceneManager.GetSceneManagerSetup()) &&
                        (!originalActive.IsValid() || SceneManager.GetActiveScene().handle == originalActive.handle);
                    _scene = "恢复";
                    Check(_result.originalSceneSetupPreserved, "原已加载、卸载和活动场景状态完整保留");
                }
                catch (Exception exception)
                {
                    failure = failure == null ? exception : new AggregateException(failure, exception);
                }
            }
            _result.success = failure == null && _result.checks.All(item => item.passed);
            _result.assertions = _result.checks.Count;
            _result.error = failure != null ? failure.ToString() : _result.success ? null : "存在失败断言，详见 checks。";
            Directory.CreateDirectory(OutputDirectory);
            string resultPath = Path.Combine(OutputDirectory, "AudioRequirementSceneChecksResult.json");
            File.WriteAllText(resultPath, JsonUtility.ToJson(_result, true), new UTF8Encoding(false));
            if (_result.success) Debug.Log("AUDIO_REQUIREMENT_SCENE_CHECKS_PASS scenes=" + _result.sceneCount + " assertions=" + _result.assertions + " result=" + resultPath);
            else
            {
                Debug.LogError("AUDIO_REQUIREMENT_SCENE_CHECKS_FAIL scenes=" + _result.sceneCount + " assertions=" + _result.assertions + " result=" + resultPath);
                foreach (var check in _result.checks.Where(item => !item.passed)) Debug.LogError(check.scene + "：" + check.description);
                if (failure != null) Debug.LogException(failure);
            }
            EditorApplication.Exit(_result.success ? 0 : 1);
        }

        private static void CheckLibrary(IReadOnlyList<AudioCue> cues, string label)
        {
            Check(cues.All(cue => cue != null && !string.IsNullOrWhiteSpace(cue.Id)), label + "库编号完整");
            Check(cues.Where(cue => cue != null).Select(cue => cue.Id).Distinct(StringComparer.Ordinal).Count() == cues.Count, label + "库编号不重复");
            foreach (var cue in cues)
            {
                if (cue == null) continue;
                Check(cue.Clip != null, label + "素材非空：" + cue.Id);
                Check(cue.Volume >= 0f && cue.Volume <= 1f && cue.MinimumInterval >= 0f, label + "参数有效：" + cue.Id);
            }
        }

        private static void CheckScene(Scene scene, MusicLibrary musicLibrary, SfxLibrary sfxLibrary)
        {
            var musicManagers = InScene<MusicManager>(scene);
            var sfxManagers = InScene<SfxManager>(scene);
            var directors = InScene<GameplayAudioDirector>(scene);
            Check(musicManagers.Length == 1 && sfxManagers.Length == 1 && directors.Length == 1, "Music/SFX/Director 各一个");
            if (musicManagers.Length != 1 || sfxManagers.Length != 1 || directors.Length != 1) return;
            var music = musicManagers[0];
            var sfx = sfxManagers[0];
            var director = directors[0];
            var directorData = new SerializedObject(director);
            Check(music.Library == musicLibrary && sfx.Library == sfxLibrary, "两个管理器引用共享音乐/音效库");
            Check(Ref<MusicManager>(director, "_music") == music && Ref<SfxManager>(director, "_sfx") == sfx, "Director 显式引用本场管理器");
            Check(director.name == "Audio Manager" && director.transform.parent == null && music.transform.parent == director.transform && sfx.transform.parent == director.transform,
                "Audio Manager 为独立根节点，Music/SFX分开挂载");
            Check(scene.GetRootGameObjects().Count(root => root.name == "Audio Manager") == 1, "唯一 Audio Manager 根节点");
            var primary = Ref<AudioSource>(music, "_primarySource");
            var secondary = Ref<AudioSource>(music, "_secondarySource");
            Check(primary != null && secondary != null && primary != secondary && primary.gameObject.scene == scene && secondary.gameObject.scene == scene,
                "两路音乐 AudioSource 均为本场不同组件");
            if (primary != null && secondary != null)
                Check(!primary.playOnAwake && !secondary.playOnAwake && Mathf.Approximately(primary.spatialBlend, 0f) && Mathf.Approximately(secondary.spatialBlend, 0f),
                    "音乐没有playOnAwake或方位衰减");
            Check(InScene<Transform>(scene).Sum(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject)) == 0, "场景没有Missing Script");

            var players = InScene<PlayerController>(scene);
            var fields = InScene<SoundField>(scene);
            Check(players.Length <= 1 && fields.Length <= 1, "Player和SoundField不重复");
            var player = players.FirstOrDefault();
            var field = fields.FirstOrDefault();
            if (player != null)
            {
                var senses = player.GetComponent<SenseController>();
                var health = player.GetComponent<Health>();
                var respawns = InScene<PlayerRespawn>(scene);
                Check(respawns.Length == 1, "现有玩家场景有唯一真实重生组件");
                var respawn = respawns.FirstOrDefault();
                var interaction = player.GetComponent<InteractionController>();
                Check(senses != null && health != null && respawn != null && interaction != null, "现有玩家拥有感官、生命、重生和互动组件");
                Check(Ref<SenseController>(director, "_senses") == senses && Ref<Health>(director, "_health") == health &&
                    Ref<PlayerRespawn>(director, "_respawn") == respawn && Ref<InteractionController>(director, "_interaction") == interaction,
                    "Director 使用本场真实玩家状态引用");
                foreach (string property in new[] { "_senses", "_health", "_respawn", "_interaction" })
                {
                    var component = directorData.FindProperty(property).objectReferenceValue as Component;
                    Check(component != null && component.gameObject.scene == scene, "玩家引用无跨场景悬挂：" + property);
                }
                var load = player.GetComponent<HearingNoiseLoad>();
                if (load != null)
                {
                    var risks = InScene<HearingRiskAudioFeedback>(scene);
                    Check(risks.Length == 1, "有负荷组件的场景有唯一 HearingRiskAudioFeedback");
                    if (risks.Length == 1)
                    {
                        var risk = risks[0];
                        Check(Ref<HearingNoiseLoad>(risk, "_load") == load && Ref<Health>(risk, "_health") == health,
                            "听觉预警引用真实Load和Health");
                        Check(Ref<SfxManager>(risk, "_sfx") == sfx && Ref<GameplayAudioDirector>(risk, "_director") == director,
                            "听觉预警使用本场管理器和门控");
                        CheckCue(sfxLibrary, String(risk, "_warningCue"), false, "危险预警编号");
                        string recovery = String(risk, "_recoveryCue");
                        if (!string.IsNullOrEmpty(recovery)) CheckCue(sfxLibrary, recovery, false, "自然恢复编号");
                    }
                }
            }
            else
            {
                Check(Ref<SenseController>(director, "_senses") == null && Ref<Health>(director, "_health") == null &&
                    Ref<PlayerRespawn>(director, "_respawn") == null && Ref<InteractionController>(director, "_interaction") == null,
                    "空骨架没有伪造或跨场景玩家引用");
            }

            var triggers = InScene<AudioCueTrigger>(scene);
            var requirementRoot = director.transform.Find("Requirement Cues");
            Check(requirementRoot != null, "Requirement Cues候选根节点存在");
            Check(triggers.Length == CueIds.Length, "每场景29个候选播放入口");
            Check(triggers.All(trigger => trigger.AwaitingGameplay), "候选入口全部保留AwaitingGameplay标记，不冒充真实事件已接");
            for (int i = 0; i < CueIds.Length; i++)
            {
                string id = CueIds[i];
                var matches = triggers.Where(trigger => trigger.CueId == id).ToArray();
                Check(matches.Length == 1, "候选编号唯一存在：" + id);
                if (matches.Length != 1) continue;
                var trigger = matches[0];
                Check(trigger.RequirementId == RequirementIds[i], "候选需求表编号匹配：" + id);
                Check(requirementRoot != null && trigger.transform.IsChildOf(requirementRoot), "候选入口位于Requirement Cues下：" + id);
                Check(Ref<SfxManager>(trigger, "_sfx") == sfx && Ref<GameplayAudioDirector>(trigger, "_director") == director,
                    "候选入口使用本场管理器：" + id);
                var asset = sfxLibrary.Resolve(id);
                Check(asset != null && asset.Clip != null, "候选素材可解析：" + id);
                if (asset != null) Check(Bool(trigger, "_loop") == asset.Loop, "候选循环参数与素材一致：" + id);
                bool spatial = RequirementIds[i] == "AUD-06" || RequirementIds[i] == "AUD-31" || id == "WORLD_CHIME_TICK" || id == "WORLD_DOOR_RATTLE";
                Check(Bool(trigger, "_requiresSpatialSource") == spatial, "空间线索门控符合用途：" + id);
                var emitter = Ref<SoundEmitter>(trigger, "_spatialEmitter");
                if (spatial && field == null)
                    Check(emitter == null && Bool(trigger, "_requiresSpatialSource"), "无SoundField时不回退为2D伪方向：" + id);
                if (spatial && field != null)
                {
                    Check(emitter != null && emitter.gameObject.scene == scene && emitter.transform.IsChildOf(trigger.transform), "空间线索有本场独立声源：" + id);
                    if (emitter != null)
                        Check(Ref<SoundField>(emitter, "_field") == field && Ref<SfxLibrary>(emitter, "_library") == sfxLibrary && String(emitter, "_cueId") == id,
                            "空间声源显式引用声场和同编号素材：" + id);
                }
            }

            var npcs = InScene<SingingNpc>(scene);
            var npcFeedbacks = InScene<NpcDialogueAudioFeedback>(scene);
            Check(npcFeedbacks.Length == 1, "场景有唯一NPC音频适配");
            if (npcFeedbacks.Length == 1)
            {
                var feedback = npcFeedbacks[0];
                Check(Ref<SfxManager>(feedback, "_sfx") == sfx && Ref<GameplayAudioDirector>(feedback, "_director") == director,
                    "NPC音频使用本场管理器");
                Check(Ref<InteractionController>(feedback, "_interaction") == (player != null ? player.GetComponent<InteractionController>() : null),
                    "NPC音频观察本场真实互动控制器");
                var bindings = new SerializedObject(feedback).FindProperty("_bindings");
                foreach (var npc in npcs)
                {
                    var matches = Enumerable.Range(0, bindings.arraySize).Where(i => bindings.GetArrayElementAtIndex(i).FindPropertyRelative("_npc").objectReferenceValue == npc).ToArray();
                    Check(matches.Length == 1, "NPC对象显式且唯一绑定，不推断入口/走廊最终身份：" + npc.name);
                    if (matches.Length != 1) continue;
                    var binding = bindings.GetArrayElementAtIndex(matches[0]);
                    string start = binding.FindPropertyRelative("_conversationStartCue").stringValue;
                    CheckCue(sfxLibrary, start, false, "NPC引子：" + npc.name);
                    var lines = binding.FindPropertyRelative("_lineCues");
                    Check(lines.arraySize > 0, "NPC整句反馈音色配置非空：" + npc.name);
                    for (int i = 0; i < lines.arraySize; i++) CheckCue(sfxLibrary, lines.GetArrayElementAtIndex(i).stringValue, false, "NPC行音：" + npc.name);
                }
                for (int i = 0; i < bindings.arraySize; i++)
                {
                    var boundNpc = bindings.GetArrayElementAtIndex(i).FindPropertyRelative("_npc").objectReferenceValue as SingingNpc;
                    Check(boundNpc != null && boundNpc.gameObject.scene == scene, "NPC绑定没有空引用/跨场景引用");
                }
            }
            var panels = InScene<PasswordPanel>(scene);
            foreach (var panel in panels)
            {
                var feedback = panel.GetComponent<PasswordAudioFeedback>();
                Check(feedback != null, "每个密码面板挂载音频适配：" + panel.name);
                if (feedback == null) continue;
                Check(Ref<PasswordPanel>(feedback, "_panel") == panel && Ref<SfxManager>(feedback, "_sfx") == sfx &&
                    Ref<GameplayAudioDirector>(feedback, "_director") == director, "密码适配引用本面板和本场管理器：" + panel.name);
                foreach (string property in new[] { "_openCue", "_confirmCue", "_invalidCue", "_closeCue" })
                    CheckCue(sfxLibrary, String(feedback, property), false, "密码音效" + property);
            }
            var huds = InScene<EmergenceHudView>(scene);
            foreach (var button in InScene<Button>(scene))
            {
                bool handle = Enumerable.Range(0, button.onClick.GetPersistentEventCount()).Any(i =>
                    huds.Contains(button.onClick.GetPersistentTarget(i) as EmergenceHudView) &&
                    button.onClick.GetPersistentTarget(i) is EmergenceHudView && button.onClick.GetPersistentMethodName(i) == "ToggleCluster") ||
                    button.GetComponent<EmergenceDrawerHandle>() != null;
                if (handle) Check(button.GetComponent<UiAudioFeedback>() == null, "HUD拉手只走专属状态反馈，无通用点击重复：" + button.name);
            }

            var rooms = directorData.FindProperty("_rooms");
            CheckRooms(scene, rooms, musicLibrary, sfxLibrary);
            _result.scenes.Add(new SceneRecord {
                path = scene.path, triggerCount = triggers.Length, playerCount = players.Length, hadPlayer = player != null,
                npcCount = npcs.Length, passwordPanelCount = panels.Length, soundFieldCount = fields.Length, roomCount = rooms.arraySize });
        }

        private static void CheckRooms(Scene scene, SerializedProperty rooms, MusicLibrary musicLibrary, SfxLibrary sfxLibrary)
        {
            bool legacy = scene.path == MainScene;
            var flows = InScene<SceneFlowController>(scene);
            GameSceneId id = flows.Length > 0 ? flows[0].SceneId : GameSceneId.Opening;
            int singleIndex = id == GameSceneId.Level01SunlitCourtyard ? 0 : id == GameSceneId.Level02Snowfield ? 1 :
                id == GameSceneId.Level03UndergroundRain ? 2 : id == GameSceneId.Level04Ocean ? 3 : id == GameSceneId.Level05StarNight ? 4 : -1;
            int expectedRooms = legacy ? 5 : singleIndex >= 0 ? 1 : 0;
            Check(rooms.arraySize == expectedRooms, "Rooms数与旧整合槽位/正式场景身份一致");
            for (int slot = 0; slot < rooms.arraySize; slot++)
            {
                int index = legacy ? slot : singleIndex;
                var room = rooms.GetArrayElementAtIndex(slot);
                foreach (string field in new[] { "_normalCue", "_visionOffCue", "_smellCue", "_touchOffCue" })
                {
                    string cueId = room.FindPropertyRelative(field).stringValue;
                    if (!string.IsNullOrEmpty(cueId))
                    {
                        var cue = musicLibrary.Resolve(cueId);
                        Check(cue != null && cue.Clip != null, "房间音乐编号可解析：" + cueId);
                        if (index == 0 || index == 1)
                            Check(cueId.EndsWith("_cue_file", StringComparison.Ordinal) && cue != null && !cue.Loop,
                                "第一/二关保留短cue而不擅自循环：" + cueId);
                    }
                }
                string ambient = room.FindPropertyRelative("_ambientCue").stringValue;
                string second = room.FindPropertyRelative("_secondaryAmbientCue").stringValue;
                if (!string.IsNullOrEmpty(ambient)) CheckCue(sfxLibrary, ambient, true, "房间环境循环");
                if (!string.IsNullOrEmpty(second)) CheckCue(sfxLibrary, second, true, "房间第二层环境循环");
                if (index == 1) Check(ambient == "SNOW_AIR_LOOP", "第二关配置薄风雪环境");
                if (index == 2) Check(ambient == "SNOW_AIR_LOOP" && second == "INNERWORLD_AMBIENCE_LOOP", "第三关配置地下雪地与里世界空腔候选");
                if (index == 4) Check(ambient == "STAR_NIGHT_AIR_LOOP", "第五关配置星夜环境");
            }
            var director = InScene<GameplayAudioDirector>(scene).Single();
            if (!legacy && id == GameSceneId.Ending)
            {
                Check(Bool(director, "_autoPlayEnding"), "独立结局场景启用自动试听候选");
                Check(Bool(director, "_automaticEndingIsProvisional"), "独立结局候选保持provisional，不假定最终分支");
                string ending = String(director, "_automaticEndingMusicId");
                Check(musicLibrary.Resolve(ending)?.Clip != null, "结局候选音乐编号可解析");
            }
        }

        private static void CheckCue(SfxLibrary library, string id, bool loop, string description)
        {
            var cue = library.Resolve(id);
            Check(!string.IsNullOrEmpty(id) && cue != null && cue.Clip != null && cue.Loop == loop, description + "可解析且循环规则正确：" + id);
        }

        private static T Ref<T>(Object target, string field) where T : Object => Property(target, field).objectReferenceValue as T;
        private static bool Bool(Object target, string field) => Property(target, field).boolValue;
        private static string String(Object target, string field) => Property(target, field).stringValue;
        private static SerializedProperty Property(Object target, string field)
        {
            var property = new SerializedObject(target).FindProperty(field);
            if (property == null) throw new InvalidOperationException(target.GetType().Name + "缺少字段" + field);
            return property;
        }

        private static T[] InScene<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static void Check(bool passed, string description) => _result.checks.Add(new CheckRecord { scene = _scene, description = description, passed = passed });

        private static bool SameSceneSetup(SceneSetup[] before, SceneSetup[] after)
        {
            if (before.Length != after.Length) return false;
            for (int i = 0; i < before.Length; i++)
                if (before[i].path != after[i].path || before[i].isLoaded != after[i].isLoaded || before[i].isActive != after[i].isActive) return false;
            return true;
        }
    }
}
