#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Perception.Player;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>仅按明确请求给原 HUD 追加触屏输入层；脏场景、运行中不自动保存或切换。</summary>
    [InitializeOnLoad]
    public static class PlayerSprintSetup
    {
        private const string ScenePath = "Assets/Scenes/GameScenes.unity";
        private const string LayerName = "Mobile Controls 手机操作";
        private static bool _running;
        private static string _lastWaiting;
        private static string RequestFile => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PlayerSprint/setup.json"));

        [Serializable] public sealed class Request { public string outputDirectory; }
        [Serializable] private sealed class Report
        {
            public string status, error, activeBefore, activeAfter, scene = ScenePath;
            public bool existingSceneBlocksPreserved, dirtySceneRefused, desktopHiddenByDefault;
            public bool onlyExistingRectSizeChanged;
            public long allowedRectId;
            public Vector2 rectSizeBefore, rectSizeAfter;
            public int originalBlocks, addedBlocks, eventSystemsBefore, eventSystemsAfter;
            public string[] changes;
        }

        static PlayerSprintSetup()
        {
            EditorApplication.update += Poll;
            Directory.CreateDirectory(Path.GetDirectoryName(RequestFile));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestFile), "setup-compiled.json"),
                "{\"utc\":\"" + DateTime.UtcNow.ToString("O") + "\"}");
        }

        private static void Poll()
        {
            if (_running || !File.Exists(RequestFile)) return;
            string waiting = EditorApplication.isPlayingOrWillChangePlaymode ? "waiting_for_edit_mode" :
                EditorApplication.isCompiling || EditorApplication.isUpdating ? "waiting_for_import" : null;
            Scene current = SceneManager.GetSceneByPath(ScenePath);
            if (waiting == null && current.IsValid() && current.isLoaded && current.isDirty) waiting = "waiting_for_user_to_save_GameScenes";
            if (waiting != null)
            {
                if (_lastWaiting != waiting)
                {
                    _lastWaiting = waiting;
                    File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestFile), "setup-waiting.json"), "{\"status\":\"" + waiting + "\"}");
                }
                return;
            }
            _running = true;
            string running = RequestFile + ".running";
            try
            {
                if (File.Exists(running)) throw new InvalidOperationException("上一次疾跑接线尚未完成。");
                File.Move(RequestFile, running);
                Apply(JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8)));
            }
            finally
            {
                if (File.Exists(running)) File.Move(running, RequestFile + ".completed-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                _running = false;
            }
        }

        public static void Apply(Request request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) throw new ArgumentException("缺少接线报告目录。");
            string output = Path.GetFullPath(request.outputDirectory); Directory.CreateDirectory(output);
            var report = new Report { status = "running" };
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = false, saved = false; GameObject added = null;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("编辑器尚未就绪，不自动切换运行状态。");
                if (scene.IsValid() && scene.isLoaded && scene.isDirty)
                { report.dirtySceneRefused = true; throw new InvalidOperationException("GameScenes 有未保存修改，保留当前内容并等待用户保存。"); }
                if (!scene.IsValid() || !scene.isLoaded)
                { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
                var player = All<PlayerController>(scene).Single();
                var input = player.GetComponent<PlayerInputReader>(); var interaction = player.GetComponent<InteractionController>();
                var slots = All<SenseToggleButton>(scene);
                var canvases = slots.Select(s => s.GetComponentInParent<Canvas>()).Where(c => c != null).Distinct().ToArray();
                if (canvases.Length != 1 || input == null || interaction == null) throw new InvalidOperationException("没有唯一的原感官 HUD Canvas 或玩家输入/交互引用。");
                var canvas = canvases[0]; var parent = canvas.transform as RectTransform;
                if (parent == null || canvas.GetComponent<GraphicRaycaster>() == null || canvas.GetComponent<CanvasScaler>() == null)
                    throw new InvalidOperationException("原 HUD 缺少 RectTransform、Scaler 或 GraphicRaycaster；保留原配置，不擅自重建。");
                report.eventSystemsBefore = All<EventSystem>(scene).Length;
                if (report.eventSystemsBefore != 1) throw new InvalidOperationException("原场景需要且只能保留一个 EventSystem。");
                var existing = parent.Find(LayerName);
                if (existing != null)
                {
                    ValidateExisting(existing.gameObject, player, input, interaction);
                    if (RepairMoveLabelHeight(scene, existing.gameObject, output, report))
                    {
                        saved = true; report.status = "passed"; report.desktopHiddenByDefault = true;
                        report.eventSystemsAfter = report.eventSystemsBefore; return;
                    }
                    report.status = "passed"; report.desktopHiddenByDefault = true; report.existingSceneBlocksPreserved = true;
                    report.eventSystemsAfter = report.eventSystemsBefore; report.changes = new[] { "已有正确的手机输入层；无重复添加、无场景保存。" }; return;
                }
                string backup = Path.Combine(output, "Backup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")); Directory.CreateDirectory(backup);
                File.Copy(ScenePath, Path.Combine(backup, "Disk-GameScenes.unity"));
                string before = Path.Combine(backup, "MemoryBefore-GameScenes.unity");
                if (!EditorSceneManager.SaveScene(scene, before, true)) throw new IOException("不能备份内存场景。");
                var baseSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/EmergenceV18/CircleBase.png");
                var ringSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/EmergenceV18/CircleRing.png");
                if (baseSprite == null || ringSprite == null) throw new InvalidOperationException("原圆形按钮 PNG 未导入为 Sprite。");
                var template = slots.SelectMany(s => s.GetComponentsInChildren<TMP_Text>(true)).FirstOrDefault(IsHudFontTemplate);
                // 感官标签可能已烘焙在 PNG 内；改用同 HUD 的原暂停文字，不取 NPC 专属得意字材质。
                if (template == null)
                    template = canvas.GetComponentsInChildren<TMP_Text>(true).Where(IsHudFontTemplate)
                        .OrderBy(t => t.text == "继续" || t.text == "继续游戏" ? 0 : IsPauseText(t) ? 1 : 2).FirstOrDefault();
                if (template == null)
                    template = All<TMP_Text>(scene).Where(t => IsHudFontTemplate(t) && IsPauseText(t))
                        .OrderBy(t => t.text == "继续" || t.text == "继续游戏" ? 0 : 1).FirstOrDefault();
                if (template == null || template.font == null) throw new InvalidOperationException("没有原 HUD 字体模板，不套用 NPC 字体。");
                added = Rect(LayerName, parent).gameObject;
                var layer = added.GetComponent<RectTransform>(); Stretch(layer);
                var group = added.AddComponent<CanvasGroup>(); group.alpha = 0; group.interactable = false; group.blocksRaycasts = false;
                var controls = added.AddComponent<MobileControlsView>();
                var safe = Rect("Safe Area 安全区", layer); Stretch(safe);
                var stickRect = Rect("Move Joystick 移动摇杆", safe); Anchor(stickRect, new Vector2(0, 0), new Vector2(144, 180), new Vector2(220, 220));
                var stickImage = stickRect.gameObject.AddComponent<Image>(); stickImage.sprite = baseSprite; stickImage.preserveAspect = true;
                var ring = Rect("Ring 圆环", stickRect); Stretch(ring); var ringImage = ring.gameObject.AddComponent<Image>();
                ringImage.sprite = ringSprite; ringImage.preserveAspect = true; ringImage.raycastTarget = false;
                var knob = Rect("Knob 摇杆", stickRect); Anchor(knob, Vector2.one * .5f, Vector2.zero, new Vector2(88, 88));
                var knobImage = knob.gameObject.AddComponent<Image>(); knobImage.sprite = baseSprite; knobImage.preserveAspect = true; knobImage.raycastTarget = false;
                var knobRing = Rect("Knob Ring 摇杆圆环", knob); Stretch(knobRing); var knobRingImage = knobRing.gameObject.AddComponent<Image>();
                knobRingImage.sprite = ringSprite; knobRingImage.preserveAspect = true; knobRingImage.raycastTarget = false;
                knobRingImage.color = new Color(1f, 1f, 1f, .8f);
                Label("Move Label 移动", stickRect, template, "移动", new Vector2(0, -72), new Vector2(112, 50), 25);
                var joystick = stickRect.gameObject.AddComponent<MobileJoystick>();
                var actionRect = Rect("Context Action 交互或疾跑", safe); Anchor(actionRect, new Vector2(1, 0), new Vector2(-128, 232), new Vector2(160, 160));
                var actionImage = actionRect.gameObject.AddComponent<Image>(); actionImage.sprite = baseSprite; actionImage.preserveAspect = true;
                var actionRing = Rect("Ring 圆环", actionRect); Stretch(actionRing); var actionRingImage = actionRing.gameObject.AddComponent<Image>();
                actionRingImage.sprite = ringSprite; actionRingImage.preserveAspect = true; actionRingImage.raycastTarget = false;
                var button = actionRect.gameObject.AddComponent<Button>(); button.targetGraphic = actionImage;
                button.transition = Selectable.Transition.ColorTint; var colors = button.colors;
                colors.normalColor = Color.white; colors.highlightedColor = new Color(.9f, .97f, 1f);
                colors.pressedColor = new Color(.55f, .68f, .7f); colors.selectedColor = Color.white;
                colors.disabledColor = new Color(.6f, .6f, .6f, .45f); colors.fadeDuration = .08f; button.colors = colors;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var actionLabel = Label("Action Label 状态", actionRect, template, "疾跑", Vector2.zero, new Vector2(130, 50), 30);
                var action = actionRect.gameObject.AddComponent<MobileContextActionButton>();
                Reference(controls, "_player", player); Reference(controls, "_input", input); Reference(controls, "_interaction", interaction);
                Reference(controls, "_canvasGroup", group); Reference(controls, "_safeAreaRoot", safe);
                Reference(controls, "_joystick", joystick); Reference(controls, "_actionButton", action); Bool(controls, "_forceMobilePreview", false);
                Reference(joystick, "_input", input); Reference(joystick, "_controls", controls); Reference(joystick, "_baseRect", stickRect); Reference(joystick, "_knob", knob);
                Reference(action, "_input", input); Reference(action, "_player", player); Reference(action, "_interaction", interaction);
                Reference(action, "_controls", controls); Reference(action, "_button", button); Reference(action, "_label", actionLabel);
                ValidateExisting(added, player, input, interaction);
                string after = Path.Combine(backup, "MemoryAfter-GameScenes.unity");
                if (!EditorSceneManager.SaveScene(scene, after, true)) throw new IOException("不能检查接线后的内存场景。");
                VerifyBlocks(before, after, parent, layer, report);
                report.eventSystemsAfter = All<EventSystem>(scene).Length;
                if (report.eventSystemsAfter != report.eventSystemsBefore) throw new InvalidOperationException("接线改变了原 EventSystem 数量。");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("不能保存手机输入接线。");
                saved = true; report.status = "passed"; report.desktopHiddenByDefault = true;
            }
            catch (Exception error)
            {
                if (!saved && added != null) Object.DestroyImmediate(added);
                report.status = "failed"; report.error = error.ToString(); Debug.LogError("PLAYER_SPRINT_SETUP_FAILED: " + error);
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && (!scene.isDirty || !saved)) EditorSceneManager.CloseScene(scene, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                report.activeAfter = SceneManager.GetActiveScene().path;
                File.WriteAllText(Path.Combine(output, "setup-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            }
        }

        private static void ValidateExisting(GameObject root, PlayerController player, PlayerInputReader input, InteractionController interaction)
        {
            var view = root.GetComponent<MobileControlsView>(); var stick = root.GetComponentInChildren<MobileJoystick>(true);
            var action = root.GetComponentInChildren<MobileContextActionButton>(true);
            if (view == null || stick == null || action == null) throw new InvalidOperationException("已有同名手机输入层不完整；保留用户对象并停止。");
            foreach (var pair in new[] { new KeyValuePair<string, Object>("_player", player), new KeyValuePair<string, Object>("_input", input), new KeyValuePair<string, Object>("_interaction", interaction) })
                if (new SerializedObject(view).FindProperty(pair.Key).objectReferenceValue != pair.Value) throw new InvalidOperationException("手机输入层引用不匹配：" + pair.Key);
            if (new SerializedObject(view).FindProperty("_forceMobilePreview").boolValue) throw new InvalidOperationException("已有手机预览强制开启；保留用户配置并停止。");
            if (action.GetComponent<Button>().onClick.GetPersistentEventCount() != 0) throw new InvalidOperationException("动作按钮出现重复 onClick 接线。");
        }

        private static bool RepairMoveLabelHeight(Scene scene, GameObject root, string output, Report report)
        {
            var label = root.transform.Find("Safe Area 安全区/Move Joystick 移动摇杆/Move Label 移动") as RectTransform;
            if (label == null || label.GetComponent<TMP_Text>() == null)
                throw new InvalidOperationException("已有手机输入层缺少原移动标签；保留用户层级并停止。");
            if (label.sizeDelta.y >= 50f) return false;
            string backup = Path.Combine(output, "MoveLabelBackup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")); Directory.CreateDirectory(backup);
            File.Copy(ScenePath, Path.Combine(backup, "Disk-GameScenes.unity"));
            string before = Path.Combine(backup, "MemoryBefore-GameScenes.unity");
            if (!EditorSceneManager.SaveScene(scene, before, true)) throw new IOException("不能备份移动标签修复前场景。");
            Vector2 originalSize = label.sizeDelta; bool saved = false;
            try
            {
                label.sizeDelta = new Vector2(originalSize.x, 50f);
                string after = Path.Combine(backup, "MemoryAfter-GameScenes.unity");
                if (!EditorSceneManager.SaveScene(scene, after, true)) throw new IOException("不能检查移动标签尺寸修复。");
                var original = Blocks(before); var updated = Blocks(after); long labelId = Id(label); int changed = 0;
                if (original.Count != updated.Count || original.Keys.Any(id => !updated.ContainsKey(id)))
                    throw new InvalidOperationException("移动标签尺寸修复新增或删除了场景块，拒绝保存。");
                foreach (var pair in original)
                {
                    string next = updated[pair.Key]; if (pair.Value == next) continue;
                    if (pair.Key != labelId || StripSizeDelta(pair.Value) != StripSizeDelta(next))
                        throw new InvalidOperationException("检测到移动标签 RectTransform 尺寸以外的变化，拒绝保存：" + pair.Key);
                    changed++;
                }
                if (changed != 1) throw new InvalidOperationException("移动标签应只改变一个 RectTransform 尺寸，实际：" + changed);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("不能保存移动标签高度修复。");
                saved = true; report.originalBlocks = original.Count; report.addedBlocks = 0;
                report.existingSceneBlocksPreserved = true; report.onlyExistingRectSizeChanged = true; report.allowedRectId = labelId;
                report.rectSizeBefore = originalSize; report.rectSizeAfter = label.sizeDelta;
                report.changes = new[] { "仅将新增手机层中的移动标签高度改为 50，避免 TMP 行高溢出；宽度、位置、字体保持原样。", "严格逐块确认除该标签 RectTransform 的 m_SizeDelta 外，所有原场景块完全一致：" + labelId };
                return true;
            }
            finally
            {
                if (!saved && label != null) label.sizeDelta = originalSize;
            }
        }

        private static TMP_Text Label(string name, RectTransform parent, TMP_Text template, string text, Vector2 position, Vector2 size, float fontSize)
        {
            var rect = Rect(name, parent); Anchor(rect, Vector2.one * .5f, position, size);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>(); label.font = template.font;
            label.fontSharedMaterial = template.fontSharedMaterial; label.fontStyle = template.fontStyle; label.color = template.color;
            label.fontSize = fontSize; label.enableAutoSizing = false; label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false; label.enableWordWrapping = false; label.text = text; return label;
        }
        private static bool IsHudFontTemplate(TMP_Text text) => text != null && text.font != null &&
            text.font.name.IndexOf("SmileySans", StringComparison.OrdinalIgnoreCase) < 0 &&
            AssetDatabase.GetAssetPath(text.font).IndexOf("SmileySans", StringComparison.OrdinalIgnoreCase) < 0;
        private static bool IsPauseText(TMP_Text text)
        {
            for (Transform parent = text.transform; parent != null; parent = parent.parent)
                if (parent.name.IndexOf("Pause", StringComparison.OrdinalIgnoreCase) >= 0 || parent.name.Contains("暂停")) return true;
            return false;
        }
        private static RectTransform Rect(string name, RectTransform parent)
        { var value = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); value.gameObject.layer = parent.gameObject.layer; value.SetParent(parent, false); return value; }
        private static void Stretch(RectTransform value) { value.anchorMin = Vector2.zero; value.anchorMax = Vector2.one; value.offsetMin = Vector2.zero; value.offsetMax = Vector2.zero; }
        private static void Anchor(RectTransform value, Vector2 anchor, Vector2 position, Vector2 size)
        { value.anchorMin = value.anchorMax = anchor; value.pivot = Vector2.one * .5f; value.sizeDelta = size; value.anchoredPosition = position; }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static long Id(Object value) => unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(value).targetObjectId);
        private static void Reference(Object target, string field, Object value)
        { var data = new SerializedObject(target); var property = data.FindProperty(field); if (property == null) throw new MissingFieldException(target.GetType().Name, field); property.objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static void Bool(Object target, string field, bool value)
        { var data = new SerializedObject(target); data.FindProperty(field).boolValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static Dictionary<long, string> Blocks(string path)
        {
            string source = File.ReadAllText(path); var matches = Regex.Matches(source, @"^--- !u!\d+ &(-?\d+).*$", RegexOptions.Multiline);
            var result = new Dictionary<long, string>();
            for (int i = 0; i < matches.Count; i++)
            { int start = matches[i].Index, end = i + 1 < matches.Count ? matches[i + 1].Index : source.Length; result.Add(long.Parse(matches[i].Groups[1].Value), source.Substring(start, end - start)); }
            return result;
        }
        private static void VerifyBlocks(string before, string after, RectTransform parent, RectTransform added, Report report)
        {
            var original = Blocks(before); var updated = Blocks(after); report.originalBlocks = original.Count;
            long parentId = Id(parent), childId = Id(added); int changed = 0;
            foreach (var pair in original)
            {
                if (!updated.TryGetValue(pair.Key, out string next)) throw new InvalidOperationException("接线删除已有场景块：" + pair.Key);
                if (pair.Value == next) continue;
                if (pair.Key != parentId) throw new InvalidOperationException("检测到手机 HUD 以外的既有对象变化：" + pair.Key);
                var previousChildren = Children(pair.Value); var nextChildren = Children(next); previousChildren.Add(childId);
                if (!previousChildren.SequenceEqual(nextChildren)) throw new InvalidOperationException("原 HUD 子对象列表被移动或改序。");
                if (StripChildren(pair.Value) != StripChildren(next)) throw new InvalidOperationException("原 HUD RectTransform 除新增子引用外发生变化。");
                changed++;
            }
            if (changed != 1) throw new InvalidOperationException("预期只更改原 HUD 的一个父 Transform，实际为：" + changed);
            var allowed = new HashSet<long>();
            foreach (var transform in added.GetComponentsInChildren<Transform>(true))
            { allowed.Add(Id(transform.gameObject)); foreach (var component in transform.GetComponents<Component>()) allowed.Add(Id(component)); }
            var additions = updated.Keys.Where(id => !original.ContainsKey(id)).ToArray();
            if (additions.Length != allowed.Count || additions.Any(id => !allowed.Contains(id))) throw new InvalidOperationException("存在新手机 HUD 子层级以外的新增场景块。");
            report.addedBlocks = additions.Length; report.existingSceneBlocksPreserved = true;
            report.changes = new[] { "仅追加原 Game HUD 的子层级；所有既有世界、玩法、字体、按钮块完全不变。", "保留原 Scaler、Canvas、GraphicRaycaster 和 EventSystem。", "原圆形 PNG＋摇杆与交互/疾跑复用键；桌面默认隐藏，手机按安全区显示。" };
        }
        private static List<long> Children(string block) => Regex.Matches(Regex.Match(block, @"  m_Children:.*?(?=  m_Father:)", RegexOptions.Singleline).Value,
            @"fileID: (-?\d+)").Cast<Match>().Select(m => long.Parse(m.Groups[1].Value)).ToList();
        private static string StripChildren(string block) => Regex.Replace(block, @"  m_Children:.*?(?=  m_Father:)", "", RegexOptions.Singleline);
        private static string StripSizeDelta(string block) => Regex.Replace(block, @"^  m_SizeDelta:.*\r?\n", "", RegexOptions.Multiline);
    }
}
#endif
