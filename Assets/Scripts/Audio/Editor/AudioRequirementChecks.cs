using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Perception.Audio;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离工程中验证新增表现钩子的边沿与暂停边界，不保存场景、不依赖声卡听审。</summary>
    public static class AudioRequirementChecks
    {
        private static int _assertions;
        [Serializable] private sealed class Result { public bool success; public int assertions; public string error; }

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("只供隔离工程批量运行。");
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception) { Finish(exception); }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            try { RunInPlayMode(); Finish(null); }
            catch (Exception exception) { Finish(exception); }
        }

        private static void Finish(Exception exception)
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "AudioRequirementChecksResult.json"));
            File.WriteAllText(path, JsonUtility.ToJson(new Result { success = exception == null, assertions = _assertions, error = exception?.ToString() }, true), new UTF8Encoding(false));
            if (exception == null) Debug.Log("AUDIO_REQUIREMENT_CHECKS_PASS assertions=" + _assertions);
            else Debug.LogException(exception);
            EditorApplication.Exit(exception == null ? 0 : 1);
        }

        public static void RunInPlayMode()
        {
            _assertions = 0;
            bool wasPaused = AudioListener.pause;
            float oldTimeScale = Time.timeScale;
            var root = new GameObject("Audio Requirement Temporary");
            root.SetActive(false);
            var clip = AudioClip.Create("Requirement check silence", 48000, 1, 48000, false);
            var musicLibrary = ScriptableObject.CreateInstance<MusicLibrary>();
            var sfxLibrary = ScriptableObject.CreateInstance<SfxLibrary>();
            try
            {
                AudioListener.pause = false;
                Time.timeScale = 1f;
                Set(musicLibrary, "_cues", new List<AudioCue>
                {
                    new AudioCue("BGM01", clip, true), new AudioCue("room", clip), new AudioCue("NEW_END_VOCAL", clip)
                });
                string[] ids = { "NPC_ENTRANCE_CUE", "NPC_CORRIDOR_CUE", "NPC_TEXT_ENTRANCE_A", "NPC_TEXT_ENTRANCE_B", "NPC_TEXT_CORRIDOR_A", "NPC_TEXT_CORRIDOR_B", "UI_DOCK_OPEN", "UI_DOCK_CLOSE", "HEARING_DANGER_WARNING", "HEARING_RECOVERY", "DEATH_TEXT_APPEAR", "UI_CONFIRM", "UI_UNAVAILABLE", "UI_BACK" };
                Set(sfxLibrary, "_cues", ids.Select(id => new AudioCue(id, clip, false, 1f, 0f, 0f, id == "HEARING_DANGER_WARNING" ? 1f : 0f)).ToList());
                var sourceA = root.AddComponent<AudioSource>();
                var sourceB = root.AddComponent<AudioSource>();
                var music = root.AddComponent<MusicManager>();
                Set(music, "_library", musicLibrary); Set(music, "_primarySource", sourceA); Set(music, "_secondarySource", sourceB);
                var sfx = root.AddComponent<SfxManager>(); Set(sfx, "_library", sfxLibrary);
                var field = root.AddComponent<SoundField>();
                var senses = root.AddComponent<SenseController>();
                Set(senses, "_initialUnlocked", SenseKind.All); Set(senses, "_initialEnabled", SenseKind.All);
                var health = root.AddComponent<Health>();
                var player = root.AddComponent<PlayerController>();
                var interaction = root.AddComponent<InteractionController>();
                Set(interaction, "_senses", senses); Set(interaction, "_player", player);
                var load = root.AddComponent<HearingNoiseLoad>(); Set(load, "_senses", senses); Set(load, "_health", health);
                var hud = root.AddComponent<EmergenceHudView>(); Set(hud, "_player", player); Set(hud, "_senses", senses); Set(hud, "_interaction", interaction);
                var title = new GameObject("Title Overlay"); title.transform.SetParent(root.transform); title.SetActive(false);
                var director = root.AddComponent<GameplayAudioDirector>();
                Set(director, "_music", music); Set(director, "_sfx", sfx); Set(director, "_senses", senses); Set(director, "_interaction", interaction); Set(director, "_hudView", hud); Set(director, "_titleOverlay", title);
                var npcAudio = root.AddComponent<NpcDialogueAudioFeedback>();
                Set(npcAudio, "_sfx", sfx); Set(npcAudio, "_director", director); Set(npcAudio, "_interaction", interaction);
                SingingNpc entrance = MakeNpc(root, field, clip, "Entrance");
                SingingNpc corridor = MakeNpc(root, field, clip, "Corridor");
                SingingNpc unknown = MakeNpc(root, field, clip, "Unknown");
                var entranceBinding = new NpcDialogueAudioFeedback.NpcAudioBinding();
                Set(entranceBinding, "_npc", entrance); Set(entranceBinding, "_conversationStartCue", "NPC_ENTRANCE_CUE");
                var corridorBinding = new NpcDialogueAudioFeedback.NpcAudioBinding();
                Set(corridorBinding, "_npc", corridor); Set(corridorBinding, "_conversationStartCue", "NPC_CORRIDOR_CUE"); Set(corridorBinding, "_lineCues", new[] { "NPC_TEXT_CORRIDOR_A", "NPC_TEXT_CORRIDOR_B" });
                Set(npcAudio, "_bindings", new[] { entranceBinding, corridorBinding });
                var areaObject = new GameObject("Noise test area"); areaObject.transform.SetParent(root.transform);
                var area = areaObject.AddComponent<HearingNoiseArea>(); Set(area, "_overloadSeconds", 20f);
                var risk = root.AddComponent<HearingRiskAudioFeedback>();
                Set(risk, "_sfx", sfx); Set(risk, "_director", director); Set(risk, "_load", load); Set(risk, "_health", health);
                root.SetActive(true);
                CheckMusicEditorCaches(music);

                Set(interaction, "_speaker", entrance); Set(interaction, "_lineIndex", 0); Call(npcAudio, "LateUpdate");
                Check(CountCue(sfx, "NPC_ENTRANCE_CUE") == 1 && CountCue(sfx, "NPC_TEXT_ENTRANCE_A") == 0, "入口首句只播交流引子，不叠字音");
                sfx.StopAll(); Call(npcAudio, "LateUpdate"); Check(sfx.ActiveVoiceCount == 0, "持续同句不会每帧重播");
                Set(interaction, "_lineIndex", 1); Call(npcAudio, "LateUpdate"); Check(CountCue(sfx, "NPC_TEXT_ENTRANCE_A") == 1, "入口换到实际下一句播放句音");
                sfx.StopAll(); Set(interaction, "_speaker", corridor); Set(interaction, "_lineIndex", 0); Call(npcAudio, "LateUpdate"); Check(CountCue(sfx, "NPC_CORRIDOR_CUE") == 1, "走廊显式绑定不同交流引子");
                sfx.StopAll(); Set(interaction, "_lineIndex", 1); Call(npcAudio, "LateUpdate"); Check(CountCue(sfx, "NPC_TEXT_CORRIDOR_A") == 1, "走廊换句使用走廊字音");
                sfx.StopAll(); Set(interaction, "_speaker", unknown); Set(interaction, "_lineIndex", 0); Call(npcAudio, "LateUpdate"); Check(CountCue(sfx, "NPC_TEXT_ENTRANCE_A") == 1, "未配置 NPC 保持入口字音，不猜真假");
                Check(entrance.GetComponent<SoundEmitter>().IsLooping && corridor.GetComponent<SoundEmitter>().IsLooping, "音频观察者不修改 NPC 原有持续歌声");
                Set(interaction, "_speaker", null); Call(npcAudio, "LateUpdate"); Check(sfx.ActiveVoiceCount == 0, "交流结束或离开时清理该 NPC 提示声"); sfx.StopAll();

                Set(load, "<CurrentArea>k__BackingField", area); Set(load, "<Load>k__BackingField", 0.2f); Call(risk, "LateUpdate");
                Check(CountCue(sfx, "HEARING_DANGER_WARNING") == 0, "未达临界的暴露不抢播危险预警");
                sfx.StopAll(); senses.TrySetEnabled(SenseKind.Hearing, false); Call(risk, "LateUpdate"); senses.TrySetEnabled(SenseKind.Hearing, true); Call(risk, "LateUpdate");
                Check(CountCue(sfx, "HEARING_DANGER_WARNING") == 0 && Mathf.Approximately(load.Load, 0.2f), "快速听觉切换不刷进入预警也不清负荷");
                Set(load, "<Load>k__BackingField", 0.9f); Call(risk, "LateUpdate"); Check(CountCue(sfx, "HEARING_DANGER_WARNING") == 1, "临界负荷有单独一次预警");
                // StopAll 清除了管理器自身的最小间隔记录；后面的无声只能由风险周期去重产生。
                sfx.StopAll(); Set(load, "<Load>k__BackingField", 0.8f); Call(risk, "LateUpdate"); Set(load, "<Load>k__BackingField", 0.9f); Call(risk, "LateUpdate"); Check(sfx.ActiveVoiceCount == 0, "同一未恢复暴露周期不会在临界附近刷预警，验证不依赖音效1秒节流");
                Set(load, "<CurrentArea>k__BackingField", null); Set(load, "<Load>k__BackingField", 0f); Call(risk, "LateUpdate"); Check(CountCue(sfx, "HEARING_RECOVERY") == 1, "实际自然恢复到零有弱反馈");
                sfx.StopAll(); Call(risk, "LateUpdate"); Check(sfx.ActiveVoiceCount == 0 && Mathf.Approximately(area.LoadPerSecond, 0.05f), "归零不重复，区域20秒规则保持");
                Set(load, "<CurrentArea>k__BackingField", area); Set(load, "<Load>k__BackingField", 0.9f); Call(risk, "LateUpdate"); Check(CountCue(sfx, "HEARING_DANGER_WARNING") == 1, "真实恢复后的新危险周期可以再次预警");
                Set(load, "<Load>k__BackingField", 0.5f); Call(risk, "LateUpdate"); health.Revive(0f); Set(load, "<Load>k__BackingField", 0f); sfx.StopAll(); Call(risk, "LateUpdate"); Check(sfx.ActiveVoiceCount == 0, "重生清零不冒充自然恢复");

                int userChanges = 0; hud.UserExpansionChanged += _ => userChanges++;
                Set(hud, "_expanded", true); hud.ToggleCluster(); Check(userChanges == 1 && CountCue(sfx, "UI_DOCK_CLOSE") == 1, "真实拉手收起只有一条状态反馈");
                sfx.StopAll(); hud.ToggleCluster(); Check(userChanges == 2 && CountCue(sfx, "UI_DOCK_OPEN") == 1, "真实拉手展开使用展开声");
                sfx.StopAll(); Set(interaction, "_speaker", entrance); Call(hud, "Refresh"); Check(!hud.IsExpanded && userChanges == 2 && sfx.ActiveVoiceCount == 0, "对话自动收起不冒充用户手势");
                Set(interaction, "_speaker", null); Call(hud, "Refresh"); Time.timeScale = 0f; hud.ToggleCluster(); Check(userChanges == 2, "暂停中拒绝的拉手操作不发假提示");

                music.Play("room", 0f); AudioListener.pause = true; title.SetActive(true); Call(director, "LateUpdate");
                Check(music.CurrentCueId == "BGM01" && (sourceA.ignoreListenerPause || sourceB.ignoreListenerPause), "标题真实显示时选标题音乐并允许暂停播放");
                Call(music, "Update");
                Check(music.CurrentCueId == "BGM01" && ((sourceA.ignoreListenerPause && sourceA.isPlaying) || (sourceB.ignoreListenerPause && sourceB.isPlaying)), "暂停中的标题声部在真实 MusicManager.Update 后仍播放，不误清为结束");
                Call(director, "LateUpdate"); Check(music.CurrentCueId == "BGM01", "持续显示标题不反复换曲");
                title.SetActive(false); Call(director, "LateUpdate"); Check(music.CurrentCueId == "room", "关闭标题恢复此前关卡选曲");
                Check(Time.timeScale == 0f && AudioListener.pause, "选曲不接管原流程暂停所有权");
                AudioListener.pause = false; Time.timeScale = 1f;
                Set(director, "_openingScene", true); title.SetActive(true); Call(director, "LateUpdate");
                Check(music.CurrentCueId == null, "无感官开场静默优先于误显的标题面板");
                Set(director, "_openingScene", false); title.SetActive(false);
                Set(director, "_autoPlayEnding", true); Call(director, "LateUpdate"); Check(music.CurrentCueId == "NEW_END_VOCAL", "独立结局可自动播放可配置人声占位，不选择分支");

                CheckTextPresenter(root, director, sfx);
                CheckPasswordAudio(root, director, sfx, senses);
            }
            finally
            {
                AudioListener.pause = wasPaused; Time.timeScale = oldTimeScale;
                Object.DestroyImmediate(root); Object.DestroyImmediate(clip); Object.DestroyImmediate(musicLibrary); Object.DestroyImmediate(sfxLibrary);
            }
        }

        private static void CheckMusicEditorCaches(MusicManager music)
        {
            object sources = Get(music, "_sources");
            try
            {
                Set(music, "_sources", null); Call(music, "OnValidate"); Check(true, "编辑期未 Awake 的空缓存 OnValidate 不异常");
                Set(music, "_sources", new AudioSource[0]); Call(music, "OnValidate"); Check(true, "编辑期零长度声部缓存 OnValidate 不越界");
                Set(music, "_sources", new AudioSource[] { null, null }); Call(music, "OnValidate"); Check(true, "编辑期含空引用的声部缓存 OnValidate 不异常");
                Set(music, "_sources", new AudioSource[] { null }); Call(music, "OnValidate"); Check(true, "编辑期声部缓存长度不足也不越界");
            }
            finally { Set(music, "_sources", sources); }
        }

        private static void CheckPasswordAudio(GameObject root, GameplayAudioDirector director, SfxManager sfx, SenseController senses)
        {
            bool previousAudioPause = AudioListener.pause;
            float previousTimeScale = Time.timeScale;
            var fixture = new GameObject("Password Audio Temporary"); fixture.SetActive(false); fixture.transform.SetParent(root.transform);
            try
            {
                var panel = fixture.AddComponent<PasswordPanel>();
                var feedback = fixture.AddComponent<PasswordAudioFeedback>(); Set(feedback, "_panel", panel); Set(feedback, "_sfx", sfx); Set(feedback, "_director", director);
                var doorObject = new GameObject("Password test door"); doorObject.transform.SetParent(fixture.transform);
                var blocker = doorObject.AddComponent<BoxCollider2D>(); blocker.isTrigger = false;
                var clearanceObject = new GameObject("Password test clearance"); clearanceObject.transform.SetParent(fixture.transform);
                var clearance = clearanceObject.AddComponent<ActorOverlapArea>(); clearance.GetComponent<BoxCollider2D>().isTrigger = true;
                var door = doorObject.AddComponent<Door>(); Set(door, "_blocker", blocker); Set(door, "_clearance", clearance);
                var terminalObject = new GameObject("Password test terminal"); terminalObject.transform.SetParent(fixture.transform);
                var terminal = terminalObject.AddComponent<PasswordTerminal>(); Set(terminal, "_door", door); Set(terminal, "_password", "1234");
                fixture.SetActive(true);
                sfx.StopAll(); Time.timeScale = 0.75f; AudioListener.pause = true;
                Check(panel.Open(terminal), "真实密码终端可打开面板");
                Check(panel.IsOpen && Time.timeScale == 0f && AudioListener.pause && CountCue(sfx, "UI_DOCK_OPEN") == 1, "密码面板持有暂停并播放一条开合反馈");
                Check(sfx.GetComponentsInChildren<AudioSource>().Any(source => source.clip != null && source.ignoreListenerPause), "密码界面提示明确忽略音频暂停");
                Check(!panel.Open(terminal) && CountCue(sfx, "UI_DOCK_OPEN") == 1, "重复打开被规则拒绝时不重复发声");
                sfx.StopAll(); Check(!panel.Confirm(), "真实错误密码保持失败结果");
                Check(panel.IsOpen && Time.timeScale == 0f && AudioListener.pause && CountCue(sfx, "UI_UNAVAILABLE") == 1 && CountCue(sfx, "UI_CONFIRM") == 0 && CountCue(sfx, "UI_BACK") == 0, "错误密码仅播无效反馈且不释放暂停");
                sfx.StopAll(); panel.Close();
                Check(!panel.IsOpen && Mathf.Approximately(Time.timeScale, 0.75f) && AudioListener.pause && CountCue(sfx, "UI_BACK") == 1, "主动关闭播返回声并恢复进入前的时间和音频暂停状态");
                panel.Close(); Check(CountCue(sfx, "UI_BACK") == 1, "已关闭面板不重复产生关闭反馈");

                senses.TrySetEnabled(SenseKind.Hearing, false); sfx.StopAll(); Check(panel.Open(terminal), "关闭听觉仍可实际打开密码终端");
                panel.Confirm(); panel.Close();
                Check(sfx.ActiveVoiceCount == 0 && Mathf.Approximately(Time.timeScale, 0.75f) && AudioListener.pause, "关闭听觉时密码开关和错误均不发声，也不改变原暂停所有权");
                senses.TrySetEnabled(SenseKind.Hearing, true); sfx.StopAll();
                Check(panel.Open(terminal), "再次打开未解锁的密码终端");
                for (int i = 0; i < 4; i++) terminal.StepDigit(i, i + 1);
                sfx.StopAll(); Check(panel.Confirm(), "真实正确密码通过原解锁逻辑");
                Check(terminal.IsUnlocked && !panel.IsOpen && CountCue(sfx, "UI_CONFIRM") == 1 && CountCue(sfx, "UI_BACK") == 0, "确认成功并自动关闭只播确认，不叠返回声");
                Check(Mathf.Approximately(Time.timeScale, 0.75f) && AudioListener.pause && terminal.EnteredCode == "1234", "成功关闭仍恢复原暂停状态并保留密码记录");
                sfx.StopAll(); Check(!panel.Open(terminal) && sfx.ActiveVoiceCount == 0, "已永久解锁终端不重开面板也不产生伪开声");
            }
            finally
            {
                Object.DestroyImmediate(fixture);
                AudioListener.pause = previousAudioPause; Time.timeScale = previousTimeScale;
            }
        }

        private static void CheckTextPresenter(GameObject root, GameplayAudioDirector director, SfxManager sfx)
        {
            var canvasObject = new GameObject("Text Check Canvas", typeof(RectTransform), typeof(Canvas)); canvasObject.transform.SetParent(root.transform);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var textObject = new GameObject("Text Check", typeof(RectTransform)); textObject.transform.SetParent(canvasObject.transform); textObject.SetActive(false);
            var label = textObject.AddComponent<TextMeshProUGUI>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/fonts/NotoSansSC-Medium.asset");
            Check(label.font != null, "逐字验证具备实际使用的中文 TMP 字库");
            label.rectTransform.sizeDelta = new Vector2(640f, 180f);
            var presenter = textObject.AddComponent<ScreenTextPresenter>(); Set(presenter, "_label", label);
            textObject.SetActive(true);
            int revealed = 0; int began = 0; int ended = 0; char lastCharacter = ' ';
            presenter.CharacterRevealed += (character, priority) => { revealed++; lastCharacter = character; };
            presenter.MessageBegan += (_, __) => began++;
            presenter.MessageEnded += (_, __) => ended++;
            Check(presenter.Show("甲，乙。", 100), "死亡字幕实际开始显示");
            Check(label.canvas != null && label.textInfo.characterCount == 4 && (int)Get(presenter, "_characterCount") == 4,
                "真实 Canvas 下 TMP 完成四字符排版，逐字验证不使用空网格");
            Set(presenter, "_elapsed", 0.3f); Call(presenter, "Update");
            Check(revealed == 1 && char.IsLetterOrDigit(lastCharacter), "掉帧同时显示多字也至多一次字音通知且跳过标点；events=" + revealed + " last=" + (int)lastCharacter + " visible=" + label.maxVisibleCharacters);
            int before = revealed; Call(presenter, "Update"); Check(revealed <= before + 1, "单帧实际显现事件有上限");
            presenter.Clear(); Check(began == 1 && ended == 1, "新增逐字事件保留 MessageBegan/Ended 原语义");
            sfx.StopAll(); Call(director, "OnMessage", "测试", 100); int startCount = sfx.ActiveVoiceCount;
            Set(director, "_nextTextCharacterTime", 0d); Call(director, "OnCharacterRevealed", '甲', 100);
            Check(sfx.ActiveVoiceCount == startCount, "默认死亡整句一次，不额外叠逐字音");
            Set(director, "_enableDeathTextCharacterSounds", true); Call(director, "OnMessage", "测试", 100); startCount = sfx.ActiveVoiceCount;
            Call(director, "OnCharacterRevealed", '甲', 100); Check(sfx.ActiveVoiceCount == startCount, "死亡起始声后有字音间隔，避免同帧叠加");
            Set(director, "_nextTextCharacterTime", 0d); Call(director, "OnCharacterRevealed", '乙', 100); int after = sfx.ActiveVoiceCount;
            Call(director, "OnCharacterRevealed", '丙', 100); Check(after == startCount + 1 && sfx.ActiveVoiceCount == after, "真实死亡字音受全局最小间隔限制");
        }

        private static SingingNpc MakeNpc(GameObject root, SoundField field, AudioClip clip, string name)
        {
            var gameObject = new GameObject(name); gameObject.transform.SetParent(root.transform);
            var emitter = gameObject.AddComponent<SoundEmitter>(); Set(emitter, "_field", field); Set(emitter, "_clip", clip);
            var npc = gameObject.AddComponent<SingingNpc>(); Set(npc, "_dialogue", new[] { "真实第一句", "真实第二句" }); return npc;
        }

        private static int CountCue(SfxManager sfx, string id)
        {
            int count = 0;
            foreach (object voice in (IList)Get(sfx, "_voices"))
            {
                AudioCue cue = (AudioCue)voice.GetType().GetField("Cue").GetValue(voice);
                if (cue != null && cue.Id == id) count++;
            }
            return count;
        }
        private static object Get(object target, string field) => target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        private static void Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, args);
        private static void Check(bool value, string message) { if (!value) throw new Exception("需求音频验证失败：" + message); _assertions++; }
    }
}
