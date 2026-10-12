using System;
using System.Linq;
using Perception.AI;
using Perception.Audio;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    public static partial class AudioIntegrationSetup
    {
        static partial void ConfigureGameplay(Scene scene, MusicManager music, SfxManager sfx, MusicLibrary musicLibrary, SfxLibrary sfxLibrary)
        {
            PlayerController player = GameFind<PlayerController>(scene).SingleOrDefault();
            SenseController senses = player != null ? player.GetComponent<SenseController>() : null;
            Health health = player != null ? player.GetComponent<Health>() : null;
            PlayerRespawn respawn = GameFind<PlayerRespawn>(scene).SingleOrDefault();
            SoundField field = GameFind<SoundField>(scene).SingleOrDefault();
            LevelFlow flow = GameFind<LevelFlow>(scene).SingleOrDefault();
            GameplayAudioDirector director = GetOrAdd<GameplayAudioDirector>(music.transform.parent.gameObject);
            GameSet(director, "_music", music);
            GameSet(director, "_sfx", sfx);
            GameSet(director, "_senses", senses);
            GameSet(director, "_health", health);
            GameSet(director, "_respawn", respawn);
            GameSet(director, "_flow", flow);
            GameSet(director, "_opening", GameFind<OpeningSequenceController>(scene).FirstOrDefault());
            GameSetBool(director, "_openingScene", scene.path == GameSceneCatalog.GetPath(GameSceneId.Opening));
            GameSet(director, "_interaction", player != null ? player.GetComponent<InteractionController>() : null);
            GameSet(director, "_projectileReceiver", player != null ? player.GetComponent<TouchDamageReceiver>() : null);
            GameSetArray(director, "_textPresenters", GameFind<ScreenTextPresenter>(scene).Cast<Object>().ToArray());
            ConfigureRooms(director, scene, flow != null ? flow.transform : null, respawn);

            foreach (HearingPresenter hearing in GameFind<HearingPresenter>(scene)) GameSet(hearing, "_sfxManager", sfx);
            foreach (HearingNoisePresenter noise in GameFind<HearingNoisePresenter>(scene))
            {
                GameSet(noise, "_sfxManager", sfx);
                GameSetIfEmpty(noise, "_library", sfxLibrary);
                GameSetStringIfEmpty(noise, "_noiseCueId", "RADIO_STATIC_LOOP");
            }

            // 已有素材转入集中库：声音本身不变，后续可直接在库换挂。未知本地素材仍保留覆盖。
            foreach (SoundEmitter emitter in GameFind<SoundEmitter>(scene))
            {
                GameSetIfEmpty(emitter, "_library", sfxLibrary);
                SerializedObject serialized = new SerializedObject(emitter);
                SerializedProperty clip = serialized.FindProperty("_clip");
                string assetPath = AssetDatabase.GetAssetPath(clip.objectReferenceValue);
                string id = assetPath == "Assets/Audioi/bg.ogg" ? "EXISTING_NPC_SONG" :
                    assetPath == "Assets/Audioi/press.ogg" ? "EXISTING_PLATE" :
                    assetPath == "Assets/Audioi/door.ogg" ? "EXISTING_DOOR" : null;
                if (id != null && serialized.FindProperty("_library").objectReferenceValue == sfxLibrary &&
                    string.IsNullOrEmpty(serialized.FindProperty("_cueId").stringValue))
                {
                    serialized.FindProperty("_cueId").stringValue = id;
                    clip.objectReferenceValue = null;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            foreach (DarknessWatcherPresenter shadow in GameFind<DarknessWatcherPresenter>(scene))
            {
                GameSetIfEmpty(shadow, "_library", sfxLibrary);
                SerializedObject serialized = new SerializedObject(shadow);
                var active = serialized.FindProperty("_activeClip");
                if (AssetDatabase.GetAssetPath(active.objectReferenceValue) == "Assets/Audioi/mao.wav" &&
                    serialized.FindProperty("_library").objectReferenceValue == sfxLibrary &&
                    string.IsNullOrEmpty(serialized.FindProperty("_activeCueId").stringValue))
                {
                    serialized.FindProperty("_activeCueId").stringValue = "EXISTING_HEARING_NOISE";
                    active.objectReferenceValue = null;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 正式场景骨架尚无玩家和声场，只预置管理器与本关曲目，不凭空创建玩法对象。
            if (field == null) return;
            foreach (PressurePlate plate in GameFind<PressurePlate>(scene)) ConfigureMechanism(plate.gameObject, field, sfxLibrary, "PLATE_CONNECT");
            foreach (Door door in GameFind<Door>(scene)) ConfigureMechanism(door.gameObject, field, sfxLibrary, "EXIT_DOOR_OPEN");
            foreach (PushableBox box in GameFind<PushableBox>(scene))
            {
                WorldAudioRelay relay = GetOrAdd<WorldAudioRelay>(box.gameObject);
                GameSet(relay, "_playerHealth", health);
                GameSet(relay, "_box", box);
                GameSet(relay, "_boxBody", box.GetComponent<Rigidbody2D>());
                GameSet(relay, "_boxStartEmitter", GameEmitter(box.transform, "Audio - Box Start", "BOX_MOVE_START", field, sfxLibrary));
                GameSet(relay, "_boxMovementEmitter", GameEmitter(box.transform, "Audio - Box Move", "BOX_MOVE_LOOP", field, sfxLibrary));
                GameSet(relay, "_boxStopEmitter", GameEmitter(box.transform, "Audio - Box Stop", "BOX_MOVE_STOP", field, sfxLibrary));
            }
            foreach (DualPlateCharge charge in GameFind<DualPlateCharge>(scene))
            {
                WorldAudioRelay relay = GetOrAdd<WorldAudioRelay>(charge.gameObject);
                GameSet(relay, "_playerHealth", health);
                GameSet(relay, "_charge", charge);
                GameSet(relay, "_chargeStartEmitter", GameEmitter(charge.transform, "Audio - Charge Start", "CHARGE_START", field, sfxLibrary));
                GameSet(relay, "_chargeLoopEmitter", GameEmitter(charge.transform, "Audio - Charge Loop", "CHARGE_ACTIVE_LOOP", field, sfxLibrary));
                GameSet(relay, "_chargeReleaseEmitter", GameEmitter(charge.transform, "Audio - Charge Release", "CHARGE_RELEASE", field, sfxLibrary));
                GameSet(relay, "_chargeCompleteEmitter", GameEmitter(charge.transform, "Audio - Charge Complete", "CHARGE_COMPLETE", field, sfxLibrary));
            }
            foreach (EnemyBrain enemy in GameFind<EnemyBrain>(scene))
            {
                WorldAudioRelay relay = GetOrAdd<WorldAudioRelay>(enemy.gameObject);
                GameSet(relay, "_playerHealth", health);
                GameSet(relay, "_enemy", enemy);
                GameSet(relay, "_enemyBody", enemy.GetComponent<Rigidbody2D>());
                GameSet(relay, "_enemyNoticeEmitter", GameEmitter(enemy.transform, "Audio - Notice", "SHADOW_ROAR_NOTICE", field, sfxLibrary));
                GameSetArray(relay, "_enemyStepEmitters", new Object[] {
                    GameEmitter(enemy.transform, "Audio - Step A", "SHADOW_STEP_A", field, sfxLibrary),
                    GameEmitter(enemy.transform, "Audio - Step B", "SHADOW_STEP_B", field, sfxLibrary),
                    GameEmitter(enemy.transform, "Audio - Step C", "SHADOW_STEP_C", field, sfxLibrary) });
            }
            foreach (Button button in GameFind<Button>(scene))
            {
                // 感官操作使用同一真实状态事件，键盘/按钮不会叠出两条声音路径。
                if (button.GetComponentInParent<SenseToggleButton>(true) != null ||
                    button.GetComponent<EmergenceDrawerHandle>() != null ||
                    Enumerable.Range(0, button.onClick.GetPersistentEventCount()).Any(i =>
                        button.onClick.GetPersistentTarget(i) is EmergenceHudView &&
                        button.onClick.GetPersistentMethodName(i) == "ToggleCluster"))
                {
                    UiAudioFeedback duplicate = button.GetComponent<UiAudioFeedback>();
                    if (duplicate != null) Undo.DestroyObjectImmediate(duplicate);
                    continue;
                }
                UiAudioFeedback feedback = GetOrAdd<UiAudioFeedback>(button.gameObject);
                GameSet(feedback, "_sfx", sfx);
                GameSet(feedback, "_director", director);
                string lower = button.name.ToLowerInvariant();
                string id = lower.Contains("retry") ? "UI_RETRY" :
                    lower.Contains("close") || lower.Contains("back") || lower.Contains("resume") ? "UI_BACK" :
                    lower.Contains("confirm") || lower.Contains("start") ? "UI_CONFIRM" : "UI_TAP_01";
                GameSetStringIfEmpty(feedback, "_cueId", id);
                GameSetBool(feedback, "_independentOfHearing", HasAncestorName(button.transform, "Title Overlay"));
            }
        }

        private static bool HasAncestorName(Transform target, string name)
        {
            for (Transform t = target; t != null; t = t.parent) if (t.name == name) return true;
            return false;
        }

        private static void ConfigureRooms(GameplayAudioDirector director, Scene scene, Transform flow, PlayerRespawn respawn)
        {
            SerializedObject serialized = new SerializedObject(director);
            var rooms = serialized.FindProperty("_rooms");
            // 安装第二次不覆盖用户已调整的场景音乐配置。
            if (rooms.arraySize > 0) return;
            bool integrated = scene.path == MainScenePath;
            SceneFlowController sceneFlow = GameFind<SceneFlowController>(scene).SingleOrDefault();
            int singleIndex = -1;
            if (!integrated && sceneFlow != null)
            {
                switch (sceneFlow.SceneId)
                {
                    case GameSceneId.Level01SunlitCourtyard: singleIndex = 0; break;
                    case GameSceneId.Level02Snowfield: singleIndex = 1; break;
                    case GameSceneId.Level03UndergroundRain: singleIndex = 2; break;
                    case GameSceneId.Level04Ocean: singleIndex = 3; break;
                    case GameSceneId.Level05StarNight: singleIndex = 4; break;
                }
            }
            rooms.arraySize = integrated ? 5 : singleIndex >= 0 ? 1 : 0;
            string[] names = { "respawn", "respawn1", "respawn2", "respawn3", "respawn4" };
            string[] labels = { "第一关 · 视觉", "第二关 · 听觉", "第三关 · 雨关候选待确认", "第四关 · 海底", "第五关 · 星夜" };
            string[] ids = { "L01_VISION_ON_cue_file", "L02_NORMAL_cue_file", "NEW_RAIN_CANDIDATE", "NEW_L04_THEME", "BGM06" };
            for (int slot = 0; slot < rooms.arraySize; slot++)
            {
                int i = integrated ? slot : singleIndex;
                var room = rooms.GetArrayElementAtIndex(slot);
                Transform checkpoint = integrated && flow != null ? flow.Find(names[i]) : null;
                if (checkpoint == null && respawn != null) checkpoint = respawn.CurrentRespawnPoint;
                room.FindPropertyRelative("_label").stringValue = labels[i];
                room.FindPropertyRelative("_checkpoint").objectReferenceValue = checkpoint;
                var additional = room.FindPropertyRelative("_additionalCheckpoints");
                Transform snowCheckpoint = integrated ? scene.GetRootGameObjects()
                    .Where(root => root.name == "respawn (1)").Select(root => root.transform).SingleOrDefault()
                    : null;
                additional.arraySize = i == 1 && snowCheckpoint != null ? 1 : 0;
                if (additional.arraySize > 0) additional.GetArrayElementAtIndex(0).objectReferenceValue = snowCheckpoint;
                room.FindPropertyRelative("_normalCue").stringValue = ids[i];
                room.FindPropertyRelative("_visionOffCue").stringValue = i == 0 ? "L01_VISION_OFF_cue_file" : string.Empty;
                room.FindPropertyRelative("_smellCue").stringValue = i == 1 ? "L02_VISION_OFF_SMELL_ON_cue_file" : string.Empty;
                room.FindPropertyRelative("_touchOffCue").stringValue = i == 3 ? "NEW_TOUCH_OFF_BGM" : string.Empty;
                room.FindPropertyRelative("_ambientCue").stringValue = i == 3 ? "SEA_ROOM_AIR_LOOP" : string.Empty;
                room.FindPropertyRelative("_secondaryAmbientCue").stringValue = i == 3 ? "SEA_OUTSIDE_WATER_LOOP" : string.Empty;
                room.FindPropertyRelative("_requireVisionUnlock").boolValue = true;
                room.FindPropertyRelative("_requireHearingUnlock").boolValue = i == 1;
                room.FindPropertyRelative("_gateWithHearing").boolValue = false;
                room.FindPropertyRelative("_provisional").boolValue = i == 2;
                if (checkpoint == null && integrated) Debug.LogWarning("音频房间缺少重生点引用：" + labels[i], director);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureMechanism(GameObject target, SoundField field, SfxLibrary library, string cueId)
        {
            SoundEmitter emitter = GetOrAdd<SoundEmitter>(target);
            GameSet(emitter, "_field", field);
            GameSetIfEmpty(emitter, "_library", library);
            SerializedObject serialized = new SerializedObject(emitter);
            if (serialized.FindProperty("_clip").objectReferenceValue == null &&
                string.IsNullOrEmpty(serialized.FindProperty("_cueId").stringValue))
            {
                serialized.FindProperty("_cueId").stringValue = cueId;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            GetOrAdd<MechanismSoundRelay>(target);
        }

        private static SoundEmitter GameEmitter(Transform parent, string name, string cueId, SoundField field, SfxLibrary library)
        {
            Transform child = parent.Find(name);
            if (child == null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                child = go.transform;
            }
            bool createdEmitter = child.GetComponent<SoundEmitter>() == null;
            SoundEmitter emitter = GetOrAdd<SoundEmitter>(child.gameObject);
            GameSet(emitter, "_field", field);
            GameSetIfEmpty(emitter, "_library", library);
            GameSetStringIfEmpty(emitter, "_cueId", cueId);
            // 单次声纹不人为占住六路声部；有声片段自身长度仍受 SoundEmitter 保证。
            SerializedObject serialized = new SerializedObject(emitter);
            if (createdEmitter) serialized.FindProperty("_duration").floatValue = 0.08f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return emitter;
        }

        private static T[] GameFind<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static void GameSet(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) throw new InvalidOperationException(target.GetType().Name + " 缺少 " + field);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void GameSetString(Object target, string field, string value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void GameSetIfEmpty(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property.objectReferenceValue != null) return;
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void GameSetStringIfEmpty(Object target, string field, string value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (!string.IsNullOrEmpty(property.stringValue)) return;
            property.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void GameSetBool(Object target, string field, bool value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void GameSetArray(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            var array = serialized.FindProperty(field);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
