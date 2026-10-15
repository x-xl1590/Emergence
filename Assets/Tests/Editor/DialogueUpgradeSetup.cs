using System;
using System.IO;
using System.Linq;
using Perception.Audio;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>增量接入双方立绘、首次独白与可编辑镜头；不替换原场景对象或存档身份。</summary>
    public static class DialogueUpgradeSetup
    {
        public const string ScenePath = "Assets/Scenes/GameScenes.unity";
        public const string TimelinePath = "Assets/Data/Dialogue/L01SixWatchers.playable";
        public const string AnimationPath = "Assets/Data/Dialogue/L01SixWatchers.anim";
        private const string PortraitPath = "Assets/Art/人物行走/exec-8bf8398c-60fc-48d4-b5c5-41ac8d386bba.png";
        private const string SnowmanPath = "Assets/Art/人物行走/singing-snowman.png";
        private const string FontPath = "Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-Regular SDF.asset";
        private const string RootName = "Dialogue Presentation 对话演出";
        private const string TriggerName = "L01_SixWatchersDialogue 六个身影独白";
        private static readonly Color Gold = new Color(.9f, .83f, .61f, 1f);

        [MenuItem("Perception/对话/接线第五关双压力板镜头")]
        public static void InstallDualPlateCamera()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("请在编辑模式打开 GameScenes。");
            // 使用已经摆放的 L05 区域，不另建触发器、不移动机关或玩家。
            var trigger = All<DialogueTrigger>(scene).Single(item => item.name == "L05");
            var sequence = trigger.GetComponentsInChildren<DialogueCameraSequence>(true).Single();
            var charge = All<DualPlateCharge>(scene).Single();
            var plates = new[] { Read<PressurePlate>(charge, "_plateA"), Read<PressurePlate>(charge, "_plateB") };
            if (plates.Any(item => item == null) || plates[0] == plates[1])
                throw new InvalidOperationException("原双板装置必须引用两个不同压力板。");
            plates = plates.OrderBy(item => item.transform.position.x).ToArray();
            var director = sequence.GetComponent<PlayableDirector>();
            var animator = sequence.GetComponent<Animator>();
            var follow = One<PlayerCameraFollow>(scene);
            if (director == null || animator == null) throw new InvalidOperationException("原镜头缺少 Director/Animator。");
            const string timelinePath = "Assets/Data/Dialogue/L05DualPlates.playable";
            const string animationPath = "Assets/Data/Dialogue/L05DualPlates.anim";
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelinePath);
            if (timeline == null)
            {
                var animation = AssetDatabase.LoadAssetAtPath<AnimationClip>(animationPath);
                if (animation == null)
                {
                    animation = new AnimationClip { name = "L05DualPlates 双板巡看", frameRate = 60f };
                    AnimationUtility.SetEditorCurve(animation, EditorCurveBinding.FloatCurve("", typeof(DialogueCameraSequence), "_blend"),
                        new AnimationCurve(new Keyframe(0, 0), new Keyframe(2, 1), new Keyframe(8, 1), new Keyframe(10, 0)));
                    AnimationUtility.SetEditorCurve(animation, EditorCurveBinding.FloatCurve("", typeof(DialogueCameraSequence), "_secondBlend"),
                        new AnimationCurve(new Keyframe(0, 0), new Keyframe(4, 0), new Keyframe(6, 1), new Keyframe(10, 1)));
                    AssetDatabase.CreateAsset(animation, animationPath);
                }
                timeline = ScriptableObject.CreateInstance<TimelineAsset>();
                timeline.name = "L05DualPlates 双压力板镜头";
                AssetDatabase.CreateAsset(timeline, timelinePath);
                var track = timeline.CreateTrack<AnimationTrack>(null, "Camera Blend 双板巡看");
                var clip = track.CreateClip(animation);
                clip.displayName = "左板停留 → 右板停留 → 返回后对白";
                clip.start = 0; clip.duration = 10;
                timeline.durationMode = TimelineAsset.DurationMode.BasedOnClips;
                EditorUtility.SetDirty(timeline);
            }
            Undo.RecordObject(director, "接线双板 Timeline");
            // 清除复制时保留的旧轨道绑定，第一关资源本身不作修改。
            if (director.playableAsset is TimelineAsset old)
                foreach (var track in old.GetOutputTracks()) director.ClearGenericBinding(track);
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.timeUpdateMode = UnityEngine.Playables.DirectorUpdateMode.Manual;
            foreach (var track in timeline.GetOutputTracks().OfType<AnimationTrack>()) director.SetGenericBinding(track, animator);
            var data = new SerializedObject(sequence);
            Required(data, "_viewCamera").objectReferenceValue = follow.GetComponent<Camera>();
            Required(data, "_cameraFollow").objectReferenceValue = follow;
            Required(data, "_director").objectReferenceValue = director;
            Required(data, "_focus").objectReferenceValue = plates[0].transform;
            Required(data, "_secondFocus").objectReferenceValue = plates[1].transform;
            Required(data, "_focusOffset").vector2Value = Vector2.zero;
            Required(data, "_focusSize").floatValue = 2.6f;
            Required(data, "_blend").floatValue = 0;
            Required(data, "_secondBlend").floatValue = 0;
            data.ApplyModifiedProperties();
            data = new SerializedObject(trigger);
            Required(data, "_flow").objectReferenceValue = One<DialogueFlow>(scene);
            Required(data, "_camera").objectReferenceValue = sequence;
            data.ApplyModifiedProperties();
            var identity = trigger.GetComponent<SaveIdentity>();
            if (identity == null) identity = Undo.AddComponent<SaveIdentity>(trigger.gameObject);
            // 复制区域可能继承第一关身份；仅修复本次副本，原身份不动。
            if (string.IsNullOrWhiteSpace(identity.Id) || All<SaveIdentity>(scene).Any(item => item != identity && item.Id == identity.Id))
                SetString(identity, "_id", Guid.NewGuid().ToString("N"));
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("DUAL_PLATE_CAMERA_SETUP_PASS：左板=" + plates[0].transform.position + "，右板=" + plates[1].transform.position + "；10 秒巡看结束再对白，区域位置和原文保留。");
        }

        [MenuItem("Perception/接入立绘对话与第一关镜头")]
        public static void Install()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("请先打开 GameScenes；接线菜单不会自动覆盖当前场景。");
            InstallInScene(scene);
            Debug.Log("立绘对话已增量接线，检查 Inspector 后保存场景；再次运行不会重置文案、位置或 Timeline 曲线。");
        }

        public static void BatchInstall()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("BatchInstall 仅供独立批处理工程使用。");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            InstallInScene(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存对话接线场景。");
            AssetDatabase.SaveAssets();
        }

        public static void InstallInScene(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("只能在已加载场景的编辑模式下接线。");
            var player = One<PlayerController>(scene);
            var view = One<NpcDialogueView>(scene);
            var interaction = player.GetComponent<InteractionController>();
            var senses = player.GetComponent<SenseController>();
            var motor = player.GetComponent<ActorMotor2D>();
            var health = player.GetComponent<Health>();
            var follow = One<PlayerCameraFollow>(scene);
            var camera = follow.GetComponent<Camera>();
            var music = One<MusicManager>(scene);
            var ui = scene.GetRootGameObjects().SingleOrDefault(go => go.name.StartsWith("50_UI", StringComparison.Ordinal));
            var hud = All<Canvas>(scene).SingleOrDefault(canvas => canvas.name == "Game HUD");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (interaction == null || senses == null || motor == null || health == null || camera == null || ui == null || hud == null || font == null)
                throw new InvalidOperationException("缺少玩家/相机/UI/中文字体的现有接线；未猜测替换目标。");
            var watchers = FindSixWatchers(scene);
            // 先验证新增字段存在，避免脚本编译尚未完成时只创建了一半对象。
            Required(new SerializedObject(view), "_flow");
            Required(new SerializedObject(interaction), "_dialogueFlow");
            foreach (var audio in All<GameplayAudioDirector>(scene)) Required(new SerializedObject(audio), "_dialogueFlow");
            foreach (var audio in All<NpcDialogueAudioFeedback>(scene)) Required(new SerializedObject(audio), "_dialogueFlow");

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("接入立绘对话与第一关镜头");
            int undoGroup = Undo.GetCurrentGroup();
            var playerPortrait = LoadSprite(PortraitPath, true);
            var root = FindOrCreateRect(ui.transform, RootName, out bool newRoot);
            var canvas = Ensure<Canvas>(root.gameObject);
            if (newRoot) { canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 250; }
            var scaler = Ensure<CanvasScaler>(root.gameObject);
            if (newRoot)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = .5f;
            }
            Ensure<GraphicRaycaster>(root.gameObject);
            var flow = Ensure<DialogueFlow>(root.gameObject);
            SetMissing(flow, "_player", player);
            SetMissing(flow, "_senses", senses);
            SetMissing(flow, "_motor", motor);
            SetMissing(flow, "_health", health);
            SetMissing(flow, "_view", view);
            SetMissing(flow, "_music", music);
            SetMissing(flow, "_playerPortrait", playerPortrait);
            if (newRoot) SetString(flow, "_playerName", "我");
            var flowData = new SerializedObject(flow);
            var hidden = Required(flowData, "_hideDuringDialogue");
            if (hidden.arraySize == 0)
            {
                hidden.arraySize = 1;
                hidden.GetArrayElementAtIndex(0).objectReferenceValue = hud;
                flowData.ApplyModifiedProperties();
            }
            WireView(view, flow, root, font);
            SetMissing(interaction, "_dialogueFlow", flow);
            foreach (var audio in All<GameplayAudioDirector>(scene)) SetMissing(audio, "_dialogueFlow", flow);
            foreach (var audio in All<NpcDialogueAudioFeedback>(scene)) SetMissing(audio, "_dialogueFlow", flow);
            foreach (var npc in All<SingingNpc>(scene)) MigrateNpc(npc);
            var trigger = WireFirstRegion(scene, flow, camera, follow, watchers);
            Validate(flow, view, trigger, canvas, hud);
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log("DIALOGUE_UPGRADE_SETUP_PASS：NPC 原文保留，独立 Canvas 已接线；区域=" + trigger.transform.position + "，镜头=" + TimelinePath);
        }

        private static void WireView(NpcDialogueView view, DialogueFlow flow, RectTransform root, TMP_FontAsset font)
        {
            var content = FindOrCreateRect(root, "Conversation Content 对话内容", out bool isNew);
            if (isNew) Stretch(content);
            var group = Ensure<CanvasGroup>(content.gameObject);
            if (isNew) { group.alpha = 1f; group.interactable = true; group.blocksRaycasts = true; }
            var oldRoot = Read<GameObject>(view, "_dialogueRoot");
            // 保留原面板和原文件 ID，只停止显示旧面板；新独立画布不会被隐藏 HUD 的逻辑一起禁用。
            if (oldRoot != null && oldRoot != content.gameObject)
            {
                Undo.RecordObject(oldRoot, "收起旧对话面板");
                oldRoot.SetActive(false);
            }
            var click = FindOrCreateRect(content, "Continue Area 点击继续", out bool newClick);
            if (newClick) Stretch(click);
            var clickImage = Ensure<Image>(click.gameObject);
            if (newClick) { clickImage.color = Color.clear; clickImage.raycastTarget = true; }
            var button = Ensure<Button>(click.gameObject);
            if (newClick)
            {
                button.targetGraphic = clickImage;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                UnityEventTools.AddPersistentListener(button.onClick, view.Continue);
            }
            var left = Portrait(content, "Player Portrait 主角完整立绘", new Vector2(.025f, .235f), new Vector2(.31f, .96f));
            var right = Portrait(content, "NPC Portrait 右侧立绘", new Vector2(.72f, .235f), new Vector2(.985f, .96f));
            var panel = FindOrCreateRect(content, "Dialogue Panel 对话底板", out bool newPanel);
            if (newPanel) Place(panel, new Vector2(.055f, .03f), new Vector2(.945f, .225f));
            var background = Ensure<Image>(panel.gameObject);
            if (newPanel) { background.color = new Color(.045f, .065f, .07f, .94f); background.raycastTarget = false; }
            Rule(panel, "Upper Gold Line 上边线", 1f);
            Rule(panel, "Lower Gold Line 下边线", 0f);
            // 保留用户已接入 PNG 的标准布局容器，避免重复生成原有 TMP。
            var textParent = panel.Find("Frame Surface PNG约束") as RectTransform;
            if (textParent == null) textParent = panel;
            var speaker = Label(textParent, "Speaker Name 说话人", font, 32f, new Vector2(.025f, .71f), new Vector2(.94f, .93f), Gold);
            var text = Label(textParent, "Dialogue Text 台词", font, 30f, new Vector2(.025f, .23f), new Vector2(.965f, .70f), new Color(.96f, .91f, .78f, 1f));
            var hint = Label(textParent, "Continue Hint 继续提示", font, 21f, new Vector2(.55f, .055f), new Vector2(.965f, .22f), new Color(.78f, .72f, .55f, 1f));
            if (isNew) hint.alignment = TextAlignmentOptions.Right;
            SetReference(view, "_dialogueRoot", content.gameObject);
            SetReference(view, "_speakerName", speaker);
            SetReference(view, "_line", text);
            SetReference(view, "_playerPortrait", left);
            SetReference(view, "_npcPortrait", right);
            SetReference(view, "_continueHint", hint);
            SetReference(view, "_panelGroup", group);
            SetMissing(view, "_flow", flow);
            if (isNew) content.gameObject.SetActive(false);
        }

        private static void MigrateNpc(SingingNpc npc)
        {
            var data = new SerializedObject(npc);
            var portrait = Required(data, "_portrait");
            if (portrait.objectReferenceValue == null)
            {
                var renderer = npc.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(item => item.sprite != null);
                portrait.objectReferenceValue = renderer != null ? renderer.sprite : LoadSprite(SnowmanPath, false);
            }
            var lines = Required(data, "_lines");
            var old = Required(data, "_dialogue");
            if (lines.arraySize == 0 && old.arraySize > 0)
            {
                lines.arraySize = old.arraySize;
                for (int i = 0; i < old.arraySize; i++)
                    WriteLine(lines.GetArrayElementAtIndex(i), DialogueSpeaker.Npc, old.GetArrayElementAtIndex(i).stringValue);
            }
            // 只给刚从旧字符串迁来的完整原文加用户确认的回应，不覆盖后来编辑的双方台词。
            bool migratedOnly = old.arraySize > 0 && lines.arraySize == old.arraySize;
            for (int i = 0; migratedOnly && i < old.arraySize; i++)
            {
                var line = lines.GetArrayElementAtIndex(i);
                migratedOnly = line.FindPropertyRelative("_speaker").enumValueIndex == (int)DialogueSpeaker.Npc &&
                    line.FindPropertyRelative("_text").stringValue == old.GetArrayElementAtIndex(i).stringValue;
            }
            if (migratedOnly)
            {
                int index = lines.arraySize;
                lines.arraySize++;
                WriteLine(lines.GetArrayElementAtIndex(index), DialogueSpeaker.Player, "我记住了。");
            }
            data.ApplyModifiedProperties();
            if (PrefabUtility.IsPartOfPrefabInstance(npc)) PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
        }

        private static DialogueTrigger WireFirstRegion(Scene scene, DialogueFlow flow, Camera camera, PlayerCameraFollow follow, Transform[] watchers)
        {
            var existing = All<DialogueTrigger>(scene).Where(item => item.name == TriggerName).ToArray();
            if (existing.Length > 1) throw new InvalidOperationException("第一关独白区域存在重复实例，未合并或重建存档身份。");
            bool isNew = existing.Length == 0;
            DialogueTrigger trigger;
            Vector3 center = watchers.Aggregate(Vector3.zero, (sum, item) => sum + item.position) / watchers.Length;
            if (isNew)
            {
                var world = scene.GetRootGameObjects().SingleOrDefault(item => item.name == "World");
                var levels = world != null ? world.transform.Find("20_Levels 关卡玩法") : null;
                var firstLevel = levels != null ? levels.Cast<Transform>().SingleOrDefault(item => item.name.StartsWith("L01 ", StringComparison.Ordinal)) : null;
                if (firstLevel == null) throw new InvalidOperationException("找不到 World/20_Levels/L01，未在错误位置新建区域。");
                var areas = firstLevel.Cast<Transform>().SingleOrDefault(item => item.name.StartsWith("70_Areas", StringComparison.Ordinal));
                if (areas == null) areas = CreateObject("70_Areas 区域与弹幕", firstLevel).transform;
                var host = CreateObject(TriggerName, areas);
                host.transform.position = FindClearApproach(center, scene);
                var collider = Undo.AddComponent<BoxCollider2D>(host);
                collider.isTrigger = true;
                collider.size = new Vector2(3f, 1f);
                trigger = Undo.AddComponent<DialogueTrigger>(host);
                var identity = Ensure<SaveIdentity>(host);
                SetString(identity, "_id", Guid.NewGuid().ToString("N"));
                var data = new SerializedObject(trigger);
                Required(data, "_requiresVision").boolValue = true;
                var lines = Required(data, "_lines");
                lines.arraySize = 1;
                WriteLine(lines.GetArrayElementAtIndex(0), DialogueSpeaker.Player, "前面……有六个身影。");
                data.ApplyModifiedProperties();
            }
            else trigger = existing[0];
            SetMissing(trigger, "_flow", flow);
            var sequence = Read<DialogueCameraSequence>(trigger, "_camera");
            if (sequence == null)
            {
                var host = trigger.transform.Find("Camera Sequence 六怪镜头");
                if (host == null) host = CreateObject("Camera Sequence 六怪镜头", trigger.transform).transform;
                sequence = Ensure<DialogueCameraSequence>(host.gameObject);
                var animator = Ensure<Animator>(host.gameObject);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var director = Ensure<PlayableDirector>(host.gameObject);
                director.playOnAwake = false;
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                director.extrapolationMode = DirectorWrapMode.Hold;
                var timeline = CreateTimeline();
                director.playableAsset = timeline;
                foreach (var track in timeline.GetOutputTracks().OfType<AnimationTrack>()) director.SetGenericBinding(track, animator);
                var focus = host.Find("Focus 六怪构图中心");
                if (focus == null)
                {
                    focus = CreateObject("Focus 六怪构图中心", host).transform;
                    const float focusSize = 2.6f;
                    // 阵列投影在画面约 (0.6, 0.6)，为左立绘和底部文字留出空间。
                    focus.position = center - new Vector3(.2f * focusSize * (16f / 9f), .2f * focusSize, 0f);
                    SetFloat(sequence, "_focusSize", focusSize);
                    SetFloat(sequence, "_holdTime", 2f);
                }
                SetMissing(sequence, "_viewCamera", camera);
                SetMissing(sequence, "_cameraFollow", follow);
                SetMissing(sequence, "_director", director);
                SetMissing(sequence, "_focus", focus);
                SetMissing(trigger, "_camera", sequence);
            }
            return trigger;
        }

        private static Transform[] FindSixWatchers(Scene scene)
        {
            var transforms = All<Transform>(scene);
            var expected = new Vector3(-2.045f, 3.575f, 0f);
            var result = Enumerable.Range(1, 6).Select(index => transforms
                .Where(item => item.name == "Watcher (" + index + ")")
                .OrderBy(item => (item.position - expected).sqrMagnitude).FirstOrDefault()).ToArray();
            if (result.Any(item => item == null || Vector2.Distance(item.position, expected) > 8f))
                throw new InvalidOperationException("未找到第一关已确认的六只 Watcher，拒绝把镜头绑到其他关卡怪物。");
            return result;
        }

        private static Vector3 FindClearApproach(Vector3 center, Scene scene)
        {
            Physics2D.SyncTransforms();
            for (int step = 0; step < 7; step++)
            {
                var candidate = center + Vector3.down * (2.7f + .25f * step);
                var occupied = Physics2D.OverlapBoxAll(candidate, new Vector2(3f, 1f), 0f)
                    .Any(item => item != null && item.gameObject.scene == scene && !item.isTrigger &&
                        (item.attachedRigidbody == null || item.attachedRigidbody.bodyType == RigidbodyType2D.Static));
                if (!occupied) return candidate;
            }
            throw new InvalidOperationException("六怪南面预定 3×1 独白区域与静态障碍重叠，需要先选择安全位置；工具未移动原关卡。");
        }

        private static TimelineAsset CreateTimeline()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath);
            if (existing != null) return existing;
            Folder("Assets/Data/Dialogue");
            var animation = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationPath);
            if (animation == null)
            {
                animation = new AnimationClip { name = "L01SixWatchers 镜头缓入停留缓出", frameRate = 60f };
                var curve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(2f, 1f, 0f, 0f), new Keyframe(4f, 0f, 0f, 0f));
                AnimationUtility.SetEditorCurve(animation, EditorCurveBinding.FloatCurve("", typeof(DialogueCameraSequence), "_blend"), curve);
                AssetDatabase.CreateAsset(animation, AnimationPath);
            }
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            timeline.name = "L01SixWatchers 六个身影镜头";
            AssetDatabase.CreateAsset(timeline, TimelinePath);
            var track = timeline.CreateTrack<AnimationTrack>(null, "Camera Blend 镜头权重");
            var clip = track.CreateClip(animation);
            clip.displayName = "移向六怪 → 等待独白 → 返回玩家";
            clip.start = 0d; clip.duration = 4d;
            timeline.durationMode = TimelineAsset.DurationMode.BasedOnClips;
            EditorUtility.SetDirty(timeline);
            return timeline;
        }

        private static void Validate(DialogueFlow flow, NpcDialogueView view, DialogueTrigger trigger, Canvas canvas, Canvas hud)
        {
            if (canvas == hud || Read<DialogueFlow>(view, "_flow") != flow || Read<DialogueFlow>(trigger, "_flow") != flow)
                throw new InvalidOperationException("对话流程或独立 Canvas 引用校验失败。");
            var sequence = Read<DialogueCameraSequence>(trigger, "_camera");
            var director = sequence != null ? Read<PlayableDirector>(sequence, "_director") : null;
            if (sequence == null || director == null || director.playableAsset == null || Read<Transform>(sequence, "_focus") == null)
                throw new InvalidOperationException("对话镜头的 Timeline/相机/Focus 接线不完整。");
            var identity = trigger.GetComponent<SaveIdentity>();
            if (identity == null || string.IsNullOrWhiteSpace(identity.Id)) throw new InvalidOperationException("独白区域缺少稳定存档身份。");
        }

        private static void WriteLine(SerializedProperty line, DialogueSpeaker speaker, string text)
        {
            line.FindPropertyRelative("_speaker").enumValueIndex = (int)speaker;
            line.FindPropertyRelative("_text").stringValue = text ?? "";
            line.FindPropertyRelative("_portrait").objectReferenceValue = null;
        }
        private static Sprite LoadSprite(string path, bool required)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite != null) return sprite;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (required && importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                // 仅在尚未导入成 Sprite 时补足类型，不改已切片素材的 GUID、PPU 或滤镜。
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
                sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            if (required && sprite == null) throw new InvalidOperationException("缺少完整主角 Sprite：" + path);
            return sprite;
        }
        private static Image Portrait(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = FindOrCreateRect(parent, name, out bool created);
            var image = Ensure<Image>(rect.gameObject);
            if (created) { Place(rect, min, max); image.preserveAspect = true; image.raycastTarget = false; }
            return image;
        }
        private static TMP_Text Label(Transform parent, string name, TMP_FontAsset font, float size, Vector2 min, Vector2 max, Color color)
        {
            var rect = FindOrCreateRect(parent, name, out bool created);
            var text = Ensure<TextMeshProUGUI>(rect.gameObject);
            if (created)
            {
                Place(rect, min, max); text.font = font; text.fontSize = size; text.color = color;
                text.alignment = TextAlignmentOptions.TopLeft; text.enableWordWrapping = true;
                text.raycastTarget = false; text.text = "";
            }
            return text;
        }
        private static void Rule(Transform parent, string name, float y)
        {
            var rect = FindOrCreateRect(parent, name, out bool created);
            if (!created) return;
            rect.anchorMin = new Vector2(0f, y); rect.anchorMax = new Vector2(1f, y);
            rect.sizeDelta = new Vector2(0f, 1.5f); rect.anchoredPosition = Vector2.zero;
            var image = Ensure<Image>(rect.gameObject); image.color = new Color(Gold.r, Gold.g, Gold.b, .75f); image.raycastTarget = false;
        }
        private static RectTransform FindOrCreateRect(Transform parent, string name, out bool created)
        {
            var existing = parent.Find(name);
            created = existing == null;
            if (existing != null)
            {
                if (existing is RectTransform rect) return rect;
                throw new InvalidOperationException("已有同名对象不是 RectTransform，未替换：" + name);
            }
            var owner = new GameObject(name, typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(owner, parent.gameObject.scene);
            owner.transform.SetParent(parent, false);
            owner.layer = LayerMask.NameToLayer("UI");
            Undo.RegisterCreatedObjectUndo(owner, "新增对话 UI");
            return (RectTransform)owner.transform;
        }
        private static GameObject CreateObject(string name, Transform parent)
        {
            var owner = new GameObject(name);
            SceneManager.MoveGameObjectToScene(owner, parent.gameObject.scene);
            owner.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(owner, "新增区域对话对象");
            return owner;
        }
        private static void Place(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private static void Stretch(RectTransform rect) => Place(rect, Vector2.zero, Vector2.one);
        private static T Ensure<T>(GameObject owner) where T : Component
        {
            // Unity 原生对象用重载的 == 判断，不能用只检查托管引用的 ??。
            var component = owner.GetComponent<T>();
            return component != null ? component : Undo.AddComponent<T>(owner);
        }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static T One<T>(Scene scene) where T : Component
        {
            var items = All<T>(scene);
            if (items.Length != 1) throw new InvalidOperationException("场景需要唯一 " + typeof(T).Name + "，实际=" + items.Length);
            return items[0];
        }
        private static SerializedProperty Required(SerializedObject owner, string name) => owner.FindProperty(name) ?? throw new InvalidOperationException(owner.targetObject.GetType().Name + " 缺少 " + name);
        private static T Read<T>(Object owner, string name) where T : Object => Required(new SerializedObject(owner), name).objectReferenceValue as T;
        private static void SetMissing(Object owner, string name, Object value)
        {
            if (Read<Object>(owner, name) == null) SetReference(owner, name, value);
        }
        private static void SetReference(Object owner, string name, Object value)
        {
            var data = new SerializedObject(owner); Required(data, name).objectReferenceValue = value; Apply(data);
        }
        private static void SetString(Object owner, string name, string value)
        {
            var data = new SerializedObject(owner); Required(data, name).stringValue = value; Apply(data);
        }
        private static void SetFloat(Object owner, string name, float value)
        {
            var data = new SerializedObject(owner); Required(data, name).floatValue = value; Apply(data);
        }
        private static void Apply(SerializedObject data)
        {
            data.ApplyModifiedProperties();
            if (PrefabUtility.IsPartOfPrefabInstance(data.targetObject)) PrefabUtility.RecordPrefabInstancePropertyModifications(data.targetObject);
        }
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
