using System;
using System.Linq;
using Perception.Audio;
using Perception.Flow;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    public static partial class AudioIntegrationSetup
    {
        private static void ConfigureRequirements(Scene scene, MusicManager music, SfxManager sfx, SfxLibrary library)
        {
            var director = music.transform.parent.GetComponent<GameplayAudioDirector>();
            var player = GameFind<PlayerController>(scene).SingleOrDefault();
            var field = GameFind<SoundField>(scene).SingleOrDefault();
            var hud = GameFind<EmergenceHudView>(scene).FirstOrDefault();
            GameSetIfEmpty(director, "_hudView", hud);
            var title = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(item => item.name == "Title Overlay");
            GameSetIfEmpty(director, "_titleOverlay", title != null ? title.gameObject : null);

            bool firstInstall = director.transform.Find("Requirement Cues") == null;
            if (scene.path == GameSceneCatalog.GetPath(GameSceneId.Ending) && firstInstall)
                GameSetBool(director, "_autoPlayEnding", true);
            FillRoomAtmospheres(director, scene);

            var npcAudio = GetOrAdd<NpcDialogueAudioFeedback>(director.gameObject);
            GameSetIfEmpty(npcAudio, "_sfx", sfx);
            GameSetIfEmpty(npcAudio, "_director", director);
            GameSetIfEmpty(npcAudio, "_interaction", player != null ? player.GetComponent<InteractionController>() : null);
            FillNpcBindings(npcAudio, GameFind<SingingNpc>(scene));

            var load = player != null ? player.GetComponent<HearingNoiseLoad>() : null;
            if (load != null)
            {
                var risk = GetOrAdd<HearingRiskAudioFeedback>(director.gameObject);
                GameSetIfEmpty(risk, "_sfx", sfx);
                GameSetIfEmpty(risk, "_director", director);
                GameSetIfEmpty(risk, "_load", load);
                GameSetIfEmpty(risk, "_health", player.GetComponent<Health>());
            }
            foreach (var panel in GameFind<PasswordPanel>(scene))
            {
                var feedback = GetOrAdd<PasswordAudioFeedback>(panel.gameObject);
                GameSetIfEmpty(feedback, "_panel", panel);
                GameSetIfEmpty(feedback, "_sfx", sfx);
                GameSetIfEmpty(feedback, "_director", director);
            }
            // 拉手有真实用户状态事件，只留专属开合声，去掉上一轮通用点击路径。
            foreach (var feedback in GameFind<UiAudioFeedback>(scene))
            {
                var button = feedback.GetComponent<UnityEngine.UI.Button>();
                if (button == null || hud == null) continue;
                bool controlsHud = Enumerable.Range(0, button.onClick.GetPersistentEventCount()).Any(i =>
                    button.onClick.GetPersistentTarget(i) == hud && button.onClick.GetPersistentMethodName(i) == "ToggleCluster");
                if (controlsHud) Undo.DestroyObjectImmediate(feedback);
            }
            CreateRequirementEntries(director, sfx, library, field);
        }

        private static void FillNpcBindings(NpcDialogueAudioFeedback feedback, SingingNpc[] npcs)
        {
            var serialized = new SerializedObject(feedback);
            var bindings = serialized.FindProperty("_bindings");
            foreach (var npc in npcs)
            {
                bool exists = Enumerable.Range(0, bindings.arraySize).Any(i =>
                    bindings.GetArrayElementAtIndex(i).FindPropertyRelative("_npc").objectReferenceValue == npc);
                if (exists) continue;
                int slot = bindings.arraySize;
                bindings.InsertArrayElementAtIndex(slot);
                var binding = bindings.GetArrayElementAtIndex(slot);
                binding.FindPropertyRelative("_npc").objectReferenceValue = npc;
                // 身份与台词未定稿，只交替占位音色，并把显式对象引用保存在 Inspector。
                bool alternate = slot % 2 == 1;
                binding.FindPropertyRelative("_conversationStartCue").stringValue = alternate ? "NPC_CORRIDOR_CUE" : "NPC_ENTRANCE_CUE";
                var lines = binding.FindPropertyRelative("_lineCues");
                lines.arraySize = 2;
                lines.GetArrayElementAtIndex(0).stringValue = alternate ? "NPC_TEXT_CORRIDOR_A" : "NPC_TEXT_ENTRANCE_A";
                lines.GetArrayElementAtIndex(1).stringValue = alternate ? "NPC_TEXT_CORRIDOR_B" : "NPC_TEXT_ENTRANCE_B";
                var note = binding.FindPropertyRelative("_roleNote");
                if (note != null) note.stringValue = "占位音色" + (alternate ? "B" : "A") + "；入口/走廊身份和正式台词待确认";
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void FillRoomAtmospheres(GameplayAudioDirector director, Scene scene)
        {
            var serialized = new SerializedObject(director);
            var rooms = serialized.FindProperty("_rooms");
            var flow = GameFind<SceneFlowController>(scene).FirstOrDefault();
            bool legacy = scene.path == MainScenePath;
            for (int slot = 0; slot < rooms.arraySize; slot++)
            {
                int index = legacy ? slot : flow != null ?
                    flow.SceneId == GameSceneId.Level02Snowfield ? 1 :
                    flow.SceneId == GameSceneId.Level03UndergroundRain ? 2 :
                    flow.SceneId == GameSceneId.Level05StarNight ? 4 : -1 : -1;
                var room = rooms.GetArrayElementAtIndex(slot);
                var ambient = room.FindPropertyRelative("_ambientCue");
                if (string.IsNullOrEmpty(ambient.stringValue))
                    ambient.stringValue = index == 1 || index == 2 ? "SNOW_AIR_LOOP" : index == 4 ? "STAR_NIGHT_AIR_LOOP" : string.Empty;
                if (index != 2) continue;
                var second = room.FindPropertyRelative("_secondaryAmbientCue");
                if (string.IsNullOrEmpty(second.stringValue)) second.stringValue = "INNERWORLD_AMBIENCE_LOOP";
                if (room.FindPropertyRelative("_label").stringValue == "第三关 · 雨关候选待确认")
                    room.FindPropertyRelative("_label").stringValue = "第三关 · 地下雪地（音乐候选待确认）";
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateRequirementEntries(GameplayAudioDirector director, SfxManager sfx, SfxLibrary library, SoundField field)
        {
            var parent = director.transform.Find("Requirement Cues");
            if (parent == null)
            {
                var created = new GameObject("Requirement Cues");
                created.transform.SetParent(director.transform, false);
                parent = created.transform;
            }
            string[] requirements = {
                "AUD-02", "AUD-02", "AUD-05", "AUD-05", "AUD-05", "AUD-06", "AUD-06",
                "AUD-07", "AUD-07", "AUD-07", "AUD-10", "AUD-10", "AUD-11", "AUD-15",
                "AUD-16", "AUD-16", "AUD-16", "AUD-26", "AUD-31", "AUD-31", "AUD-31",
                "AUD-32", "AUD-32", "AUD-32", "AUD-35", "AUD-35", "AUD-35", "AUD-36", "AUD-36" };
            string[] ids = {
                "LIE_VEIL_A", "LIE_VEIL_B", "ATTACK_PREPARE", "ATTACK_WARNING", "ATTACK_STRIKE", "DIRECTION_BEACON_MONO", "DIRECTION_DROP_MONO",
                "BULLET_LOCK", "BULLET_PREVIEW_TICK", "BULLET_CANCEL", "RAIN_VEIL_LOOP", "RAIN_HEAVY_LOOP", "SHADOW_LAST_POSITION", "RETRY_RESET",
                "INNERWORLD_FALL", "INNERWORLD_RETURN", "INNERWORLD_AMBIENCE_LOOP", "UI_SENSE_SELECT", "PIPE_KNOCK_A", "PIPE_KNOCK_B", "PIPE_KNOCK_C",
                "RADIO_ON", "RADIO_OFF", "RADIO_STATIC_LOOP", "WORLD_WIND_LOOP", "WORLD_CHIME_TICK", "WORLD_DOOR_RATTLE", "WEATHER_SHIFT_SNOW", "WEATHER_SHIFT_PETALS" };
            for (int i = 0; i < ids.Length; i++)
            {
                string name = requirements[i] + " " + ids[i] + " (待玩法)";
                var child = parent.Find(name);
                if (child == null)
                {
                    var created = new GameObject(name);
                    created.transform.SetParent(parent, false);
                    child = created.transform;
                }
                var cue = GetOrAdd<AudioCueTrigger>(child.gameObject);
                GameSetIfEmpty(cue, "_sfx", sfx);
                GameSetIfEmpty(cue, "_director", director);
                GameSetStringIfEmpty(cue, "_requirementId", requirements[i]);
                GameSetStringIfEmpty(cue, "_cueId", ids[i]);
                AudioCue asset = library.Resolve(ids[i]);
                if (asset != null && asset.Loop) GameSetBool(cue, "_loop", true);
                bool spatial = requirements[i] == "AUD-06" || requirements[i] == "AUD-31" ||
                    ids[i] == "WORLD_CHIME_TICK" || ids[i] == "WORLD_DOOR_RATTLE";
                if (!spatial) continue;
                GameSetBool(cue, "_requiresSpatialSource", true);
                if (field == null) continue;
                var emitter = GameEmitter(child, "Spatial Source (位置待配置)", ids[i], field, library);
                GameSetIfEmpty(cue, "_spatialEmitter", emitter);
            }
        }
    }
}
