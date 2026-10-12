using System;
using System.Linq;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>验证导入资源和真实物理步中的四向动画。运行只使用临时场景，不保存用户场景。</summary>
    public static class CharacterAnimationChecks
    {
        private const string PlayerTexturePath = "Assets/Art/Characters/Player/walk_outline_3px.png";
        private const string ShadowTexturePath = "Assets/Art/Characters/Shadow/walk_black.png";
        private const string PlayerControllerPath = "Assets/Art/Characters/Player/PlayerOutlined.controller";
        private const string ShadowControllerPath = "Assets/Art/Characters/Shadow/ShadowMonster.controller";
        private static readonly string[] Directions = { "Down", "Up", "Left", "Right" };
        private static int _stage;
        private static double _started, _realUntil;
        private static float _until, _pausedNormalizedTime;
        private static bool _savedPlayOptionsEnabled;
        private static EnterPlayModeOptions _savedPlayOptions;
        private static GameObject _actor;
        private static PlayerController _player;
        private static PlayerRespawn _respawn;
        private static SenseController _senses;
        private static DiamondVisual _diamond;
        private static PlayerAppearance _appearance;
        private static ActorMotor2D _motor, _shadowMotor;
        private static FourDirectionAnimator _motion, _shadowMotion;
        private static Rigidbody2D _body, _shadowBody;
        private static CircleCollider2D _collider;
        private static Animator _animator, _shadowAnimator;
        private static SpriteRenderer _renderer, _shadowRenderer;
        private static Vector2 _before, _pausedPosition, _transferDestination;
        private static Sprite _pausedSprite;

        public static void RunBatch()
        {
            if (!Application.isBatchMode || Application.isPlaying)
                throw new InvalidOperationException("此检查只供隔离工程的 Unity batch 使用。");
            try
            {
                CheckResources(PlayerTexturePath, PlayerControllerPath, "Player");
                CheckResources(ShadowTexturePath, ShadowControllerPath, "Shadow");
                CheckSceneWiring();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                _savedPlayOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
                _savedPlayOptions = EditorSettings.enterPlayModeOptions;
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                _stage = 0;
                _started = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static void CheckResources(string texturePath, string controllerPath, string prefix)
        {
            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            Check(importer != null && importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Multiple, prefix + " 应按多张 Sprite 导入");
            Check(importer.maxTextureSize >= 8192 && importer.textureCompression == TextureImporterCompression.Uncompressed,
                prefix + " 不能缩小或压缩原图");
            Check(importer.alphaIsTransparency && importer.npotScale == TextureImporterNPOTScale.None,
                prefix + " 应保留透明背景与原始尺寸");
            Check(Mathf.Approximately(importer.spritePixelsPerUnit, 1024f), prefix + " PPU 应为 1024");
            var sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToArray();
            Check(sprites.Length == 16, prefix + " 必须有 16 个切片");
            for (int row = 0; row < Directions.Length; row++)
            {
                for (int frame = 0; frame < 4; frame++)
                {
                    string spriteName = prefix + "_" + Directions[row].ToLowerInvariant() + "_" + frame;
                    var sprite = sprites.SingleOrDefault(item => item.name == spriteName);
                    Check(sprite != null, "缺少切片 " + spriteName);
                    Check(sprite.rect == new Rect(frame * 1024, (3 - row) * 1408, 1024, 1408),
                        spriteName + " 切片位置或尺寸错误");
                }
            }
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            Check(controller != null, "缺少状态机 " + controllerPath);
            CheckParameter(controller, FourDirectionAnimator.IsMovingParameter, AnimatorControllerParameterType.Bool);
            CheckParameter(controller, FourDirectionAnimator.FacingXParameter, AnimatorControllerParameterType.Float);
            CheckParameter(controller, FourDirectionAnimator.FacingYParameter, AnimatorControllerParameterType.Float);
            var clips = controller.animationClips.Distinct().ToArray();
            Check(clips.Length == 8, prefix + " 状态机必须实际引用八个 Idle/Walk 动画");
            foreach (string direction in Directions)
            {
                foreach (string mode in new[] { "Idle", "Walk" })
                {
                    string clipName = mode + "_" + direction;
                    var clip = clips.SingleOrDefault(item => item.name == clipName);
                    Check(clip != null, prefix + " 缺少动画 " + clipName);
                    var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                    Check(bindings.Length == 1 && bindings[0].type == typeof(SpriteRenderer) &&
                        bindings[0].propertyName == "m_Sprite" && bindings[0].path == string.Empty,
                        prefix + " " + clipName + " 应只驱动自身 SpriteRenderer.sprite");
                    Check(AnimationUtility.GetCurveBindings(clip).Length == 0,
                        clipName + " 不能覆盖视觉开关、Transform 或物理属性");
                    var keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
                    Check(Mathf.Abs(clip.length - 0.8f) < 0.001f && Mathf.Approximately(clip.frameRate, 5f),
                        clipName + " 应保持 5 fps 与 0.8 秒周期");
                    if (mode == "Walk")
                    {
                        Check(keys.Length == 4 && AnimationUtility.GetAnimationClipSettings(clip).loopTime,
                            clipName + " 必须包含四帧并启用循环");
                        for (int frame = 0; frame < keys.Length; frame++)
                        {
                            Check(Mathf.Abs(keys[frame].time - frame * 0.2f) < 0.001f,
                                clipName + " 帧间隔应为 200 毫秒");
                            Check(keys[frame].value != null && keys[frame].value.name ==
                                prefix + "_" + direction.ToLowerInvariant() + "_" + frame,
                                clipName + " 帧序或方向错误");
                        }
                    }
                    else
                    {
                        Check(keys.Length == 2 && keys.All(key => key.value == keys[0].value),
                            clipName + " 待机应保持当前方向的静止帧");
                    }
                }
            }
        }

        private static void CheckParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            Check(controller.parameters.Any(parameter => parameter.name == name && parameter.type == type),
                controller.name + " 缺少动画参数 " + name);
        }

        private static void CheckSceneWiring()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var appearance = Object.FindObjectOfType<PlayerAppearance>();
            Check(appearance != null, "主场景缺少 PlayerAppearance");
            var renderer = new SerializedObject(appearance).FindProperty("_renderer").objectReferenceValue as SpriteRenderer;
            Check(renderer != null && renderer.transform.parent == appearance.transform,
                "主角应使用持久化的 Character Sprite 子节点");
            var animator = renderer.GetComponent<Animator>();
            Check(animator != null && AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) == PlayerControllerPath,
                "主角未接描边版 AnimatorController");
            var driver = appearance.GetComponent<FourDirectionAnimator>();
            Check(driver != null && new SerializedObject(driver).FindProperty("_animator").objectReferenceValue == animator,
                "主角四向动画驱动未指向图片 Animator");
            var respawn = Object.FindObjectsOfType<PlayerRespawn>(true).SingleOrDefault(item =>
                item.gameObject.scene == appearance.gameObject.scene &&
                new SerializedObject(item).FindProperty("_player").objectReferenceValue == appearance.GetComponent<PlayerController>());
            Check(respawn != null && new SerializedObject(driver).FindProperty("_respawn").objectReferenceValue == respawn,
                "主角动画驱动必须显式引用 LevelFlow 上的 PlayerRespawn，才能排除短距传送位移");
            var shadowDrivers = Object.FindObjectsOfType<FourDirectionAnimator>(true).Where(item =>
            {
                var data = new SerializedObject(item).FindProperty("_animator");
                var visual = data.objectReferenceValue as Animator;
                return visual != null && AssetDatabase.GetAssetPath(visual.runtimeAnimatorController) == ShadowControllerPath;
            }).ToArray();
            Check(shadowDrivers.Length == 9, "黑影动画应接入第一关八只普通怪物和第四关的一只目标怪物");
            var observer = appearance.GetComponent<VisionSensor>();
            var firstLevelDrivers = shadowDrivers.Where(item => item.GetComponent<DarknessWatcher>() == null).ToArray();
            Check(firstLevelDrivers.Length == 8, "第一关必须有八只普通黑影怪物");
            foreach (var firstLevelDriver in firstLevelDrivers)
            {
                Check(firstLevelDriver.GetComponent<EnemyBrain>() != null &&
                    firstLevelDriver.GetComponent<PatrolRoute>() == null &&
                    HierarchyPath(firstLevelDriver.transform.parent) == "World/Room Grid/Walls",
                    "普通黑影动画应只接第一关 Walls 下的普通 Watcher");
                Check(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(firstLevelDriver.gameObject) ==
                    "Assets/Prefabs/Enemies/Watcher.prefab", "第一关黑影应保留原 Watcher 预制体实例");
                CheckShadowWiring(firstLevelDriver, observer);
            }
            var darknessDrivers = shadowDrivers.Where(item => item.GetComponent<DarknessWatcher>() != null).ToArray();
            Check(darknessDrivers.Length == 1, "第四关应只接入一个暗视觉黑影，其他暗视觉怪物不变");
            var shadowDriver = darknessDrivers[0];
            Check(shadowDriver.transform.parent != null &&
                shadowDriver.transform.parent.name == "DarknessWatcher",
                "黑影动画应接第四关数字谜题中间的 DarknessWatcher 实例");
            CheckShadowWiring(shadowDriver, observer);
            var presenter = shadowDriver.GetComponent<DarknessWatcherPresenter>();
            Check(presenter != null && new SerializedObject(presenter).FindProperty("_useAnimatedSprite").boolValue,
                "目标怪物的双图片表现不能覆盖 Animator 的精灵帧");
            var shadowAnimators = Object.FindObjectsOfType<Animator>(true).Where(item =>
                AssetDatabase.GetAssetPath(item.runtimeAnimatorController) == ShadowControllerPath).ToArray();
            Check(shadowAnimators.Length == 9 && shadowAnimators.All(item => shadowDrivers.Any(candidate =>
                new SerializedObject(candidate).FindProperty("_animator").objectReferenceValue == item)),
                "其他普通怪物、巡逻怪物或陷阱不可额外套用黑影 Animator");
            foreach (var other in Object.FindObjectsOfType<DarknessWatcherPresenter>(true))
                if (other != presenter)
                    Check(!new SerializedObject(other).FindProperty("_useAnimatedSprite").boolValue,
                        "其他暗视觉怪物应保留原先双图片表现");
        }

        private static void CheckShadowWiring(FourDirectionAnimator driver, VisionSensor observer)
        {
            var body = driver.GetComponent<Rigidbody2D>();
            var data = new SerializedObject(driver);
            var animator = data.FindProperty("_animator").objectReferenceValue as Animator;
            Check(body != null && body.bodyType == RigidbodyType2D.Dynamic && body.simulated &&
                data.FindProperty("_body").objectReferenceValue == body &&
                data.FindProperty("_motor").objectReferenceValue == driver.GetComponent<ActorMotor2D>(),
                "黑影动画驱动应读取原怪物刚体和移动组件");
            Check(animator != null && animator.transform.parent == driver.transform && animator.name == "Body" &&
                animator.GetComponent<SpriteRenderer>() != null,
                "黑影 Animator 应挂在原 Body 图片节点，不得替换怪物根对象");
            var visionLink = driver.GetComponent<VisionLink>();
            Check(visionLink != null && new SerializedObject(visionLink).FindProperty("_observer").objectReferenceValue == observer,
                "黑影显隐应继续读取玩家视觉状态");
        }

        private static string HierarchyPath(Transform node) => node == null ? string.Empty :
            node.parent == null ? node.name : HierarchyPath(node.parent) + "/" + node.name;

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 55)
                    throw new InvalidOperationException("角色动画检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                switch (_stage)
                {
                    case 0:
                        BuildActors();
                        CheckClosedVision();
                        Check(!_senses.TrySetEnabled(SenseKind.Vision, true), "未获得视觉不能显示主角图片");
                        _senses.Unlock(SenseKind.Vision);
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        CheckOpenVision();
                        int childCount = _actor.GetComponentsInChildren<Transform>(true).Length;
                        for (int i = 0; i < 20; i++)
                        {
                            _senses.TryToggle(SenseKind.Vision);
                            _appearance.enabled = false;
                            _appearance.enabled = true;
                        }
                        Check(_actor.GetComponentsInChildren<Transform>(true).Length == childCount,
                            "快速切换或重新启用 Appearance 不应重复创建图片和菱形节点");
                        var assigned = LoadSprite(PlayerTexturePath, "Player_right_2");
                        _renderer.sprite = assigned;
                        _appearance.Refresh();
                        Check(_renderer.sprite == assigned, "视觉 Refresh 不能把 Animator 当前帧改回初帧");
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        _before = _body.position;
                        _motor.BeginMoving(Vector2.down);
                        _shadowMotor.BeginMoving(Vector2.right);
                        Wait(0.24f);
                        break;
                    case 1:
                        if (!Ready()) return;
                        CheckMoving(_motion, _animator, _renderer, "Player", Vector2.down, "down");
                        Check(_body.position.y < _before.y - 0.1f, "闭眼时物理模拟和移动仍应继续");
                        CheckClosedVision();
                        CheckMoving(_shadowMotion, _shadowAnimator, _shadowRenderer, "Shadow", Vector2.right, "right");
                        Check(!_shadowRenderer.enabled && _shadowBody.simulated,
                            "闭眼隐藏黑影图像时仍保留怪物模拟");
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        CheckOpenVision();
                        _motor.SetMoveIntent(Vector2.right);
                        Wait(0.24f);
                        break;
                    case 2:
                        if (!Ready()) return;
                        CheckMoving(_motion, _animator, _renderer, "Player", Vector2.right, "right");
                        var current = _renderer.sprite;
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        Check(_renderer.sprite == current, "快速闭睁眼不能复位当前方向或帧");
                        _motor.SetMoveIntent(Vector2.up);
                        Wait(0.24f);
                        break;
                    case 3:
                        if (!Ready()) return;
                        CheckMoving(_motion, _animator, _renderer, "Player", Vector2.up, "up");
                        _motor.SetMoveIntent(Vector2.left);
                        Wait(0.24f);
                        break;
                    case 4:
                        if (!Ready()) return;
                        CheckMoving(_motion, _animator, _renderer, "Player", Vector2.left, "left");
                        Check(_shadowRenderer.enabled && _shadowMotor.enabled,
                            "睁眼恢复黑影渲染不能重启或停用 AI 移动组件");
                        _motor.Stop();
                        Wait(0.16f);
                        break;
                    case 5:
                        if (!Ready()) return;
                        CheckIdle(Vector2.left, "left");
                        _before = _body.position;
                        _body.constraints = RigidbodyConstraints2D.FreezeAll;
                        _motor.SetMoveIntent(Vector2.right);
                        Wait(0.16f);
                        break;
                    case 6:
                        if (!Ready()) return;
                        Check(Vector2.Distance(_body.position, _before) < 0.001f,
                            "受阻测试中的刚体应保持原位");
                        CheckIdle(Vector2.left, "left");
                        _motor.Stop();
                        _body.constraints = RigidbodyConstraints2D.FreezeRotation;
                        _motor.BeginMoving(Vector2.up);
                        Wait(0.24f);
                        break;
                    case 7:
                        if (!Ready()) return;
                        CheckMoving(_motion, _animator, _renderer, "Player", Vector2.up, "up");
                        Time.timeScale = 0f;
                        WaitReal(0.08);
                        break;
                    case 8:
                        if (!RealReady()) return;
                        _pausedPosition = _body.position;
                        _pausedSprite = _renderer.sprite;
                        _pausedNormalizedTime = _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        WaitReal(0.25);
                        break;
                    case 9:
                        if (!RealReady()) return;
                        Check(Vector2.Distance(_body.position, _pausedPosition) < 0.001f &&
                            _renderer.sprite == _pausedSprite &&
                            Mathf.Abs(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime - _pausedNormalizedTime) < 0.001f,
                            "密码面板等暂停期间，刚体和动画都应停止推进");
                        Time.timeScale = 1f;
                        _motor.Stop();
                        Wait(0.16f);
                        break;
                    case 10:
                        if (!Ready()) return;
                        CheckIdle(Vector2.up, "up");
                        _transferDestination = _body.position + Vector2.right * 0.1f;
                        int revision = _respawn.PositionRevision;
                        _player.enabled = true;
                        Check(_respawn.TryRelocate(_player, _transferDestination), "短距离测试传送应成功");
                        _player.enabled = false;
                        Check(_respawn.PositionRevision == revision + 1, "真实传送应更新位置修订号");
                        Wait(0.16f);
                        break;
                    case 11:
                        if (!Ready()) return;
                        Check(Vector2.Distance(_body.position, _transferDestination) < 0.001f,
                            "短距离传送目标应准确");
                        CheckIdle(Vector2.up, "up");
                        _motor.BeginMoving(Vector2.left);
                        Wait(0.24f);
                        break;
                    case 12:
                        if (!Ready()) return;
                        CheckMoving(_motion, _animator, _renderer, "Player", Vector2.left, "left");
                        var health = _actor.GetComponent<Health>();
                        Check(health.TryApplyDamage(health.CurrentHealth), "应进入现有死亡重生流程");
                        Check(!_motion.IsMoving && !_body.simulated, "死亡停步应由原重生流程和动画重置共同完成");
                        Wait(0.24f);
                        break;
                    case 13:
                        if (!Ready()) return;
                        Check(!_respawn.IsRespawning && _body.simulated && !_motion.IsMoving,
                            "重生完成应恢复物理模拟且保持待机");
                        CheckClosedVision();
                        _shadowMotor.SetMoveIntent(Vector2.left);
                        Wait(0.24f);
                        break;
                    case 14:
                        if (!Ready()) return;
                        CheckMoving(_shadowMotion, _shadowAnimator, _shadowRenderer, "Shadow", Vector2.left, "left");
                        Debug.Log("CHARACTER_ANIMATION_PASS：32切片、双状态机/16动画、主场景接线、四方向动停、闭眼菱形/睁眼描边、隐藏模拟、反复切换幂等、受阻待机、暂停冻结、短距传送和死亡重生均通过。");
                        Finish(0);
                        break;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }

        private static void BuildActors()
        {
            Time.timeScale = 1f;
            _actor = new GameObject("Character Animation Check Player");
            _actor.SetActive(false);
            _motor = _actor.AddComponent<ActorMotor2D>();
            _body = _actor.GetComponent<Rigidbody2D>();
            _body.interpolation = RigidbodyInterpolation2D.None;
            _collider = _actor.AddComponent<CircleCollider2D>();
            _collider.radius = 0.1f;
            _senses = _actor.AddComponent<SenseController>();
            var observer = _actor.AddComponent<VisionSensor>();
            _player = _actor.AddComponent<PlayerController>();
            _player.enabled = false;
            _actor.GetComponent<PlayerInputReader>().enabled = false;
            var health = _actor.AddComponent<Health>();
            _diamond = _actor.AddComponent<DiamondVisual>();
            var material = new Material(Shader.Find("Sprites/Default"));
            _diamond.Configure(material, 0.2f, 0.02f, Color.white, 4f, 0.05f);
            var visual = new GameObject("Character Sprite", typeof(SpriteRenderer), typeof(Animator));
            visual.transform.SetParent(_actor.transform, false);
            _renderer = visual.GetComponent<SpriteRenderer>();
            _renderer.sprite = LoadSprite(PlayerTexturePath, "Player_down_0");
            _animator = visual.GetComponent<Animator>();
            _animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerControllerPath);
            _appearance = _actor.AddComponent<PlayerAppearance>();
            var appearanceData = new SerializedObject(_appearance);
            appearanceData.FindProperty("_senses").objectReferenceValue = _senses;
            appearanceData.FindProperty("_diamond").objectReferenceValue = _diamond;
            appearanceData.FindProperty("_renderer").objectReferenceValue = _renderer;
            appearanceData.FindProperty("_visionSprite").objectReferenceValue = _renderer.sprite;
            appearanceData.ApplyModifiedPropertiesWithoutUndo();
            var spawn = new GameObject("Animation Check Respawn Point").transform;
            spawn.position = new Vector3(10f, 10f);
            var cameraFollow = new GameObject("Animation Check Follow").AddComponent<PlayerCameraFollow>();
            cameraFollow.BeginFollowing(_actor.transform);
            // 正式场景的重生流程在 LevelFlow 上，不能让同根自动缓存掩盖场景漏接线。
            var flowObject = new GameObject("Animation Check LevelFlow");
            flowObject.SetActive(false);
            _respawn = flowObject.AddComponent<PlayerRespawn>();
            var respawnData = new SerializedObject(_respawn);
            respawnData.FindProperty("_health").objectReferenceValue = health;
            respawnData.FindProperty("_player").objectReferenceValue = _player;
            respawnData.FindProperty("_motor").objectReferenceValue = _motor;
            respawnData.FindProperty("_body").objectReferenceValue = _body;
            respawnData.FindProperty("_senses").objectReferenceValue = _senses;
            respawnData.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            respawnData.FindProperty("_respawnPoint").objectReferenceValue = spawn;
            respawnData.FindProperty("_deathDelay").floatValue = 0.06f;
            respawnData.FindProperty("_protectionSeconds").floatValue = 0f;
            respawnData.ApplyModifiedPropertiesWithoutUndo();
            _motion = _actor.AddComponent<FourDirectionAnimator>();
            var motionData = new SerializedObject(_motion);
            motionData.FindProperty("_respawn").objectReferenceValue = _respawn;
            motionData.ApplyModifiedPropertiesWithoutUndo();
            _motion.Configure(_animator);
            _actor.SetActive(true);
            flowObject.SetActive(true);

            var shadow = new GameObject("Character Animation Check Shadow");
            shadow.SetActive(false);
            shadow.transform.position = new Vector3(20f, 20f);
            _shadowMotor = shadow.AddComponent<ActorMotor2D>();
            _shadowBody = shadow.GetComponent<Rigidbody2D>();
            _shadowBody.interpolation = RigidbodyInterpolation2D.None;
            var shadowVisual = new GameObject("Character Sprite", typeof(SpriteRenderer), typeof(Animator));
            shadowVisual.transform.SetParent(shadow.transform, false);
            _shadowRenderer = shadowVisual.GetComponent<SpriteRenderer>();
            _shadowRenderer.sprite = LoadSprite(ShadowTexturePath, "Shadow_down_0");
            _shadowAnimator = shadowVisual.GetComponent<Animator>();
            _shadowAnimator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ShadowControllerPath);
            _shadowMotion = shadow.AddComponent<FourDirectionAnimator>();
            _shadowMotion.Configure(_shadowAnimator);
            shadow.AddComponent<VisionLink>().Bind(observer);
            shadow.SetActive(true);
        }

        private static Sprite LoadSprite(string path, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(item => item.name == name);

        private static void CheckClosedVision()
        {
            Check(!_renderer.enabled && _diamond.enabled, "闭眼时应只保留原菱形，隐藏人物图片");
            Check(_body.simulated && _collider.enabled && _motor.enabled && _animator.enabled,
                "视觉关闭不得禁用刚体、碰撞、移动或 Animator");
            Check(!_shadowRenderer.enabled && _shadowBody.simulated && _shadowAnimator.enabled,
                "原有 VisionLink 应隐藏黑影图片并保留模拟和动画");
        }

        private static void CheckOpenVision()
        {
            Check(_renderer.enabled && !_diamond.enabled, "睁眼时应显示描边人物并隐藏菱形");
            Check(_body.simulated && _collider.enabled, "睁眼不能改变玩家物理设置");
            Check(_shadowRenderer.enabled && _shadowBody.simulated,
                "同一个视觉状态应让原有 VisionLink 恢复黑影图片");
        }

        private static void CheckMoving(FourDirectionAnimator motion, Animator animator, SpriteRenderer renderer,
            string prefix, Vector2 direction, string row)
        {
            Check(motion.IsMoving && motion.ActualSpeed > 0.02f && animator.GetBool(FourDirectionAnimator.IsMovingParameter),
                prefix + " 真实位移后应进入 Walk");
            Check(motion.FacingDirection == direction &&
                Mathf.Approximately(animator.GetFloat(FourDirectionAnimator.FacingXParameter), direction.x) &&
                Mathf.Approximately(animator.GetFloat(FourDirectionAnimator.FacingYParameter), direction.y),
                prefix + " 行走朝向应为 " + row);
            Check(renderer.sprite != null && renderer.sprite.name.StartsWith(prefix + "_" + row + "_", StringComparison.Ordinal),
                prefix + " 状态机未实际输出 " + row + " 方向图片");
            Check(animator.GetCurrentAnimatorClipInfo(0).Any(info => info.weight > 0.5f &&
                info.clip.name == "Walk_" + char.ToUpperInvariant(row[0]) + row.Substring(1)),
                prefix + " 参数变化后应实际播放对应的 Walk 动画");
        }

        private static void CheckIdle(Vector2 direction, string row)
        {
            Check(!_motion.IsMoving && !_animator.GetBool(FourDirectionAnimator.IsMovingParameter),
                "没有真实位移应进入 Idle");
            Check(_motion.FacingDirection == direction && _renderer.sprite != null &&
                _renderer.sprite.name.StartsWith("Player_" + row + "_", StringComparison.Ordinal),
                "停步、受阻和传送应保留上次真实行走朝向");
            Check(_animator.GetCurrentAnimatorClipInfo(0).Any(info => info.weight > 0.5f &&
                info.clip.name == "Idle_" + char.ToUpperInvariant(row[0]) + row.Substring(1)),
                "停止后应实际播放对应的 Idle 动画");
        }

        private static void Wait(float seconds) { _until = Time.time + seconds; _stage++; }
        private static bool Ready() => Time.time >= _until;
        private static void WaitReal(double seconds) { _realUntil = EditorApplication.timeSinceStartup + seconds; _stage++; }
        private static bool RealReady() => EditorApplication.timeSinceStartup >= _realUntil;

        private static void Finish(int exitCode)
        {
            Time.timeScale = 1f;
            EditorApplication.update -= Tick;
            EditorSettings.enterPlayModeOptionsEnabled = _savedPlayOptionsEnabled;
            EditorSettings.enterPlayModeOptions = _savedPlayOptions;
            EditorApplication.Exit(exitCode);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("角色动画检查失败：" + message);
        }
    }
}
