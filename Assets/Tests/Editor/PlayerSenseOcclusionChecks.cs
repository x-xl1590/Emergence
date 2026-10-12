using System;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离工程中验证感官遮挡、物理边界和真实动画采样；不保存被检查的关卡。</summary>
    public static class PlayerSenseOcclusionChecks
    {
        private const string ScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string TexturePath = "Assets/Art/Characters/Player/walk_outline_3px.png";
        private const string ControllerPath = "Assets/Art/Characters/Player/PlayerOutlined.controller";
        private const float OriginalScale = 0.18181819f;
        private static readonly string[] Rows = { "down", "up", "left", "right" };
        private static readonly Vector2[] Directions = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
        private static readonly SenseKind[] SenseBits = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
        private static PlayerSenseOcclusionLibrary _library;
        private static float _scale, _offsetY, _until;
        private static double _started, _realUntil;
        private static int _stage;
        private static bool _savedOptionsEnabled;
        private static EnterPlayModeOptions _savedOptions;
        private static GameObject _actor;
        private static ActorMotor2D _motor;
        private static Rigidbody2D _body;
        private static CircleCollider2D _circle;
        private static SenseController _senses;
        private static DiamondVisual _diamond;
        private static PlayerAppearance _appearance;
        private static FourDirectionAnimator _motion;
        private static PlayerSenseOcclusion _occlusion;
        private static SpriteRenderer _character;
        private static Animator _animator;
        private static Material _previewMaterial;
        private static Vector2 _pausedBody;
        private static float _pausedPhase;
        private static Sprite _pausedCharacter;
        private static Sprite[] _pausedEffects;
        private static Vector3[] _pausedAnchors;
        private static string Output
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-occlusionChecksOutput") return Path.GetFullPath(args[i + 1]);
                return Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            }
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode || Application.isPlaying)
                throw new InvalidOperationException("此检查仅用于隔离工程的 Unity batch。");
            try
            {
                Directory.CreateDirectory(Output);
                File.Delete(Path.Combine(Output, "OcclusionChecks_ERROR.txt"));
                File.Delete(Path.Combine(Output, "OcclusionChecks_PASS.txt"));
                // 在隔离工程连续迁移两次，验证旧组件迁根与重复执行都能安全保存。
                Perception.EditorTools.PlayerSenseOcclusionSetup.DisablePlayerMosaic();
                Perception.EditorTools.PlayerSenseOcclusionSetup.DisablePlayerMosaic();
                CheckSceneAndAssets();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                _savedOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
                _savedOptions = EditorSettings.enterPlayModeOptions;
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                _stage = 0;
                _started = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(Output, "OcclusionChecks_ERROR.txt"), error.ToString());
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static void CheckSceneAndAssets()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var appearances = Object.FindObjectsOfType<PlayerAppearance>(true);
            Check(appearances.Length == 1, "正式场景应保留唯一 PlayerAppearance");
            var appearance = appearances[0];
            var data = new SerializedObject(appearance);
            var character = data.FindProperty("_renderer").objectReferenceValue as SpriteRenderer;
            Check(character != null && character.transform.parent == appearance.transform, "图片仍在玩家的独立子节点");
            var component = appearance.GetComponent<PlayerSenseOcclusion>();
            Check(component != null && component.Library != null && !component.enabled,
                "Player 根节点应持久保留默认关闭的独立遮挡组件与图库");
            Check(character.GetComponent<PlayerSenseOcclusion>() == null, "图片节点不应残留第二份遮挡组件");
            Check(component.LayerRenderers.All(layer => layer != null && !layer.enabled), "默认关闭的五层应持久隐藏");
            _library = component.Library;
            _scale = data.FindProperty("_spriteScale").floatValue;
            Vector2 offset = data.FindProperty("_spriteOffset").vector2Value;
            _offsetY = offset.y;
            Check(Mathf.Abs(offset.x) < 0.00001f, "放大不能横向挪动角色图片");
            Check(Mathf.Abs(1.375f * _scale - 0.5f) < 0.0001f, "人物整格世界高度应为 0.5");
            Check((character.transform.localScale - Vector3.one * _scale).sqrMagnitude < 0.000001f,
                "持久化图片 Transform 与 PlayerAppearance 的尺寸配置应一致");
            Check(Vector2.Distance(character.transform.localPosition, offset) < 0.0001f,
                "持久化图片偏移与 PlayerAppearance 的配置应一致");
            Check(appearance.transform.localScale == Vector3.one, "玩家根节点不能缩放");
            var circle = appearance.GetComponent<CircleCollider2D>();
            var body = appearance.GetComponent<Rigidbody2D>();
            Check(circle != null && Mathf.Abs(circle.radius - 0.2f) < 0.00001f && circle.offset == Vector2.zero && !circle.isTrigger,
                "玩家原碰撞半径 0.2、零偏移和实体属性不能改变");
            Check(body != null && body.bodyType == RigidbodyType2D.Dynamic && body.simulated &&
                body.gravityScale == 0f && Mathf.Approximately(body.mass, 1f) &&
                body.constraints == RigidbodyConstraints2D.FreezeRotation, "原刚体类型、质量、重力和约束不能改变");
            Check(Mathf.Abs(appearance.GetComponent<ActorMotor2D>().MoveSpeed - 3.04f) < 0.0001f, "放大不能改变原移动速度");
            Check(component.LayerRenderers.Length == 5 && component.LayerRenderers.All(layer => layer != null && layer.transform.parent == character.transform),
                "五个遮挡层应持久挂在 Character Sprite 下");
            Check(component.LayerRenderers.Select(layer => layer.GetInstanceID()).Distinct().Count() == 5,
                "五个部位不能共用同一渲染器");

            Check(_library.characterCellSize == new Vector2(1024f, 1408f), "图库应使用原画单格像素坐标");
            Check(_library.characterFrames != null && _library.characterFrames.Length == 16, "应映射全部 16 个身体帧");
            Check(_library.parts != null && _library.parts.Length == 5, "应有耳罩两层、口罩和手套两层");
            Check(_library.parts.Select(part => part.id).Distinct().Count() == 5, "五部位 id 应唯一");
            Check(_library.parts.Count(part => part.sense == SenseKind.Hearing) == 2 &&
                _library.parts.Count(part => part.sense == SenseKind.Touch) == 2 &&
                _library.parts.Count(part => part.sense == SenseKind.Smell) == 1, "耳罩/手套/口罩应分别读取听觉/触觉/嗅觉");
            for (int row = 0; row < 4; row++)
            for (int pose = 0; pose < 4; pose++)
            {
                var sprite = _library.characterFrames[row * 4 + pose];
                Check(sprite != null && sprite.name == "Player_" + Rows[row] + "_" + pose, "身体帧映射顺序错误");
                Check(sprite.rect.size == new Vector2(1024f, 1408f) && sprite.pivot == new Vector2(512f, 704f) &&
                    Mathf.Approximately(sprite.pixelsPerUnit, 1024f), "原人物切片、中心 pivot 和 PPU 不应改变");
            }
            foreach (var part in _library.parts)
            {
                Check(part.frames != null && part.frames.Length == 8 && part.frames.All(sprite => sprite != null), part.id + " 缺少八帧");
                Check(part.frames.Distinct().Count() == 8, part.id + " 的八帧必须是独立 Sprite 引用");
                Check(part.baseArtExtent.x > 0f && part.baseArtExtent.y > 0f, part.id + " 原生外包尺寸应有效");
                Check(part.directions != null && part.directions.Length == 4, part.id + " 缺少四向锚点");
                foreach (var placement in part.directions)
                {
                    Check(placement != null && placement.centers != null && placement.centers.Length == 4 &&
                        placement.angles != null && placement.angles.Length == 4, part.id + " 缺少四步态位置与角度");
                    Check(placement.artExtent.x > 0f && placement.artExtent.y > 0f, part.id + " 方向尺寸应有效");
                }
                foreach (var frame in part.frames)
                    Check(Mathf.Approximately(frame.pixelsPerUnit, 1024f), part.id + " 应与原人物使用相同 PPU");
            }
            var mask = _library.parts.Single(part => part.sense == SenseKind.Smell);
            Check(!mask.directions[1].visible, "背面鼻嘴不可出现口罩");
            Check(_library.parts.Where(part => part.sense == SenseKind.Hearing).Count(part => part.directions[2].visible) == 1 &&
                _library.parts.Where(part => part.sense == SenseKind.Touch).Count(part => part.directions[2].visible) == 1,
                "侧面只应显示近耳和近手，不能露出远侧悬空块");
            CheckAlphaBottomCompensation(_library.characterFrames[0]);
            Debug.Log("OCCLUSION_SCENE_PASS：五层持久接线、16身体帧、40特效帧、世界格高0.5、脚底补偿与原物理均通过。");
        }

        private static void CheckAlphaBottomCompensation(Sprite first)
        {
            var readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Check(readable.LoadImage(File.ReadAllBytes(TexturePath), false), "无法读取人物原图进行脚底检查");
                int x0 = Mathf.RoundToInt(first.rect.x), y0 = Mathf.RoundToInt(first.rect.y);
                int width = Mathf.RoundToInt(first.rect.width), height = Mathf.RoundToInt(first.rect.height);
                var pixels = readable.GetPixels32();
                int bottom = -1;
                // 全轮廓最低处包含青色袖尾/手爪；只读取鞋底所在的原画横向区间。
                Check(width >= 645, "正面首帧宽度不足以定位原画鞋底");
                for (int y = 0; y < height && bottom < 0; y++)
                for (int x = 500; x < 645; x++)
                {
                    Color32 pixel = pixels[(y0 + y) * readable.width + x0 + x];
                    bool cyanOrnament = pixel.g > pixel.r + 30 && pixel.b > pixel.r + 30;
                    if (pixel.a >= 128 && !cyanOrnament) { bottom = y; break; }
                }
                Check(bottom >= 0, "正面首帧鞋底区域应有不透明像素");
                float localBottom = (bottom - first.pivot.y) / first.pixelsPerUnit;
                float oldBottom = localBottom * OriginalScale;
                float newBottom = _offsetY + localBottom * _scale;
                Check(Mathf.Abs(newBottom - oldBottom) < 0.006f, "图片放大后真实鞋底偏移过大");
                Debug.Log("OCCLUSION_FOOT_PASS：shoeBottom=" + localBottom.ToString("F6") +
                    "，scale=" + _scale.ToString("F6") + "，offsetY=" + _offsetY.ToString("F6") +
                    "，worldBottomDelta=" + (newBottom - oldBottom).ToString("F6"));
            }
            finally { Object.DestroyImmediate(readable); }
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 55d)
                    throw new InvalidOperationException("感官遮挡检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                switch (_stage)
                {
                    case 0:
                        BuildActor();
                        CheckUnclaimedAndCombinations();
                        CheckRapidChanges();
                        SetSenses(SenseKind.Vision);
                        _motor.BeginMoving(Vector2.down);
                        Wait(0.25f);
                        break;
                    case 1:
                        if (Time.time < _until) return;
                        Check(_motion.IsMoving && _motion.FacingDirection == Vector2.down, "真实移动应驱动 Walk 与下方向");
                        CheckAllAnimationSamples();
                        _motor.BeginMoving(Vector2.right);
                        Wait(0.22f);
                        break;
                    case 2:
                        if (Time.time < _until) return;
                        Check(_motion.IsMoving && _motion.FacingDirection == Vector2.right, "真实移动切向右时应更新身体方向");
                        CheckCurrentRuntimeLayers(3, true, null);
                        Time.timeScale = 0f;
                        WaitReal(0.08d);
                        break;
                    case 3:
                        if (EditorApplication.timeSinceStartup < _realUntil) return;
                        _pausedBody = _body.position;
                        _pausedPhase = _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        _pausedCharacter = _character.sprite;
                        _pausedEffects = _occlusion.LayerRenderers.Select(layer => layer.sprite).ToArray();
                        _pausedAnchors = _occlusion.LayerRenderers.Select(layer => layer.transform.localPosition).ToArray();
                        WaitReal(0.25d);
                        break;
                    case 4:
                        if (EditorApplication.timeSinceStartup < _realUntil) return;
                        Check(Vector2.Distance(_body.position, _pausedBody) < 0.0001f && _character.sprite == _pausedCharacter &&
                            Mathf.Abs(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime - _pausedPhase) < 0.0001f,
                            "timeScale=0时身体、移动和Animator应冻结");
                        for (int i = 0; i < _pausedEffects.Length; i++)
                            Check(_occlusion.LayerRenderers[i].sprite == _pausedEffects[i] &&
                                Vector3.Distance(_occlusion.LayerRenderers[i].transform.localPosition, _pausedAnchors[i]) < 0.00001f,
                                "暂停时红点八帧与身体锚点也应冻结");
                        Time.timeScale = 1f;
                        _motor.Stop();
                        _motion.ResetMotion();
                        CapturePreview();
                        File.WriteAllText(Path.Combine(Output, "OcclusionChecks_PASS.txt"),
                            "PLAYER_SENSE_OCCLUSION_PASS\n" +
                            "场景五层与8帧图库、原物理、格高0.5及脚底稳定；未解锁/16感官组合/快速切换/闭眼隐藏；" +
                            "真实四向Animator的32 Walk与32 Idle采样和锚点；暂停冻结；Unity实际渲染preview.png。\n");
                        Debug.Log("PLAYER_SENSE_OCCLUSION_PASS：感官组合、显隐、动画锚点、暂停与实际渲染通过。");
                        Finish(0);
                        break;
                }
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(Output, "OcclusionChecks_ERROR.txt"), error.ToString());
                Debug.LogException(error);
                Finish(1);
            }
        }

        private static void BuildActor()
        {
            Time.timeScale = 1f;
            _actor = new GameObject("Isolated Sense Occlusion Check Player");
            _actor.SetActive(false);
            _motor = _actor.AddComponent<ActorMotor2D>();
            _body = _actor.GetComponent<Rigidbody2D>();
            _body.interpolation = RigidbodyInterpolation2D.None;
            _body.gravityScale = 0f;
            _body.constraints = RigidbodyConstraints2D.FreezeRotation;
            _circle = _actor.AddComponent<CircleCollider2D>();
            _circle.radius = 0.2f;
            _senses = _actor.AddComponent<SenseController>();
            _diamond = _actor.AddComponent<DiamondVisual>();
            _previewMaterial = new Material(Shader.Find("Sprites/Default"));
            _diamond.Configure(_previewMaterial, 0.125f, 0.015f, Color.white, 4.8f, 0.07f);
            var visual = new GameObject("Character Sprite", typeof(SpriteRenderer), typeof(Animator));
            visual.transform.SetParent(_actor.transform, false);
            _character = visual.GetComponent<SpriteRenderer>();
            _character.sprite = _library.characterFrames[0];
            _character.sharedMaterial = _previewMaterial;
            _character.sortingOrder = 12;
            _animator = visual.GetComponent<Animator>();
            _animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            _appearance = _actor.AddComponent<PlayerAppearance>();
            var data = new SerializedObject(_appearance);
            data.FindProperty("_senses").objectReferenceValue = _senses;
            data.FindProperty("_diamond").objectReferenceValue = _diamond;
            data.FindProperty("_renderer").objectReferenceValue = _character;
            data.FindProperty("_visionSprite").objectReferenceValue = _character.sprite;
            data.FindProperty("_spriteMaterial").objectReferenceValue = _previewMaterial;
            data.FindProperty("_spriteScale").floatValue = _scale;
            data.FindProperty("_spriteOffset").vector2Value = new Vector2(0f, _offsetY);
            data.ApplyModifiedPropertiesWithoutUndo();
            _motion = _actor.AddComponent<FourDirectionAnimator>();
            _motion.Configure(_animator);
            _occlusion = _actor.AddComponent<PlayerSenseOcclusion>();
            _occlusion.enabled = false;
            _occlusion.Configure(_library, _senses, _appearance, _motion);
            _actor.SetActive(true);
            _animator.Update(0f);
            _occlusion.Refresh();
        }

        private static void CheckUnclaimedAndCombinations()
        {
            foreach (var bit in SenseBits)
                Check(!_senses.TrySetEnabled(bit, true) && !_senses.IsEnabled(bit), "未解锁感官不能开启：" + bit);
            Check(!_character.enabled && _diamond.enabled && _occlusion.LayerRenderers.All(layer => !layer.enabled),
                "未获得视觉应仅保留菱形，全部身体遮挡隐藏");
            _senses.Unlock(SenseKind.Vision);
            _senses.TrySetEnabled(SenseKind.Vision, true);
            _occlusion.Refresh();
            Check(_character.enabled && _occlusion.LayerRenderers.All(layer => !layer.enabled),
                "默认关闭组件时，开启视觉也应只显示原人物");
            foreach (var bit in SenseBits) _senses.Unlock(bit);
            for (int mask = 0; mask < 16; mask++)
            {
                SetSenses((SenseKind)mask);
                Check(_occlusion.LayerRenderers.All(layer => !layer.enabled),
                    "默认关闭时，任何感官组合都不能重新显示马赛克");
            }
            SetSenses(SenseKind.Vision);
            _occlusion.enabled = true;
            _occlusion.Refresh();
            CheckCurrentRuntimeLayers(0, false, 0);
            Check(_occlusion.LayerRenderers.All(layer => layer.enabled), "其余三感未获得时，正面五部位都应被遮挡");
            foreach (var bit in SenseBits) _senses.Unlock(bit);
            for (int mask = 0; mask < 16; mask++)
            {
                SetSenses((SenseKind)mask);
                CheckCurrentRuntimeLayers(0, false, 0);
                Check(_body.simulated && _circle.enabled && _motor.enabled && _animator.enabled,
                    "任何感官组合都不能停用原移动、碰撞或Animator");
            }
            SetSenses(SenseKind.All);
            Check(_occlusion.LayerRenderers.All(layer => !layer.enabled), "四感全开应恢复原人物，没有残留遮挡");
            Debug.Log("OCCLUSION_SENSE_PASS：未解锁与全部16种感官组合通过。");
        }

        private static void CheckRapidChanges()
        {
            int children = _character.GetComponentsInChildren<Transform>(true).Length;
            for (int i = 0; i < 30; i++)
            {
                foreach (var bit in SenseBits) _senses.TryToggle(bit);
                _occlusion.Refresh();
                CheckCurrentRuntimeLayers(0, false, 0);
                _occlusion.enabled = false;
                Check(_occlusion.LayerRenderers.All(layer => !layer.enabled), "停用表现组件应隐藏全部层");
                _occlusion.enabled = true;
            }
            _occlusion.Configure(_library, _senses, _appearance, _motion);
            _occlusion.Configure(_library, _senses, _appearance, _motion);
            Check(_character.GetComponentsInChildren<Transform>(true).Length == children,
                "快速切换、重新启用或重接线不得重复创建遮挡层");
            SetSenses(SenseKind.Vision);
            _character.enabled = false;
            _occlusion.Refresh();
            Check(_occlusion.LayerRenderers.All(layer => !layer.enabled), "身体被其他流程隐藏时遮挡不能悬空");
            _appearance.Refresh();
            _occlusion.Refresh();
            CheckCurrentRuntimeLayers(0, false, 0);
        }

        private static void CheckAllAnimationSamples()
        {
            SetSenses(SenseKind.Vision);
            // Animator 真正采样身体 Sprite，再检查遮挡映射；不直接设置被测组件的私有相位。
            for (int row = 0; row < 4; row++)
            for (int effect = 0; effect < 8; effect++)
            {
                _animator.SetBool(FourDirectionAnimator.IsMovingParameter, true);
                _animator.SetFloat(FourDirectionAnimator.FacingXParameter, Directions[row].x);
                _animator.SetFloat(FourDirectionAnimator.FacingYParameter, Directions[row].y);
                _animator.Play("Walk", 0, (effect + 0.25f) / 8f);
                _animator.Update(0f);
                _occlusion.Refresh();
                Check(_character.sprite == _library.characterFrames[row * 4 + effect / 2], "真实 Walk 采样的身体步态或方向错误");
                CheckCurrentRuntimeLayers(row, true, effect);
            }
            _motion.ResetMotion();
            for (int row = 0; row < 4; row++)
            for (int effect = 0; effect < 8; effect++)
            {
                _animator.SetBool(FourDirectionAnimator.IsMovingParameter, false);
                _animator.SetFloat(FourDirectionAnimator.FacingXParameter, Directions[row].x);
                _animator.SetFloat(FourDirectionAnimator.FacingYParameter, Directions[row].y);
                _animator.Play("Idle", 0, (effect + 0.25f) / 8f);
                _animator.Update(0f);
                _occlusion.Refresh();
                Check(_character.sprite == _library.characterFrames[row * 4], "Idle 应使用该方向首步态");
                CheckCurrentRuntimeLayers(row, false, effect);
            }
            Debug.Log("OCCLUSION_ANCHOR_PASS：实际Animator四向32个Walk与32个Idle采样及八帧锚点均通过。");
        }

        private static void CheckCurrentRuntimeLayers(int row, bool walking, int? knownEffect)
        {
            _occlusion.Refresh();
            int bodyIndex = Array.IndexOf(_library.characterFrames, _character.sprite);
            Check(bodyIndex >= 0 && bodyIndex / 4 == row, "身体方向应与检查样本一致");
            int pose = walking ? bodyIndex % 4 : 0;
            var original = _character.sprite;
            for (int i = 0; i < _library.parts.Length; i++)
            {
                var part = _library.parts[i];
                var placement = part.directions[row];
                var layer = _occlusion.LayerRenderers[i];
                bool visible = _senses.IsEnabled(SenseKind.Vision) && placement.visible && !_senses.IsEnabled(part.sense);
                Check(layer.enabled == visible, part.id + " 的感官显隐错误");
                if (!visible) continue;
                if (knownEffect.HasValue)
                    Check(layer.sprite == part.frames[knownEffect.Value], part.id + " 八帧相位与身体步态不同步");
                else Check(part.frames.Contains(layer.sprite), part.id + " 应输出图库中的特效帧");
                Vector2 point = placement.centers[pose];
                Vector3 expected = new Vector3((point.x - 512f) / 1024f, (704f - point.y) / 1024f, 0f);
                Check(Vector3.Distance(layer.transform.localPosition, expected) < 0.00001f, part.id + " 应跟随该方向当前步态的原生像素锚点");
                Check(Vector3.Distance(layer.transform.localScale, new Vector3(placement.artExtent.x / part.baseArtExtent.x,
                    placement.artExtent.y / part.baseArtExtent.y, 1f)) < 0.00001f, part.id + " 方向尺寸比例错误");
                Check(Mathf.Abs(Mathf.DeltaAngle(layer.transform.localEulerAngles.z, placement.angles[pose])) < 0.001f,
                    part.id + " 抬手/末步角度错误");
                Check(layer.flipX == placement.mirrorX && layer.sortingOrder == _character.sortingOrder + placement.sortingOffset &&
                    layer.sharedMaterial == _character.sharedMaterial, part.id + " 镜像、层级或材质应跟随配置与身体");
            }
            Check(_character.sprite == original, "遮挡刷新不能重写身体Animator输出");
        }

        private static void SetSenses(SenseKind enabled)
        {
            foreach (var bit in SenseBits) _senses.TrySetEnabled(bit, (enabled & bit) != 0);
            _appearance.Refresh();
            _occlusion.Refresh();
        }

        private static void CapturePreview()
        {
            // 临时隔离场景中的八个角色由真实 SpriteRenderer 和新组件绘制，不用外部拼图冒充Unity渲染。
            _actor.transform.position = new Vector3(10000f, 10000f, 0f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int row = 0; row < 2; row++)
            for (int direction = 0; direction < 4; direction++)
            {
                var clone = Object.Instantiate(_actor);
                clone.name = "Preview " + Rows[direction] + (row == 0 ? " senses closed" : " senses open");
                clone.transform.position = new Vector3(-1.05f + 0.7f * direction, row == 0 ? 0.5f : -0.25f, 0f);
                clone.GetComponent<ActorMotor2D>().enabled = false;
                clone.GetComponent<Rigidbody2D>().simulated = false;
                var motion = clone.GetComponent<FourDirectionAnimator>();
                motion.enabled = false;
                var character = clone.GetComponent<PlayerAppearance>().CharacterRenderer;
                character.GetComponent<Animator>().enabled = false;
                character.sprite = _library.characterFrames[direction * 4];
                var senses = clone.GetComponent<SenseController>();
                foreach (var bit in SenseBits) senses.Unlock(bit);
                foreach (var bit in SenseBits) senses.TrySetEnabled(bit, row == 0 ? bit == SenseKind.Vision : true);
                var appearance = clone.GetComponent<PlayerAppearance>();
                appearance.Refresh();
                clone.GetComponent<PlayerSenseOcclusion>().Configure(_library, senses, appearance, motion);
                Label(font, Rows[direction], new Vector3(clone.transform.position.x, row == 0 ? 0.99f : 0.22f, 0f), 0.035f);
            }
            Label(font, "Hearing / Touch / Smell OFF", new Vector3(0f, 1.2f, 0f), 0.035f);
            Label(font, "All senses ON", new Vector3(0f, 0.36f, 0f), 0.035f);
            var camera = new GameObject("Occlusion Evidence Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0.3f, -10f);
            camera.orthographic = true;
            camera.orthographicSize = 1.05f;
            camera.aspect = 1.44f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.77f, 0.75f, 0.73f, 1f);
            var target = new RenderTexture(1440, 1000, 24);
            var pixels = new Texture2D(1440, 1000, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1440, 1000), 0, 0);
                pixels.Apply();
                var colors = pixels.GetPixels32();
                int dark = colors.Count(color => color.r < 60 && color.g < 60 && color.b < 60);
                int light = colors.Count(color => color.r > 215 && color.g > 215 && color.b > 215);
                int magenta = colors.Count(color => color.r > 220 && color.g < 30 && color.b > 220);
                Check(dark > 2000 && light > 2000 && magenta < colors.Length / 100,
                    "Unity离屏渲染应包含黑色遮挡和浅色人物，不能是空画面或丢失材质");
                File.WriteAllBytes(Path.Combine(Output, "preview.png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static void Label(Font font, string text, Vector3 position, float size)
        {
            var label = new GameObject("Preview Label", typeof(TextMesh)).GetComponent<TextMesh>();
            label.transform.position = position;
            label.text = text;
            label.font = font;
            label.fontSize = 36;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = new Color(0.12f, 0.10f, 0.10f, 1f);
            var renderer = label.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.sortingOrder = 100;
        }

        private static void Wait(float seconds) { _until = Time.time + seconds; _stage++; }
        private static void WaitReal(double seconds) { _realUntil = EditorApplication.timeSinceStartup + seconds; _stage++; }
        private static void Finish(int code)
        {
            Time.timeScale = 1f;
            EditorApplication.update -= Tick;
            EditorSettings.enterPlayModeOptionsEnabled = _savedOptionsEnabled;
            EditorSettings.enterPlayModeOptions = _savedOptions;
            EditorApplication.Exit(code);
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("人物感官遮挡检查失败：" + message);
        }
    }
}
