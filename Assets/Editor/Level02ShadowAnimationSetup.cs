using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTools
{
    /// <summary>仅补齐正式第二关已有注视者的黑影动画，不修改玩家、地图或怪物规则。</summary>
    [InitializeOnLoad]
    public static class Level02ShadowAnimationSetup
    {
        public const string ScenePath = "Assets/Scenes/Game/20_Level02_Snowfield.unity";
        private const string RequestName = ".Level02ShadowAnimation.request.json";
        private const int ExpectedMonsterCount = 11;
        private const string TargetPrefix = "World/Room Grid/Walls (1)/";
        private static readonly HashSet<string> TargetPaths = new HashSet<string>(new[]
        {
            TargetPrefix + "Trap", TargetPrefix + "Trap (1)", TargetPrefix + "Trap (2)",
            TargetPrefix + "Trap (3)", TargetPrefix + "Trap (4)", TargetPrefix + "Trap (5)",
            TargetPrefix + "Trap (6)", TargetPrefix + "Trap (7)",
            TargetPrefix + "PatrollingWatcher/Watcher", TargetPrefix + "PatrollingWatcher (1)/Watcher",
            TargetPrefix + "PatrollingWatcher (2)/Watcher"
        });
        private static double _nextPoll;

        [Serializable] private sealed class Request
        {
            public string backupDirectory;
            public string reportPath;
        }

        [Serializable] private sealed class Report
        {
            public bool success;
            public string scene;
            public string sceneBackup;
            public int monsterCount;
            public Vector2 playerWorldSize;
            public MonsterReport[] monsters;
            public bool originalConfigurationPreserved;
            public int protectedComponentCount;
            public string error;
            public string completedUtc;
        }

        [Serializable] private sealed class MonsterReport
        {
            public string path;
            public string prefab;
            public Vector2 beforeWorldSize;
            public Vector2 bodyWorldSize;
            public string body;
            public string upperBand;
            public string lowerBand;
        }

        private sealed class Target
        {
            public EnemyBrain Brain;
            public SpriteRenderer Body;
            public Vector3 Position;
            public Quaternion Rotation;
            public float ScaleZ;
            public Vector2 BeforeWorldSize;
            public Material Material;
            public int SortingLayer;
            public int SortingOrder;
            public bool Enabled;
            public bool ForceRenderingOff;
            public SpriteDrawMode DrawMode;
            public Vector2 Size;
            public SpriteSortPoint SortPoint;
            public SpriteMaskInteraction MaskInteraction;
        }

        static Level02ShadowAnimationSetup()
        {
            // 独立请求持续轮询，避免复用旧工具请求造成提前消费或错误接入其他关卡。
            if (!Application.isBatchMode) EditorApplication.update += PollRequest;
        }

        private static void PollRequest()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, RequestName);
            if (!File.Exists(path)) return;
            Request request = null;
            try
            {
                request = JsonUtility.FromJson<Request>(File.ReadAllText(path));
                if (request == null) throw new InvalidOperationException("第二关动画接入请求为空。");
                File.Move(path, path + ".processing");
                InstallCore(request);
                File.Delete(path + ".processing");
            }
            catch (Exception exception)
            {
                if (request != null) WriteReport(request, new Report { scene = ScenePath, error = exception.ToString() });
                Debug.LogException(exception);
            }
        }

        [MenuItem("Perception/补齐第二关黑影与马赛克动画")]
        public static void Install()
        {
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Level02ShadowAnimation"));
            InstallForChecks(output);
        }

        /// <summary>实时接入和隔离工程检查复用同一安装过程；不会重切资源或重建状态机。</summary>
        public static void InstallForChecks(string outputPath)
        {
            if (string.IsNullOrEmpty(outputPath)) throw new ArgumentException("需要备份和报告目录。", nameof(outputPath));
            var request = new Request
            {
                backupDirectory = Path.Combine(Path.GetFullPath(outputPath), "SceneBackups"),
                reportPath = Path.Combine(Path.GetFullPath(outputPath), "InstallResult.json")
            };
            try { InstallCore(request); }
            catch (Exception exception)
            {
                WriteReport(request, new Report { scene = ScenePath, error = exception.ToString() });
                throw;
            }
        }

        private static void InstallCore(Request request)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式，再保存第二关黑影素材接线。");
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimationSetup.ShadowControllerPath);
            Sprite[] shadowFrames = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimationSetup.ShadowTexturePath).OfType<Sprite>().ToArray();
            Sprite first = shadowFrames.SingleOrDefault(sprite => sprite.name == "Shadow_down_0");
            Sprite[] effects = AssetDatabase.LoadAllAssetsAtPath(ShadowMosaicBandsSetup.TexturePath).OfType<Sprite>().ToArray();
            if (controller == null || first == null || shadowFrames.Length != 16 ||
                controller.animationClips.Distinct().Count() != 8 || effects.Length != 8)
                throw new InvalidOperationException("缺少既有纯黑四方向状态机、十六帧身体或八帧紫红马赛克；未修改资源。");
            string[] directions = { "down", "up", "left", "right" };
            foreach (string direction in directions)
                for (int pose = 0; pose < 4; pose++)
                    if (shadowFrames.Count(sprite => sprite.name == "Shadow_" + direction + "_" + pose) != 1)
                        throw new InvalidOperationException("黑影切帧命名不完整，未修改场景。");
            for (int i = 0; i < 8; i++)
                if (effects.Count(sprite => sprite.name == "MosaicBand_" + i) != 1)
                    throw new InvalidOperationException("紫红马赛克切帧命名不完整，未修改场景。");

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                if (scene.path != ScenePath) throw new InvalidOperationException("拒绝将第二关接线应用到其他场景。");
                EnemyBrain[] allEnemies = FindInScene<EnemyBrain>(scene);
                EnemyBrain[] enemies = allEnemies.Where(IsTarget).ToArray();
                if (enemies.Length != ExpectedMonsterCount || allEnemies.Length != ExpectedMonsterCount ||
                    enemies.Select(enemy => HierarchyPath(enemy.transform)).Distinct().Count() != ExpectedMonsterCount)
                    throw new InvalidOperationException("第二关应有 " + ExpectedMonsterCount + " 只指定注视者，实际 " + enemies.Length + "；数量变化时先确认范围。");
                Vector2 targetSize = GetPlayerWorldSize(scene);
                Target[] targets = enemies.Select(enemy => CaptureTarget(enemy, scene)).ToArray();
                Dictionary<Component, string> protectedComponents = CaptureProtectedComponents(scene, targets);
                string backup = BackupLiveScene(scene, request.backupDirectory);
                var results = new List<MonsterReport>();
                foreach (Target target in targets)
                {
                    SpriteRenderer body = target.Body;
                    Undo.RecordObject(body, "第二关补齐黑影素材");
                    Undo.RecordObject(body.transform, "第二关黑影匹配玩家尺寸");
                    body.sprite = first;
                    body.color = Color.white;
                    body.flipX = body.flipY = false;
                    body.size = target.Size;
                    MatchWorldSize(body, targetSize);
                    Animator animator = body.GetComponent<Animator>();
                    if (animator == null) animator = Undo.AddComponent<Animator>(body.gameObject);
                    Undo.RecordObject(animator, "第二关接入四方向状态机");
                    animator.runtimeAnimatorController = controller;
                    animator.applyRootMotion = false;
                    animator.updateMode = AnimatorUpdateMode.Normal;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.enabled = true;
                    FourDirectionAnimator driver = target.Brain.GetComponent<FourDirectionAnimator>();
                    if (driver == null) driver = Undo.AddComponent<FourDirectionAnimator>(target.Brain.gameObject);
                    Undo.RecordObject(driver, "第二关绑定真实位移动画");
                    driver.Configure(animator);
                    driver.enabled = true;
                    ShadowMosaicBandsSetup.ConfigureForBody(body, driver);
                    ShadowMosaicBands bands = body.GetComponent<ShadowMosaicBands>();
                    bands.enabled = true;
                    bands.Refresh();
                    foreach (Component component in new Component[] { body, body.transform, animator, driver, bands })
                    {
                        EditorUtility.SetDirty(component);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                    }
                    AssertTarget(target, controller, targetSize);
                    results.Add(new MonsterReport
                    {
                        path = HierarchyPath(target.Brain.transform),
                        prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(target.Brain.gameObject),
                        beforeWorldSize = target.BeforeWorldSize,
                        bodyWorldSize = WorldSize(body), body = HierarchyPath(body.transform),
                        upperBand = HierarchyPath(bands.UpperRenderer.transform),
                        lowerBand = HierarchyPath(bands.LowerRenderer.transform)
                    });
                }
                foreach (KeyValuePair<Component, string> pair in protectedComponents)
                    if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                        throw new InvalidOperationException("原 AI、碰撞、巡逻、玩家或地图组件发生变化，未保存：" + (pair.Key != null ? HierarchyPath(pair.Key.transform) + "/" + pair.Key.GetType().Name : "对象被移除"));
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("第二关黑影接线后的场景保存失败。");
                AssetDatabase.SaveAssets();
                WriteReport(request, new Report
                {
                    success = true, scene = ScenePath, sceneBackup = backup, monsterCount = results.Count,
                    playerWorldSize = targetSize, monsters = results.ToArray(),
                    originalConfigurationPreserved = true, protectedComponentCount = protectedComponents.Count,
                    completedUtc = DateTime.UtcNow.ToString("O")
                });
                Debug.Log("LEVEL02_SHADOW_ANIMATION_INSTALL_PASS：第二关 " + results.Count + " 只怪物已接纯黑四向动画和上下紫红条带，玩家、雪人、地图与原 AI/物理保持。");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static bool IsTarget(EnemyBrain enemy)
        {
            if (enemy.GetComponent<DarknessWatcher>() != null || enemy.GetComponent<VisionLink>() == null ||
                enemy.transform.Find("Body")?.GetComponent<SpriteRenderer>() == null) return false;
            // 巡逻预制体内的 Watcher 是嵌套实例，按已确认层级定位，不能只按最近预制体根筛选。
            return TargetPaths.Contains(HierarchyPath(enemy.transform));
        }

        private static Target CaptureTarget(EnemyBrain enemy, Scene scene)
        {
            SpriteRenderer body = enemy.transform.Find("Body").GetComponent<SpriteRenderer>();
            var linkData = new SerializedObject(enemy.GetComponent<VisionLink>());
            VisionSensor observer = linkData.FindProperty("_observer").objectReferenceValue as VisionSensor;
            if (body.sprite == null || body.drawMode != SpriteDrawMode.Simple || enemy.GetComponent<Rigidbody2D>() == null ||
                enemy.GetComponent<ActorMotor2D>() == null || observer == null || observer.gameObject.scene != scene)
                throw new InvalidOperationException("第二关注视者缺少原有图片、刚体、移动或本场景观察者：" + HierarchyPath(enemy.transform));
            return new Target
            {
                Brain = enemy, Body = body, Position = body.transform.localPosition, Rotation = body.transform.localRotation,
                ScaleZ = body.transform.localScale.z, BeforeWorldSize = WorldSize(body),
                Material = body.sharedMaterial, SortingLayer = body.sortingLayerID, SortingOrder = body.sortingOrder,
                Enabled = body.enabled, ForceRenderingOff = body.forceRenderingOff, DrawMode = body.drawMode,
                Size = body.size, SortPoint = body.spriteSortPoint, MaskInteraction = body.maskInteraction
            };
        }

        private static Dictionary<Component, string> CaptureProtectedComponents(Scene scene, Target[] targets)
        {
            var result = new Dictionary<Component, string>();
            foreach (Component component in FindInScene<Component>(scene))
            {
                if (component == null) continue;
                bool allowed = targets.Any(target =>
                    (component.gameObject == target.Brain.gameObject && component is FourDirectionAnimator) ||
                    (component.gameObject == target.Body.gameObject && (component is SpriteRenderer || component is Transform || component is Animator || component is ShadowMosaicBands)) ||
                    IsBandChild(component.transform, target.Body.transform));
                if (!allowed) result.Add(component, EditorJsonUtility.ToJson(component));
            }
            return result;
        }

        private static bool IsBandChild(Transform transform, Transform body)
        {
            Transform upper = body.Find("Mosaic Band - Upper");
            Transform lower = body.Find("Mosaic Band - Lower");
            return (upper != null && (transform == upper || transform.IsChildOf(upper))) ||
                (lower != null && (transform == lower || transform.IsChildOf(lower)));
        }

        private static void AssertTarget(Target target, RuntimeAnimatorController controller, Vector2 targetSize)
        {
            SpriteRenderer body = target.Body;
            FourDirectionAnimator driver = target.Brain.GetComponent<FourDirectionAnimator>();
            ShadowMosaicBands bands = body.GetComponent<ShadowMosaicBands>();
            if (body.transform.localPosition != target.Position || body.transform.localRotation != target.Rotation ||
                !Mathf.Approximately(body.transform.localScale.z, target.ScaleZ) ||
                body.sharedMaterial != target.Material || body.sortingLayerID != target.SortingLayer || body.sortingOrder != target.SortingOrder ||
                body.enabled != target.Enabled || body.forceRenderingOff != target.ForceRenderingOff || body.drawMode != target.DrawMode ||
                body.size != target.Size || body.spriteSortPoint != target.SortPoint || body.maskInteraction != target.MaskInteraction)
                throw new InvalidOperationException("原身体位置、材质、排序或显隐配置发生变化，未保存：" + HierarchyPath(body.transform));
            if ((WorldSize(body) - targetSize).sqrMagnitude > 0.00000001f || driver == null ||
                driver.VisualAnimator != body.GetComponent<Animator>() || driver.VisualAnimator.runtimeAnimatorController != controller ||
                bands == null || bands.UpperRenderer == null || bands.LowerRenderer == null ||
                bands.UpperRenderer.transform.parent != body.transform || bands.LowerRenderer.transform.parent != body.transform)
                throw new InvalidOperationException("黑影尺寸、状态机或两道条带验证失败：" + HierarchyPath(body.transform));
        }

        private static Vector2 GetPlayerWorldSize(Scene scene)
        {
            PlayerAppearance[] players = FindInScene<PlayerAppearance>(scene);
            if (players.Length != 1) throw new InvalidOperationException("第二关需要且只能有一个 PlayerAppearance。");
            PlayerAppearance player = players[0];
            var data = new SerializedObject(player);
            Sprite sprite = data.FindProperty("_visionSprite").objectReferenceValue as Sprite;
            SpriteRenderer image = player.CharacterRenderer;
            if (sprite == null || image == null || image.transform.parent != player.transform)
                throw new InvalidOperationException("第二关玩家图片引用或直属子节点不完整，未改动玩家。");
            // 视觉刷新按 _spriteScale 恢复缩放，因此读取玩家配置，避免隐藏状态下的旧 Transform 尺寸。
            float scale = Mathf.Abs(data.FindProperty("_spriteScale").floatValue);
            return new Vector2(sprite.bounds.size.x * player.transform.TransformVector(image.transform.localRotation * Vector3.right * scale).magnitude,
                sprite.bounds.size.y * player.transform.TransformVector(image.transform.localRotation * Vector3.up * scale).magnitude);
        }

        private static Vector2 WorldSize(SpriteRenderer body) => new Vector2(
            body.sprite.bounds.size.x * body.transform.TransformVector(Vector3.right).magnitude,
            body.sprite.bounds.size.y * body.transform.TransformVector(Vector3.up).magnitude);

        private static void MatchWorldSize(SpriteRenderer body, Vector2 target)
        {
            Transform visual = body.transform;
            float width = body.sprite.bounds.size.x * visual.parent.TransformVector(visual.localRotation * Vector3.right).magnitude;
            float height = body.sprite.bounds.size.y * visual.parent.TransformVector(visual.localRotation * Vector3.up).magnitude;
            if (width <= 0f || height <= 0f || target.x <= 0f || target.y <= 0f)
                throw new InvalidOperationException("黑影或玩家尺寸无效。");
            Vector3 scale = visual.localScale;
            visual.localScale = new Vector3((scale.x < 0f ? -1f : 1f) * target.x / width,
                (scale.y < 0f ? -1f : 1f) * target.y / height, scale.z);
        }

        private static string BackupLiveScene(Scene scene, string directory)
        {
            if (string.IsNullOrEmpty(directory)) throw new InvalidOperationException("需要第二关当前内存场景的备份目录。");
            Directory.CreateDirectory(directory);
            string name = "第二关黑影补接前_含未保存编辑_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            string temporary = "Assets/" + name;
            if (!EditorSceneManager.SaveScene(scene, temporary, true)) throw new InvalidOperationException("无法备份当前内存场景，未修改接线。");
            string source = Path.Combine(Application.dataPath, name);
            string destination = Path.Combine(directory, name);
            File.Copy(source, destination, false);
            if (File.Exists(source + ".meta")) File.Copy(source + ".meta", destination + ".meta", false);
            AssetDatabase.DeleteAsset(temporary);
            return destination;
        }

        private static T[] FindInScene<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static string HierarchyPath(Transform transform) => transform.parent == null ? transform.name : HierarchyPath(transform.parent) + "/" + transform.name;

        private static void WriteReport(Request request, Report report)
        {
            if (string.IsNullOrEmpty(request.reportPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(request.reportPath)));
            File.WriteAllText(request.reportPath, JsonUtility.ToJson(report, true));
        }
    }
}
