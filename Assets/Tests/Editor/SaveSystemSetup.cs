using System;
using System.Collections.Generic;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>保留用户场景、按钮与滑条，增量补充三槽存档接线与稳定标识。</summary>
    public static class SaveSystemSetup
    {
        public const string TitleScene = "Assets/Scenes/Start Scene.unity";
        public const string GameScene = "Assets/Scenes/GameScenes.unity";
        private static TMP_FontAsset _font;
        private static readonly Color Ink = new Color(0.86f, 0.82f, 0.61f);
        private static readonly Color Back = new Color(0.10f, 0.135f, 0.145f, 1f);

        [MenuItem("Perception/UI/接入三存档与标题设置")]
        public static void Install()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请先退出运行模式。");
            // 保存已有修改再切换场景，不从磁盘覆盖尚未保存的布局。
            if (!EditorSceneManager.SaveOpenScenes()) throw new InvalidOperationException("保存当前场景失败。");
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-Regular SDF.asset");
            if (_font == null) throw new InvalidOperationException("缺少现有中文 TMP 字库。");
            EditorSceneManager.OpenScene(GameScene);
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            var respawn = Object.FindObjectOfType<PlayerRespawn>(true);
            var player = Object.FindObjectOfType<PlayerController>(true);
            var hud = GameObject.Find("Game HUD");
            if (flow == null || respawn == null || player == null || hud == null) throw new InvalidOperationException("游戏场景缺少核心对象。");
            var saves = Component<GameSaveController>(flow.gameObject);
            Set(saves, "_flow", flow); Set(saves, "_respawn", respawn); Set(saves, "_senses", player.GetComponent<SenseController>());
            var pause = hud.GetComponent<PauseMenuController>();
            if (pause == null) throw new InvalidOperationException("缺少现有暂停控制器。");
            var gameMenu = BuildMenu(hud, false, saves, pause);
            Set(pause, "_saveMenu", gameMenu);
            var pauseRoot = hud.transform.Find("Pause Panel");
            Hook(pauseRoot.Find("Title Button").GetComponent<Button>(), gameMenu.ReturnToTitle);
            Hook(MakeButton("Settings Button", pauseRoot, new Vector2(-100, -230), new Vector2(180, 58), "设置"), gameMenu.OpenSettings);
            Hook(MakeButton("Save Button", pauseRoot, new Vector2(100, -230), new Vector2(180, 58), "存档"), gameMenu.SaveGame);
            AssignIdentities(respawn);
            MusicSource();
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            EditorSceneManager.OpenScene(TitleScene);
            var canvas = Object.FindObjectOfType<Canvas>(true);
            if (canvas == null) throw new InvalidOperationException("标题场景缺少 Canvas。");
            var scaler = Component<CanvasScaler>(canvas.gameObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var title = BuildMenu(canvas.gameObject, true, null, null);
            var buttons = canvas.GetComponentsInChildren<Button>(true);
            Button Named(string name) => buttons.First(b => b.name == name);
            Hook(Named("StartButton"), title.NewGame); LabelExisting(Named("StartButton"), "开始游戏");
            Hook(Named("ContinueButton"), title.ContinueGame); LabelExisting(Named("ContinueButton"), "继续游戏");
            Hook(Named("SettingButton"), title.OpenSettings); LabelExisting(Named("SettingButton"), "设置");
            Hook(Named("ExitButton"), title.QuitGame); LabelExisting(Named("ExitButton"), "退出游戏");
            Set(title, "_continueButton", Named("ContinueButton"));
            MusicSource();
            var events = Object.FindObjectOfType<EventSystem>();
            if (events != null) events.sendNavigationEvents = false;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            // 启动场景置顶，保留其余存在的场景；去掉已被用户删除的旧入口。
            var build = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(TitleScene, true), new EditorBuildSettingsScene(GameScene, true) };
            build.AddRange(EditorBuildSettings.scenes.Where(s => s.path != TitleScene && s.path != GameScene && AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) != null));
            EditorBuildSettings.scenes = build.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("SAVE_SETUP_PASS：标题/游戏三槽存档、UGUI 设置、返回标题与稳定 ID 已保存。");
        }

        private static SaveMenuController BuildMenu(GameObject owner, bool title, GameSaveController saves, PauseMenuController pause)
        {
            var menu = Component<SaveMenuController>(owner);
            Bool(menu, "_isTitle", title); Set(menu, "_saves", saves); Set(menu, "_pause", pause);
            var settings = Component<AudioSettingsPanel>(owner);
            var settingsRoot = owner.transform.Find("SettingPanel") as RectTransform;
            if (settingsRoot == null) settingsRoot = Panel("SettingPanel", owner.transform, 310);
            Overlay(settingsRoot.gameObject, 310);
            var image = settingsRoot.GetComponent<Image>();
            if (image != null) { image.color = Back; image.sprite = null; image.type = Image.Type.Simple; }
            var music = FindOrMakeSlider(settingsRoot, "music", new Vector2(70, 50));
            var effects = FindOrMakeSlider(settingsRoot, "sound", new Vector2(70, -40));
            Text("Settings Heading", settingsRoot, new Vector2(0, 160), new Vector2(600, 60), "声音设置", 34);
            Text("Music Label", settingsRoot, new Vector2(-245, 50), new Vector2(150, 50), "音乐", 28);
            Text("Effects Label", settingsRoot, new Vector2(-245, -40), new Vector2(150, 50), "音效", 28);
            Set(settings, "_root", settingsRoot.gameObject); Set(settings, "_music", music); Set(settings, "_effects", effects);
            Hook(MakeButton("Settings Close", settingsRoot, new Vector2(0, -160), new Vector2(200, 58), "返回"), settings.Close);
            Set(menu, "_settings", settings);

            var slots = Panel("Save Slots", owner.transform, 300);
            Set(menu, "_slotsRoot", slots.gameObject);
            Set(menu, "_slotsTitle", Text("Heading", slots, new Vector2(0, 240), new Vector2(850, 60), "选择存档", 34));
            var slotButtons = new Button[3]; var labels = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                slotButtons[i] = MakeButton("Slot " + (i + 1), slots, new Vector2(0, 115 - i * 135), new Vector2(760, 110), "存档 " + (i + 1));
                labels[i] = slotButtons[i].GetComponentInChildren<TMP_Text>(true); labels[i].fontSize = 25;
            }
            Hook(slotButtons[0], menu.ChooseSlot1); Hook(slotButtons[1], menu.ChooseSlot2); Hook(slotButtons[2], menu.ChooseSlot3);
            Array(menu, "_slotButtons", slotButtons); Array(menu, "_slotLabels", labels);
            Hook(MakeButton("Slots Close", slots, new Vector2(0, -285), new Vector2(200, 58), "返回"), menu.ClosePanels);
            var confirmation = Panel("Save Confirmation", owner.transform, 320);
            Set(menu, "_confirmationRoot", confirmation.gameObject);
            Set(menu, "_confirmationText", Text("Message", confirmation, new Vector2(0, 70), new Vector2(800, 130), "确认覆盖？", 30));
            Hook(MakeButton("Confirm", confirmation, new Vector2(-130, -75), new Vector2(220, 58), "覆盖"), menu.ConfirmOverwrite);
            Hook(MakeButton("Cancel", confirmation, new Vector2(130, -75), new Vector2(220, 58), "取消"), menu.CancelOverwrite);
            var status = Text("Save Status", owner.transform, new Vector2(0, -430), new Vector2(1100, 100), "", 25);
            Overlay(status.gameObject, 330);
            Set(menu, "_status", status);
            settingsRoot.gameObject.SetActive(false); slots.gameObject.SetActive(false); confirmation.gameObject.SetActive(false);
            return menu;
        }

        private static void AssignIdentities(PlayerRespawn respawn)
        {
            var targets = new HashSet<GameObject>();
            void AddTarget(Object target) { if (target is UnityEngine.Component c) targets.Add(c.gameObject); }
            AddTarget(new SerializedObject(respawn).FindProperty("_respawnPoint").objectReferenceValue);
            foreach (var item in Object.FindObjectsOfType<LevelEnd>(true)) AddTarget(new SerializedObject(item).FindProperty("_destination").objectReferenceValue);
            foreach (var item in Object.FindObjectsOfType<RespawnPointTrigger>(true))
            { AddTarget(item); AddTarget(new SerializedObject(item).FindProperty("_destination").objectReferenceValue); }
            foreach (var item in Object.FindObjectsOfType<Door>(true)) AddTarget(item);
            foreach (var item in Object.FindObjectsOfType<DualPlateCharge>(true)) AddTarget(item);
            foreach (var item in Object.FindObjectsOfType<SensePickup>(true)) AddTarget(item);
            foreach (var item in Object.FindObjectsOfType<DialogueTrigger>(true)) AddTarget(item);
            foreach (var target in targets) Component<SaveIdentity>(target);
            var used = new HashSet<string>();
            // 层级顺序确保再次执行不重新编号；复制对象只给重复的那一份新 ID。
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var identity in root.GetComponentsInChildren<SaveIdentity>(true))
                {
                    if (!string.IsNullOrEmpty(identity.Id) && used.Add(identity.Id)) continue;
                    var so = new SerializedObject(identity); string id = Guid.NewGuid().ToString("N");
                    so.FindProperty("_id").stringValue = id; so.ApplyModifiedPropertiesWithoutUndo(); used.Add(id);
                }
        }
        private static void MusicSource()
        {
            var existing = GameObject.Find("Background Music");
            if (existing != null) return;
            var music = new GameObject("Background Music", typeof(AudioSource), typeof(AudioVolumeSource));
            var source = music.GetComponent<AudioSource>(); source.loop = true; source.playOnAwake = true; source.spatialBlend = 0;
            // 音乐 Clip 由用户在 Inspector 指定，不把 NPC 歌声误当背景音乐。
        }
        private static Slider FindOrMakeSlider(Transform parent, string name, Vector2 position)
        {
            var slider = parent.Find(name)?.GetComponent<Slider>();
            if (slider == null)
            {
                var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
                go.name = name; go.transform.SetParent(parent, false); slider = go.GetComponent<Slider>();
            }
            var rect = (RectTransform)slider.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f); rect.anchoredPosition = position; rect.sizeDelta = new Vector2(380, 32);
            slider.minValue = 0; slider.maxValue = 1; slider.wholeNumbers = false; slider.value = 1;
            return slider;
        }
        private static T Component<T>(GameObject go) where T : UnityEngine.Component
        {
            // Unity 的原生组件可能返回伪空对象，必须使用 Unity 的 == null 判断。
            var component = go.GetComponent<T>();
            return component == null ? go.AddComponent<T>() : component;
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = parent.Find(name) as RectTransform;
            if (rect != null) return rect;
            rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.gameObject.layer = 5;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f); rect.sizeDelta = size; rect.anchoredPosition = position;
            return rect;
        }
        private static RectTransform Panel(string name, Transform parent, int order)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = Component<Image>(rect.gameObject); image.color = Back; image.raycastTarget = true;
            Overlay(rect.gameObject, order);
            return rect;
        }
        private static void Overlay(GameObject go, int order)
        {
            var canvas = Component<Canvas>(go); canvas.overrideSorting = true; canvas.sortingOrder = order;
            Component<GraphicRaycaster>(go);
        }
        private static TMP_Text Text(string name, Transform parent, Vector2 position, Vector2 size, string text, float fontSize)
        {
            var rect = Rect(name, parent, position, size);
            var label = Component<TextMeshProUGUI>(rect.gameObject);
            label.font = _font; label.fontSize = fontSize; label.color = Ink; label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false; label.text = text;
            return label;
        }
        private static Button MakeButton(string name, Transform parent, Vector2 position, Vector2 size, string text)
        {
            var rect = Rect(name, parent, position, size);
            var image = Component<Image>(rect.gameObject); image.color = new Color(0.23f, 0.28f, 0.27f);
            var button = Component<Button>(rect.gameObject); button.targetGraphic = image;
            Text("Label", rect, Vector2.zero, size - new Vector2(20, 8), text, 28);
            return button;
        }
        private static void LabelExisting(Button button, string text)
        {
            foreach (var old in button.GetComponentsInChildren<UnityEngine.UI.Text>(true)) old.enabled = false;
            var size = ((RectTransform)button.transform).sizeDelta;
            var label = Text("Menu Label", button.transform, Vector2.zero, size - new Vector2(12, 4), text, 28);
            label.color = new Color(0.12f, 0.17f, 0.18f);
        }
        private static void Hook(Button button, UnityAction action)
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == action.Target as Object && button.onClick.GetPersistentMethodName(i) == action.Method.Name) return;
            UnityEventTools.AddPersistentListener(button.onClick, action); EditorUtility.SetDirty(button);
        }
        private static void Set(Object target, string field, Object value)
        { var so = new SerializedObject(target); so.FindProperty(field).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        private static void Bool(Object target, string field, bool value)
        { var so = new SerializedObject(target); so.FindProperty(field).boolValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        private static void Array(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field); p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
