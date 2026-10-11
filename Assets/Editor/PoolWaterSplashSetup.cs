using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>池塘踩水效果的接线、真实物理验证及临时试玩；不改正式开场和出生配置。</summary>
    [InitializeOnLoad]
    public static class PoolWaterSplashSetup
    {
        private const string ScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string ArtPath = "World/Room Grid/Poolcore Level 01";
        private const string WaterPath = ArtPath + "/02 Shallow Water - Visual Only";
        private const string SplashAtlasPath = "Assets/Art/PoolcoreLevel01/WaterSplashes/WaterTileSplash.png";
        private static readonly string[] CropNames =
        {
            "RippleShort", "RippleMedium", "RippleLong", "DropShort", "RippleMediumB", "RippleLongB"
        };
        // 裁片位置使用 Unity 的左下角像素坐标；仅切新图集，原池塘瓦片不重新导入。
        private static readonly Rect[] CropRects =
        {
            new Rect(4, 217, 87, 35), new Rect(96, 217, 192, 35),
            new Rect(4, 172, 392, 36), new Rect(300, 216, 73, 36),
            new Rect(4, 126, 181, 36), new Rect(4, 80, 319, 35)
        };
        private const string Prefix = "Perception.PoolWaterSplashSetup.";
        private static string OutputPath => SessionState.GetString(Prefix + "OutputPath",
            Path.GetFullPath(Path.Combine(Application.dataPath, "../PoolcorePreviewEvidence/WaterSplashes")));
        private static string RequestPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../.PoolWaterSplashRequest.json"));
        private static double _nextPoll;
        private static PlayerController _player;
        private static ActorMotor2D _motor;
        private static PlayerWaterSplash _splash;
        private static Rigidbody2D _body;
        private static Tilemap _water;
        private static Tilemap _floor;
        private static Tilemap _walls;
        private static int _sampleCount;
        private static int _maximumActive;
        private static int _frameIndex;
        private static double _nextCapture;
        private static Vector2 _startPosition;
        private static float _maximumTravel;

        [Serializable]
        private sealed class Job
        {
            public string action;
            public string outputPath;
        }

        [Serializable]
        private sealed class SavedState
        {
            public Vector3 PlayerPosition;
            public Quaternion PlayerRotation;
            public Vector3 PlayerScale;
            public Vector3 CameraPosition;
            public Quaternion CameraRotation;
            public float CameraSize;
            public int InitialUnlocked;
            public int InitialEnabled;
            public bool SkipOpening;
            public bool RunInBackground;
            public Vector3 WetStart;
            public Vector3 WetEnd;
            public Vector3 DryStart;
            public Vector3 DryEnd;
        }

        static PoolWaterSplashSetup()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("Perception/池塘踩水/接线并保存")]
        public static void Setup() => Begin("setup");

        [MenuItem("Perception/池塘踩水/验证并试玩")]
        public static void ValidateAndPreview() => Begin("setup-test-preview");

        [MenuItem("Perception/池塘踩水/临时试玩（跳开场）")]
        public static void Preview() => Begin("preview");

        [MenuItem("Perception/池塘踩水/刷新裁片资源")]
        public static void Refresh() => AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        private static void Begin(string action)
        {
            if (SessionState.GetBool(Prefix + "Pending", false))
                throw new InvalidOperationException("池塘踩水作业已在进行中。");
            if (action != "setup" && action != "setup-test-preview" && action != "preview")
                throw new InvalidOperationException("未知的池塘踩水作业：" + action);
            Directory.CreateDirectory(OutputPath);
            File.Delete(Path.Combine(OutputPath, "Validation_ERROR.txt"));
            File.Delete(Path.Combine(OutputPath, "Validation_PASS.txt"));
            File.WriteAllText(Path.Combine(OutputPath, "progress.txt"), "收到作业：" + action + "\n");
            File.WriteAllText(Path.Combine(OutputPath, "checks.txt"), string.Empty);
            SessionState.SetString(Prefix + "Action", action);
            SessionState.SetString(Prefix + "Error", string.Empty);
            SessionState.SetBool(Prefix + "Focused", false);
            SessionState.SetBool(Prefix + "Pending", true);
            SessionState.SetFloat(Prefix + "Started", (float)EditorApplication.timeSinceStartup);
            SetStage(10);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }

        private static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!SessionState.GetBool(Prefix + "Pending", false))
            {
                if (EditorApplication.timeSinceStartup < _nextPoll) return;
                _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
                if (!File.Exists(RequestPath)) return;
                try
                {
                    string request = File.ReadAllText(RequestPath);
                    File.Delete(RequestPath);
                    var job = JsonUtility.FromJson<Job>(request);
                    if (job != null && !string.IsNullOrEmpty(job.outputPath))
                        SessionState.SetString(Prefix + "OutputPath", Path.GetFullPath(job.outputPath));
                    // 刷新只触发新资源和新 DLL 导入，后续作业由新域重新读取，避免旧 DLL 先接线。
                    if (job != null && job.action == "reload")
                    {
                        Refresh();
                        return;
                    }
                    Begin(job == null ? string.Empty : job.action);
                }
                catch (Exception exception) { Fail(exception); }
                return;
            }

            try
            {
                var error = SessionState.GetString(Prefix + "Error", string.Empty);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException("验证期间 Console 出错：\n" + error);
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefix + "Started", 0f) > 150d)
                    throw new TimeoutException("池塘踩水验证超时，阶段 " + Stage);
                if (Stage == 10)
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    WireAndSave();
                    string action = SessionState.GetString(Prefix + "Action", string.Empty);
                    if (action == "setup") { Complete("池塘踩水接线已保存。\n"); return; }
                    SetStage(action == "preview" ? 41 : 21);
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Stage == 31)
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    CheckRestoredState();
                    File.WriteAllText(Path.Combine(OutputPath, "Validation_PASS.txt"),
                        "WATER_SPLASH_PLAYMODE_PASS\n真实 Play Mode 使用原 ActorMotor2D 与 Rigidbody2D 行走。\n" +
                        "静止、水面行走、干地行走、离水、瞬移、视觉开关及 16 个容量边界均通过。\n" +
                        "退出试玩后正式出生、相机、初始感官和开场设置均已恢复。\n" +
                        "累计水花：" + SessionState.GetInt(Prefix + "Emitted", 0) +
                        "；实测最大同时存活：" + SessionState.GetInt(Prefix + "MaximumActive", 0) + "。\n");
                    SetStage(41);
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (!EditorApplication.isPlaying) return;
                if (Stage >= 21 && Stage <= 30)
                {
                    Application.runInBackground = true;
                    EditorApplication.isPaused = false;
                    if (!SessionState.GetBool(Prefix + "Focused", false))
                    {
                        var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                        if (gameViewType != null) EditorWindow.GetWindow(gameViewType).Focus();
                        SessionState.SetBool(Prefix + "Focused", true);
                    }
                }
                EditorApplication.QueuePlayerLoopUpdate();
                if (Stage == 21 || Stage == 41)
                {
                    if (!PrepareGameplay()) return;
                    var state = ReadState();
                    FindLane(true, out state.WetStart, out state.WetEnd);
                    FindLane(false, out state.DryStart, out state.DryEnd);
                    SaveState(state);
                    Relocate(state.WetStart);
                    SetCamera((state.WetStart + state.WetEnd) * 0.5f, 1.5f, false);
                    if (Stage == 41)
                    {
                        _player.enabled = true;
                        _motor.Stop();
                        SetCamera(state.WetStart, 2f, true);
                        var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                        if (gameViewType != null) EditorWindow.GetWindow(gameViewType).Focus();
                        Complete("池塘踩水试玩已就绪：WASD / 方向键移动，1 切换视觉；退出 Play 后恢复正式开场。\n");
                        Debug.Log("池塘踩水试玩已就绪，按 WASD 在当前水面走动即可查看涟漪和水花。");
                        return;
                    }
                    _player.enabled = false;
                    _sampleCount = _splash.EmittedSplashCount;
                    _maximumActive = _splash.ActiveSplashCount;
                    SetStage(22);
                    return;
                }
                CacheRuntime();
                _maximumActive = Mathf.Max(_maximumActive, _splash.ActiveSplashCount);
                Check(_splash.ActiveSplashCount <= 16, "同时存活水花不超过 16", false);
                var saved = ReadState();
                if (Stage == 22 && StageElapsed >= 0.65d)
                {
                    Check(_splash.EmittedSplashCount == _sampleCount, "站在水面静止不生成水花");
                    Relocate(saved.DryStart);
                    _player.enabled = false;
                    _sampleCount = _splash.EmittedSplashCount;
                    _startPosition = _body.position;
                    _maximumTravel = 0f;
                    SetStage(23);
                }
                else if (Stage == 23)
                {
                    DriveLane(saved.DryStart, saved.DryEnd);
                    _maximumTravel = Mathf.Max(_maximumTravel, Vector2.Distance(_body.position, _startPosition));
                    if (StageElapsed < 0.85d) return;
                    _motor.Stop();
                    Check(_maximumTravel > 0.12f, "干地测试发生真实物理位移");
                    Check(_splash.EmittedSplashCount == _sampleCount, "干地真实移动不生成水花");
                    Relocate(saved.WetStart);
                    _player.enabled = false;
                    SetStage(24);
                }
                else if (Stage == 24 && StageElapsed >= 0.25d)
                {
                    Check(_splash.EmittedSplashCount == _sampleCount, "移入水面后静止不补发沿途水花");
                    _startPosition = _body.position;
                    _frameIndex = 0;
                    _nextCapture = Time.time;
                    SetStage(25);
                }
                else if (Stage == 25)
                {
                    DriveLane(saved.WetStart, saved.WetEnd);
                    if (Time.time >= _nextCapture && _frameIndex < 36)
                    {
                        Capture("frames/" + (_frameIndex++).ToString("D3") + ".png");
                        _nextCapture = Time.time + 0.08d;
                    }
                    if (StageElapsed < 3.5d) return;
                    Check(_splash.EmittedSplashCount >= _sampleCount + 3, "水面真实移动连续生成脚边水花");
                    Check(_maximumActive > 0, "水花在真实帧中存活并更新");
                    Check(_splash.SplashRenderer != null && !_splash.SplashRenderer.forceRenderingOff,
                        "视觉开启时水花渲染可见");
                    ValidateCropReferences(true);
                    Capture("01_水面行走.png");
                    _motor.Stop();
                    _sampleCount = _splash.EmittedSplashCount;
                    SessionState.SetBool(Prefix + "StopSettled", false);
                    SetStage(26);
                }
                else if (Stage == 26)
                {
                    // Editor update 可早于该帧 LateUpdate；让最后一个已走过的物理步先完成采样。
                    if (StageElapsed < 0.12d) return;
                    if (!SessionState.GetBool(Prefix + "StopSettled", false))
                    {
                        _sampleCount = _splash.EmittedSplashCount;
                        SessionState.SetBool(Prefix + "StopSettled", true);
                    }
                    if (StageElapsed < 1.05d) return;
                    Check(_splash.EmittedSplashCount == _sampleCount, "停步后停止发射");
                    Check(_splash.ActiveSplashCount == 0, "停步后旧水花自然消散");
                    Relocate(saved.DryStart);
                    _player.enabled = false;
                    _sampleCount = _splash.EmittedSplashCount;
                    SetStage(27);
                }
                else if (Stage == 27)
                {
                    DriveLane(saved.DryStart, saved.DryEnd);
                    if (StageElapsed < 0.7d) return;
                    _motor.Stop();
                    Check(_splash.EmittedSplashCount == _sampleCount, "离开水面后移动停止发射");
                    Relocate(saved.WetEnd);
                    _player.enabled = false;
                    _sampleCount = _splash.EmittedSplashCount;
                    SetStage(28);
                }
                else if (Stage == 28 && StageElapsed >= 0.3d)
                {
                    Check(_splash.EmittedSplashCount == _sampleCount, "瞬移到另一水格不补长拖尾");
                    Check(_player.GetComponent<SenseController>().TrySetEnabled(SenseKind.Vision, false), "能关闭已获得视觉");
                    SetStage(29);
                }
                else if (Stage == 29)
                {
                    DriveLane(saved.WetEnd, saved.WetStart);
                    if (StageElapsed < 0.4d) return;
                    Check(_splash.SplashRenderer != null && _splash.SplashRenderer.forceRenderingOff,
                        "关闭视觉只隐藏水花渲染");
                    Check(_splash.EmittedSplashCount > _sampleCount, "关闭视觉后水面与水花仍继续模拟");
                    Check(_body.simulated && _motor.enabled, "视觉关闭保留移动与刚体模拟");
                    Check(_player.GetComponent<SenseController>().TrySetEnabled(SenseKind.Vision, true), "能重新开启视觉");
                    SetStage(30);
                }
                else if (Stage == 30 && StageElapsed >= 0.25d)
                {
                    Check(!_splash.SplashRenderer.forceRenderingOff, "重新开启视觉恢复水花显示");
                    Capture("02_水花近景.png");
                    _motor.Stop();
                    _player.enabled = true;
                    SessionState.SetInt(Prefix + "Emitted", _splash.EmittedSplashCount);
                    SessionState.SetInt(Prefix + "MaximumActive", _maximumActive);
                    Time.timeScale = 1f;
                    Application.runInBackground = saved.RunInBackground;
                    SetStage(31);
                    EditorApplication.ExitPlaymode();
                }
            }
            catch (Exception exception) { Fail(exception); }
        }

        private static void WireAndSave()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("为保留当前工作，本工具只操作已经打开的主场景，请打开 " + ScenePath);
            _player = Object.FindObjectOfType<PlayerController>(true);
            if (_player == null) throw new InvalidOperationException("主场景缺少 PlayerController。");
            var waterObject = GameObject.Find(WaterPath);
            if (waterObject == null) throw new InvalidOperationException("主场景缺少已拼装的池塘水 Tilemap。");
            _water = waterObject.GetComponent<Tilemap>();
            var visuals = Object.FindObjectOfType<WorldVisualGroup>(true);
            if (_water == null || visuals == null) throw new InvalidOperationException("池塘水层或世界视觉组件缺失。");
            var backupPath = Path.Combine(OutputPath, "接线前备份");
            Directory.CreateDirectory(backupPath);
            string sceneAbsolute = Path.GetFullPath(ScenePath);
            string backupName = "PerceptionWatcher_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            File.Copy(sceneAbsolute, Path.Combine(backupPath, backupName), false);
            File.Copy(sceneAbsolute + ".meta", Path.Combine(backupPath, backupName + ".meta"), false);
            if (scene.isDirty)
            {
                // 磁盘旧版已有备份，再保存并复制当前内存快照，保留尚未落盘的用户调整。
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保留当前未保存的主场景调整。");
                File.Copy(sceneAbsolute, Path.Combine(backupPath, "Unsaved_" + backupName), false);
            }
            _splash = _player.GetComponent<PlayerWaterSplash>();
            if (_splash == null) _splash = Undo.AddComponent<PlayerWaterSplash>(_player.gameObject);
            Undo.RecordObject(_splash, "接线池塘踩水");
            var data = new SerializedObject(_splash);
            Assign(data, "_waterTiles", _water);
            Assign(data, "_worldVisuals", visuals);
            Assign(data, "_body", _player.GetComponent<Rigidbody2D>());
            Assign(data, "_motor", _player.GetComponent<ActorMotor2D>());
            Assign(data, "_player", _player);
            Assign(data, "_respawn", Object.FindObjectOfType<PlayerRespawn>(true));
            Assign(data, "_foamMaterial", EnsureFoamMaterial());
            var waterSprites = EnsureCropSprites();
            var spriteArray = data.FindProperty("_waterSprites");
            if (spriteArray == null || !spriteArray.isArray)
                throw new InvalidOperationException("PlayerWaterSplash 缺少瓦片裁片数组 _waterSprites，请等待新脚本编译完成。");
            bool firstCropConversion = spriteArray.arraySize != waterSprites.Length;
            if (!firstCropConversion)
                for (int i = 0; i < waterSprites.Length; i++)
                    if (spriteArray.GetArrayElementAtIndex(i).objectReferenceValue != waterSprites[i])
                        firstCropConversion = true;
            spriteArray.arraySize = waterSprites.Length;
            for (int i = 0; i < waterSprites.Length; i++)
                spriteArray.GetArrayElementAtIndex(i).objectReferenceValue = waterSprites[i];
            if (firstCropConversion) data.FindProperty("_foamColor").colorValue = Color.white;
            data.ApplyModifiedProperties();
            ValidateCropReferences(false);
            EditorUtility.SetDirty(_splash);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("池塘踩水主场景保存失败。");
            AssetDatabase.SaveAssets();
            SaveState(ReadEditorState());
            Check(true, "PlayerWaterSplash 已接线到现有水 Tilemap 和 WorldVisualGroup，主场景已保存");
        }

        private static Sprite[] EnsureCropSprites()
        {
            if (!File.Exists(Path.GetFullPath(SplashAtlasPath)))
                throw new FileNotFoundException("池塘水纹裁片图集尚未放入项目。", SplashAtlasPath);
            AssetDatabase.ImportAsset(SplashAtlasPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(SplashAtlasPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("无法读取池塘水纹裁片图集导入器。");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 320f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 512;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(rect => rect.name);
            var slices = new List<SpriteRect>(CropNames.Length);
            for (int i = 0; i < CropNames.Length; i++)
                slices.Add(new SpriteRect
                {
                    name = CropNames[i],
                    spriteID = previous.TryGetValue(CropNames[i], out var old) ? old.spriteID : GUID.Generate(),
                    rect = CropRects[i], alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f)
                });
            provider.SetSpriteRects(slices.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null)
                names.SetNameFileIdPairs(slices.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            var loaded = AssetDatabase.LoadAllAssetsAtPath(SplashAtlasPath).OfType<Sprite>()
                .ToDictionary(sprite => sprite.name);
            return CropNames.Select(name => loaded.TryGetValue(name, out var sprite) ? sprite :
                throw new InvalidOperationException("新图集中缺少池塘水纹裁片：" + name)).ToArray();
        }

        private static void ValidateCropReferences(bool runtime)
        {
            var data = new SerializedObject(_splash);
            var array = data.FindProperty("_waterSprites");
            Check(array != null && array.arraySize == CropNames.Length, "水花引用 6 个原瓦片裁片");
            Texture2D texture = null;
            for (int i = 0; i < CropNames.Length; i++)
            {
                var sprite = array.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                Check(sprite != null && sprite.name == CropNames[i] && sprite.texture.name == "WaterTileSplash" &&
                    AssetDatabase.GetAssetPath(sprite) == SplashAtlasPath,
                    "裁片顺序和图集来源正确：" + CropNames[i]);
                if (texture == null) texture = sprite.texture;
                Check(sprite.texture == texture, "6 个裁片共用池塘水纹图集", false);
            }
            if (!runtime) return;
            var renderer = _splash.SplashRenderer;
            Check(renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.mainTexture == texture,
                "真实运行水花材质直接采样池塘瓦片裁片图集");
        }

        private static Material EnsureFoamMaterial()
        {
            const string path = "Assets/Art/PoolcoreLevel01/WaterFoam.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new InvalidOperationException("找不到项目内置的 2D Sprite 着色器。");
            material = new Material(shader) { name = "WaterFoam" };
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", Texture2D.whiteTexture);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void Assign(SerializedObject data, string field, Object value)
        {
            var property = data.FindProperty(field);
            if (property == null || value == null) throw new InvalidOperationException("接线缺少字段或组件：" + field);
            property.objectReferenceValue = value;
        }

        private static bool PrepareGameplay()
        {
            Time.timeScale = 1f;
            EditorApplication.isPaused = false;
            EditorApplication.QueuePlayerLoopUpdate();
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            if (flow == null) throw new InvalidOperationException("主场景缺少 LevelFlow。");
            var data = new SerializedObject(flow);
            data.FindProperty("_skipOpening").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            if (flow.CurrentPhase != LevelFlow.Phase.Playing) return false;
            CacheRuntime();
            if (Stage == 21)
            {
                // 只在本轮自动水花验收临时停住追逐者，避免它们推挤测试刚体；退出 Play 自动恢复。
                foreach (var enemy in Object.FindObjectsOfType<Perception.AI.EnemyBrain>(true))
                    enemy.enabled = false;
            }
            var senses = _player.GetComponent<SenseController>();
            senses.Unlock(SenseKind.Vision);
            senses.TrySetEnabled(SenseKind.Vision, true);
            _motor.Stop();
            return true;
        }

        private static void CacheRuntime()
        {
            if (_player == null) _player = Object.FindObjectOfType<PlayerController>(true);
            if (_player == null) throw new InvalidOperationException("找不到运行时玩家。");
            if (_motor == null) _motor = _player.GetComponent<ActorMotor2D>();
            if (_body == null) _body = _player.GetComponent<Rigidbody2D>();
            if (_splash == null) _splash = _player.GetComponent<PlayerWaterSplash>();
            if (_water == null) _water = GameObject.Find(WaterPath).GetComponent<Tilemap>();
            if (_floor == null) _floor = GameObject.Find(ArtPath + "/01 Ceramic Floor").GetComponent<Tilemap>();
            if (_walls == null) _walls = GameObject.Find("World/Room Grid/Walls").GetComponent<Tilemap>();
            if (_splash == null || _motor == null || _body == null) throw new InvalidOperationException("踩水运行时接线不完整。");
        }

        private static void FindLane(bool wet, out Vector3 start, out Vector3 end)
        {
            var tiles = wet ? _water : _floor;
            int bestLength = 0;
            float bestScore = float.NegativeInfinity;
            start = end = Vector3.zero;
            foreach (var cell in tiles.cellBounds.allPositionsWithin)
            {
                if (!SafeCell(cell, wet)) continue;
                for (int direction = 0; direction < 2; direction++)
                {
                    Vector3Int step = direction == 0 ? Vector3Int.right : Vector3Int.up;
                    int length = 1;
                    while (length < 32 && SafeCell(cell + step * length, wet)) length++;
                    if (length < 5) continue;
                    Vector3 candidate = tiles.GetCellCenterWorld(cell + step);
                    float score = length * 0.02f - Vector3.SqrMagnitude(candidate - _player.transform.position);
                    if (score <= bestScore) continue;
                    bestScore = score;
                    bestLength = length;
                    // 两端留一格给刚体制动，避免踩到边界；镜头最多覆盖 3 世界单位。
                    int span = Mathf.Min(length - 3, 10);
                    start = tiles.GetCellCenterWorld(cell + step);
                    end = tiles.GetCellCenterWorld(cell + step * (span + 1));
                }
            }
            Check(bestLength >= 5, wet ? "找到连续安全水面行走线" : "找到连续安全干地行走线");
            File.AppendAllText(Path.Combine(OutputPath, "checks.txt"),
                (wet ? "水面" : "干地") + "行走线：" + start.ToString("F3") + " → " + end.ToString("F3") + "\n");
        }

        private static bool SafeCell(Vector3Int cell, bool wet)
        {
            if (!_floor.HasTile(cell) || _water.HasTile(cell) != wet) return false;
            var point = _floor.GetCellCenterWorld(cell);
            if (_water.HasTile(_water.WorldToCell(point + Vector3.down * 0.055f)) != wet) return false;
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (_walls.HasTile(cell + new Vector3Int(x, y, 0))) return false;
            var hits = Physics2D.OverlapCircleAll(point, 0.18f);
            foreach (var hit in hits)
                if (!hit.isTrigger && !hit.transform.IsChildOf(_player.transform) && hit.transform != _player.transform)
                    return false;
            return true;
        }

        private static void DriveLane(Vector3 start, Vector3 end)
        {
            float duration = Vector3.Distance(start, end) / Mathf.Max(0.1f, _motor.MoveSpeed * 0.62f);
            bool backwards = ((int)(StageElapsed / Mathf.Max(0.35f, duration)) & 1) != 0;
            var target = (Vector2)(backwards ? start : end);
            var difference = target - _body.position;
            _motor.SetMoveIntent(difference.sqrMagnitude > 0.0064f ? difference.normalized * 0.62f : Vector2.zero);
        }

        private static void Relocate(Vector3 position)
        {
            _motor.Stop();
            _player.enabled = true;
            var respawn = Object.FindObjectOfType<PlayerRespawn>(true);
            Check(respawn != null && respawn.TryRelocate(_player, position), "临时移动沿用 PlayerRespawn.TryRelocate", false);
            Physics2D.SyncTransforms();
        }

        private static void SetCamera(Vector3 center, float size, bool followPlayer)
        {
            var camera = RequireCamera();
            var follow = camera.GetComponent<PlayerCameraFollow>();
            camera.transform.position = new Vector3(center.x, center.y, -10f);
            camera.transform.rotation = Quaternion.identity;
            camera.orthographic = true;
            camera.orthographicSize = size;
            if (follow != null)
            {
                follow.enabled = followPlayer;
                follow.BeginFollowing(_player.transform);
            }
        }

        private static Camera RequireCamera()
        {
            var camera = Camera.main;
            if (camera == null) camera = Object.FindObjectOfType<Camera>(true);
            if (camera == null) throw new InvalidOperationException("缺少主摄像机。");
            return camera;
        }

        private static SavedState ReadEditorState()
        {
            var player = Object.FindObjectOfType<PlayerController>(true);
            var camera = RequireCamera();
            var senses = new SerializedObject(player.GetComponent<SenseController>());
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>(true));
            return new SavedState
            {
                PlayerPosition = player.transform.position,
                PlayerRotation = player.transform.rotation,
                PlayerScale = player.transform.localScale,
                CameraPosition = camera.transform.position,
                CameraRotation = camera.transform.rotation,
                CameraSize = camera.orthographicSize,
                InitialUnlocked = senses.FindProperty("_initialUnlocked").intValue,
                InitialEnabled = senses.FindProperty("_initialEnabled").intValue,
                SkipOpening = flow.FindProperty("_skipOpening").boolValue,
                RunInBackground = Application.runInBackground
            };
        }

        private static void CheckRestoredState()
        {
            var expected = ReadState();
            var actual = ReadEditorState();
            Check(expected.PlayerPosition == actual.PlayerPosition && expected.PlayerRotation == actual.PlayerRotation &&
                expected.PlayerScale == actual.PlayerScale, "退出验证恢复正式出生点、朝向和角色尺度");
            Check(expected.CameraPosition == actual.CameraPosition && expected.CameraRotation == actual.CameraRotation &&
                Mathf.Approximately(expected.CameraSize, actual.CameraSize), "退出验证恢复正式镜头配置");
            Check(expected.InitialUnlocked == actual.InitialUnlocked && expected.InitialEnabled == actual.InitialEnabled,
                "退出验证恢复初始感官配置");
            Check(expected.SkipOpening == actual.SkipOpening, "退出验证恢复正式开场设置");
        }

        private static void Capture(string name)
        {
            var camera = RequireCamera();
            const int width = 1600;
            const int height = 900;
            var target = new RenderTexture(width, height, 24);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            float previousAspect = camera.aspect;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                string path = Path.Combine(OutputPath, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(image);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static SavedState ReadState() => JsonUtility.FromJson<SavedState>(SessionState.GetString(Prefix + "Saved", ""));
        private static void SaveState(SavedState state) => SessionState.SetString(Prefix + "Saved", JsonUtility.ToJson(state));
        private static int Stage => SessionState.GetInt(Prefix + "Stage", 0);
        // 验证等待以实际游戏时间为准，避免后台 Editor 的墙钟先跑完、物理帧尚未执行。
        private static double StageElapsed => EditorApplication.isPlaying
            ? Time.time - SessionState.GetFloat(Prefix + "StageGameStarted", 0f)
            : EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefix + "StageStarted", 0f);

        private static void SetStage(int stage)
        {
            SessionState.SetInt(Prefix + "Stage", stage);
            SessionState.SetFloat(Prefix + "StageStarted", (float)EditorApplication.timeSinceStartup);
            SessionState.SetFloat(Prefix + "StageGameStarted", Time.time);
            File.AppendAllText(Path.Combine(OutputPath, "progress.txt"), "阶段 " + stage + "\n");
        }

        private static void Check(bool condition, string message, bool record = true)
        {
            if (!condition) throw new InvalidOperationException("池塘踩水验证失败：" + message);
            if (record) File.AppendAllText(Path.Combine(OutputPath, "checks.txt"), "PASS " + message + "\n");
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(Prefix + "Pending", false)) return;
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (string.IsNullOrEmpty(SessionState.GetString(Prefix + "Error", string.Empty)))
                SessionState.SetString(Prefix + "Error", message + "\n" + stackTrace);
        }

        private static void Complete(string message)
        {
            SessionState.SetBool(Prefix + "Pending", false);
            File.AppendAllText(Path.Combine(OutputPath, "progress.txt"), message);
        }

        private static void Fail(Exception exception)
        {
            SessionState.SetBool(Prefix + "Pending", false);
            Directory.CreateDirectory(OutputPath);
            File.WriteAllText(Path.Combine(OutputPath, "Validation_ERROR.txt"), exception.ToString());
            File.AppendAllText(Path.Combine(OutputPath, "progress.txt"), "失败：" + exception.Message + "\n");
            Time.timeScale = 1f;
            var state = ReadState();
            if (state != null) Application.runInBackground = state.RunInBackground;
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            Debug.LogException(exception);
        }
    }
}
