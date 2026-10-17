using System;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace Perception.Ending.Editor
{
    /// <summary>一次性创建独立结局场景；已有 EndingScene 时不覆盖用户布局。</summary>
    public static class EndingSceneSetup
    {
        public const string ScenePath = "Assets/Scenes/EndingScene.unity";
        private static readonly Color Gold = new Color(.86f,.82f,.61f,1f);
        private static TMP_FontAsset _font;
        private static Material _lineMaterial;
        private static Color _background;
        internal static void Set(Object target, string field, Object value)
        { var data = new SerializedObject(target); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        internal static void Number(Object target, string field, float value)
        { var data = new SerializedObject(target); data.FindProperty(field).floatValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static void Bool(Object target, string field, bool value)
        { var data = new SerializedObject(target); data.FindProperty(field).boolValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        private static T Read<T>(Object target, string field) where T : Object => new SerializedObject(target).FindProperty(field).objectReferenceValue as T;
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static GameObject Node(string name, Transform parent = null)
        { var go = new GameObject(name); if (parent != null) go.transform.SetParent(parent, false); return go; }

        [MenuItem("Perception/结局/创建场景与接入入口")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var game = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            if (!game.IsValid() || !game.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            var sourcePlayer = All<PlayerController>(game).Single();
            var originalSymbols = All<SenseUnlockPresentation>(game).Single();
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-Regular SDF.asset");
            _lineMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            var background = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningBackground.mat");
            _background = background.GetColor("_Color");
            Directory.CreateDirectory("Logs/Ending");
            if (!File.Exists("Logs/Ending/before-game.unity")) File.Copy(game.path, "Logs/Ending/before-game.unity");
            if (!File.Exists(ScenePath)) BuildScene(sourcePlayer, originalSymbols, background);
            SceneManager.SetActiveScene(game);
            InstallEntrance(game, sourcePlayer);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            else scenes.First(s => s.path == ScenePath).enabled = true;
            EditorBuildSettings.scenes = scenes.ToArray();
            EditorSceneManager.SaveScene(game);
            AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/Ending/setup.txt", "ENDING_SETUP_PASS\n" + ScenePath + "\n入口=" + PathOf(All<EndingEntrance>(game).Single().transform));
            Debug.Log("ENDING_SETUP_PASS");
        }

        private static void BuildScene(PlayerController sourcePlayer, SenseUnlockPresentation originalSymbols, Material background)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var systems = Node("00_Flow 结局流程"); var battle = systems.AddComponent<EndingBattle>();
            var player = Node("10_Player 菱形玩家"); player.transform.localScale = sourcePlayer.transform.lossyScale;
            var body = player.AddComponent<Rigidbody2D>(); EditorUtility.CopySerialized(sourcePlayer.GetComponent<Rigidbody2D>(), body);
            var collider = player.AddComponent<CircleCollider2D>(); EditorUtility.CopySerialized(sourcePlayer.GetComponent<CircleCollider2D>(), collider);
            var input = player.AddComponent<PlayerInputReader>(); EditorUtility.CopySerialized(sourcePlayer.GetComponent<PlayerInputReader>(), input);
            var motor = player.AddComponent<ActorMotor2D>(); Number(motor, "_moveSpeed", sourcePlayer.GetComponent<ActorMotor2D>().MoveSpeed);
            var senses = player.AddComponent<SenseController>();
            var controller = player.AddComponent<PlayerController>(); Bool(controller, "_allowSenseSwitching", false);
            Set(controller, "_input", input); Set(controller, "_motor", motor); Set(controller, "_senses", senses);
            var health = player.AddComponent<Health>(); var hd = new SerializedObject(health); hd.FindProperty("_maxHealth").intValue = 5; hd.FindProperty("_regenerationEnabled").boolValue = true; hd.ApplyModifiedPropertiesWithoutUndo();
            player.AddComponent<PlayerHealthPresenter>();
            var diamond = player.AddComponent<DiamondVisual>(); EditorUtility.CopySerialized(sourcePlayer.GetComponent<DiamondVisual>(), diamond);
            var dd = new SerializedObject(diamond); dd.FindProperty("_color").colorValue = new Color(.24f,.68f,1f,1f); dd.ApplyModifiedPropertiesWithoutUndo();
            float diameter = collider.radius * 2f * Mathf.Max(player.transform.lossyScale.x, player.transform.lossyScale.y);
            var cameraObject = Node("20_Camera 镜头"); var camera = cameraObject.AddComponent<Camera>(); cameraObject.tag = "MainCamera";
            camera.orthographic = true; camera.orthographicSize = diameter * 8f; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = _background; camera.nearClipPlane = .1f; camera.farClipPlane = 100f;
            camera.transform.position = new Vector3(0, 0, -10); cameraObject.AddComponent<AudioListener>();
            var course = Node("30_Arena 固定生存场地");
            ConfigureArena(battle, course.transform, diameter);
            var barrageRoot = Node("40_Barrage 四感官弹幕"); var barrage = barrageRoot.AddComponent<EndingBarrage>();
            Set(barrage, "_battle", battle);
            var warning = barrageRoot.AddComponent<AudioSource>(); warning.playOnAwake = false; warning.spatialBlend = 0f;
            Set(barrage, "_warningAudio", warning);
            var patternData = new SerializedObject(barrage);
            patternData.FindProperty("_patterns").GetArrayElementAtIndex(1).FindPropertyRelative("WarningClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Imported/Sfx/BULLET_PREVIEW_TICK.wav");
            patternData.ApplyModifiedPropertiesWithoutUndo();
            Directory.CreateDirectory("Assets/Prefabs/Ending"); AssetDatabase.Refresh();
            const string prefabPath = "Assets/Prefabs/Ending/EndingProjectile.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                var template = Node("EndingProjectile"); var renderer = template.AddComponent<LineRenderer>();
                renderer.sharedMaterial = _lineMaterial; renderer.useWorldSpace = false; renderer.positionCount = 0;
                template.AddComponent<EndingProjectile>();
                prefab = PrefabUtility.SaveAsPrefabAsset(template, prefabPath); Object.DestroyImmediate(template);
            }
            Set(barrage, "_projectilePrefab", prefab.GetComponent<EndingProjectile>());
            var ui = BuildUi(battle); var view = ui.GetComponent<EndingView>();
            var symbolRoot = Node("60_Symbols 放弃符号倒放"); var presentation = symbolRoot.AddComponent<SenseUnlockPresentation>();
            EditorUtility.CopySerialized(originalSymbols, presentation);
            var pd = new SerializedObject(presentation);
            foreach (string field in new[] { "_textPresenter", "_hearing", "_smell", "_playerVisual" }) pd.FindProperty(field).objectReferenceValue = null;
            pd.FindProperty("_gameplayCanvases").arraySize = 0; pd.FindProperty("_gameplayOverlays").arraySize = 0;
            pd.FindProperty("_viewCamera").objectReferenceValue = camera;
            pd.FindProperty("_started").FindPropertyRelative("m_PersistentCalls.m_Calls").arraySize = 0;
            pd.FindProperty("_completed").FindPropertyRelative("m_PersistentCalls.m_Calls").arraySize = 0;
            var original = new SerializedObject(originalSymbols).FindProperty("_symbols");
            var array = pd.FindProperty("_symbols"); array.arraySize = original.arraySize;
            for (int i = 0; i < original.arraySize; i++)
            {
                var source = (SymbolStrokeReveal)original.GetArrayElementAtIndex(i).objectReferenceValue;
                var copy = Object.Instantiate(source, symbolRoot.transform); copy.name = source.name; copy.gameObject.SetActive(true);
                array.GetArrayElementAtIndex(i).objectReferenceValue = copy;
            }
            pd.ApplyModifiedPropertiesWithoutUndo();
            Set(battle, "_player", controller); Set(battle, "_camera", camera); Set(battle, "_barrage", barrage);
            Set(battle, "_view", view); Set(battle, "_symbols", presentation); Set(battle, "_openingBackground", background);
            ConfigureProjectileMaterial(prefab);
            EditorSceneManager.SaveScene(scene, ScenePath); EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("Perception/结局/更新为三阶段固定场地")]
        public static void UpgradeFixedArena()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            if (scene.isDirty)
            {
                // 在当前内存场景上更新，保留尚未保存的布局；另存快照便于比较，不重新载入旧磁盘版本。
                Directory.CreateDirectory("Logs/Ending");
                if (!EditorSceneManager.SaveScene(scene,"Logs/Ending/before-fixed-arena-unsaved.unity",true))
                    throw new InvalidOperationException("无法备份当前未保存场景，未执行更新。");
            }
            _lineMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            var battle = All<EndingBattle>(scene).Single();
            var player = Read<PlayerController>(battle,"_player");
            var diamond = player.GetComponent<DiamondVisual>();
            if (diamond != null)
            {
                var appearance = new SerializedObject(diamond);
                appearance.FindProperty("_color").colorValue = new Color(.24f,.68f,1f,1f);
                appearance.FindProperty("_width").floatValue = .035f;
                appearance.ApplyModifiedPropertiesWithoutUndo();
            }
            float diameter = player.GetComponent<CircleCollider2D>().radius * 2f * Mathf.Max(player.transform.lossyScale.x, player.transform.lossyScale.y);
            var course = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "30_Course 四段通路" || g.name == "30_Arena 固定生存场地");
            if (course == null) { course = Node("30_Arena 固定生存场地"); SceneManager.MoveGameObjectToScene(course,scene); }
            course.name = "30_Arena 固定生存场地";
            // 只移除旧生成器留下的阶段标记；用户添加的其他子物体与引用保持原样。
            foreach (Transform child in course.transform.Cast<Transform>().ToArray())
                if (Enumerable.Range(1,4).Any(i => child.name == "Stage " + i + " 起点" || child.name == "Stage " + i + " 分界"))
                    Object.DestroyImmediate(child.gameObject);
            var oldLower = course.transform.Find("Checkpoint Boundary 当前段下边界");
            if (oldLower != null) oldLower.name = "Bottom Boundary 下边界";
            ConfigureArena(battle,course.transform,diameter);
            var data = new SerializedObject(battle);
            data.FindProperty("_widthDiameters").floatValue = 26f; data.FindProperty("_heightDiameters").floatValue = 16f;
            var seconds = data.FindProperty("_segmentSeconds"); seconds.arraySize = 3;
            for (int i = 0; i < 3; i++) seconds.GetArrayElementAtIndex(i).floatValue = 60f;
            data.ApplyModifiedPropertiesWithoutUndo();
            var camera = Read<Camera>(battle,"_camera"); camera.transform.position = new Vector3(0,0,-10);
            camera.orthographicSize = diameter * 10f;
            var barrage = All<EndingBarrage>(scene).Single();
            data = new SerializedObject(barrage);
            var patterns = data.FindProperty("_patterns");
            float[,] values = { {1.25f,.60f,.42f,.68f,.72f}, {5.4f,.72f,.42f,.68f,.9f}, {1.2f,.5f,.42f,.64f,1.05f}, {.1f,0f,.42f,.78f,.85f} };
            string[] names = { "Interval","SpeedRatio","DiameterRatio","HitRatio","WarningSeconds" };
            for (int i = 0; i < Mathf.Min(4,patterns.arraySize); i++)
                for (int j = 0; j < names.Length; j++) patterns.GetArrayElementAtIndex(i).FindPropertyRelative(names[j]).floatValue = values[i,j];
            data.FindProperty("_maxProjectiles").intValue = 480; data.FindProperty("_maxSmell").intValue = 160;
            data.FindProperty("_smellHistorySeconds").floatValue = 2f; data.FindProperty("_smellDangerSeconds").floatValue = 3.4f;
            data.FindProperty("_hearingBeatGap").floatValue = .72f; data.FindProperty("_variation").floatValue = .04f;
            data.ApplyModifiedPropertiesWithoutUndo();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ending/EndingProjectile.prefab");
            ConfigureProjectileMaterial(prefab);
            var view = All<EndingView>(scene).Single();
            ReplaceDefault(view,"_introduction","每一种感知，都让世界与你产生联系。\n向上前进。失败后，你可以选择放弃一种感官。","每一种感知，都让世界与你产生联系。\n在这里坚持三个阶段，每阶段60秒。\n失败后，你可以选择继续，或放弃一种感官。");
            ReplaceDefault(view,"_deathDescription","保留感官，继续前进；或放弃一种感官，减少一种危险。","保留感官，重试当前阶段；或放弃一种感官，减少一种危险。");
            ReplaceDefault(view,"_pauseDescription","重试返回本段起点，保留已经做出的选择。","重试会清零当前阶段的计时，保留已完成阶段与已经做出的选择。");
            ReplaceDefault(view,"_emptyWalk","已经没有什么能够伤害你。\n向前走吧。","已经没有什么能够伤害你。");
            ReplaceDefault(view,"_retryLabel","重试本段","重试当前阶段");
            ReplaceDefault(view,"_hudFormat","生命 {生命}/{上限}    第 {阶段} 段    {感官}","生命 {生命}/{上限}    阶段 {阶段}/{总阶段} · 剩余 {剩余}秒    {感官}");
            data = new SerializedObject(view);
            var messages = data.FindProperty("_stageMessages");
            if (messages.arraySize == 4 && messages.GetArrayElementAtIndex(0).stringValue == "向上前进，认识四种感知。")
            {
                messages.arraySize = 3;
                string[] texts = { "光会转向，声音会回响。", "走过的路，也留下了你的气息。", "带着全部的感受，坚持下去。" };
                for (int i = 0; i < 3; i++) messages.GetArrayElementAtIndex(i).stringValue = texts[i];
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            if (opened) EditorSceneManager.CloseScene(scene,true);
            Debug.Log("ENDING_FIXED_ARENA_PASS：3×60秒，场地26×16玩家直径；保留原UI/CG/入口引用。");
        }

        private static void ReplaceDefault(Object target,string field,string before,string after)
        {
            var data = new SerializedObject(target); var value = data.FindProperty(field);
            if (value.stringValue != before) return;
            value.stringValue = after; data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureProjectileMaterial(GameObject prefab)
        {
            if (prefab == null) return;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Ending/EndingSenseParticle.mat");
            if (material != null) Set(prefab.GetComponent<EndingProjectile>(),"_particleMaterial",material);
            AssetDatabase.SaveAssetIfDirty(prefab);
        }

        private static void ConfigureArena(EndingBattle battle,Transform course,float d)
        {
            float w = d*13f, h = d*8f;
            string[] names = { "Left Boundary 左边界", "Right Boundary 右边界", "Bottom Boundary 下边界", "Top Boundary 上边界" };
            var positions = new[] { new Vector2(-w-d*.5f,0),new Vector2(w+d*.5f,0),new Vector2(0,-h-d*.5f),new Vector2(0,h+d*.5f) };
            var sizes = new[] { new Vector2(d,2*h+2*d),new Vector2(d,2*h+2*d),new Vector2(2*w,d),new Vector2(2*w,d) };
            var starts = new[] { new Vector3(-w,-h),new Vector3(w,-h),new Vector3(-w,-h),new Vector3(-w,h) };
            var ends = new[] { new Vector3(-w,h),new Vector3(w,h),new Vector3(w,-h),new Vector3(w,h) };
            string[] guides = { "Left Guide", "Right Guide", "Bottom Guide", "Top Guide" };
            var data = new SerializedObject(battle); var bounds = data.FindProperty("_boundaries"); var lines = data.FindProperty("_worldLines");
            bounds.arraySize = lines.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var wall = course.Find(names[i]);
                if (wall == null) wall = Wall(names[i],course,positions[i],sizes[i]).transform;
                wall.position = positions[i]; var box = wall.GetComponent<BoxCollider2D>(); box.size = sizes[i];
                bounds.GetArrayElementAtIndex(i).objectReferenceValue = box;
                var guide = course.Find(guides[i]);
                var line = guide != null ? guide.GetComponent<LineRenderer>() : Line(guides[i],course,starts[i],ends[i],d*.04f);
                line.useWorldSpace = true; line.positionCount = 2; line.SetPosition(0,starts[i]); line.SetPosition(1,ends[i]);
                lines.GetArrayElementAtIndex(i).objectReferenceValue = line;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BuildUi(EndingBattle battle)
        {
            var canvas = Canvas("50_UI 结局界面", 100); var view = canvas.gameObject.AddComponent<EndingView>(); Set(view, "_battle", battle);
            var curtain = Rect("Curtain 开场同色底幕", canvas.transform, Vector2.zero, Vector2.zero); Stretch(curtain);
            curtain.gameObject.AddComponent<Image>().color = _background; curtain.GetComponent<Image>().raycastTarget = false;
            var group = curtain.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0; group.blocksRaycasts = false; Set(view,"_curtain",group);
            var videoRect = Rect("CG 空资源显示区", canvas.transform, Vector2.zero, new Vector2(1920,1080));
            var image = videoRect.gameObject.AddComponent<RawImage>(); image.raycastTarget = false; image.color = Color.white;
            var fitter = videoRect.gameObject.AddComponent<AspectRatioFitter>(); fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fitter.aspectRatio = 16f/9f;
            var video = canvas.gameObject.AddComponent<VideoPlayer>(); video.renderMode = VideoRenderMode.RenderTexture; video.playOnAwake = false;
            var audio = canvas.gameObject.AddComponent<AudioSource>(); audio.playOnAwake = false;
            Set(view,"_videoImage",image); Set(view,"_video",video); Set(view,"_videoAudio",audio);
            var text = Text("Narration 可配置打字机",canvas.transform,new Vector2(0,100),new Vector2(1450,380),30);
            var presenter = text.gameObject.AddComponent<ScreenTextPresenter>(); Set(presenter,"_label",text); Set(view,"_text",presenter);
            var hud = Text("HUD 生命与感官",canvas.transform,new Vector2(0,-40),new Vector2(1350,60),23); hud.rectTransform.anchorMin = hud.rectTransform.anchorMax = new Vector2(.5f,1);
            Set(view,"_hud",hud);
            var pause = Button("Pause 暂停",canvas.transform); var pr = (RectTransform)pause.transform;
            pr.anchorMin = pr.anchorMax = new Vector2(1,1); pr.anchoredPosition = new Vector2(-90,-40); pr.sizeDelta = new Vector2(140,50); Set(view,"_pause",pause);
            var menu = Rect("Menu 死亡选择与暂停",canvas.transform,Vector2.zero,Vector2.zero); Stretch(menu);
            menu.gameObject.AddComponent<Image>().color = new Color(_background.r,_background.g,_background.b,.95f); Set(view,"_menu",menu.gameObject);
            Set(view,"_heading",Text("Heading",menu,new Vector2(0,260),new Vector2(1350,90),36));
            Set(view,"_description",Text("Description",menu,new Vector2(0,150),new Vector2(1300,110),25));
            var buttonList = Rect("Buttons 原生UGUI",menu,new Vector2(0,-105),new Vector2(630,390));
            var layout = buttonList.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing = 12; layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            foreach (string field in new[] { "_continue","_abandon","_resume","_retry" }) Set(view,field,Button(field,buttonList));
            var data = new SerializedObject(view); var buttons = data.FindProperty("_senseButtons"); buttons.arraySize = 4;
            foreach (int i in Enumerable.Range(0,4)) buttons.GetArrayElementAtIndex(i).objectReferenceValue = Button(new[] {"视觉","听觉","触觉","嗅觉"}[i],buttonList);
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (string field in new[] {"_confirm","_back","_title"}) Set(view,field,Button(field,buttonList));
            var events = Node("UI EventSystem"); events.AddComponent<EventSystem>(); events.AddComponent<StandaloneInputModule>();
            return canvas.gameObject;
        }

        private static void InstallEntrance(Scene game, PlayerController player)
        {
            if (All<EndingEntrance>(game).Length > 0) return;
            var charge = All<DualPlateCharge>(game).Single(); var door = Read<Door>(charge,"_door");
            var root = Node("L05_EndingEntrance 结局入口",charge.transform.parent);
            root.transform.position = door.transform.position + Vector3.up * 2f;
            var trigger = root.AddComponent<BoxCollider2D>(); trigger.isTrigger = true; trigger.size = new Vector2(2.4f,.65f);
            var entrance = root.AddComponent<EndingEntrance>();
            var checkpoint = Node("Checkpoint 结局前检查点",root.transform); checkpoint.transform.localPosition = Vector3.down * 1f;
            var identity = checkpoint.AddComponent<SaveIdentity>(); var id = new SerializedObject(identity); id.FindProperty("_id").stringValue = Guid.NewGuid().ToString("N"); id.ApplyModifiedPropertiesWithoutUndo();
            Set(entrance,"_checkpoint",checkpoint.transform); Set(entrance,"_save",All<GameSaveController>(game).Single());
            var hints = All<DeathTextRelay>(game).First(); Set(entrance,"_hints",Read<ScreenTextPresenter>(hints,"_presenter"));
            var fadeCanvas = Canvas("Entrance Fade 结局入口淡出",500); fadeCanvas.transform.SetParent(root.transform,false);
            var fadeRect = Rect("Fade",fadeCanvas.transform,Vector2.zero,Vector2.zero); Stretch(fadeRect);
            fadeRect.gameObject.AddComponent<Image>().color = _background;
            var group = fadeRect.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0; group.blocksRaycasts = false; Set(entrance,"_fade",group);
            var mark = Line("Entrance Gold 入口标记",root.transform,new Vector3(-1.05f,0,0),new Vector3(1.05f,0,0),.025f);
            var worldGroup = All<WorldVisualGroup>(game).First();
            var wg = new SerializedObject(worldGroup); var renders = wg.FindProperty("_renderers");
            if (renders != null) { int i = renders.arraySize++; renders.GetArrayElementAtIndex(i).objectReferenceValue = mark; wg.ApplyModifiedPropertiesWithoutUndo(); }
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(game);
        }
        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent)+"/"+t.name;
        private static GameObject Wall(string name,Transform parent,Vector2 position,Vector2 size)
        { var g = Node(name,parent); g.transform.position = position; g.AddComponent<BoxCollider2D>().size = size; return g; }
        private static LineRenderer Line(string name,Transform parent,Vector3 a,Vector3 b,float width)
        {
            var line = Node(name,parent).AddComponent<LineRenderer>(); line.sharedMaterial = _lineMaterial; line.useWorldSpace = false;
            line.positionCount = 2; line.SetPosition(0,a); line.SetPosition(1,b); line.widthMultiplier = width;
            var color = Gold; color.a = .3f; line.startColor = line.endColor = color; return line;
        }
        private static Canvas Canvas(string name,int order)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920,1080); scaler.matchWidthOrHeight = .5f;
            return canvas;
        }
        private static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
        {
            var rt = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>(); rt.SetParent(parent,false);
            rt.anchorMin = rt.anchorMax = new Vector2(.5f,.5f); rt.anchoredPosition = position; rt.sizeDelta = size; return rt;
        }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static TMP_Text Text(string name,Transform parent,Vector2 position,Vector2 size,float fontSize)
        {
            var text = Rect(name,parent,position,size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font; text.fontSize = fontSize; text.color = Gold; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false; text.text = ""; return text;
        }
        private static Button Button(string name,Transform parent)
        {
            var r = Rect(name,parent,Vector2.zero,new Vector2(600,54)); var image = r.gameObject.AddComponent<Image>();
            image.color = new Color(.18f,.21f,.21f,1f); var button = r.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1.4f,1.3f,1.1f); colors.pressedColor = new Color(.7f,.65f,.5f); button.colors = colors;
            var layout = r.gameObject.AddComponent<LayoutElement>(); layout.preferredHeight = 54;
            var label = Text("Label",r,Vector2.zero,Vector2.zero,25); Stretch(label.rectTransform); label.text = name;
            return button;
        }
    }
}
