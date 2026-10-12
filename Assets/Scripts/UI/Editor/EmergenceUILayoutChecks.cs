using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>隔离工程检查双端外观、真实按钮/拖拽、暂停所有权及原感官状态；不保存场景。</summary>
    public static class EmergenceUILayoutChecks
    {
        private const string PrefKey = "Emergence.UI.Layout";
        private static readonly string[] Scenes =
        {
            "Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity",
            "Assets/Scenes/Game/20_Level02_Snowfield.unity",
            "Assets/Scenes/Game/30_Level03_UndergroundRain.unity",
            "Assets/Scenes/Game/40_Level04_Ocean.unity",
            "Assets/Scenes/Game/50_Level05_StarNight.unity"
        };
        private static readonly string[] LegacyScenes = { "Assets/Scenes/PerceptionWatcher.unity" };
        private static readonly SenseKind[] Kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
        private static readonly string[] KeyHints = { "Vision Key Hint", "Hearing Key Hint", "Touch Key Hint", "Smell Key Hint" };
        private static readonly Dictionary<string, string> SceneHashes = new Dictionary<string, string>();
        private static readonly List<string> Log = new List<string>();
        private static readonly List<BudgetRecord> Budgets = new List<BudgetRecord>();
        private static string _output;
        private static bool _hadPref, _finished;
        private static int _oldPref, _events;
        private static double _started, _nextTick;
        private static float _oldScale;
        private static bool _oldAudio;
        private static IEnumerator _steps;
        private static EmergenceHudView _hud;
        private static EmergenceUILayout _layout;
        private static EmergencePauseMenu _menu;
        private static PlayerController _player;
        private static SenseController _senses;
        private static Health _health;
        private static InteractionController _interaction;
        private static SenseToggleButton[] _views;
        private static CanvasGroup _left, _right;
        private static Button _leftHandle, _rightHandle, _desktop, _mobile;
        private static Vector2 _leftOpen, _rightOpen;

        [Serializable]
        private sealed class BudgetRecord
        {
            public string state;
            public string[] functional;
            public string[] narrative;
            public int functionalCount, narrativeCount;
        }
        [Serializable]
        private sealed class BudgetReport
        {
            public string limitations = "验证真实 Unity UI 与关卡现有状态；不代表全关解谜通关、手机移动输入或独立构建验收。离屏图使用实际场景相机、Canvas及CanvasScaler目标尺寸算法。";
            public List<BudgetRecord> states;
        }

        public static void RunBatch() => Run(Scenes, false);

        /// <summary>仅验证旧整合场景的双端UI；开场跳过只用于本次内存夹具，不写回场景。</summary>
        public static void RunLegacyBatch() => Run(LegacyScenes, true);

        private static void Run(string[] scenes, bool skipLegacyOpening)
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程批处理，不在正式编辑会话中运行。");
            _output = Environment.GetEnvironmentVariable("CODEX_UI_LAYOUT_VALIDATION");
            if (string.IsNullOrWhiteSpace(_output)) _output = Path.GetFullPath("UILayoutValidation");
            Directory.CreateDirectory(_output);
            _hadPref = PlayerPrefs.HasKey(PrefKey);
            _oldPref = PlayerPrefs.GetInt(PrefKey, 0);
            _oldScale = Time.timeScale;
            _oldAudio = AudioListener.pause;
            _finished = false;
            Log.Clear(); Budgets.Clear(); SceneHashes.Clear();
            try
            {
                foreach (string scene in scenes) SceneHashes.Add(scene, Hash(scene));
                foreach (string scene in scenes)
                {
                    EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                    CheckScene(scene);
                }
                PlayerPrefs.SetInt(PrefKey, 0);
                EditorSceneManager.OpenScene(scenes[0], OpenSceneMode.Single);
                if (skipLegacyOpening)
                {
                    var flow = Object.FindObjectOfType<LevelFlow>(true);
                    Check(flow != null, "旧整合场景存在原LevelFlow");
                    var flowData = new SerializedObject(flow);
                    var skipOpening = flowData.FindProperty("_skipOpening");
                    Check(skipOpening != null, "旧整合场景可在内存跳过开场");
                    skipOpening.boolValue = true;
                    flowData.ApplyModifiedPropertiesWithoutUndo();
                    Log.Add("FIXTURE: 仅内存设置LevelFlow._skipOpening=true，不保存。");
                }
                _started = EditorApplication.timeSinceStartup;
                _nextTick = 0;
                _steps = CheckRuntime();
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception) { Finish(exception); }
        }

        private static void CheckScene(string scene)
        {
            Check(Object.FindObjectsOfType<EmergenceHudView>(true).Length == 1 &&
                Object.FindObjectsOfType<EmergencePauseMenu>(true).Length == 1 &&
                Object.FindObjectsOfType<EmergenceUILayout>(true).Length == 1 &&
                Object.FindObjectsOfType<EventSystem>(true).Length == 1, scene + "：HUD/暂停/布局/事件系统各一个");
            var views = Object.FindObjectsOfType<SenseToggleButton>(true);
            Check(views.Length == 4 && Kinds.All(kind => views.Count(view => Field<SenseKind>(view, "_kind") == kind) == 1), scene + "：原四感官不重复");
            foreach (var view in views)
            {
                Button button = Field<Button>(view, "_button");
                Listener(button, view, "Toggle", view.name + " 原感官入口");
            }
            var layout = Object.FindObjectOfType<EmergenceUILayout>(true);
            var menu = Object.FindObjectOfType<EmergencePauseMenu>(true);
            GameObject panel = Field<GameObject>(menu, "_pausePanel");
            Listener(Named<Button>(panel.transform, "Desktop Option"), layout, "UseDesktop", "电脑选项");
            Listener(Named<Button>(panel.transform, "Mobile Option"), layout, "UseMobile", "手机选项");
            var handles = Object.FindObjectsOfType<EmergenceDrawerHandle>(true);
            Check(handles.Length == 2, scene + "：左右把手各一个");
            foreach (var handle in handles) Listener(handle.GetComponent<Button>(), handle, "Click", handle.name);
            Camera camera = Camera.main;
            Check(camera != null && SameRgb(camera.backgroundColor, new Color(0.10f, 0.135f, 0.145f)) &&
                camera.clearFlags == CameraClearFlags.SolidColor, scene + "：恢复旧炭灰底色");
        }

        private static void Tick()
        {
            if (_finished) return;
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 150) throw new Exception("双端 UI 检查超时。");
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _nextTick) return;
                if (!_steps.MoveNext()) { Finish(null); return; }
                _nextTick = EditorApplication.timeSinceStartup + (_steps.Current is float delay ? delay : 0.05f);
            }
            catch (Exception exception) { Finish(exception); }
        }

        private static IEnumerator CheckRuntime()
        {
            while ((_player = Object.FindObjectOfType<PlayerController>()) == null || !_player.CanToggleSenses) yield return 0.05f;
            _hud = Object.FindObjectOfType<EmergenceHudView>();
            _layout = Object.FindObjectOfType<EmergenceUILayout>();
            _menu = Object.FindObjectOfType<EmergencePauseMenu>();
            _senses = _player.GetComponent<SenseController>();
            _health = _player.GetComponent<Health>();
            _interaction = _player.GetComponent<InteractionController>();
            _views = Object.FindObjectsOfType<SenseToggleButton>(true);
            _left = Named<CanvasGroup>(_hud.transform, "Left Tray Body");
            _right = Named<CanvasGroup>(_hud.transform, "Right Tray Body");
            _leftHandle = Named<Button>(_hud.transform, "Left Tray Handle");
            _rightHandle = Named<Button>(_hud.transform, "Right Tray Handle");
            GameObject pause = Field<GameObject>(_menu, "_pausePanel");
            _desktop = Named<Button>(pause.transform, "Desktop Option");
            _mobile = Named<Button>(pause.transform, "Mobile Option");
            _events = 0;
            _hud.UserExpansionChanged += CountUserExpansion;
            foreach (var view in _views)
            {
                view.SendMessage("LateUpdate");
                if (!_senses.IsUnlocked(Field<SenseKind>(view, "_kind")))
                    Check(!Field<Button>(view, "_button").gameObject.activeInHierarchy, "未获得感官按钮隐藏");
            }
            foreach (SenseKind kind in Kinds) _senses.Unlock(kind);
            _senses.TrySetEnabled(SenseKind.Vision, true);
            yield return 0.4f;
            Check(_senses.IsEnabled(SenseKind.Vision), "截图fixture启用真实视觉，显示现有关卡庭院");
            Check(_layout.IsDesktop, "首次使用电脑布局");
            CheckDesktop();
            RecordBudget("PC 展开", 15);
            Capture("01_PC_Expanded", 1920, 1080);
            Capture("01b_PC_1280x720", 1280, 720);
            _leftOpen = ((RectTransform)_left.transform).anchoredPosition;
            _rightOpen = ((RectTransform)_right.transform).anchoredPosition;

            SenseKind enabled = _senses.Enabled, unlocked = _senses.Unlocked;
            int life = _health.CurrentHealth, events = _events;
            _menu.Open();
            yield return 0.1f;
            Check(_menu.IsOpen && Time.timeScale == 0f && AudioListener.pause, "暂停保留原时间与音频所有权");
            RecordBudget("暂停选项", 20, 16);
            Capture("02_Pause_LayoutOptions", 1920, 1080);
            Capture("02b_Pause_832x642", 832, 642);
            _mobile.onClick.Invoke();
            yield return 0.05f;
            Check(!_layout.IsDesktop, "真实手机选项切换布局");
            NoGameplayChange(enabled, unlocked, life, 0f, true, "暂停切手机");
            _desktop.onClick.Invoke();
            yield return 0.05f;
            Check(_layout.IsDesktop && _events == events, "真实电脑选项切换且不冒充折叠手势");
            NoGameplayChange(enabled, unlocked, life, 0f, true, "暂停切电脑");
            _menu.Resume();
            yield return 0.4f;
            Check(!_menu.IsOpen && Time.timeScale == 1f && !AudioListener.pause, "继续恢复本菜单暂停");
            CheckDesktop();

            _leftHandle.onClick.Invoke();
            yield return 0.4f;
            Check(!_hud.IsLeftExpanded && _hud.IsRightExpanded && _events == events + 1, "真实左把手只收起左侧并通知一次");
            CheckBody(_left, false, _leftOpen, true);
            CheckBody(_right, true, _rightOpen, false);
            NoGameplayChange(enabled, unlocked, life, 1f, false, "左侧收起");
            RecordBudget("PC 左侧收起", 15);
            Capture("03_PC_LeftCollapsed", 1920, 1080);
            _leftHandle.onClick.Invoke();
            yield return 0.4f;
            _rightHandle.onClick.Invoke();
            yield return 0.4f;
            Check(_hud.IsLeftExpanded && !_hud.IsRightExpanded, "真实右把手只收起右侧");
            CheckBody(_left, true, _leftOpen, true);
            CheckBody(_right, false, _rightOpen, false);
            NoGameplayChange(enabled, unlocked, life, 1f, false, "右侧收起");
            Capture("04_PC_RightCollapsed", 1920, 1080);
            _rightHandle.onClick.Invoke();
            yield return 0.4f;
            _leftHandle.onClick.Invoke();
            _leftHandle.onClick.Invoke();
            yield return 0.4f;
            Check(_hud.IsLeftExpanded, "快速收起再展开收敛到最终展开");
            CheckBody(_left, true, _leftOpen, true);

            // StandaloneInputModule 可先发送 pointerClick 再发送 endDrag。
            // 直接注入该顺序，即使其他调用方忽略 eligibleForClick，运行时拖拽守卫也必须安全。
            DragWithEarlyClick(_leftHandle, 80f, true, 0, "已展开左栏向内拖");
            yield return 0.4f;
            CheckBody(_left, true, _leftOpen, true);
            DragWithEarlyClick(_rightHandle, 8f, true, 0, "右栏微小拖动");
            yield return 0.4f;
            CheckBody(_right, true, _rightOpen, false);
            DragWithEarlyClick(_leftHandle, -80f, false, 1, "左栏向外收起");
            yield return 0.4f;
            CheckBody(_left, false, _leftOpen, true);
            DragWithEarlyClick(_leftHandle, 80f, true, 1, "左栏反向展开");
            yield return 0.4f;
            CheckBody(_left, true, _leftOpen, true);

            events = _events;
            Drag(_leftHandle, -80f);
            ClickPointer(_leftHandle);
            yield return 0.4f;
            Check(!_hud.IsLeftExpanded && _events == events + 1, "左拖超过阈值只操作一次，后续click被抑制");
            CheckBody(_left, false, _leftOpen, true);
            Drag(_leftHandle, 80f);
            ClickPointer(_leftHandle);
            yield return 0.4f;
            Check(_hud.IsLeftExpanded && _events == events + 2, "反向拖回左栏只展开一次");
            events = _events;
            Drag(_rightHandle, 8f);
            Check(_hud.IsRightExpanded && _events == events, "低于拖拽阈值不改变布局");
            ClickPointer(_rightHandle);
            Check(_hud.IsRightExpanded && _events == events, "微小拖动释放不被同帧click重复解释");
            yield return 0.15f;
            ClickPointer(_rightHandle);
            yield return 0.4f;
            Check(!_hud.IsRightExpanded && _events == events + 1, "拖动结束后的独立点击仍可操作一次");
            _rightHandle.onClick.Invoke();
            yield return 0.4f;
            NoGameplayChange(enabled, unlocked, life, 1f, false, "拖拽与快速反向");
            CheckSenseIconsAndKeys();

            _menu.Open();
            _mobile.onClick.Invoke();
            _menu.Resume();
            yield return 0.4f;
            CheckMobile();
            RecordBudget("手机展开", 11);
            Capture("05_Mobile_2340x1080", 2340, 1080);
            Capture("05b_Mobile_1920x1080", 1920, 1080);
            var probe = new GameObject("Layout Pref Validation", typeof(EmergenceUILayout));
            Check(probe.GetComponent<EmergenceUILayout>().Mode == _layout.Mode && PlayerPrefs.GetInt(PrefKey, -1) == 1,
                "新布局实例读取与当前模式相同的首选项");
            Object.Destroy(probe);

            _menu.Open(); _desktop.onClick.Invoke(); _menu.Resume();
            yield return 0.4f;
            events = _events;
            var dialogue = Object.FindObjectOfType<EmergenceDialogueView>();
            var npcObject = new GameObject("UI Layout Validation NPC", typeof(BoxCollider2D), typeof(SingingNpc));
            npcObject.transform.position = _player.transform.position;
            var npc = npcObject.GetComponent<SingingNpc>();
            const string story = "闭上眼睛，也可以循着歌声找到我。留意机关和门传来的声音。";
            string longStory = string.Concat(Enumerable.Repeat(story, 8));
            Set(npc, "_displayName", "歌者");
            Set(npc, "_dialogue", new[] { longStory });
            _senses.TrySetEnabled(SenseKind.Hearing, true);
            Check(npc.BeginConversation(), "临时原NPC准备完整长剧情");
            Set(_interaction, "_speaker", npc); Set(_interaction, "_lineIndex", 0);
            _hud.SendMessage("LateUpdate"); dialogue.SendMessage("LateUpdate");
            yield return 0.4f;
            Check(_interaction.IsTalking && !_hud.IsLeftExpanded && !_hud.IsRightExpanded && _events == events,
                "NPC自动收起两侧，不发送用户手势事件");
            var body = Field<TMP_Text>(dialogue, "_body");
            var scroll = Field<ScrollRect>(dialogue, "_scroll");
            Canvas.ForceUpdateCanvases();
            Check(body.text == longStory && Count(longStory) > 20 && scroll.vertical &&
                scroll.content.rect.height > scroll.viewport.rect.height, "超过20字剧情完整保留且可滚动");
            Check(_left.alpha < 0.001f && _right.alpha < 0.001f && !_left.blocksRaycasts && !_right.blocksRaycasts &&
                !Field<GameObject>(_hud, "_interact").activeInHierarchy && Field<CanvasGroup>(_hud, "_gameHud").alpha > 0.99f,
                "NPC保留原可见性：托盘收起、交互隐藏，生命和暂停保持原HUD显示");
            RecordBudget("长NPC剧情", 20);
            Capture("06_NPC_FullStoryScroll", 1920, 1080);
            scroll.verticalNormalizedPosition = 0f;
            Capture("06b_NPC_StoryBottom", 1280, 720);
            _interaction.EndConversation(); Object.Destroy(npcObject);
            yield return 0.4f;
            _leftHandle.onClick.Invoke(); _rightHandle.onClick.Invoke();
            yield return 0.4f;
            bool visionBefore = _senses.IsEnabled(SenseKind.Vision);
            _senses.TrySetEnabled(SenseKind.Vision, false);
            yield return 0.1f;
            Capture("07_Background_NoVision", 1920, 1080);
            Capture("07b_Background_832x642", 832, 642);
            Check(SameRgb(Camera.main.backgroundColor, new Color(0.10f, 0.135f, 0.145f)), "无视觉仍为原炭灰底色");
            _senses.TrySetEnabled(SenseKind.Vision, visionBefore);
            Check(PlayerPrefs.HasKey(PrefKey), "切换模式有本地UI首选项");
        }

        private static void CheckDesktop()
        {
            Check(_layout.IsDesktop && _leftHandle.gameObject.activeInHierarchy && _rightHandle.gameObject.activeInHierarchy,
                "电脑模式显示左右把手");
            foreach (var view in _views)
            {
                SenseKind kind = Field<SenseKind>(view, "_kind");
                bool left = kind == SenseKind.Vision || kind == SenseKind.Hearing;
                Check(view.transform.IsChildOf((left ? _left : _right).transform), kind + " 的电脑侧栏分组正确");
                var button = Field<Button>(view, "_button");
                foreach (string name in new[] { "Key", "Key Badge" })
                {
                    Transform child = button.transform.Find(name);
                    Check(child != null && !child.gameObject.activeInHierarchy, kind + " 原重复键位隐藏");
                }
            }
            Check(Field<GameObject>(_hud, "_interact").activeInHierarchy, "电脑保留原交互按钮");
            CheckSenseIconsAndKeys(false);
        }

        private static void CheckMobile()
        {
            Check(!_layout.IsDesktop && !_leftHandle.gameObject.activeInHierarchy && !_rightHandle.gameObject.activeInHierarchy,
                "手机模式隐藏电脑把手");
            Transform keyRoot = Named<RectTransform>(_hud.transform, "Key Hint");
            Check(!keyRoot.gameObject.activeInHierarchy, "手机模式隐藏电脑键位框");
            Check(Field<GameObject>(_hud, "_interact").activeInHierarchy, "手机保留原交互按钮");
            var positions = _views.Select(view => ((RectTransform)view.transform).anchoredPosition).ToArray();
            foreach (var view in _views)
                Check(!view.transform.IsChildOf(_left.transform) && !view.transform.IsChildOf(_right.transform), "手机恢复原扇区父节点");
            foreach (object pose in Field<Array>(_layout, "_mobilePoses"))
            {
                if (pose == null) continue;
                RectTransform target = Field<RectTransform>(pose, "_target");
                Check(target.parent == Field<Transform>(pose, "_parent") && target.GetSiblingIndex() == Field<int>(pose, "_sibling"),
                    target.name + " 手机切回后恢复原父节点和绘制次序");
            }
            Check(positions.Distinct().Count() == 4 && _views.All(view => Field<Button>(view, "_button").gameObject.activeInHierarchy),
                "手机四个原槽位保持可见与独立位置");
        }

        private static void CheckSenseIconsAndKeys(bool exerciseButtons = true)
        {
            foreach (SenseKind kind in Kinds)
            {
                var view = _views.Single(item => Field<SenseKind>(item, "_kind") == kind);
                var button = Field<Button>(view, "_button");
                int index = Array.IndexOf(Kinds, kind);
                var hint = Named<RectTransform>(_hud.transform, KeyHints[index]);
                var key = Named<TMP_Text>(hint, "Key");
                Check(key.text == (index + 1).ToString() && hint.gameObject.activeInHierarchy == _senses.IsUnlocked(kind),
                    kind + " 键位框1~4映射及解锁显隐正确");
                if (!exerciseButtons) continue;
                bool before = _senses.IsEnabled(kind);
                button.onClick.Invoke();
                Check(_senses.IsEnabled(kind) != before, kind + " 原按钮入口实际切换");
                Check(button.image.sprite == Field<Sprite>(view, _senses.IsEnabled(kind) ? "_onSprite" : "_offSprite"),
                    kind + " 开关图标跟随真实状态");
                Check(Named<Image>(hint, "Icon").sprite == button.image.sprite, kind + " 键位框图标同步真实开关状态");
                button.onClick.Invoke();
                Check(_senses.IsEnabled(kind) == before, kind + " 测试后恢复原状态");
            }
        }

        private static void CheckBody(CanvasGroup body, bool expanded, Vector2 open, bool left)
        {
            Vector2 position = ((RectTransform)body.transform).anchoredPosition;
            Check(Mathf.Abs(body.alpha - (expanded ? 1f : 0f)) < 0.01f && body.blocksRaycasts == expanded &&
                body.interactable == expanded, body.name + " 动画终点透明度及点击状态正确");
            Check(expanded ? Vector2.Distance(position, open) < 0.5f : (left ? position.x < open.x - 8f : position.x > open.x + 8f),
                body.name + " 动画终点位置正确");
        }

        private static void Drag(Button button, float pixels)
        {
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                position = new Vector2(300, 300), pressPosition = new Vector2(300, 300), eligibleForClick = true };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.beginDragHandler);
            Check(!pointer.eligibleForClick, button.name + " BeginDrag清除普通点击资格");
            pointer.dragging = true;
            pointer.position += new Vector2(pixels, 0f); pointer.delta = new Vector2(pixels, 0f);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.endDragHandler);
        }

        private static void DragWithEarlyClick(Button button, float pixels, bool expectedExpanded, int eventDelta, string label)
        {
            bool isLeft = Field<bool>(button.GetComponent<EmergenceDrawerHandle>(), "_isLeft");
            bool before = isLeft ? _hud.IsLeftExpanded : _hud.IsRightExpanded;
            bool otherBefore = isLeft ? _hud.IsRightExpanded : _hud.IsLeftExpanded;
            int eventsBefore = _events;
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                position = new Vector2(300, 300), pressPosition = new Vector2(300, 300), eligibleForClick = true,
                pointerPress = button.gameObject, pointerDrag = button.gameObject };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.beginDragHandler);
            Check(!pointer.eligibleForClick, label + "：BeginDrag清除eligibleForClick");
            pointer.dragging = true;
            pointer.position += new Vector2(pixels, 0f); pointer.delta = new Vector2(pixels, 0f);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Check((isLeft ? _hud.IsLeftExpanded : _hud.IsRightExpanded) == before && _events == eventsBefore,
                label + "：endDrag前的pointerClick不提前切换状态或发事件");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.endDragHandler);
            Check((isLeft ? _hud.IsLeftExpanded : _hud.IsRightExpanded) == expectedExpanded &&
                (isLeft ? _hud.IsRightExpanded : _hud.IsLeftExpanded) == otherBefore && _events == eventsBefore + eventDelta,
                label + "：endDrag仅提交最终方向，另一侧不变，事件次数准确");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Check((isLeft ? _hud.IsLeftExpanded : _hud.IsRightExpanded) == expectedExpanded && _events == eventsBefore + eventDelta,
                label + "：endDrag后的残留click同样不重复操作");
        }

        private static void ClickPointer(Button button) => ExecuteEvents.Execute(button.gameObject,
            new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);

        private static void NoGameplayChange(SenseKind enabled, SenseKind unlocked, int health, float scale, bool audio, string state) =>
            Check(_senses.Enabled == enabled && _senses.Unlocked == unlocked && _health.CurrentHealth == health &&
                Mathf.Approximately(Time.timeScale, scale) && AudioListener.pause == audio, state + "仅改布局，感官/生命/时间/音频不变");

        private static void Listener(Button button, Object target, string method, string label) => Check(button != null &&
            button.onClick.GetPersistentEventCount() == 1 && button.onClick.GetPersistentTarget(0) == target &&
            button.onClick.GetPersistentMethodName(0) == method, label + "唯一原生按钮监听");

        private static void RecordBudget(string state, int maximum, int exact = -1)
        {
            var storyLabels = new HashSet<TMP_Text>();
            var dialogue = Object.FindObjectOfType<EmergenceDialogueView>(true);
            if (dialogue != null) { storyLabels.Add(Field<TMP_Text>(dialogue, "_body")); storyLabels.Add(Field<TMP_Text>(dialogue, "_speaker")); }
            var presenter = Object.FindObjectOfType<ScreenTextPresenter>(true);
            if (presenter != null) storyLabels.Add(Field<TMP_Text>(presenter, "_label"));
            var functional = new List<string>(); var narrative = new List<string>();
            foreach (var label in Object.FindObjectsOfType<TMP_Text>())
            {
                if (!Visible(label) || string.IsNullOrWhiteSpace(label.text)) continue;
                (storyLabels.Contains(label) ? narrative : functional).Add(label.text);
            }
            foreach (var image in Object.FindObjectsOfType<Image>())
            {
                if (!Visible(image) || image.sprite == null) continue;
                switch (image.sprite.name)
                {
                    case "PauseIcon": functional.Add("||"); break;
                    case "InteractIcon": functional.Add("交互"); break;
                    case "Handle_Expanded": functional.Add("‹"); break;
                    case "Handle_Collapsed": functional.Add("›"); break;
                    case "Title_Paused": functional.Add("暂停"); break;
                    case "Title_Game": functional.Add("涌现"); break;
                    case "Label_Resume": functional.Add("继续"); break;
                    case "Label_Retry": functional.Add("重试"); break;
                    case "Label_ReturnTitle": functional.Add("返回标题"); break;
                    case "Label_Start": functional.Add("开始"); break;
                }
            }
            var record = new BudgetRecord { state = state, functional = functional.ToArray(), narrative = narrative.ToArray(),
                functionalCount = functional.Sum(Count), narrativeCount = narrative.Sum(Count) };
            Budgets.Add(record);
            Check(record.functionalCount <= maximum && record.functionalCount <= 20 &&
                (exact < 0 || record.functionalCount == exact), state + "实际可见功能文字 " + record.functionalCount + "/20；剧情 " + record.narrativeCount + " 字豁免");
        }

        private static bool Visible(Graphic graphic) => graphic != null && graphic.isActiveAndEnabled &&
            graphic.color.a > 0.001f && EffectiveAlpha(graphic.transform) > 0.001f;
        private static float EffectiveAlpha(Transform transform)
        {
            float alpha = 1f;
            for (Transform current = transform; current != null; current = current.parent)
                foreach (var group in current.GetComponents<CanvasGroup>())
                {
                    if (!group.enabled) continue;
                    alpha *= group.alpha;
                    if (group.ignoreParentGroups) return alpha;
                }
            return alpha;
        }
        private static int Count(string value)
        {
            int count = 0;
            for (int i = 0; i < value.Length; i++)
            {
                if (char.IsWhiteSpace(value, i)) continue;
                if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) i++;
                count++;
            }
            return count;
        }

        private static void Capture(string name, int width, int height)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new Exception("当前无图形设备，不能完成要求的实际UGUI渲染验收。");
            Camera camera = Camera.main;
            var target = new RenderTexture(width, height, 24);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture previousTarget = camera.targetTexture, previousActive = RenderTexture.active;
            float previousAspect = camera.aspect;
            var canvases = Object.FindObjectsOfType<Canvas>(true).Where(item => item.isRootCanvas).ToArray();
            var modes = canvases.Select(item => item.renderMode).ToArray();
            var cameras = canvases.Select(item => item.worldCamera).ToArray();
            var distances = canvases.Select(item => item.planeDistance).ToArray();
            var scales = canvases.Select(item => item.scaleFactor).ToArray();
            var scalers = canvases.Select(item => item.GetComponent<CanvasScaler>()).ToArray();
            var scalerEnabled = scalers.Select(item => item != null && item.enabled).ToArray();
            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = camera; canvases[i].planeDistance = 1f;
                    var scaler = scalers[i];
                    if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                    {
                        scaler.enabled = false;
                        float x = width / scaler.referenceResolution.x, y = height / scaler.referenceResolution.y;
                        canvases[i].scaleFactor = scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(x, y) :
                            scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink ? Mathf.Max(x, y) :
                            Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(x, 2f), Mathf.Log(y, 2f), scaler.matchWidthOrHeight));
                    }
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(_output, name + ".png"), pixels.EncodeToPNG());
                Log.Add("CAPTURE: " + name + ".png " + width + "×" + height);
            }
            finally
            {
                RenderTexture.active = previousActive; camera.targetTexture = previousTarget; camera.aspect = previousAspect;
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cameras[i];
                    canvases[i].planeDistance = distances[i]; canvases[i].scaleFactor = scales[i];
                    if (scalers[i] != null) scalers[i].enabled = scalerEnabled[i];
                }
                target.Release(); Object.Destroy(target); Object.Destroy(pixels);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void Finish(Exception error)
        {
            if (_finished) return;
            _finished = true; EditorApplication.update -= Tick;
            if (_hud != null) _hud.UserExpansionChanged -= CountUserExpansion;
            if (_hadPref) PlayerPrefs.SetInt(PrefKey, _oldPref); else PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
            Time.timeScale = _oldScale; AudioListener.pause = _oldAudio;
            try
            {
                foreach (var pair in SceneHashes)
                {
                    string after = Hash(pair.Key);
                    Log.Add("SCENE_SHA256: " + pair.Key + " before=" + pair.Value + " after=" + after);
                    Check(after == pair.Value, pair.Key + "场景完整字节哈希不变（含世界/地图/玩家）");
                }
            }
            catch (Exception hashError) { if (error == null) error = hashError; else Log.Add(hashError.ToString()); }
            File.WriteAllText(Path.Combine(_output, "functional_budget.json"), JsonUtility.ToJson(new BudgetReport { states = Budgets }, true));
            Log.Add("PREF_RESTORED: " + (_hadPref ? _oldPref.ToString() : "absent"));
            Log.Add("LIMIT: 不代表完整通关、手机移动输入或发布构建验收。");
            if (error != null) { Log.Add(error.ToString()); Debug.LogException(error); }
            else { Log.Add("EMERGENCE_UI_LAYOUT_CHECKS_PASS"); Debug.Log("EMERGENCE_UI_LAYOUT_CHECKS_PASS"); }
            File.WriteAllLines(Path.Combine(_output, "checks.txt"), Log);
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        private static T Named<T>(Transform root, string name) where T : Component =>
            root.GetComponentsInChildren<T>(true).Single(item => item.name == name);
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static bool SameRgb(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.0001f && Mathf.Abs(a.g - b.g) < 0.0001f && Mathf.Abs(a.b - b.b) < 0.0001f;
        private static void CountUserExpansion(bool value) => _events++;
        private static string Hash(string path)
        {
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", string.Empty).ToLowerInvariant();
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("双端UI检查失败：" + message);
            Log.Add("PASS: " + message); Debug.Log("UI_LAYOUT_PASS: " + message);
        }
    }
}
