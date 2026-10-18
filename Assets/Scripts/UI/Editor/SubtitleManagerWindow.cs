using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTools
{
    public sealed class SubtitleManagerWindow : EditorWindow
    {
        private static readonly string[] Categories = { "全部分类", "开场", "CG 与转场", "NPC 与对白", "感官拾取", "死亡提示", "关卡旁白与提示", "结局" };
        private static readonly string[] States = { "全部状态", "空白字幕", "对象或组件禁用" };
        private static readonly string[] ScenePaths = { "Assets/Scenes/Start Scene.unity", "Assets/Scenes/GameScenes.unity", "Assets/Scenes/EndingScene.unity" };
        [SerializeField] private string _search = "";
        [SerializeField] private int _category, _state;
        [SerializeField] private SceneSetup[] _previousScenes;
        private List<SubtitleCatalog.Entry> _entries = new List<SubtitleCatalog.Entry>();
        private SubtitleCatalog.Entry _selected;
        private SerializedObject _serialized;
        private Vector2 _listScroll, _detailScroll;
        private bool _rescan, _timingOpen;
        private string _notice = "";
        private GUIStyle _previewStyle;

        [MenuItem("Tools/渐生/字幕管理")]
        [MenuItem("Perception/字幕管理")]
        public static void Open()
        {
            var window = GetWindow<SubtitleManagerWindow>("字幕管理");
            window.minSize = new Vector2(880, 540);
            window.Show();
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += RequestScan;
            EditorApplication.hierarchyChanged += RequestScan;
            EditorApplication.playModeStateChanged += OnPlayMode;
            _rescan = true;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= RequestScan;
            EditorApplication.hierarchyChanged -= RequestScan;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            _serialized?.Dispose();
            _serialized = null;
        }

        private void OnFocus() => RequestScan();
        private void OnPlayMode(PlayModeStateChange state) => RequestScan();
        private void RequestScan() { _rescan = true; Repaint(); }

        private void Scan()
        {
            var previous = _selected;
            _entries = SubtitleCatalog.Scan();
            Select(_entries.FirstOrDefault(e => previous != null && e.Target == previous.Target && e.PropertyPath == previous.PropertyPath));
            _rescan = false;
        }

        private void Select(SubtitleCatalog.Entry entry)
        {
            _serialized?.Dispose();
            _selected = entry;
            _serialized = entry?.Target != null ? new SerializedObject(entry.Target) : null;
            _detailScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        private void OnGUI()
        {
            if (_rescan && Event.current.type == EventType.Layout) Scan();
            bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(playing))
                {
                    if (GUILayout.Button("载入游戏场景", EditorStyles.toolbarButton, GUILayout.Width(105))) LoadGameScenes();
                    using (new EditorGUI.DisabledScope(_previousScenes == null || _previousScenes.Length == 0))
                        if (GUILayout.Button("返回原场景", EditorStyles.toolbarButton, GUILayout.Width(85))) RestoreScenes();
                    if (GUILayout.Button("刷新", EditorStyles.toolbarButton, GUILayout.Width(45))) RequestScan();
                    if (GUILayout.Button("保存选中场景", EditorStyles.toolbarButton, GUILayout.Width(105))) SaveSelectedScene();
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("导出当前列表 CSV", EditorStyles.toolbarButton, GUILayout.Width(135))) Export();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("搜索", GUILayout.Width(30));
                _search = EditorGUILayout.TextField(_search, GUILayout.MinWidth(140));
                _category = EditorGUILayout.Popup(_category, Categories, GUILayout.Width(130));
                _state = EditorGUILayout.Popup(_state, States, GUILayout.Width(135));
            }
            if (playing) EditorGUILayout.HelpBox("运行中仅查看。退出 Play 后编辑，避免改动随运行结束丢失。", MessageType.Info);
            if (!string.IsNullOrEmpty(_notice)) EditorGUILayout.HelpBox(_notice, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawList();
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                using (new EditorGUI.DisabledScope(playing)) DrawDetails();
            }
            GUILayout.Label($"已索引 {_entries.Count} 组 / {_entries.Sum(e => e.LineCount)} 条文字 · 包含已载入场景与当前 Prefab Mode · 修改支持 Ctrl+Z", EditorStyles.miniLabel);
        }

        private bool Matches(SubtitleCatalog.Entry entry)
        {
            if (entry.Target == null) return false;
            if (_category > 0 && entry.Category != Categories[_category]) return false;
            if (_state == 1 && !entry.Empty) return false;
            if (_state == 2 && entry.Target.enabled && entry.Target.gameObject.activeInHierarchy) return false;
            return (_search ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .All(term => entry.SearchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void DrawList()
        {
            if (_previewStyle == null) _previewStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { clipping = TextClipping.Clip };
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Min(400, position.width * .40f))))
            {
                var visible = _entries.Where(Matches).ToList();
                GUILayout.Label($"字幕列表 · {visible.Count} 组", EditorStyles.boldLabel);
                _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
                foreach (var entry in visible)
                {
                    Rect rect = GUILayoutUtility.GetRect(10, 76, GUILayout.ExpandWidth(true));
                    if (_selected == entry) EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(.20f, .32f, .43f) : new Color(.65f, .80f, .93f));
                    GUI.Label(new Rect(rect.x + 6, rect.y + 3, rect.width - 12, 18), entry.Label + $"  [{entry.LineCount}]", EditorStyles.boldLabel);
                    GUI.Label(new Rect(rect.x + 6, rect.y + 22, rect.width - 12, 16), entry.Target.gameObject.scene.name + " / " + entry.Target.name, EditorStyles.miniLabel);
                    GUI.Label(new Rect(rect.x + 6, rect.y + 39, rect.width - 12, 34), entry.Empty ? "（留空）" : entry.Preview, _previewStyle);
                    if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
                    {
                        Select(entry);
                        Event.current.Use();
                        Repaint();
                    }
                }
                EditorGUILayout.EndScrollView();
                if (visible.Count == 0) EditorGUILayout.HelpBox("没有匹配的字幕。可清空搜索，或点击“载入游戏场景”。", MessageType.Info);
            }
        }

        private void DrawDetails()
        {
            if (_selected?.Target == null || _serialized == null)
            {
                EditorGUILayout.HelpBox("选择左侧字幕组进行编辑。\n“载入游戏场景”会追加打开标题、主关卡和结局，保留已经打开的场景及未保存修改。", MessageType.Info);
                return;
            }
            _serialized.Update();
            var root = _serialized.FindProperty(_selected.PropertyPath);
            if (root == null) { RequestScan(); return; }
            GUILayout.Label(_selected.Label, EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(_selected.Category + " · " + _selected.Target.GetType().Name, EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("定位对象", GUILayout.Width(80)))
                {
                    Selection.activeGameObject = _selected.Target.gameObject;
                    EditorGUIUtility.PingObject(_selected.Target.gameObject);
                    if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
                }
            }
            EditorGUILayout.SelectableLabel(_selected.ObjectPath, EditorStyles.wordWrappedMiniLabel, GUILayout.Height(36));
            if (!_selected.Target.gameObject.activeInHierarchy || !_selected.Target.enabled)
                EditorGUILayout.HelpBox("当前对象或组件禁用。工具仍保留其字幕，可能由开场或关卡流程启用。", MessageType.Info);
            EditorGUILayout.HelpBox(SubtitleCatalog.ContextNote(_selected), MessageType.None);
            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            EditorGUI.BeginChangeCheck();
            DrawContent(root, SubtitleCatalog.CanResize(_selected));
            bool changed = EditorGUI.EndChangeCheck();
            if (changed && _serialized.ApplyModifiedProperties())
            {
                SubtitleCatalog.MarkChanged(_selected.Target);
                SubtitleCatalog.Refresh(_selected, _serialized.FindProperty(_selected.PropertyPath));
            }
            DrawTiming();
            EditorGUILayout.EndScrollView();
            GUILayout.Label("编辑立即作用于场景；保存后写入工程。原文、换行与富文本标签均按输入保留。", EditorStyles.wordWrappedMiniLabel);
        }

        private static void DrawContent(SerializedProperty property, bool canResize)
        {
            if (property.propertyType == SerializedPropertyType.String)
            {
                string value = property.stringValue ?? "";
                float height = Mathf.Clamp(54 + value.Count(c => c == '\n') * 17, 72, 220);
                property.stringValue = EditorGUILayout.TextArea(value, EditorStyles.textArea, GUILayout.MinHeight(height));
                GUILayout.Label($"{property.stringValue.Length} 字符", EditorStyles.miniLabel);
                return;
            }
            if (property.isArray)
            {
                EditorGUILayout.LabelField("句子顺序", property.arraySize + " 条");
                int remove = -1, moveFrom = -1, moveTo = -1;
                for (int i = 0; i < property.arraySize; i++)
                {
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Label("第 " + (i + 1) + " 条", EditorStyles.boldLabel);
                            GUILayout.FlexibleSpace();
                            using (new EditorGUI.DisabledScope(!canResize))
                            {
                                using (new EditorGUI.DisabledScope(i == 0)) if (GUILayout.Button("↑", GUILayout.Width(26))) { moveFrom = i; moveTo = i - 1; }
                                using (new EditorGUI.DisabledScope(i == property.arraySize - 1)) if (GUILayout.Button("↓", GUILayout.Width(26))) { moveFrom = i; moveTo = i + 1; }
                                if (GUILayout.Button("删除", GUILayout.Width(42))) remove = i;
                            }
                        }
                        DrawContent(property.GetArrayElementAtIndex(i), false);
                    }
                }
                if (remove >= 0) { property.DeleteArrayElementAtIndex(remove); GUI.changed = true; }
                if (moveFrom >= 0) { property.MoveArrayElement(moveFrom, moveTo); GUI.changed = true; }
                if (canResize && GUILayout.Button("＋ 添加一句"))
                {
                    property.InsertArrayElementAtIndex(property.arraySize);
                    foreach (var text in SubtitleCatalog.TextLeaves(property.GetArrayElementAtIndex(property.arraySize - 1))) text.stringValue = "";
                    GUI.changed = true;
                }
                if (!canResize) EditorGUILayout.HelpBox("此列表与阶段或演出绑定，只修改文字，保持原有数量和顺序。", MessageType.None);
                return;
            }
            // 保留对白的说话人配置；立绘、视频、感官枚举等不由文字工具重写。
            var speaker = property.FindPropertyRelative("_speaker");
            if (speaker != null) EditorGUILayout.PropertyField(speaker, new GUIContent("说话人"));
            var sense = property.FindPropertyRelative("Sense");
            if (sense != null) using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(sense, new GUIContent("感官"));
            foreach (var text in SubtitleCatalog.TextLeaves(property)) DrawContent(text, false);
        }

        private void DrawTiming()
        {
            _timingOpen = EditorGUILayout.Foldout(_timingOpen, "字幕速度与停留（关联组件）", true);
            if (!_timingOpen) return;
            var targets = new HashSet<MonoBehaviour> { _selected.Target };
            foreach (string reference in new[] { "_presenter", "_text", "_afterVisionText", "_lyrics" })
            {
                var p = _serialized.FindProperty(reference);
                if (p != null && p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue is MonoBehaviour linked && linked.GetType().Name == "ScreenTextPresenter") targets.Add(linked);
            }
            bool any = false;
            foreach (var target in targets)
            using (var timing = new SerializedObject(target))
            {
                bool heading = false;
                var names = new[] { "_charactersPerSecond", "_holdSeconds", "_fadeSeconds", "_messageGapSeconds", "_gapSeconds" };
                var labels = new[] { "每秒字数", "整句停留 / 秒", "淡出 / 秒", "句间间隔 / 秒", "句间间隔 / 秒" };
                for (int i = 0; i < names.Length; i++)
                {
                    var property = timing.FindProperty(names[i]);
                    if (property == null || property.propertyType != SerializedPropertyType.Float) continue;
                    if (!heading) { EditorGUILayout.LabelField(target.name + " · " + target.GetType().Name, EditorStyles.miniBoldLabel); heading = true; }
                    any = true;
                    float value = EditorGUILayout.FloatField(labels[i], property.floatValue);
                    if (value != property.floatValue) property.floatValue = Mathf.Max(i == 0 ? 1f : 0f, value);
                }
                if (timing.ApplyModifiedProperties()) SubtitleCatalog.MarkChanged(target);
            }
            if (!any) EditorGUILayout.HelpBox("本组没有直接关联的播放参数。NPC 的打字速度位于场景的 NpcDialogueView。", MessageType.None);
            else EditorGUILayout.HelpBox("共用 Presenter 会影响使用它的其他字幕；CG 中由代码临时配置的速度仍以原演出为准。", MessageType.None);
        }

        public static void LoadGameScenesAdditively()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("运行时不能载入编辑场景。");
            Scene active = SceneManager.GetActiveScene();
            foreach (string path in ScenePaths)
            {
                if (!File.Exists(path)) continue;
                Scene scene = SceneManager.GetSceneByPath(path);
                if (!scene.IsValid() || !scene.isLoaded) EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }
            if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
        }

        private void LoadGameScenes()
        {
            if (_previousScenes == null || _previousScenes.Length == 0) _previousScenes = EditorSceneManager.GetSceneManagerSetup();
            LoadGameScenesAdditively();
            _notice = "游戏场景已追加打开。编辑结束可点击“返回原场景”，再进入 Play 试玩。";
            RequestScan();
        }

        private void RestoreScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.RestoreSceneManagerSetup(_previousScenes);
            _previousScenes = null;
            _notice = "已恢复载入字幕前的场景列表。";
            RequestScan();
        }

        private void SaveSelectedScene()
        {
            if (_selected?.Target == null) { _notice = "先选择一组字幕。"; return; }
            Scene scene = _selected.Target.gameObject.scene;
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.scene == scene)
            {
                _notice = "当前为 Prefab Mode，请使用 Unity 的预制体保存按钮 / Ctrl+S 保存。";
                return;
            }
            string backup = SubtitleCatalog.BackupScene(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            _notice = saved ? "已保存 " + scene.name + "（包括该场景内其他未保存修改）。" + (backup != null ? " 保存前磁盘副本位于 Logs/SubtitleManager/Backups。" : "") : "未保存场景。";
        }

        private void Export()
        {
            string path = EditorUtility.SaveFilePanel("导出当前筛选结果（供审阅，不回写工程）", "", "渐生字幕.csv", "csv");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, SubtitleCatalog.ExportCsv(_entries.Where(Matches)), new UTF8Encoding(true));
            _notice = "已导出当前筛选结果：" + path;
        }
    }
}
