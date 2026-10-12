using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.EditorTools;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>仅在隔离工程补接第二关，进入真实关卡检查显隐、物理和原四向动画；不保存 Play 改动。</summary>
    public static class Level02ShadowAnimationChecks
    {
        private const string ScenePath = "Assets/Scenes/Game/20_Level02_Snowfield.unity";
        private static readonly string[] DirectionNames = { "down", "up", "left", "right" };
        private static readonly Vector2[] Directions = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
        private static readonly List<DirectionResult> DirectionResults = new List<DirectionResult>();
        private static readonly HashSet<int> SeenPoses = new HashSet<int>();
        private static readonly HashSet<int> SeenEffects = new HashSet<int>();
        private static Actor[] _actors;
        private static Actor _representative;
        private static PlayerAppearance _player;
        private static SenseController _senses;
        private static Sprite[] _bodyFrames, _effectFrames;
        private static string _output, _preview, _corridorPreview;
        private static int _stage, _direction, _lastFrame;
        private static float _until, _captureDelta;
        private static double _started, _realUntil;
        private static bool _savedOptionsEnabled;
        private static EnterPlayModeOptions _savedOptions;
        private static Vector2 _hiddenStart, _pausedPosition;
        private static float _pausedPhase;
        private static Sprite _pausedBody, _pausedUpper, _pausedLower;
        private static Vector3 _pausedUpperPosition, _pausedLowerPosition;
        private static bool _installerPreservedConfiguration, _closedEyesKeptSimulation, _closedEyesMoved,
            _reopened, _pausePassed, _playerMosaicDisabled, _npcsPreserved;

        private sealed class Actor
        {
            public EnemyBrain Brain;
            public ActorMotor2D Motor;
            public Rigidbody2D Rigidbody;
            public Collider2D Collider;
            public VisionLink Vision;
            public FourDirectionAnimator Driver;
            public SpriteRenderer Image;
            public Animator Animator;
            public ShadowMosaicBands Bands;
            public Vector2[] UpperAnchors, LowerAnchors;
            public Vector2 UpperSize, LowerSize;
        }

        [Serializable] private sealed class DirectionResult
        {
            public string direction;
            public int walkBodyPoseCount;
            public int walkEffectFrameCount;
            public int idleBodyPose;
            public int idleEffectFrameCount;
        }

        [Serializable] private sealed class ActorResult
        {
            public string path;
            public float motorSpeed;
            public float bodyWorldWidth;
            public float bodyWorldHeight;
            public string controller;
            public string upper;
            public string lower;
        }

        [Serializable] private sealed class Result
        {
            public bool success;
            public string error;
            public string scope;
            public string runtimeIsolation;
            public int monsterCount;
            public int stationaryTrapCount;
            public int patrollingCount;
            public int npcCount;
            public bool installerPreservedConfiguration;
            public bool playerMosaicDisabled;
            public bool npcsPreserved;
            public bool closedEyesKeptAiAndPhysics;
            public bool closedEyesActualMotorMoved;
            public bool reopenRestoredImagesAndBands;
            public bool pauseFrozeMovementAnimationAndBands;
            public string representative;
            public string preview;
            public string corridorPreview;
            public ActorResult[] actors;
            public DirectionResult[] directions;
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode || Application.isPlaying)
                throw new InvalidOperationException("只能在有图形的隔离 Unity batch 工程运行第二关验收。");
            _output = OutputDirectory();
            Directory.CreateDirectory(_output);
            _preview = Path.Combine(_output, "level02_patrol_closeups.png");
            _corridorPreview = Path.Combine(_output, "level02_corridor.png");
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                EnemyBrain[] beforeEnemies = Object.FindObjectsOfType<EnemyBrain>(true);
                Check(beforeEnemies.Length == 11, "原第二关应有 11 个 EnemyBrain");
                Check(beforeEnemies.Count(enemy => Mathf.Approximately(enemy.GetComponent<ActorMotor2D>().MoveSpeed, 0f)) == 8,
                    "八个固定 Trap 的原速度必须保持 0");
                Check(beforeEnemies.Count(enemy => enemy.GetComponent<ActorMotor2D>().MoveSpeed > 0f) == 3,
                    "原第二关应有三个可移动巡逻注视者");
                Dictionary<Component, string> protectedComponents = beforeEnemies
                    .SelectMany(enemy => enemy.GetComponents<Component>())
                    .Where(component => component != null && !(component is FourDirectionAnimator))
                    .Concat(Object.FindObjectsOfType<PatrolRoute>(true).Cast<Component>())
                    .Distinct().ToDictionary(component => component, EditorJsonUtility.ToJson);
                SingingNpc[] beforeNpcs = Object.FindObjectsOfType<SingingNpc>(true);
                Check(beforeNpcs.Length == 4, "原第二关应保留四名 NPC");
                var npcComponents = beforeNpcs.SelectMany(npc => npc.GetComponentsInChildren<Component>(true))
                    .Where(component => component != null).Distinct().ToDictionary(component => component, EditorJsonUtility.ToJson);
                Level02ShadowAnimationSetup.InstallForChecks(_output);
                foreach (var pair in protectedComponents)
                    Check(pair.Key != null && EditorJsonUtility.ToJson(pair.Key) == pair.Value,
                        "安装不能修改原 AI/碰撞/根变换/速度/巡逻点引用");
                foreach (var pair in npcComponents)
                    Check(pair.Key != null && EditorJsonUtility.ToJson(pair.Key) == pair.Value, "四名 NPC 及原图片不能改变");
                _installerPreservedConfiguration = true;
                LoadAssets();
                CheckSceneWiring();
                _savedOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
                _savedOptions = EditorSettings.enterPlayModeOptions;
                _captureDelta = Time.captureDeltaTime;
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                GameSessionState.Reset();
                DirectionResults.Clear();
                _stage = 0;
                _direction = 0;
                _lastFrame = -1;
                _started = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                WriteResult(false, exception.ToString());
                EditorApplication.Exit(1);
            }
        }

        private static void LoadAssets()
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimationSetup.ShadowTexturePath).OfType<Sprite>().ToArray();
            _bodyFrames = DirectionNames.SelectMany(direction => Enumerable.Range(0, 4)
                .Select(pose => sprites.Single(sprite => sprite.name == "Shadow_" + direction + "_" + pose))).ToArray();
            sprites = AssetDatabase.LoadAllAssetsAtPath(ShadowMosaicBandsSetup.TexturePath).OfType<Sprite>().ToArray();
            _effectFrames = Enumerable.Range(0, 8).Select(index => sprites.Single(sprite => sprite.name == "MosaicBand_" + index)).ToArray();
        }

        private static void CheckSceneWiring()
        {
            _actors = Object.FindObjectsOfType<EnemyBrain>(true).OrderBy(enemy => PathOf(enemy.transform)).Select(CreateActor).ToArray();
            Check(_actors.Length == 11, "第二关应只替换原 11 个怪物");
            foreach (Actor actor in _actors)
            {
                Check(actor.Driver != null && actor.Animator != null && actor.Bands != null && actor.Vision != null &&
                    actor.Rigidbody != null && actor.Collider != null, "每个原怪物应接齐四向动画与上下长条");
                Check(actor.Driver.VisualAnimator == actor.Animator && actor.Bands.UpperRenderer != null && actor.Bands.LowerRenderer != null,
                    "驱动和上下长条引用不能缺失");
                Check(AssetDatabase.GetAssetPath(actor.Animator.runtimeAnimatorController) == CharacterAnimationSetup.ShadowControllerPath,
                    "每个原 Body 应使用现有纯黑状态机");
                Check(actor.Image.color == Color.white && _bodyFrames.Contains(actor.Image.sprite), "原红色图片应替换成纯黑身体帧并清除红色 tint");
                Check(Mathf.Abs(WorldSize(actor.Image).y - 0.5f) < 0.0001f &&
                    Mathf.Abs(WorldSize(actor.Image).x - 0.36363637f) < 0.0001f,
                    "包括有父级缩放的 Trap，身体整格世界尺寸都应与玩家一致");
                Check(actor.Image.transform.childCount == 2 && actor.Bands.UpperRenderer.transform.parent == actor.Image.transform &&
                    actor.Bands.LowerRenderer.transform.parent == actor.Image.transform, "每个 Body 只能有上下两个条带子层");
                var data = new SerializedObject(actor.Bands);
                Check(data.FindProperty("_body").objectReferenceValue == actor.Image &&
                    data.FindProperty("_fourDirectionAnimator").objectReferenceValue == actor.Driver,
                    "条带必须读取所属怪物的真实 Body 和驱动");
                CheckFrames(data.FindProperty("_shadowFrames"), _bodyFrames);
                CheckFrames(data.FindProperty("_effectFrames"), _effectFrames);
            }
            _player = Object.FindObjectsOfType<PlayerAppearance>(true).Single();
            PlayerSenseOcclusion[] playerMosaic = _player.GetComponentsInChildren<PlayerSenseOcclusion>(true);
            Check(playerMosaic.Length == 1 && playerMosaic[0].gameObject == _player.gameObject && !playerMosaic[0].enabled &&
                playerMosaic[0].LayerRenderers.Length == 5 && playerMosaic[0].LayerRenderers.All(layer => layer != null && !layer.enabled),
                "玩家独立马赛克组件必须继续关闭");
            _playerMosaicDisabled = true;
            SingingNpc[] npcs = Object.FindObjectsOfType<SingingNpc>(true);
            Check(npcs.Length == 4 && npcs.All(npc => npc.GetComponentsInChildren<ShadowMosaicBands>(true).Length == 0 &&
                npc.GetComponentsInChildren<Animator>(true).All(animator => AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) != CharacterAnimationSetup.ShadowControllerPath)),
                "四名 NPC 不能被转成黑影怪物");
            _npcsPreserved = true;
        }

        private static Actor CreateActor(EnemyBrain brain)
        {
            var actor = new Actor { Brain = brain, Motor = brain.GetComponent<ActorMotor2D>(), Rigidbody = brain.GetComponent<Rigidbody2D>(),
                Collider = brain.GetComponent<Collider2D>(), Vision = brain.GetComponent<VisionLink>(), Driver = brain.GetComponent<FourDirectionAnimator>() };
            actor.Image = brain.transform.Find("Body").GetComponent<SpriteRenderer>();
            actor.Animator = actor.Image.GetComponent<Animator>();
            actor.Bands = actor.Image.GetComponent<ShadowMosaicBands>();
            Check(actor.Bands != null, "原怪物 Body 缺少马赛克组件");
            var data = new SerializedObject(actor.Bands);
            actor.UpperAnchors = ReadAnchors(data.FindProperty("_upperAnchors"));
            actor.LowerAnchors = ReadAnchors(data.FindProperty("_lowerAnchors"));
            actor.UpperSize = data.FindProperty("_upperSizePixels").vector2Value;
            actor.LowerSize = data.FindProperty("_lowerSizePixels").vector2Value;
            return actor;
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 120d)
                    throw new InvalidOperationException("第二关检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying || Time.frameCount == _lastFrame) return;
                _lastFrame = Time.frameCount;
                switch (_stage)
                {
                    case 0:
                        if (Time.frameCount < 3) return;
                        Time.timeScale = 1f;
                        Time.captureDeltaTime = 0.02f;
                        CheckSceneWiring();
                        _senses = _player.GetComponent<SenseController>();
                        // 只隔离人工输入与死亡干扰；视觉、世界、所有怪物 AI 与物理仍运行。
                        _player.GetComponent<PlayerController>().enabled = false;
                        _player.GetComponent<ActorMotor2D>().Stop();
                        foreach (Collider2D collider in _player.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
                        foreach (PlayerCameraFollow follow in Object.FindObjectsOfType<PlayerCameraFollow>(true)) follow.enabled = false;
                        _senses.Unlock(SenseKind.Vision);
                        SetVision(true);
                        AssertVisible(true);
                        SetVision(false);
                        Wait(0.1f, 1);
                        break;
                    case 1:
                        if (!Ready()) return;
                        AssertVisible(false);
                        foreach (Actor actor in _actors)
                            Check(actor.Brain.isActiveAndEnabled && actor.Motor.isActiveAndEnabled && actor.Rigidbody.simulated && actor.Collider.enabled &&
                                actor.Brain.gameObject.activeInHierarchy && actor.Vision.isActiveAndEnabled,
                                "闭眼只能隐藏图片，11 个怪物 AI/实体/移动/视觉联系不能停用");
                        _closedEyesKeptSimulation = true;
                        SetVision(true);
                        Wait(0.1f, 2);
                        break;
                    case 2:
                        if (!Ready()) return;
                        AssertVisible(true);
                        _reopened = true;
                        CaptureCorridor();
                        _representative = _actors.First(actor => actor.Motor.MoveSpeed > 0f);
                        _representative.Brain.enabled = false;
                        _representative.Motor.Stop();
                        _representative.Rigidbody.interpolation = RigidbodyInterpolation2D.None;
                        // 移到空地仅用于真实 ActorMotor 四向验收，避免原走廊碰墙影响观察；从不保存 Play 状态。
                        _representative.Rigidbody.position = (Vector2)_player.transform.position + new Vector2(150f, 150f);
                        _representative.Driver.ResetMotion();
                        _hiddenStart = _representative.Rigidbody.position;
                        SetVision(false);
                        _representative.Motor.BeginMoving(Vector2.right);
                        Wait(0.25f, 3);
                        break;
                    case 3:
                        if (!Ready()) return;
                        AssertVisible(false);
                        Check(Vector2.Distance(_representative.Rigidbody.position, _hiddenStart) > 0.04f &&
                            _representative.Driver.IsMoving && _representative.Rigidbody.simulated && _representative.Collider.enabled,
                            "闭眼后代表怪物仍应通过真实刚体位移运行");
                        Check(_actors.Where(actor => actor != _representative).All(actor => actor.Brain.isActiveAndEnabled),
                            "隔离代表移动不应关闭其余十个怪物的 AI");
                        _closedEyesMoved = true;
                        _representative.Motor.Stop();
                        SetVision(true);
                        BeginDirection();
                        break;
                    case 4:
                        if (!Ready()) return;
                        AssertVisible(true);
                        Check(_representative.Driver.IsMoving && _representative.Driver.FacingDirection == Directions[_direction],
                            "真实物理位移必须驱动当前行走方向");
                        _representative.Animator.Play("Walk", 0, 0f);
                        _representative.Animator.Update(0f);
                        SeenPoses.Clear();
                        SeenEffects.Clear();
                        _until = Time.time + 1.02f;
                        _stage = 5;
                        break;
                    case 5:
                        Probe(true);
                        if (!Ready()) return;
                        Check(SeenPoses.Count == 4 && SeenEffects.Count == 8, "每方向行走应实际经过四个身体姿势与八个条带帧");
                        DirectionResults.Add(new DirectionResult { direction = DirectionNames[_direction], walkBodyPoseCount = SeenPoses.Count,
                            walkEffectFrameCount = SeenEffects.Count });
                        _representative.Motor.Stop();
                        Wait(0.14f, 6);
                        break;
                    case 6:
                        if (!Ready()) return;
                        Check(!_representative.Driver.IsMoving && _representative.Driver.FacingDirection == Directions[_direction],
                            "停步应切 Idle 并保留最后朝向");
                        SeenPoses.Clear();
                        SeenEffects.Clear();
                        _until = Time.time + 1.02f;
                        _stage = 7;
                        break;
                    case 7:
                        Probe(false);
                        if (!Ready()) return;
                        Check(SeenPoses.SetEquals(new[] { 0 }) && SeenEffects.Count == 8, "Idle 应保留当前方向初帧且条带持续八帧");
                        DirectionResults.Last().idleBodyPose = 0;
                        DirectionResults.Last().idleEffectFrameCount = SeenEffects.Count;
                        _direction++;
                        if (_direction < 4) BeginDirection();
                        else
                        {
                            _representative.Motor.BeginMoving(Vector2.right);
                            Wait(0.12f, 8);
                        }
                        break;
                    case 8:
                        if (!Ready()) return;
                        Time.timeScale = 0f;
                        _realUntil = EditorApplication.timeSinceStartup + 0.08d;
                        _stage = 9;
                        break;
                    case 9:
                        if (EditorApplication.timeSinceStartup < _realUntil) return;
                        _representative.Bands.Refresh();
                        _pausedPosition = _representative.Rigidbody.position;
                        _pausedPhase = _representative.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        _pausedBody = _representative.Image.sprite;
                        _pausedUpper = _representative.Bands.UpperRenderer.sprite;
                        _pausedLower = _representative.Bands.LowerRenderer.sprite;
                        _pausedUpperPosition = _representative.Bands.UpperRenderer.transform.position;
                        _pausedLowerPosition = _representative.Bands.LowerRenderer.transform.position;
                        _realUntil = EditorApplication.timeSinceStartup + 0.25d;
                        _stage = 10;
                        break;
                    case 10:
                        if (EditorApplication.timeSinceStartup < _realUntil) return;
                        _representative.Bands.Refresh();
                        Check(_representative.Rigidbody.position == _pausedPosition && _representative.Image.sprite == _pausedBody &&
                            _representative.Bands.UpperRenderer.sprite == _pausedUpper && _representative.Bands.LowerRenderer.sprite == _pausedLower &&
                            _representative.Bands.UpperRenderer.transform.position == _pausedUpperPosition &&
                            _representative.Bands.LowerRenderer.transform.position == _pausedLowerPosition &&
                            Mathf.Abs(_representative.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime - _pausedPhase) < 0.0001f,
                            "暂停必须冻结物理位移、身体动画、长条帧和位置");
                        _pausePassed = true;
                        Check(_actors.Count(actor => Mathf.Approximately(actor.Motor.MoveSpeed, 0f)) == 8,
                            "验收全程不能把固定 Trap 变成移动怪物");
                        Debug.Log("LEVEL02_SHADOW_ANIMATION_PASS：11 个原怪物同尺寸黑影与上下长条，玩家遮挡关闭/四名NPC保留；真实视觉显隐、闭眼物理、四向Walk/Idle八帧与暂停通过，已输出第二关真实近景。");
                        Finish(true, null);
                        break;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(false, exception.ToString());
            }
        }

        private static void BeginDirection()
        {
            _representative.Motor.BeginMoving(Directions[_direction]);
            Wait(0.18f, 4);
        }

        private static void SetVision(bool enabled)
        {
            Check(_senses.TrySetEnabled(SenseKind.Vision, enabled) && _senses.IsEnabled(SenseKind.Vision) == enabled,
                "感官组件必须接受视觉切换请求");
            _player.Refresh();
            foreach (Actor actor in _actors) actor.Bands.Refresh();
        }

        private static void AssertVisible(bool visible)
        {
            foreach (Actor actor in _actors)
            {
                actor.Bands.Refresh();
                Check(actor.Image.enabled == visible && actor.Bands.UpperRenderer.enabled == visible && actor.Bands.LowerRenderer.enabled == visible,
                    "原 VisionLink 显隐应同步 Body 与上下两道长条：" + PathOf(actor.Brain.transform));
                if (visible) Check(!actor.Image.forceRenderingOff && !actor.Bands.UpperRenderer.forceRenderingOff && !actor.Bands.LowerRenderer.forceRenderingOff,
                    "睁眼后世界组不能继续强制隐藏身体或条带");
            }
            PlayerSenseOcclusion mosaic = _player.GetComponent<PlayerSenseOcclusion>();
            Check(!mosaic.enabled && mosaic.LayerRenderers.All(layer => !layer.enabled), "切视觉不能重新打开玩家马赛克");
        }

        private static void Probe(bool walking)
        {
            Actor actor = _representative;
            actor.Bands.Refresh();
            int bodyIndex = Array.IndexOf(_bodyFrames, actor.Image.sprite);
            Check(bodyIndex >= 0 && bodyIndex / 4 == _direction && actor.Driver.IsMoving == walking, "真实身体帧应匹配当前方向与移动状态");
            int pose = bodyIndex % 4;
            float phase = Mathf.Repeat(actor.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
            int effect = walking ? pose * 2 + (Mathf.Repeat(phase * 4f, 1f) >= 0.5f ? 1 : 0) : Mathf.Min(7, Mathf.FloorToInt(phase * 8f));
            Check(actor.Bands.UpperRenderer.sprite == _effectFrames[effect] && actor.Bands.LowerRenderer.sprite == _effectFrames[(effect + 4) % 8],
                "上下长条必须跟随原 Animator 相位并错开四帧");
            CheckLayer(actor, actor.Bands.UpperRenderer, actor.UpperAnchors[bodyIndex], actor.UpperSize, 1);
            CheckLayer(actor, actor.Bands.LowerRenderer, actor.LowerAnchors[bodyIndex], actor.LowerSize, 2);
            SeenPoses.Add(pose);
            SeenEffects.Add(effect);
        }

        private static void CheckLayer(Actor actor, SpriteRenderer layer, Vector2 anchor, Vector2 size, int sortingOffset)
        {
            Sprite sprite = actor.Image.sprite;
            Vector2 expected = new Vector2((anchor.x - sprite.pivot.x) / sprite.pixelsPerUnit,
                (sprite.rect.height - anchor.y - sprite.pivot.y) / sprite.pixelsPerUnit);
            Check(layer.enabled && !layer.forceRenderingOff && layer.transform.parent == actor.Image.transform &&
                Vector2.Distance(layer.transform.localPosition, expected) < 0.00001f, "条带应贴合真实身体帧锚点");
            Vector2 actual = new Vector2(layer.sprite.rect.width * Mathf.Abs(layer.transform.localScale.x) / layer.sprite.pixelsPerUnit,
                layer.sprite.rect.height * Mathf.Abs(layer.transform.localScale.y) / layer.sprite.pixelsPerUnit);
            Check(Vector2.Distance(actual, size / sprite.pixelsPerUnit) < 0.00001f && layer.sharedMaterial == actor.Image.sharedMaterial &&
                layer.sortingLayerID == actor.Image.sortingLayerID && layer.sortingOrder == actor.Image.sortingOrder + sortingOffset,
                "条带尺寸、材质和排序应继承原 Body");
        }

        private static void CaptureCorridor()
        {
            Actor[] patrols = _actors.Where(actor => actor.Motor.MoveSpeed > 0f).ToArray();
            Check(patrols.Length == 3, "预览应包含原走廊三只巡逻怪物");
            Camera original = Camera.main ?? Object.FindObjectOfType<Camera>();
            var camera = new GameObject("Level02 Temporary Check Camera", typeof(Camera)).GetComponent<Camera>();
            if (original != null) camera.CopyFrom(original);
            camera.enabled = false;
            camera.targetTexture = null;
            camera.orthographic = true;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.82f, 0.86f, 0.92f, 1f);
            const int width = 480, height = 720;
            var combined = new Texture2D(width * 3, height, TextureFormat.RGBA32, false);
            try
            {
                for (int index = 0; index < patrols.Length; index++)
                {
                    camera.transform.position = patrols[index].Image.bounds.center + Vector3.back * 10f;
                    camera.orthographicSize = 0.65f;
                    Texture2D panel = Render(camera, width, height);
                    Color32[] pixels = panel.GetPixels32();
                    Check(pixels.Count(pixel => pixel.r < 45 && pixel.g < 45 && pixel.b < 45) > 100,
                        "第二关近景必须真实渲染黑影身体");
                    Check(pixels.Count(pixel => pixel.r > pixel.g + 12 && pixel.b > pixel.g + 12) > 8,
                        "第二关近景必须真实渲染紫红马赛克");
                    combined.SetPixels(index * width, 0, width, height, panel.GetPixels());
                    Object.DestroyImmediate(panel);
                }
                combined.Apply();
                File.WriteAllBytes(_preview, combined.EncodeToPNG());
                Bounds bounds = patrols[0].Image.bounds;
                foreach (Actor actor in patrols.Skip(1)) bounds.Encapsulate(actor.Image.bounds);
                camera.transform.position = bounds.center + Vector3.back * 10f;
                camera.orthographicSize = Mathf.Max(bounds.extents.y + 0.7f, (bounds.extents.x + 0.7f) / (16f / 9f));
                Texture2D corridor = Render(camera, 1600, 900);
                File.WriteAllBytes(_corridorPreview, corridor.EncodeToPNG());
                Object.DestroyImmediate(corridor);
            }
            finally
            {
                Object.DestroyImmediate(combined);
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        private static Texture2D Render(Camera camera, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                target.Create();
                camera.aspect = (float)width / height;
                if (GraphicsSettings.currentRenderPipeline != null)
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                else
                {
                    camera.targetTexture = target;
                    camera.Render();
                    camera.targetTexture = null;
                }
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                image.Apply();
                return image;
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static void CheckFrames(SerializedProperty property, Sprite[] expected)
        {
            Check(property != null && property.arraySize == expected.Length, "身体/效果帧引用数量不正确");
            for (int index = 0; index < expected.Length; index++)
                Check(property.GetArrayElementAtIndex(index).objectReferenceValue == expected[index], "身体/效果帧顺序或资源引用错误");
        }

        private static Vector2[] ReadAnchors(SerializedProperty property)
        {
            Check(property != null && property.arraySize == 16, "每个方向步态都应有条带锚点");
            return Enumerable.Range(0, 16).Select(index => property.GetArrayElementAtIndex(index).vector2Value).ToArray();
        }

        private static Vector2 WorldSize(SpriteRenderer renderer) => new Vector2(
            renderer.sprite.bounds.size.x * renderer.transform.TransformVector(Vector3.right).magnitude,
            renderer.sprite.bounds.size.y * renderer.transform.TransformVector(Vector3.up).magnitude);

        private static string PathOf(Transform transform) => transform.parent == null ? transform.name : PathOf(transform.parent) + "/" + transform.name;
        private static void Wait(float seconds, int next) { _until = Time.time + seconds; _stage = next; }
        private static bool Ready() => Time.time >= _until;

        private static string OutputDirectory()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-level02ShadowOutput");
            return index >= 0 && index + 1 < args.Length ? Path.GetFullPath(args[index + 1])
                : Path.GetFullPath(Path.Combine(Application.dataPath, "../../Level02ShadowChecks"));
        }

        private static void WriteResult(bool success, string error)
        {
            var result = new Result
            {
                success = success, error = error, scope = "第二关原 11 个注视者的黑影替换与原显隐、动画、尺寸；未测试全关解谜或构建。",
                runtimeIsolation = "仅在隔离 Play 临时停玩家输入/碰撞及镜头跟随，停代表巡逻怪 Brain 并移到空地驱动真实 ActorMotor；八个 Trap 的零速度和其余十个 AI 保留，不保存 Play 改动。",
                monsterCount = _actors != null ? _actors.Length : 0,
                stationaryTrapCount = _actors != null ? _actors.Count(actor => Mathf.Approximately(actor.Motor.MoveSpeed, 0f)) : 0,
                patrollingCount = _actors != null ? _actors.Count(actor => actor.Motor.MoveSpeed > 0f) : 0,
                npcCount = 4, installerPreservedConfiguration = _installerPreservedConfiguration,
                playerMosaicDisabled = _playerMosaicDisabled, npcsPreserved = _npcsPreserved,
                closedEyesKeptAiAndPhysics = _closedEyesKeptSimulation, closedEyesActualMotorMoved = _closedEyesMoved,
                reopenRestoredImagesAndBands = _reopened, pauseFrozeMovementAnimationAndBands = _pausePassed,
                representative = _representative != null ? PathOf(_representative.Brain.transform) : null,
                preview = _preview, corridorPreview = _corridorPreview, directions = DirectionResults.ToArray(),
                actors = _actors != null ? _actors.Select(actor => new ActorResult
                {
                    path = PathOf(actor.Brain.transform), motorSpeed = actor.Motor.MoveSpeed,
                    bodyWorldWidth = WorldSize(actor.Image).x, bodyWorldHeight = WorldSize(actor.Image).y,
                    controller = AssetDatabase.GetAssetPath(actor.Animator.runtimeAnimatorController),
                    upper = actor.Bands.UpperRenderer.name, lower = actor.Bands.LowerRenderer.name
                }).ToArray() : new ActorResult[0]
            };
            File.WriteAllText(Path.Combine(_output, "ChecksResult.json"), JsonUtility.ToJson(result, true));
            File.WriteAllText(Path.Combine(_output, success ? "Checks_PASS.txt" : "Checks_FAIL.txt"), success ? "LEVEL02_SHADOW_ANIMATION_PASS" : error);
        }

        private static void Finish(bool success, string error)
        {
            EditorApplication.update -= Tick;
            Time.timeScale = 1f;
            Time.captureDeltaTime = _captureDelta;
            EditorSettings.enterPlayModeOptionsEnabled = _savedOptionsEnabled;
            EditorSettings.enterPlayModeOptions = _savedOptions;
            WriteResult(success, error);
            EditorApplication.Exit(success ? 0 : 1);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("第二关黑影验收失败：" + message);
        }
    }
}
