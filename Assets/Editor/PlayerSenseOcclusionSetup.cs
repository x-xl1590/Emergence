using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTools
{
    /// <summary>导入独立遮罩并增量接线；保存前备份当前内存场景，包括未保存编辑。</summary>
    [InitializeOnLoad]
    public static class PlayerSenseOcclusionSetup
    {
        public const string ArtFolder = "Assets/Art/Characters/SenseOcclusion";
        public const string LibraryPath = ArtFolder + "/PlayerSenseOcclusion.asset";
        public const string ScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        public const float CharacterCellHeight = 0.5f;
        private const string RequestName = "PlayerSenseOcclusionInstall.request.json";
        private const string HideRequestName = "PlayerMosaicDisable.request.json";
        private static readonly string[] PartNames = { "mask", "ear_left", "ear_right", "arm_left", "arm_right" };
        private static readonly string[] Directions = { "down", "up", "left", "right" };
        private static double _nextRequestPoll;

        [Serializable] private sealed class Layout
        {
            public Vector2 characterCellSize;
            public PlayerSenseOcclusionLibrary.Part[] parts;
        }

        [Serializable] private sealed class Request
        {
            public string backupDirectory;
            public string reportPath;
            public bool hideOnly;
        }

        [Serializable] private sealed class Report
        {
            public bool success;
            public string scene;
            public string sceneBackup;
            public string[] scenes;
            public string[] sceneBackups;
            public string player;
            public float previousScale;
            public float installedScale;
            public float characterCellHeight;
            public int disabledPlayerCount;
            public bool playerRootComponent;
            public string error;
            public string completedUtc;
        }

        static PlayerSenseOcclusionSetup()
        {
            if (!Application.isBatchMode) EditorApplication.update += PollInstallRequest;
        }

        private static void PollInstallRequest()
        {
            if (EditorApplication.timeSinceStartup < _nextRequestPoll || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _nextRequestPoll = EditorApplication.timeSinceStartup + 0.5d;
            TryInstallRequested();
        }

        private static void TryInstallRequested()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string hidePath = Path.Combine(project, HideRequestName);
            string path = File.Exists(hidePath) ? hidePath : Path.Combine(project, RequestName);
            if (!File.Exists(path)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += TryInstallRequested;
                return;
            }
            Request request = JsonUtility.FromJson<Request>(File.ReadAllText(path));
            if (path == hidePath) request.hideOnly = true;
            File.Move(path, path + ".processing");
            try
            {
                InstallCore(request);
                File.Delete(path + ".processing");
            }
            catch (Exception exception)
            {
                WriteReport(request, new Report { error = exception.ToString() });
                Debug.LogException(exception);
            }
        }

        [MenuItem("Perception/接入感官遮挡与放大人物")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式再接入人物遮挡。");
            InstallCore(DefaultRequest());
        }

        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("隔离验证入口只在 batch 工程中使用。");
            InstallCore(DefaultRequest());
        }

        [MenuItem("Perception/玩家马赛克/整理为玩家组件并关闭")]
        public static void DisablePlayerMosaic()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式再整理玩家马赛克。");
            Request request = DefaultRequest();
            request.hideOnly = true;
            InstallCore(request);
        }

        private static Request DefaultRequest()
        {
            string parent = Directory.GetParent(Directory.GetParent(Application.dataPath).FullName).FullName;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-occlusionChecksOutput") parent = Path.GetFullPath(args[i + 1]);
            return new Request
            {
                backupDirectory = Path.Combine(parent, "SceneBackups"),
                reportPath = Path.Combine(parent, "SenseOcclusionInstallResult.json")
            };
        }

        private static void InstallCore(Request request)
        {
            if (request.hideOnly)
            {
                HidePlayerMosaicCore(request);
                return;
            }
            PlayerSenseOcclusionLibrary library = ImportLibrary();
            Scene main = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !main.IsValid() || !main.isLoaded;
            if (opened) main = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var scenes = new List<Scene> { main };
            // 分关迁移可能仍在编辑器内存中，不能用磁盘上的旧骨架覆盖用户已迁移的玩家。
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded == main || !loaded.isLoaded || !loaded.path.StartsWith("Assets/Scenes/Game/")) continue;
                if (loaded.GetRootGameObjects().Any(root => root.GetComponentsInChildren<PlayerAppearance>(true).Length > 0))
                    scenes.Add(loaded);
            }
            var reports = scenes.Select(scene => InstallScene(scene, library, request)).ToArray();
            Report report = reports[0];
            report.scenes = reports.Select(item => item.scene).ToArray();
            report.sceneBackups = reports.Select(item => item.sceneBackup).ToArray();
            WriteReport(request, report);
            if (opened) EditorSceneManager.CloseScene(main, true);
            Debug.Log("PLAYER_SENSE_OCCLUSION_INSTALL_PASS：五层遮挡已接为 Player 独立组件，默认关闭；人物整格高度0.5；场景数=" + reports.Length);
        }

        // 只整理已有遮挡，不重新导入素材、放大人物或重新配置感官。
        private static void HidePlayerMosaicCore(Request request)
        {
            Scene active = SceneManager.GetActiveScene();
            var reports = new List<Report>();
            var paths = new List<string> { ScenePath };
            for (int i = 0; i < GameSceneCatalog.Count; i++) paths.Add(GameSceneCatalog.GetAt(i).Path);
            foreach (string path in paths.Distinct())
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened)
                {
                    if (!File.Exists(path) || !File.ReadAllText(path).Contains("83e4549514d94f33a1afcc1405f5048d")) continue;
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }
                try
                {
                    PlayerAppearance[] players = scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<PlayerAppearance>(true))
                        .Where(player => player.GetComponentsInChildren<PlayerSenseOcclusion>(true).Length > 0).ToArray();
                    if (players.Length == 0) continue;
                    foreach (PlayerAppearance player in players)
                        if (player.GetComponentsInChildren<PlayerSenseOcclusion>(true).Length != 1)
                            throw new InvalidOperationException("玩家遮挡组件数量异常，未整理：" + scene.path);
                    string backup = BackupLiveScene(scene, request.backupDirectory);
                    foreach (PlayerAppearance player in players)
                    {
                        Component[] original = player.GetComponents<Component>()
                            .Where(component => component != null && !(component is PlayerSenseOcclusion)).ToArray();
                        string[] state = original.Select(component => EditorJsonUtility.ToJson(component)).ToArray();
                        SpriteRenderer body = player.CharacterRenderer;
                        if (body == null) throw new InvalidOperationException("玩家身体引用缺失。");
                        string bodyState = EditorJsonUtility.ToJson(body);
                        string transformState = EditorJsonUtility.ToJson(body.transform);
                        Animator animator = body.GetComponent<Animator>();
                        string animatorState = animator != null ? EditorJsonUtility.ToJson(animator) : null;
                        PlayerSenseOcclusion previous = player.GetComponentsInChildren<PlayerSenseOcclusion>(true).Single();
                        PlayerSenseOcclusionLibrary library = previous.Library;
                        SpriteRenderer[] layers = previous.LayerRenderers.ToArray();
                        PlayerSenseOcclusion component = PlaceOnPlayerRoot(player);
                        if (component == null || component.gameObject != player.gameObject || component.enabled ||
                            component.Library != library || !component.LayerRenderers.SequenceEqual(layers) || component.LayerRenderers.Length != 5 ||
                            component.LayerRenderers.Any(layer => layer == null || layer.enabled))
                            throw new InvalidOperationException("玩家马赛克未完整关闭。");
                        for (int i = 0; i < original.Length; i++)
                            if (EditorJsonUtility.ToJson(original[i]) != state[i])
                                throw new InvalidOperationException("原玩家组件发生变化，未保存：" + original[i].GetType().Name);
                        if (EditorJsonUtility.ToJson(body) != bodyState || EditorJsonUtility.ToJson(body.transform) != transformState ||
                            (animator != null && EditorJsonUtility.ToJson(animator) != animatorState))
                            throw new InvalidOperationException("原玩家身体或动画发生变化，未保存。");
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("关闭玩家马赛克保存失败。");
                    reports.Add(new Report { success = true, scene = scene.path, sceneBackup = backup,
                        disabledPlayerCount = players.Length, playerRootComponent = true });
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
            if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            var result = new Report { success = true, disabledPlayerCount = reports.Sum(report => report.disabledPlayerCount),
                playerRootComponent = true, scenes = reports.Select(report => report.scene).ToArray(),
                sceneBackups = reports.Select(report => report.sceneBackup).ToArray(), completedUtc = DateTime.UtcNow.ToString("O") };
            WriteReport(request, result);
            Debug.Log("PLAYER_MOSAIC_DISABLED_PASS：" + result.disabledPlayerCount + " 个玩家马赛克已归 Player 根节点并关闭，五层素材与接线保留。");
        }

        private static PlayerSenseOcclusion PlaceOnPlayerRoot(PlayerAppearance appearance)
        {
            PlayerSenseOcclusion[] existing = appearance.GetComponentsInChildren<PlayerSenseOcclusion>(true);
            if (existing.Length > 1) throw new InvalidOperationException("玩家存在多个遮挡组件，未迁移。");
            PlayerSenseOcclusion component = existing.SingleOrDefault();
            if (component == null) return null;
            Undo.RecordObject(component, "关闭玩家马赛克");
            component.enabled = false;
            component.Refresh();
            if (component.gameObject != appearance.gameObject)
            {
                PlayerSenseOcclusion previous = component;
                component = Undo.AddComponent<PlayerSenseOcclusion>(appearance.gameObject);
                EditorUtility.CopySerialized(previous, component);
                component.enabled = false;
                Undo.DestroyObjectImmediate(previous);
            }
            component.Refresh();
            EditorUtility.SetDirty(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            foreach (SpriteRenderer layer in component.LayerRenderers)
            {
                if (layer == null) continue;
                EditorUtility.SetDirty(layer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(layer);
            }
            return component;
        }

        private static Report InstallScene(Scene scene, PlayerSenseOcclusionLibrary library, Request request)
        {
            var players = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerAppearance>(true)).ToArray();
            if (players.Length != 1) throw new InvalidOperationException("场景需要唯一已接人物动画的 PlayerAppearance。");
            PlayerAppearance appearance = players[0];
            SpriteRenderer image = appearance.CharacterRenderer;
            var driver = appearance.GetComponent<FourDirectionAnimator>();
            var senses = appearance.GetComponent<SenseController>();
            if (image == null || driver == null || senses == null || driver.VisualAnimator == null ||
                image.transform.parent != appearance.transform || !library.characterFrames.Contains(image.sprite))
                throw new InvalidOperationException("原人物动画或感官接线不完整，未修改场景。");
            // 保留物理、生命、流程等所有根组件的配置，视觉大小只改 PlayerAppearance 与图片子节点。
            Component[] protectedComponents = appearance.GetComponents<Component>().Where(component => component != null &&
                component != appearance && !(component is PlayerSenseOcclusion)).ToArray();
            string[] protectedState = protectedComponents.Select(component => EditorJsonUtility.ToJson(component)).ToArray();
            string animatorState = EditorJsonUtility.ToJson(driver.VisualAnimator);
            string backup = BackupLiveScene(scene, request.backupDirectory);
            var data = new SerializedObject(appearance);
            float oldScale = data.FindProperty("_spriteScale").floatValue;
            float newScale = CharacterCellHeight / image.sprite.bounds.size.y;
            Vector2 offset = data.FindProperty("_spriteOffset").vector2Value;
            // 正面初帧鞋底边界为 y=1252（顶端原点）；更低的青色手爪不能当作落脚点。
            float footY = (1408f - 1252f - library.characterFrames[0].pivot.y) / library.characterFrames[0].pixelsPerUnit;
            offset.y += footY * (oldScale - newScale);
            data.FindProperty("_spriteScale").floatValue = newScale;
            data.FindProperty("_spriteOffset").vector2Value = offset;
            data.ApplyModifiedPropertiesWithoutUndo();
            image.transform.localScale = Vector3.one * newScale;
            image.transform.localPosition = offset;
            PlayerSenseOcclusion occlusion = PlaceOnPlayerRoot(appearance);
            if (occlusion == null) occlusion = Undo.AddComponent<PlayerSenseOcclusion>(appearance.gameObject);
            occlusion.enabled = false;
            occlusion.Configure(library, senses, appearance, driver);
            occlusion.Refresh();
            for (int i = 0; i < protectedComponents.Length; i++)
                if (EditorJsonUtility.ToJson(protectedComponents[i]) != protectedState[i])
                    throw new InvalidOperationException("原角色规则或物理配置发生变化，未保存：" + protectedComponents[i].GetType().Name);
            if (EditorJsonUtility.ToJson(driver.VisualAnimator) != animatorState)
                throw new InvalidOperationException("原人物动画配置发生变化，未保存。");
            if (occlusion.LayerRenderers.Length != 5 || occlusion.LayerRenderers.Any(renderer => renderer == null))
                throw new InvalidOperationException("五个独立遮罩图层引用不完整。");
            EditorUtility.SetDirty(appearance);
            EditorUtility.SetDirty(occlusion);
            EditorUtility.SetDirty(image.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("人物遮挡场景保存失败。");
            AssetDatabase.SaveAssets();
            return new Report
            {
                success = true, scene = scene.path, player = appearance.name, sceneBackup = backup,
                previousScale = oldScale, installedScale = newScale, characterCellHeight = CharacterCellHeight,
                completedUtc = DateTime.UtcNow.ToString("O")
            };
        }

        private static PlayerSenseOcclusionLibrary ImportLibrary()
        {
            Layout layout = JsonUtility.FromJson<Layout>(File.ReadAllText(ArtFolder + "/layout.json"));
            if (layout.parts == null || layout.parts.Length != 5) throw new InvalidOperationException("遮挡布局应有五个部位。");
            var library = AssetDatabase.LoadAssetAtPath<PlayerSenseOcclusionLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<PlayerSenseOcclusionLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.characterCellSize = layout.characterCellSize;
            Sprite[] characterSprites = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimationSetup.PlayerTexturePath).OfType<Sprite>().ToArray();
            library.characterFrames = Enumerable.Range(0, 16).Select(i => characterSprites.Single(sprite => sprite.name == "Player_" + Directions[i / 4] + "_" + i % 4)).ToArray();
            library.parts = layout.parts;
            foreach (var part in library.parts)
            {
                if (!PartNames.Contains(part.id) || part.directions.Length != 4) throw new InvalidOperationException("遮挡部位或四方向布局不完整。");
                int cellWidth = part.id == "mask" ? 384 : part.id.StartsWith("ear") ? 256 : 320;
                string texturePath = ArtFolder + "/" + part.id + "_8f.png";
                var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("缺少遮挡图：" + texturePath);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = 1024;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                var slices = Enumerable.Range(0, 8).Select(i => new SpriteMetaData
                {
                    name = part.id + "_" + i,
                    rect = new Rect(i % 4 * cellWidth, (1 - i / 4) * 256, cellWidth, 256),
                    alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f)
                }).ToArray();
                importer.spritesheet = slices;
                importer.SaveAndReimport();
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToArray();
                part.frames = slices.Select(slice => sprites.Single(sprite => sprite.name == slice.name)).ToArray();
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        private static string BackupLiveScene(Scene scene, string directory)
        {
            Directory.CreateDirectory(directory);
            string name = "感官遮挡接入前_" + scene.name + "_含未保存编辑_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            string temporaryPath = "Assets/" + name;
            if (!EditorSceneManager.SaveScene(scene, temporaryPath, true)) throw new InvalidOperationException("场景备份失败，未接线。");
            string destination = Path.Combine(directory, name);
            File.Copy(Path.Combine(Application.dataPath, name), destination, false);
            if (File.Exists(Path.Combine(Application.dataPath, name) + ".meta"))
                File.Copy(Path.Combine(Application.dataPath, name) + ".meta", destination + ".meta", false);
            AssetDatabase.DeleteAsset(temporaryPath);
            return destination;
        }

        private static void WriteReport(Request request, Report report)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(request.reportPath));
            File.WriteAllText(request.reportPath, JsonUtility.ToJson(report, true));
        }
    }
}
