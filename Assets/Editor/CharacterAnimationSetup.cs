using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>切帧、生成状态机并增量接线，不重建地图、移动组件或怪物规则。</summary>
    [InitializeOnLoad]
    public static class CharacterAnimationSetup
    {
        public const string PlayerTexturePath = "Assets/Art/Characters/Player/walk_outline_3px.png";
        public const string ShadowTexturePath = "Assets/Art/Characters/Shadow/walk_black.png";
        public const string PlayerControllerPath = "Assets/Art/Characters/Player/PlayerOutlined.controller";
        public const string ShadowControllerPath = "Assets/Art/Characters/Shadow/ShadowMonster.controller";
        public const string MainScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string RequestName = "CharacterAnimationInstall.request.json";
        private static readonly string[] Directions = { "down", "up", "left", "right" };
        private static readonly string[] ClipDirections = { "Down", "Up", "Left", "Right" };
        private static readonly Vector2[] Positions = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
        private const int CellWidth = 1024;
        private const int CellHeight = 1408;

        [Serializable]
        private sealed class InstallRequest
        {
            public string backupDirectory;
            public string reportPath;
            public bool levelOneOnly;
            public bool matchMonsterSizeOnly;
        }

        [Serializable]
        private sealed class InstallReport
        {
            public bool success;
            public string scene;
            public string player;
            public string shadowMonster;
            public string[] shadowMonsters;
            public int monsterCount;
            public string sceneBackup;
            public string error;
            public string completedUtc;
            public SizeSceneReport[] sizeScenes;
        }

        [Serializable]
        private sealed class SizeSceneReport
        {
            public string scene;
            public string sceneBackup;
            public Vector2 playerWorldSize;
            public SizeMonsterReport[] monsters;
        }

        [Serializable]
        private sealed class SizeMonsterReport
        {
            public string path;
            public Vector2 beforeWorldSize;
            public Vector2 afterWorldSize;
        }

        static CharacterAnimationSetup()
        {
            // 正式工程导入后在 Unity 自己的主线程执行，保留内存中尚未保存的场景内容。
            if (!Application.isBatchMode) EditorApplication.delayCall += TryInstallRequested;
        }

        private static void TryInstallRequested()
        {
            string requestPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, RequestName);
            if (!File.Exists(requestPath)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += TryInstallRequested;
                return;
            }
            InstallRequest request = JsonUtility.FromJson<InstallRequest>(File.ReadAllText(requestPath));
            // 先移走请求，避免 AssetDatabase 刷新造成同一安装重复执行。
            File.Move(requestPath, requestPath + ".processing");
            try
            {
                if (request.matchMonsterSizeOnly) MatchMonsterSizesCore(request);
                else if (request.levelOneOnly) InstallLevelOneCore(request);
                else InstallCore(request);
                File.Delete(requestPath + ".processing");
            }
            catch (Exception exception)
            {
                WriteReport(request, new InstallReport { success = false, error = exception.ToString() });
                Debug.LogException(exception);
            }
        }

        [MenuItem("Perception/接入人物与第四关黑影动画")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式再接入人物动画。");
            var request = new InstallRequest
            {
                backupDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SceneBackups")),
                reportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../CharacterAnimationInstallResult.json"))
            };
            InstallCore(request);
        }

        private static void InstallCore(InstallRequest request)
        {
            Sprite[] playerSprites = ImportSprites(PlayerTexturePath, "Player");
            Sprite[] shadowSprites = ImportSprites(ShadowTexturePath, "Shadow");
            AnimatorController playerController = BuildController(PlayerControllerPath, playerSprites);
            AnimatorController shadowController = BuildController(ShadowControllerPath, shadowSprites);

            Scene main = SceneManager.GetSceneByPath(MainScenePath);
            bool openedForInstall = !main.IsValid() || !main.isLoaded;
            if (openedForInstall)
                main = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            // 先校验唯一接入对象，找不到时拒绝把别的怪物换成黑影。
            PlayerAppearance[] players = FindInScene<PlayerAppearance>(main);
            if (players.Length != 1) throw new InvalidOperationException("正式场景需要且只能有一个 PlayerAppearance。");
            DarknessWatcher shadow = FindLevelFourShadow(main);
            if (FindInScene<PlayerRespawn>(main).Length != 1)
                throw new InvalidOperationException("正式场景需要唯一 PlayerRespawn，用于排除短距离传送采样。");
            if (shadow.GetComponentInChildren<SpriteRenderer>(true) == null || shadow.GetComponent<DarknessWatcherPresenter>() == null)
                throw new InvalidOperationException("第四关怪物缺少原有图片或 Presenter，未修改场景。");
            string backup = BackupLiveScene(main, request.backupDirectory);

            ConfigurePlayer(players[0], playerController, playerSprites[0]);
            ConfigureShadow(shadow, shadowController, shadowSprites[0]);
            EditorSceneManager.MarkSceneDirty(main);
            if (!EditorSceneManager.SaveScene(main)) throw new InvalidOperationException("人物动画接线后的场景保存失败。");
            AssetDatabase.SaveAssets();
            WriteReport(request, new InstallReport
            {
                success = true,
                scene = MainScenePath,
                player = HierarchyPath(players[0].transform),
                shadowMonster = HierarchyPath(shadow.transform),
                sceneBackup = backup,
                completedUtc = DateTime.UtcNow.ToString("O")
            });
            if (openedForInstall) EditorSceneManager.CloseScene(main, true);
            Debug.Log("CHARACTER_ANIMATION_INSTALL_PASS：描边主角与第四关纯黑怪物已接入，视觉显隐沿用原系统。");
        }

        [MenuItem("Perception/接入第一关黑影动画")]
        public static void InstallLevelOne()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式再接入人物动画。");
            InstallLevelOneCore(new InstallRequest
            {
                levelOneOnly = true,
                backupDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../LevelOneShadowBackups")),
                reportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../LevelOneShadowInstallResult.json"))
            });
        }

        private static void InstallLevelOneCore(InstallRequest request)
        {
            // 复用已验证的纯黑资源，不重新切片、不触碰玩家或第四关动画。
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ShadowControllerPath);
            Sprite first = AssetDatabase.LoadAllAssetsAtPath(ShadowTexturePath).OfType<Sprite>()
                .SingleOrDefault(sprite => sprite.name == "Shadow_down_0");
            if (controller == null || first == null || controller.animationClips.Distinct().Count() != 8)
                throw new InvalidOperationException("缺少已接入的纯黑动画资源。");
            foreach (AnimationClip clip in controller.animationClips.Distinct())
                if (!Mathf.Approximately(clip.length, 0.8f) || !Mathf.Approximately(clip.frameRate, 5f))
                    throw new InvalidOperationException("纯黑动画节奏应为每帧 200 毫秒、周期 0.8 秒。");

            string firstScenePath = GameSceneCatalog.GetPath(GameSceneId.Level01SunlitCourtyard);
            Scene scene = SceneManager.GetSceneByPath(firstScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(firstScenePath, OpenSceneMode.Additive);
            EnemyBrain[] enemies = FindInScene<EnemyBrain>(scene).Where(IsOrdinaryWatcher).ToArray();
            if (enemies.Length == 0)
            {
                // 新第一关目前只有流程骨架；既有可玩内容仍在旧整合场景中，按原对象组精确接线。
                if (opened) EditorSceneManager.CloseScene(scene, true);
                scene = SceneManager.GetSceneByPath(MainScenePath);
                opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
                enemies = FindInScene<EnemyBrain>(scene).Where(enemy => IsOrdinaryWatcher(enemy)
                    && enemy.transform.parent != null && HierarchyPath(enemy.transform.parent) == "World/Room Grid/Walls").ToArray();
                if (enemies.Length != 8)
                    throw new InvalidOperationException("旧整合第一关应有八只指定 Watcher，数量变化时请重新确认接入范围。");
            }

            var protectedComponents = new Dictionary<Component, string>();
            foreach (EnemyBrain enemy in enemies)
            {
                SpriteRenderer image = enemy.transform.Find("Body")?.GetComponent<SpriteRenderer>();
                var link = enemy.GetComponent<VisionLink>();
                var observer = link != null ? new SerializedObject(link).FindProperty("_observer").objectReferenceValue as VisionSensor : null;
                if (image == null || enemy.GetComponent<Rigidbody2D>() == null || enemy.GetComponent<ActorMotor2D>() == null
                    || observer == null || observer.gameObject.scene != scene)
                    throw new InvalidOperationException("第一关注视者缺少原有图片、刚体、移动或本场景观察者引用：" + enemy.name);
                foreach (Component component in enemy.GetComponents<Component>())
                    if (component != null && !(component is FourDirectionAnimator))
                        protectedComponents.Add(component, EditorJsonUtility.ToJson(component));
            }
            string backup = BackupLiveScene(scene, request.backupDirectory);
            foreach (EnemyBrain enemy in enemies)
            {
                SpriteRenderer image = enemy.transform.Find("Body").GetComponent<SpriteRenderer>();
                image.sprite = first;
                image.color = Color.white;
                image.flipX = image.flipY = false;
                MatchSpriteSizeToPlayer(image, scene);
                ConfigureAnimator(enemy.gameObject, image, controller);
                PrefabUtility.RecordPrefabInstancePropertyModifications(image);
                PrefabUtility.RecordPrefabInstancePropertyModifications(image.transform);
                var driver = enemy.GetComponent<FourDirectionAnimator>();
                if (driver.VisualAnimator != image.GetComponent<Animator>() || driver.VisualAnimator.runtimeAnimatorController != controller)
                    throw new InvalidOperationException("第一关动画引用验证失败：" + enemy.name);
            }
            foreach (var pair in protectedComponents)
                if (EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new InvalidOperationException("原注视者规则或物理配置发生变化，未保存：" + pair.Key.name + "/" + pair.Key.GetType().Name);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("第一关动画场景保存失败。");
            AssetDatabase.SaveAssets();
            WriteReport(request, new InstallReport
            {
                success = true, scene = scene.path,
                shadowMonsters = enemies.Select(enemy => HierarchyPath(enemy.transform)).ToArray(),
                monsterCount = enemies.Length, sceneBackup = backup, completedUtc = DateTime.UtcNow.ToString("O")
            });
            if (opened) EditorSceneManager.CloseScene(scene, true);
            Debug.Log("LEVEL_ONE_SHADOW_ANIMATION_PASS：第一关 " + enemies.Length + " 只注视者接入纯黑四方向动画，原物理、追逐和显隐配置保持。");
        }

        private static bool IsOrdinaryWatcher(EnemyBrain enemy)
        {
            return enemy.GetComponent<DarknessWatcher>() == null &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(enemy.gameObject) == "Assets/Prefabs/Enemies/Watcher.prefab";
        }

        [MenuItem("Perception/统一黑影与玩家尺寸")]
        public static void MatchMonsterSizes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式再统一图片尺寸。");
            MatchMonsterSizesCore(new InstallRequest
            {
                matchMonsterSizeOnly = true,
                backupDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../MonsterSizeBackups")),
                reportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../MonsterSizeResult.json"))
            });
        }

        private static void MatchMonsterSizesCore(InstallRequest request)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ShadowControllerPath);
            if (controller == null) throw new InvalidOperationException("缺少已接入的纯黑动画控制器。");
            var paths = new List<string> { MainScenePath };
            for (int i = 0; i < GameSceneCatalog.Count; i++) paths.Add(GameSceneCatalog.GetAt(i).Path);
            var reports = new List<SizeSceneReport>();
            int count = 0;
            foreach (string path in paths.Distinct())
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                // 只处理已引用黑影动画的场景；不向其他关卡新增怪物。
                if (opened && !AssetDatabase.GetDependencies(path).Contains(ShadowControllerPath)) continue;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    FourDirectionAnimator[] actors = FindInScene<FourDirectionAnimator>(scene).Where(actor =>
                        actor.VisualAnimator != null && actor.VisualAnimator.runtimeAnimatorController == controller).ToArray();
                    if (actors.Length == 0) continue;
                    Vector2 targetSize = GetPlayerWorldSize(scene);
                    SpriteRenderer[] images = actors.Select(actor => actor.VisualAnimator.GetComponent<SpriteRenderer>()).ToArray();
                    if (images.Any(image => image == null || image.sprite == null))
                        throw new InvalidOperationException("黑影缺少图片，未修改尺寸：" + path);
                    var protectedComponents = new Dictionary<Component, string>();
                    foreach (FourDirectionAnimator actor in actors)
                    {
                        foreach (Component component in actor.GetComponents<Component>())
                            if (component != null) protectedComponents[component] = EditorJsonUtility.ToJson(component);
                        protectedComponents[actor.VisualAnimator] = EditorJsonUtility.ToJson(actor.VisualAnimator);
                    }
                    foreach (SpriteRenderer image in images)
                    {
                        if (images.Any(other => other != image && other.transform.IsChildOf(image.transform)))
                            throw new InvalidOperationException("黑影图片不能互为父子节点，未修改尺寸。");
                        protectedComponents[image] = EditorJsonUtility.ToJson(image);
                    }
                    string backup = BackupLiveScene(scene, request.backupDirectory);
                    var monsters = new List<SizeMonsterReport>();
                    foreach (SpriteRenderer image in images)
                    {
                        Vector2 before = GetSpriteWorldSize(image);
                        Vector3 position = image.transform.localPosition;
                        Quaternion rotation = image.transform.localRotation;
                        Undo.RecordObject(image.transform, "黑影尺寸与玩家一致");
                        MatchSpriteSizeToPlayer(image, scene);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(image.transform);
                        Vector2 after = GetSpriteWorldSize(image);
                        if ((after - targetSize).sqrMagnitude > 0.00000001f
                            || image.transform.localPosition != position || image.transform.localRotation != rotation)
                            throw new InvalidOperationException("黑影图片尺寸或位置验证失败：" + HierarchyPath(image.transform));
                        monsters.Add(new SizeMonsterReport
                        {
                            path = HierarchyPath(image.transform), beforeWorldSize = before, afterWorldSize = after
                        });
                    }
                    foreach (var pair in protectedComponents)
                        if (EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                            throw new InvalidOperationException("黑影原有物理、规则或动画配置发生变化，未保存：" + pair.Key.name);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("统一尺寸后场景保存失败：" + path);
                    reports.Add(new SizeSceneReport
                    {
                        scene = path, sceneBackup = backup, playerWorldSize = targetSize, monsters = monsters.ToArray()
                    });
                    count += actors.Length;
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
            if (count == 0) throw new InvalidOperationException("未找到已经接入纯黑动画的怪物。");
            WriteReport(request, new InstallReport
            {
                success = true, monsterCount = count, sizeScenes = reports.ToArray(), completedUtc = DateTime.UtcNow.ToString("O")
            });
            Debug.Log("MONSTER_SIZE_MATCH_PASS：" + count + " 个黑影图片已与各自场景玩家世界宽高一致。");
        }

        private static Vector2 GetPlayerWorldSize(Scene scene)
        {
            PlayerAppearance[] players = FindInScene<PlayerAppearance>(scene);
            if (players.Length != 1) throw new InvalidOperationException("统一尺寸需要本场景唯一玩家：" + scene.path);
            PlayerAppearance player = players[0];
            SpriteRenderer image = player.CharacterRenderer;
            var data = new SerializedObject(player);
            Sprite sprite = data.FindProperty("_visionSprite").objectReferenceValue as Sprite;
            if (image == null || sprite == null || image.transform.parent != player.transform)
                throw new InvalidOperationException("玩家图片必须是 PlayerAppearance 的直属子节点：" + scene.path);
            // Refresh 会恢复 _spriteScale；用序列化配置计算实际游戏尺寸，避免隐藏状态下的旧缩放。
            float scale = Mathf.Abs(data.FindProperty("_spriteScale").floatValue);
            return new Vector2(
                sprite.bounds.size.x * player.transform.TransformVector(image.transform.localRotation * Vector3.right * scale).magnitude,
                sprite.bounds.size.y * player.transform.TransformVector(image.transform.localRotation * Vector3.up * scale).magnitude);
        }

        private static Vector2 GetSpriteWorldSize(SpriteRenderer image)
        {
            return new Vector2(image.sprite.bounds.size.x * image.transform.TransformVector(Vector3.right).magnitude,
                image.sprite.bounds.size.y * image.transform.TransformVector(Vector3.up).magnitude);
        }

        private static void MatchSpriteSizeToPlayer(SpriteRenderer image, Scene scene)
        {
            Vector2 target = GetPlayerWorldSize(scene);
            Transform visual = image.transform;
            if (image.sprite == null || visual.parent == null) throw new InvalidOperationException("黑影缺少图片子节点。");
            float width = image.sprite.bounds.size.x * visual.parent.TransformVector(visual.localRotation * Vector3.right).magnitude;
            float height = image.sprite.bounds.size.y * visual.parent.TransformVector(visual.localRotation * Vector3.up).magnitude;
            if (width <= 0f || height <= 0f || target.x <= 0f || target.y <= 0f)
                throw new InvalidOperationException("玩家或黑影尺寸无效，未修改图片。");
            // 只改图片子节点，抵消父级缩放；根节点、碰撞体和活动区保持原样。
            Vector3 scale = visual.localScale;
            visual.localScale = new Vector3((scale.x < 0f ? -1f : 1f) * target.x / width,
                (scale.y < 0f ? -1f : 1f) * target.y / height, scale.z);
        }

        private static string BackupLiveScene(Scene scene, string backupDirectory)
        {
            Directory.CreateDirectory(backupDirectory);
            string name = "人物动画接入前_含未保存编辑_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            string temporaryPath = "Assets/" + name;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(temporaryPath) != null)
                throw new InvalidOperationException("场景备份名冲突，未执行接线。");
            if (!EditorSceneManager.SaveScene(scene, temporaryPath, true))
                throw new InvalidOperationException("无法备份当前场景，未执行接线。");
            string destination = Path.Combine(backupDirectory, name);
            string temporaryAbsolutePath = Path.Combine(Application.dataPath, name);
            File.Copy(temporaryAbsolutePath, destination, false);
            if (File.Exists(temporaryAbsolutePath + ".meta")) File.Copy(temporaryAbsolutePath + ".meta", destination + ".meta", false);
            AssetDatabase.DeleteAsset(temporaryPath);
            return destination;
        }

        private static T[] FindInScene<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        }

        private static DarknessWatcher FindLevelFourShadow(Scene scene)
        {
            // 当前数字谜题的活动区原点；另一只在约 (210,84)，不能批量替换同类预制体。
            var candidates = FindInScene<DarknessWatcher>(scene).Where(watcher =>
            {
                var area = new SerializedObject(watcher).FindProperty("_activityArea").objectReferenceValue as Collider2D;
                return watcher.transform.parent != null && watcher.transform.parent.name == "DarknessWatcher"
                    && watcher.name == "Darkness Watcher" && area != null
                    && Vector2.Distance(area.transform.position, new Vector2(185.11218f, 6.33919f)) < 2f;
            }).ToArray();
            if (candidates.Length != 1)
                throw new InvalidOperationException("无法唯一定位第四关数字谜题的暗视觉怪物，未修改场景。请保持活动区位置或更新接线定位。");
            return candidates[0];
        }

        private static Sprite[] ImportSprites(string path, string prefix)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("缺少人物图：" + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 8192;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            var slices = new SpriteMetaData[16];
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
                slices[row * 4 + col] = new SpriteMetaData
                {
                    name = prefix + "_" + Directions[row] + "_" + col,
                    rect = new Rect(col * CellWidth, (3 - row) * CellHeight, CellWidth, CellHeight),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            importer.spritesheet = slices;
            importer.SaveAndReimport();
            Sprite[] loaded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            return slices.Select(slice => loaded.Single(sprite => sprite.name == slice.name)).ToArray();
        }

        private static AnimatorController BuildController(string path, Sprite[] sprites)
        {
            string directory = Path.GetDirectoryName(path).Replace('\\', '/');
            string animations = directory + "/Animations";
            if (!AssetDatabase.IsValidFolder(animations)) AssetDatabase.CreateFolder(directory, "Animations");
            var idleClips = new AnimationClip[4];
            var walkClips = new AnimationClip[4];
            for (int i = 0; i < 4; i++)
            {
                idleClips[i] = BuildClip(animations + "/Idle_" + ClipDirections[i] + ".anim", sprites, i, false);
                walkClips[i] = BuildClip(animations + "/Walk_" + ClipDirections[i] + ".anim", sprites, i, true);
            }
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null) return controller;
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(FourDirectionAnimator.IsMovingParameter, AnimatorControllerParameterType.Bool);
            controller.AddParameter(FourDirectionAnimator.FacingXParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(FourDirectionAnimator.FacingYParameter, AnimatorControllerParameterType.Float);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle", new Vector3(240, 80));
            var walk = machine.AddState("Walk", new Vector3(480, 80));
            idle.motion = BuildBlendTree(controller, "IdleDirections", idleClips);
            walk.motion = BuildBlendTree(controller, "WalkDirections", walkClips);
            machine.defaultState = idle;
            ConfigureTransition(idle.AddTransition(walk), AnimatorConditionMode.If);
            ConfigureTransition(walk.AddTransition(idle), AnimatorConditionMode.IfNot);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip BuildClip(string path, Sprite[] sprites, int direction, bool walking)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.frameRate = 5f;
            clip.name = Path.GetFileNameWithoutExtension(path);
            // Sprite 曲线的末帧会自动保持一个采样间隔；四个关键帧即可得到 0.8 秒。
            var keys = new ObjectReferenceKeyframe[walking ? 4 : 2];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = walking ? i * 0.2f : i * 0.6f,
                    value = sprites[direction * 4 + (walking ? i % 4 : 0)]
                };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.startTime = 0f;
            settings.stopTime = 0.8f;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static BlendTree BuildBlendTree(AnimatorController controller, string name, AnimationClip[] clips)
        {
            var tree = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = FourDirectionAnimator.FacingXParameter,
                blendParameterY = FourDirectionAnimator.FacingYParameter,
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            for (int i = 0; i < clips.Length; i++) tree.AddChild(clips[i], Positions[i]);
            return tree;
        }

        private static void ConfigureTransition(AnimatorStateTransition transition, AnimatorConditionMode mode)
        {
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.AddCondition(mode, 0f, FourDirectionAnimator.IsMovingParameter);
        }

        private static void ConfigurePlayer(PlayerAppearance appearance, AnimatorController controller, Sprite firstSprite)
        {
            var data = new SerializedObject(appearance);
            var oldSprite = data.FindProperty("_visionSprite").objectReferenceValue as Sprite;
            float scale = data.FindProperty("_spriteScale").floatValue;
            float height = oldSprite != null ? oldSprite.bounds.size.y * scale : 0.25f;
            Transform existing = appearance.transform.Find("Character Sprite");
            var visual = existing != null ? existing.gameObject : new GameObject("Character Sprite");
            if (existing == null) { Undo.RegisterCreatedObjectUndo(visual, "接入人物动画"); visual.transform.SetParent(appearance.transform, false); }
            SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = Undo.AddComponent<SpriteRenderer>(visual);
            renderer.sprite = firstSprite;
            renderer.color = Color.white;
            renderer.sortingOrder = 12;
            Material material = data.FindProperty("_spriteMaterial").objectReferenceValue as Material;
            if (material != null) renderer.sharedMaterial = material;
            data.FindProperty("_renderer").objectReferenceValue = renderer;
            data.FindProperty("_visionSprite").objectReferenceValue = firstSprite;
            data.FindProperty("_spriteScale").floatValue = height / firstSprite.bounds.size.y;
            data.ApplyModifiedPropertiesWithoutUndo();
            renderer.transform.localPosition = data.FindProperty("_spriteOffset").vector2Value;
            renderer.transform.localScale = Vector3.one * data.FindProperty("_spriteScale").floatValue;
            ConfigureAnimator(appearance.gameObject, renderer, controller);
            PlayerRespawn[] respawns = FindInScene<PlayerRespawn>(appearance.gameObject.scene);
            if (respawns.Length != 1) throw new InvalidOperationException("玩家需要唯一 PlayerRespawn，用于排除短距离传送采样。");
            var driverData = new SerializedObject(appearance.GetComponent<FourDirectionAnimator>());
            driverData.FindProperty("_respawn").objectReferenceValue = respawns[0];
            driverData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureShadow(DarknessWatcher watcher, AnimatorController controller, Sprite firstSprite)
        {
            SpriteRenderer renderer = watcher.GetComponentInChildren<SpriteRenderer>(true);
            if (renderer == null) throw new InvalidOperationException("第四关怪物缺少 SpriteRenderer。");
            renderer.sprite = firstSprite;
            renderer.color = Color.white;
            renderer.flipX = renderer.flipY = false;
            MatchSpriteSizeToPlayer(renderer, watcher.gameObject.scene);
            ConfigureAnimator(watcher.gameObject, renderer, controller);
            var presenter = watcher.GetComponent<DarknessWatcherPresenter>();
            if (presenter == null) throw new InvalidOperationException("第四关怪物缺少原有 Presenter。");
            var data = new SerializedObject(presenter);
            data.FindProperty("_useAnimatedSprite").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(presenter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
        }

        private static void ConfigureAnimator(GameObject actor, SpriteRenderer renderer, AnimatorController controller)
        {
            Animator animator = renderer.GetComponent<Animator>();
            if (animator == null) animator = Undo.AddComponent<Animator>(renderer.gameObject);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            FourDirectionAnimator driver = actor.GetComponent<FourDirectionAnimator>();
            if (driver == null) driver = Undo.AddComponent<FourDirectionAnimator>(actor);
            driver.Configure(animator);
            EditorUtility.SetDirty(driver);
            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(animator);
        }

        private static string HierarchyPath(Transform transform)
        {
            return transform.parent == null ? transform.name : HierarchyPath(transform.parent) + "/" + transform.name;
        }

        private static void WriteReport(InstallRequest request, InstallReport report)
        {
            if (string.IsNullOrEmpty(request.reportPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(request.reportPath));
            File.WriteAllText(request.reportPath, JsonUtility.ToJson(report, true));
        }
    }
}
