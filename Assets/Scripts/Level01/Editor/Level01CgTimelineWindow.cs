using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Level01.EditorTools
{
    /// <summary>只编辑编排资产和明确选中的剧情触发器；预览不运行游戏、不触发解锁或存档。</summary>
    public sealed class Level01CgTimelineWindow : EditorWindow
    {
        public const string DefaultAssetPath = "Assets/Data/Level01/Level01CgTimeline.asset";
        private const string GameScenePath = "Assets/Scenes/GameScenes.unity";
        private static readonly string[] EffectLabels = { "静止画面", "左页逐格幻灯片", "右页逐格幻灯片", "镜头从上往下", "镜头从下往上", "两图渐变", "黑场文字", "揭开游戏世界" };
        [SerializeField] private Level01VisionCgSequence _sequence;
        [SerializeField] private Level01CgTimeline _timeline;
        [SerializeField] private int _selected;
        [SerializeField] private bool _settings;
        [SerializeField] private bool _related;
        [SerializeField] private bool _showAllDialogues;
        [SerializeField] private bool _previewAll;
        private SerializedObject _assetObject;
        private ReorderableList _shotList;
        private Vector2 _detailScroll;
        private Vector2 _listScroll;
        private readonly List<Level01CgLayout.Frame> _frames = new List<Level01CgLayout.Frame>();
        private readonly HashSet<int> _expandedTriggers = new HashSet<int>();
        private readonly HashSet<int> _expandedPickups = new HashSet<int>();
        private bool _playing;
        private float _previewTime;
        private double _lastTick;
        private bool IsReadOnly => EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Tools/第一关 CG 编辑器")]
        [MenuItem("Tools/渐生/第一关 CG 编辑器")]
        public static void OpenWindow()
        {
            var window = GetWindow<Level01CgTimelineWindow>("第一关 CG 编辑器");
            window.minSize = new Vector2(860f, 650f);
            window.Show();
            window.FindSequence();
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.update += TickPreview;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            _playing = false;
            _lastTick = EditorApplication.timeSinceStartup;
            RefreshAsset();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.update -= TickPreview;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        }

        private void OnSceneOpened(Scene scene, OpenSceneMode mode) { FindSequence(); Repaint(); }
        private void OnPlayModeChanged(PlayModeStateChange state) { StopPreview(); Repaint(); }
        private void OnUndoRedo() { FindSequence(); Repaint(); }

        private static T[] Loaded<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(item => item != null && !EditorUtility.IsPersistent(item) && item.gameObject.scene.IsValid() && item.gameObject.scene.isLoaded).ToArray();

        private void FindSequence()
        {
            var sequences = Loaded<Level01VisionCgSequence>();
            if (_sequence == null || !sequences.Contains(_sequence))
                _sequence = sequences.FirstOrDefault(item => item.gameObject.scene.path == GameScenePath) ?? sequences.FirstOrDefault();
            if (_sequence != null)
            {
                var field = new SerializedObject(_sequence).FindProperty("_timeline");
                if (field != null) _timeline = field.objectReferenceValue as Level01CgTimeline;
            }
            RefreshAsset();
        }

        private void RefreshAsset()
        {
            StopPreview();
            _assetObject = _timeline != null ? new SerializedObject(_timeline) : null;
            _shotList = null;
            if (_assetObject == null) return;
            var shots = _assetObject.FindProperty("_shots");
            _shotList = new ReorderableList(_assetObject, shots, true, true, false, false)
            {
                elementHeight = 66f,
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "拖动左侧把手调整实际播放顺序"),
                drawElementCallback = DrawShotRow,
                onSelectCallback = list => { _selected = list.index; StopPreview(); Repaint(); },
                onReorderCallback = list => { _selected = list.index; StopPreview(); EditorUtility.SetDirty(_timeline); }
            };
            ClampSelection();
        }

        private void ClampSelection()
        {
            int count = _timeline != null ? _timeline.Shots.Count : 0;
            _selected = count == 0 ? -1 : Mathf.Clamp(_selected, 0, count - 1);
            if (_shotList != null) _shotList.index = _selected;
        }

        private void OnGUI()
        {
            DrawBinding();
            if (IsReadOnly) EditorGUILayout.HelpBox("正在运行游戏：编辑功能已锁定。退出 Play 后再保存修改。窗口预览只读取编排资产。", MessageType.Info);
            if (_timeline == null)
            {
                EditorGUILayout.HelpBox("当前演出尚未连接编排资产。连接已有资产后，列表才会成为游戏实际读取的 CG 顺序。", MessageType.Warning);
                return;
            }
            if (_assetObject == null || _assetObject.targetObject != _timeline) RefreshAsset();
            _assetObject.Update();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * .28f, 235f, 330f))))
                {
                    _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
                    using (new EditorGUI.DisabledScope(IsReadOnly)) _shotList.DoLayoutList();
                    EditorGUILayout.EndScrollView();
                    using (new EditorGUI.DisabledScope(IsReadOnly)) DrawListActions();
                    EditorGUILayout.LabelField("启用画面合计：" + _timeline.TotalDuration.ToString("0.0") + " 秒", EditorStyles.miniLabel);
                    if (!_timeline.Validate(out string error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    DrawPreview();
                    _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
                    using (new EditorGUI.DisabledScope(IsReadOnly))
                    {
                        DrawDetails();
                        DrawSettings();
                        DrawRelatedText();
                    }
                    EditorGUILayout.EndScrollView();
                }
            }
            if (_assetObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_timeline);
                ClampSelection();
                _previewTime = Mathf.Clamp(_previewTime, 0f, CurrentShot?.Duration ?? 0f);
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(IsReadOnly))
                {
                    if (GUILayout.Button("保存 CG 编排资产", EditorStyles.toolbarButton)) SaveTimelineAsset();
                    using (new EditorGUI.DisabledScope(_sequence == null || !_sequence.gameObject.scene.isDirty))
                        if (GUILayout.Button("保存当前演出场景", EditorStyles.toolbarButton)) SaveSequenceScene();
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label(EditorUtility.IsDirty(_timeline) ? "编排尚未保存" : "编排已保存", EditorStyles.miniLabel);
                if (_sequence != null && _sequence.gameObject.scene.isDirty) GUILayout.Label("场景尚未保存", EditorStyles.miniLabel);
            }
        }

        private void DrawBinding()
        {
            EditorGUILayout.LabelField("工程：" + Path.GetFullPath(Path.Combine(Application.dataPath, "..")), EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(IsReadOnly))
                {
                    EditorGUI.BeginChangeCheck();
                    var sequence = (Level01VisionCgSequence)EditorGUILayout.ObjectField("实际演出组件", _sequence, typeof(Level01VisionCgSequence), true);
                    if (EditorGUI.EndChangeCheck())
                    {
                        if (sequence != null && (EditorUtility.IsPersistent(sequence) || !sequence.gameObject.scene.IsValid())) sequence = null;
                        _sequence = sequence;
                        _timeline = _sequence != null ? new SerializedObject(_sequence).FindProperty("_timeline")?.objectReferenceValue as Level01CgTimeline : null;
                        RefreshAsset();
                    }
                    if (GUILayout.Button("定位 GameScenes", GUILayout.Width(126f))) OpenGameScene();
                }
            }
            if (_sequence != null)
                EditorGUILayout.LabelField("场景：" + _sequence.gameObject.scene.path + "  /  " + HierarchyPath(_sequence.transform), EditorStyles.wordWrappedMiniLabel);
            else EditorGUILayout.HelpBox("尚未加载第一关演出场景。点击“定位 GameScenes”。", MessageType.Info);
            using (new EditorGUI.DisabledScope(IsReadOnly))
            {
                EditorGUI.BeginChangeCheck();
                var asset = (Level01CgTimeline)EditorGUILayout.ObjectField("CG 编排资产", _timeline, typeof(Level01CgTimeline), false);
                if (EditorGUI.EndChangeCheck())
                {
                    _timeline = asset;
                    BindAssetToSequence();
                    RefreshAsset();
                }
                if (_timeline == null)
                {
                    using (new EditorGUI.DisabledScope(_sequence == null || AssetDatabase.LoadAssetAtPath<Level01CgTimeline>(DefaultAssetPath) == null))
                        if (GUILayout.Button("连接项目已有的第一关 CG 编排"))
                        {
                            _timeline = AssetDatabase.LoadAssetAtPath<Level01CgTimeline>(DefaultAssetPath);
                            BindAssetToSequence(); RefreshAsset();
                        }
                }
            }
            if (_timeline != null) EditorGUILayout.LabelField("资产：" + AssetDatabase.GetAssetPath(_timeline), EditorStyles.wordWrappedMiniLabel);
        }

        private void BindAssetToSequence()
        {
            if (_sequence == null) return;
            var serialized = new SerializedObject(_sequence);
            var field = serialized.FindProperty("_timeline");
            if (field == null) return;
            field.objectReferenceValue = _timeline;
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(_sequence.gameObject.scene);
        }

        private void OpenGameScene()
        {
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            }
            FindSequence();
            if (_sequence != null) { Selection.activeObject = _sequence.gameObject; EditorGUIUtility.PingObject(_sequence.gameObject); }
        }

        private void DrawShotRow(Rect rect, int index, bool active, bool focused)
        {
            var item = _shotList.serializedProperty.GetArrayElementAtIndex(index);
            rect.y += 4f;
            var enabled = item.FindPropertyRelative("_enabled");
            enabled.boolValue = EditorGUI.Toggle(new Rect(rect.x, rect.y + 20f, 18f, 18f), enabled.boolValue);
            Texture2D texture = item.FindPropertyRelative("_image").objectReferenceValue as Texture2D;
            Rect thumb = new Rect(rect.x + 22f, rect.y, 70f, 54f);
            EditorGUI.DrawRect(thumb, Color.black);
            if (texture != null) GUI.DrawTexture(thumb, texture, ScaleMode.ScaleToFit);
            Rect label = new Rect(thumb.xMax + 8f, rect.y + 3f, Mathf.Max(20f, rect.xMax - thumb.xMax - 10f), 20f);
            EditorGUI.LabelField(label, (index + 1) + ". " + item.FindPropertyRelative("_name").stringValue, EditorStyles.boldLabel);
            label.y += 23f;
            int effect = item.FindPropertyRelative("_effect").enumValueIndex;
            EditorGUI.LabelField(label, EffectLabels[Mathf.Clamp(effect, 0, EffectLabels.Length - 1)] + "  " + item.FindPropertyRelative("_duration").floatValue.ToString("0.0") + "s", EditorStyles.miniLabel);
        }

        private void DrawListActions()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("添加")) AddShot(false);
                using (new EditorGUI.DisabledScope(_selected < 0))
                {
                    if (GUILayout.Button("复制")) AddShot(true);
                    if (GUILayout.Button("删除")) DeleteSelectedShot();
                }
            }
        }

        private void DeleteSelectedShot()
        {
            if (IsReadOnly || _assetObject == null || _selected < 0) return;
            var shots = _assetObject.FindProperty("_shots");
            if (_selected >= shots.arraySize) return;
            Undo.RecordObject(_timeline, "删除 CG 画面");
            shots.DeleteArrayElementAtIndex(_selected);
            _assetObject.ApplyModifiedProperties();
            RefreshAsset();
        }

        private void SaveTimelineAsset()
        {
            if (IsReadOnly || _timeline == null || _assetObject == null) return;
            _assetObject.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(_timeline);
        }

        private void SaveSequenceScene()
        {
            if (!IsReadOnly && _sequence != null && _sequence.gameObject.scene.IsValid())
                EditorSceneManager.SaveScene(_sequence.gameObject.scene);
        }

        private void AddShot(bool duplicate)
        {
            if (IsReadOnly || _assetObject == null || (duplicate && _selected < 0)) return;
            _assetObject.ApplyModifiedProperties();
            _assetObject.Update();
            var shots = _assetObject.FindProperty("_shots");
            int at = _selected >= 0 ? _selected + 1 : shots.arraySize;
            Undo.RecordObject(_timeline, duplicate ? "复制 CG 画面" : "添加 CG 画面");
            // 不依赖 Unity 插入数组时的未定义初值：复制和新增均明确填写全部字段。
            if (duplicate)
            {
                var source = _timeline.Shots[_selected];
                bool commit = shots.GetArrayElementAtIndex(_selected).FindPropertyRelative("_commitVision").boolValue;
                shots.InsertArrayElementAtIndex(at);
                var target = shots.GetArrayElementAtIndex(at);
                Set(target, "_enabled", source.Enabled); Set(target, "_name", source.Name + "（副本）");
                target.FindPropertyRelative("_effect").enumValueIndex = (int)source.Animation;
                target.FindPropertyRelative("_image").objectReferenceValue = source.Image;
                target.FindPropertyRelative("_secondaryImage").objectReferenceValue = source.SecondaryImage;
                Set(target, "_subtitle", source.Subtitle); Set(target, "_quotes", source.Quotes);
                Set(target, "_duration", source.Duration); Set(target, "_fadeIn", source.FadeIn); Set(target, "_fadeOut", source.FadeOut);
                Set(target, "_panelInterval", source.PanelInterval); Set(target, "_panelFade", source.PanelFade);
                Set(target, "_blendStart", source.BlendStart); Set(target, "_blendSeconds", source.BlendSeconds);
                Set(target, "_commitVision", commit);
                var panels = target.FindPropertyRelative("_panels");
                panels.arraySize = source.Panels?.Count ?? 0;
                for (int i = 0; i < panels.arraySize; i++) panels.GetArrayElementAtIndex(i).rectValue = source.Panels[i];
                _selected = at;
            }
            else
            {
                shots.InsertArrayElementAtIndex(at);
                var item = shots.GetArrayElementAtIndex(at);
                Set(item, "_enabled", true); Set(item, "_name", "新画面");
                item.FindPropertyRelative("_effect").enumValueIndex = 0;
                item.FindPropertyRelative("_image").objectReferenceValue = null;
                item.FindPropertyRelative("_secondaryImage").objectReferenceValue = null;
                Set(item, "_subtitle", ""); Set(item, "_quotes", true);
                Set(item, "_duration", 6f); Set(item, "_fadeIn", .4f); Set(item, "_fadeOut", .3f);
                Set(item, "_panelInterval", 1.8f); Set(item, "_panelFade", .3f);
                Set(item, "_blendStart", .7f); Set(item, "_blendSeconds", 1.8f);
                Set(item, "_commitVision", false);
                item.FindPropertyRelative("_panels").ClearArray();
                _selected = at;
            }
            _assetObject.ApplyModifiedProperties();
            RefreshAsset();
        }

        private static void Set(SerializedProperty item, string field, bool value) => item.FindPropertyRelative(field).boolValue = value;
        private static void Set(SerializedProperty item, string field, float value) => item.FindPropertyRelative(field).floatValue = value;
        private static void Set(SerializedProperty item, string field, string value) => item.FindPropertyRelative(field).stringValue = value;

        private Level01CgTimeline.Shot CurrentShot => _timeline != null && _selected >= 0 && _selected < _timeline.Shots.Count ? _timeline.Shots[_selected] : null;

        private void DrawDetails()
        {
            if (_selected < 0 || _selected >= _assetObject.FindProperty("_shots").arraySize) return;
            var item = _assetObject.FindProperty("_shots").GetArrayElementAtIndex(_selected);
            EditorGUILayout.LabelField("第 " + (_selected + 1) + " 项 · 配图与字幕", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(item.FindPropertyRelative("_name"), new GUIContent("画面名称"));
            EditorGUILayout.PropertyField(item.FindPropertyRelative("_enabled"), new GUIContent("参与实际播放"));
            var effect = item.FindPropertyRelative("_effect");
            effect.enumValueIndex = EditorGUILayout.Popup("演出效果", effect.enumValueIndex, EffectLabels);
            var animation = (Level01CgTimeline.Effect)effect.enumValueIndex;
            if (animation != Level01CgTimeline.Effect.Black && animation != Level01CgTimeline.Effect.RevealWorld)
            {
                EditorGUILayout.PropertyField(item.FindPropertyRelative("_image"), new GUIContent("原始图片"));
                if (GUILayout.Button("从文件导入图片…", GUILayout.Width(150f))) ImportImage();
            }
            if (animation == Level01CgTimeline.Effect.Crossfade)
            {
                EditorGUILayout.PropertyField(item.FindPropertyRelative("_secondaryImage"), new GUIContent("渐变后的图片"));
                PositiveField(item, "_blendStart", "开始渐变（秒）", 0f);
                PositiveField(item, "_blendSeconds", "渐变时长（秒）", .01f);
            }
            if (_timeline.TypewriterSubtitles)
            {
                string fullText = CurrentShot.Quotes ? NarrativeQuotation.Wrap(CurrentShot.Subtitle) : CurrentShot.Subtitle;
                float typingEnd = CurrentShot.FadeIn + Level01CgSubtitleReveal.CharacterCount(fullText) / _timeline.CharactersPerSecond;
                if (typingEnd > CurrentShot.Duration - CurrentShot.FadeOut)
                    EditorGUILayout.HelpBox("字幕可能在打完前淡出，请延长本画面总时长或提高打字速度。", MessageType.Warning);
            }
            EditorGUILayout.LabelField("本画面字幕（与本图同步，换行保留）");
            var subtitle = item.FindPropertyRelative("_subtitle");
            subtitle.stringValue = EditorGUILayout.TextArea(subtitle.stringValue, EditorStyles.textArea, GUILayout.MinHeight(66f));
            EditorGUILayout.PropertyField(item.FindPropertyRelative("_quotes"), new GUIContent("自动加中文双引号"));
            PositiveField(item, "_duration", "停留总时长（秒）", .1f);
            PositiveField(item, "_fadeIn", "淡入（秒）", 0f);
            PositiveField(item, "_fadeOut", "淡出（秒）", 0f);
            EditorGUILayout.PropertyField(item.FindPropertyRelative("_commitVision"), new GUIContent("进入本项时提交视觉"));
            if (animation == Level01CgTimeline.Effect.RevealWorld)
                EditorGUILayout.HelpBox("世界揭幕会提交视觉，并显露当前游戏场景。编辑器预览以棋盘代替实际世界。", MessageType.Info);
            if (animation == Level01CgTimeline.Effect.PanelsLeft || animation == Level01CgTimeline.Effect.PanelsRight)
            {
                PositiveField(item, "_panelInterval", "逐格间隔（秒）", 0f);
                PositiveField(item, "_panelFade", "每格淡入（秒）", .01f);
                EditorGUILayout.HelpBox("左页与紧随的右页会配对显示。分格坐标以原图左上角为原点，X、Y、宽、高均为 0～1。留空沿用本漫画默认切分。", MessageType.None);
                var panels = item.FindPropertyRelative("_panels");
                EditorGUILayout.PropertyField(panels, new GUIContent("自定义分格（按出现顺序）"), true);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("填入默认切分"))
                    {
                        IReadOnlyList<Rect> defaults = Level01CgLayout.DefaultPanels(animation);
                        panels.arraySize = defaults.Count;
                        for (int i = 0; i < defaults.Count; i++) panels.GetArrayElementAtIndex(i).rectValue = defaults[i];
                    }
                    if (GUILayout.Button("清空，使用默认切分")) panels.ClearArray();
                }
                float lastReveal = Mathf.Max(0, (panels.arraySize == 0 ? Level01CgLayout.DefaultPanels(animation).Count : panels.arraySize) - 1) * item.FindPropertyRelative("_panelInterval").floatValue + item.FindPropertyRelative("_panelFade").floatValue;
                if (lastReveal > item.FindPropertyRelative("_duration").floatValue)
                    EditorGUILayout.HelpBox("当前停留时长不足以显示最后一格，请延长总时长或缩短逐格间隔。", MessageType.Warning);
            }
        }

        private static void PositiveField(SerializedProperty item, string field, string label, float min)
        {
            var property = item.FindPropertyRelative(field);
            property.floatValue = Mathf.Max(min, EditorGUILayout.FloatField(label, property.floatValue));
        }

        private void DrawSettings()
        {
            _settings = EditorGUILayout.Foldout(_settings, "整段字幕与旧前奏设置", true);
            if (!_settings) return;
            EditorGUILayout.PropertyField(_assetObject.FindProperty("_contentFraction"), new GUIContent("漫画画面占比"));
            EditorGUILayout.PropertyField(_assetObject.FindProperty("_typewriterSubtitles"), new GUIContent("CG 字幕逐字出现"));
            using (new EditorGUI.DisabledScope(!_assetObject.FindProperty("_typewriterSubtitles").boolValue))
                EditorGUILayout.PropertyField(_assetObject.FindProperty("_charactersPerSecond"), new GUIContent("打字速度（字/秒）"));
            EditorGUILayout.PropertyField(_assetObject.FindProperty("_subtitleColor"), new GUIContent("字幕颜色"));
            EditorGUILayout.PropertyField(_assetObject.FindProperty("_subtitleSize"), new GUIContent("字幕字号（以 1080 高为基准）"));
            EditorGUILayout.PropertyField(_assetObject.FindProperty("_playPickupPrelude"), new GUIContent("额外播放拾取前黑场文字"));
            EditorGUILayout.PropertyField(_assetObject.FindProperty("_playVisionSymbol"), new GUIContent("CG 前绘制视觉菱形"));
            EditorGUILayout.HelpBox("CG 顺序、图片、字幕以此资产列表为准。黑场文字也应作为列表中的独立一项编辑；前奏复选框通常保持关闭。", MessageType.None);
        }

        private void DrawPreview()
        {
            var shot = CurrentShot;
            EditorGUILayout.LabelField(shot == null ? "选择左侧画面预览" : "预览：第 " + (_selected + 1) + " / " + _timeline.Shots.Count + " 项 · " + shot.Name + (shot.Enabled ? "" : "（未启用）"), EditorStyles.boldLabel);
            float width = Mathf.Max(180f, position.width - Mathf.Clamp(position.width * .28f, 235f, 330f) - 35f);
            Rect box = GUILayoutUtility.GetRect(width, Mathf.Min(width * 9f / 16f, position.height * .37f), GUILayout.ExpandWidth(true));
            float fit = Mathf.Min(box.width / 16f, box.height / 9f);
            Rect stage = new Rect(box.center.x - fit * 8f, box.center.y - fit * 4.5f, fit * 16f, fit * 9f);
            var presenter = _sequence != null ? new SerializedObject(_sequence).FindProperty("_text")?.objectReferenceValue as ScreenTextPresenter : null;
            Font previewFont = presenter != null && presenter.Label != null && presenter.Label.font != null ? presenter.Label.font.sourceFontFile : null;
            DrawPreviewStage(stage, _timeline, _selected, _previewTime, _frames, previewFont);
            if (shot == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(_playing ? "暂停预览" : "播放预览", GUILayout.Width(80f)))
                {
                    if (_playing) _playing = false;
                    else
                    {
                        if (!shot.Enabled) _selected = _timeline.NextEnabled(_selected - 1);
                        if (CurrentShot != null && _previewTime >= CurrentShot.Duration) _previewTime = 0f;
                        _playing = CurrentShot != null;
                        _lastTick = EditorApplication.timeSinceStartup;
                        if (_shotList != null) _shotList.index = _selected;
                    }
                }
                if (GUILayout.Button("重播", GUILayout.Width(48f)))
                {
                    if (_previewAll) _selected = _timeline.NextEnabled(-1);
                    _previewTime = 0f; _lastTick = EditorApplication.timeSinceStartup;
                    if (_shotList != null) _shotList.index = _selected;
                }
                _previewAll = GUILayout.Toggle(_previewAll, "连续预览全部", GUILayout.Width(115f));
                GUILayout.FlexibleSpace();
                GUILayout.Label(_previewTime.ToString("0.0") + " / " + shot.Duration.ToString("0.0") + " 秒", EditorStyles.miniLabel);
            }
            EditorGUI.BeginChangeCheck();
            float seek = EditorGUILayout.Slider("当前画面进度", _previewTime, 0f, shot.Duration);
            if (EditorGUI.EndChangeCheck()) { _previewTime = seek; _lastTick = EditorApplication.timeSinceStartup; }
            if (_previewAll)
            {
                EditorGUI.BeginChangeCheck();
                float timelineSeek = EditorGUILayout.Slider("整段进度", TimelineTime(), 0f, _timeline.TotalDuration);
                if (EditorGUI.EndChangeCheck()) SeekTimeline(timelineSeek);
            }
        }

        private float TimelineTime()
        {
            float total = 0f;
            for (int i = 0; i < _timeline.Shots.Count && i < _selected; i++)
                if (_timeline.Shots[i] != null && _timeline.Shots[i].Enabled) total += _timeline.Shots[i].Duration;
            return total + (CurrentShot != null && CurrentShot.Enabled ? _previewTime : 0f);
        }

        private void SeekTimeline(float seconds)
        {
            int index = _timeline.NextEnabled(-1);
            float remaining = Mathf.Clamp(seconds, 0f, _timeline.TotalDuration);
            while (index >= 0)
            {
                int next = _timeline.NextEnabled(index);
                if (remaining <= _timeline.Shots[index].Duration || next < 0)
                {
                    _selected = index;
                    _previewTime = Mathf.Min(remaining, _timeline.Shots[index].Duration);
                    _lastTick = EditorApplication.timeSinceStartup;
                    if (_shotList != null) _shotList.index = index;
                    Repaint(); return;
                }
                remaining -= _timeline.Shots[index].Duration;
                index = next;
            }
        }

        /// <summary>与运行时共同使用 Layout，可由编辑器验证入口绘制同一取景。</summary>
        public static void DrawPreviewStage(Rect stage, Level01CgTimeline timeline, int index, float time, List<Level01CgLayout.Frame> frames, Font font = null)
        {
            EditorGUI.DrawRect(stage, Color.black);
            if (timeline == null || index < 0 || index >= timeline.Shots.Count) return;
            var shot = timeline.Shots[index];
            if (shot == null) return;
            Color previous = GUI.color;
            if (shot.Animation == Level01CgTimeline.Effect.RevealWorld)
            {
                float reveal = Level01CgLayout.Ease(time / shot.Duration);
                for (int row = 0; row < 9; row++) for (int col = 0; col < 16; col++)
                    EditorGUI.DrawRect(new Rect(stage.x + col * stage.width / 16f, stage.y + row * stage.height / 9f, stage.width / 16f + 1f, stage.height / 9f + 1f), new Color(1f, 1f, 1f, ((row + col) % 2 == 0 ? .16f : .09f) * reveal));
                GUI.Label(new Rect(stage.x, stage.center.y - 14f, stage.width, 28f), "世界揭幕 · 游戏中显示实际场景", new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleCenter });
            }
            Level01CgLayout.Build(timeline, index, time, stage, frames);
            foreach (var frame in frames)
            {
                GUI.color = new Color(1f, 1f, 1f, frame.Alpha);
                GUI.DrawTextureWithTexCoords(frame.Destination, frame.Texture, frame.Uv, true);
            }
            GUI.color = previous;
            if (!string.IsNullOrEmpty(shot.Subtitle))
            {
                var style = new GUIStyle(EditorStyles.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    fontSize = Mathf.Max(9, Mathf.RoundToInt(timeline.SubtitleSize * stage.height / 1080f)),
                    fontStyle = FontStyle.Bold,
                    richText = true
                };
                if (font != null) style.font = font;
                Color caption = timeline.SubtitleColor;
                caption.a *= Level01CgLayout.Alpha(shot, time);
                style.normal.textColor = caption;
                Rect captionRect = shot.Animation == Level01CgTimeline.Effect.Black
                    ? new Rect(stage.x + stage.width * .12f, stage.y + stage.height * .35f, stage.width * .76f, stage.height * .3f)
                    : Level01CgLayout.CaptionRect(stage);
                string fullText = shot.Quotes ? NarrativeQuotation.Wrap(shot.Subtitle) : shot.Subtitle;
                int visible = Level01CgSubtitleReveal.VisibleCharacters(timeline, shot, time, Level01CgSubtitleReveal.CharacterCount(fullText));
                GUI.Label(captionRect, Level01CgSubtitleReveal.PreviewText(fullText, visible), style);
            }
        }

        private void ImportImage()
        {
            if (IsReadOnly || _timeline == null || _assetObject == null || _selected < 0) return;
            _assetObject.ApplyModifiedProperties();
            string source = EditorUtility.OpenFilePanelWithFilters("选择 CG 图片", "", new[] { "图片", "png,jpg,jpeg" });
            if (string.IsNullOrEmpty(source)) return;
            string extension = Path.GetExtension(source).ToLowerInvariant();
            if (extension != ".png" && extension != ".jpg" && extension != ".jpeg")
            {
                EditorUtility.DisplayDialog("图片格式", "请选择 PNG 或 JPG 图片。", "确定"); return;
            }
            try
            {
                const string folder = "Assets/Art/Level01/TimelineImported";
                EnsureFolder(folder);
                string name = new string(Path.GetFileNameWithoutExtension(source).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
                string destination = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + extension);
                string absolute = Path.Combine(Directory.GetParent(Application.dataPath).FullName, destination);
                File.Copy(source, absolute, false);
                AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(destination) is TextureImporter importer)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.mipmapEnabled = false;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.maxTextureSize = 8192;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                var image = AssetDatabase.LoadAssetAtPath<Texture2D>(destination);
                if (image == null) throw new InvalidOperationException("Unity 未能读取这张图片。");
                Undo.RecordObject(_timeline, "替换 CG 图片");
                _assetObject.Update();
                _assetObject.FindProperty("_shots").GetArrayElementAtIndex(_selected).FindPropertyRelative("_image").objectReferenceValue = image;
                _assetObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(_timeline);
                StopPreview();
            }
            catch (Exception error) { EditorUtility.DisplayDialog("导入图片失败", error.Message, "确定"); }
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private void TickPreview()
        {
            if (!_playing || _timeline == null || CurrentShot == null) return;
            double now = EditorApplication.timeSinceStartup;
            _previewTime += (float)Math.Max(0d, now - _lastTick);
            _lastTick = now;
            while (CurrentShot != null && _previewTime >= CurrentShot.Duration)
            {
                float remainder = _previewTime - CurrentShot.Duration;
                int next = _previewAll ? _timeline.NextEnabled(_selected) : -1;
                if (next < 0) { _previewTime = CurrentShot.Duration; _playing = false; break; }
                _selected = next; _previewTime = remainder;
                if (_shotList != null) _shotList.index = _selected;
            }
            Repaint();
        }

        private void StopPreview() { _playing = false; _previewTime = 0f; _lastTick = EditorApplication.timeSinceStartup; }

        private void DrawRelatedText()
        {
            _related = EditorGUILayout.Foldout(_related, "检查附近的额外文字与对话框", true);
            if (!_related || _sequence == null) return;
            EditorGUILayout.HelpBox("这里直接编辑同一场景里的真实触发器。关闭某个触发器即可移除它的对话框、文字和立绘；保存场景后生效。不会修改 NPC 会话。", MessageType.Info);
            var pickups = Loaded<SensePickup>().Where(item => item.gameObject.scene == _sequence.gameObject.scene && item.Sense == SenseKind.Vision && PickupUsesSequence(item)).ToArray();
            if (pickups.Length == 0) EditorGUILayout.HelpBox("当前场景未找到连接此 CG 的视觉拾取物。附近筛选暂无中心，可开启“显示本场景全部区域对话”。", MessageType.Warning);
            foreach (var pickup in pickups)
            {
                int id = pickup.GetInstanceID();
                bool expanded = EditorGUILayout.Foldout(_expandedPickups.Contains(id), "视觉拾取前文字 · " + HierarchyPath(pickup.transform), true);
                ToggleExpanded(_expandedPickups, id, expanded);
                if (!expanded) continue;
                var data = new SerializedObject(pickup); data.Update();
                EditorGUILayout.PropertyField(data.FindProperty("_unlockMessages"), new GUIContent("旧黑场文字（前奏开启时才播放）"), true);
                if (data.ApplyModifiedProperties()) EditorSceneManager.MarkSceneDirty(pickup.gameObject.scene);
            }
            using (new EditorGUI.DisabledScope(true))
            {
                var legacy = new SerializedObject(_sequence).FindProperty("_afterVisionMessages");
                if (legacy != null) EditorGUILayout.PropertyField(legacy, new GUIContent("旧后置旁白（连接编排时不读取）"), true);
            }
            _showAllDialogues = EditorGUILayout.ToggleLeft("显示本场景全部区域对话", _showAllDialogues);
            var triggers = Loaded<DialogueTrigger>().Where(item => item.gameObject.scene == _sequence.gameObject.scene)
                .Where(item => _showAllDialogues || pickups.Any(pickup => Vector2.Distance(pickup.transform.position, item.transform.position) <= 20f))
                .OrderBy(item => HierarchyPath(item.transform)).ToArray();
            EditorGUILayout.LabelField("区域对话触发器：" + triggers.Length + " 个" + (_showAllDialogues ? "" : "（视觉拾取物周围 20 单位）"), EditorStyles.miniLabel);
            foreach (var trigger in triggers) DrawTrigger(trigger);
        }

        private bool PickupUsesSequence(SensePickup pickup)
        {
            var flow = new SerializedObject(pickup).FindProperty("_unlockFlow")?.objectReferenceValue;
            if (flow == null) return false;
            var presentation = new SerializedObject(flow).FindProperty("_presentation")?.objectReferenceValue;
            return presentation != null && new SerializedObject(presentation).FindProperty("_visionCg")?.objectReferenceValue == _sequence;
        }

        private void DrawTrigger(DialogueTrigger trigger)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool enabled = EditorGUILayout.Toggle(trigger.enabled, GUILayout.Width(18f));
                    if (enabled != trigger.enabled)
                    {
                        Undo.RecordObject(trigger, enabled ? "启用区域对话" : "关闭区域对话");
                        trigger.enabled = enabled; EditorUtility.SetDirty(trigger);
                        EditorSceneManager.MarkSceneDirty(trigger.gameObject.scene);
                    }
                    int id = trigger.GetInstanceID();
                    bool expanded = EditorGUILayout.Foldout(_expandedTriggers.Contains(id), trigger.name + (trigger.gameObject.activeInHierarchy ? "" : "（对象未启用）"), true);
                    ToggleExpanded(_expandedTriggers, id, expanded);
                    if (GUILayout.Button("定位", GUILayout.Width(42f)))
                    {
                        Selection.activeGameObject = trigger.gameObject;
                        EditorGUIUtility.PingObject(trigger.gameObject);
                        SceneView.lastActiveSceneView?.FrameSelected();
                    }
                }
                EditorGUILayout.LabelField(HierarchyPath(trigger.transform), EditorStyles.wordWrappedMiniLabel);
                var serialized = new SerializedObject(trigger); serialized.Update();
                var lines = serialized.FindProperty("_lines");
                if (!_expandedTriggers.Contains(trigger.GetInstanceID()))
                {
                    string summary = lines.arraySize > 0 ? lines.GetArrayElementAtIndex(0).FindPropertyRelative("_text").stringValue : "（无文本）";
                    EditorGUILayout.LabelField(summary, EditorStyles.wordWrappedLabel);
                }
                else
                {
                    EditorGUILayout.PropertyField(serialized.FindProperty("_requiresVision"), new GUIContent("开启视觉后才触发"));
                    EditorGUILayout.PropertyField(lines, new GUIContent("对话内容"), true);
                }
                if (serialized.ApplyModifiedProperties()) EditorSceneManager.MarkSceneDirty(trigger.gameObject.scene);
            }
        }

        private static void ToggleExpanded(HashSet<int> expanded, int id, bool value) { if (value) expanded.Add(id); else expanded.Remove(id); }
        private static string HierarchyPath(Transform transform)
        {
            string result = transform.name;
            while (transform.parent != null) { transform = transform.parent; result = transform.name + "/" + result; }
            return result;
        }
    }
}
