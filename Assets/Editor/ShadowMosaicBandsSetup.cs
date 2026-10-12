using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.Flow;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTools
{
    /// <summary>复用已有紫红马赛克，给已接黑影动画的 Body 增量装配两道条带。</summary>
    [InitializeOnLoad]
    public static class ShadowMosaicBandsSetup
    {
        public const string TexturePath = "Assets/Art/Characters/Shadow/Mosaic/mosaic_bands_8f.png";
        private const string RequestName = ".ShadowMosaicBands.request.json";
        private static readonly string[] Directions = { "down", "up", "left", "right" };
        private static double _nextPoll;

        [Serializable] private sealed class Request
        {
            public string backupDirectory;
            public string reportPath;
        }

        [Serializable] private sealed class Report
        {
            public bool success;
            public int monsterCount;
            public SceneReport[] scenes;
            public string error;
            public string completedUtc;
        }

        [Serializable] private sealed class SceneReport
        {
            public string scene;
            public string sceneBackup;
            public string[] monsters;
            public Vector2[] bodyWorldSizes;
        }

        static ShadowMosaicBandsSetup()
        {
            if (!Application.isBatchMode) EditorApplication.update += PollRequest;
        }

        private static void PollRequest()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, RequestName);
            if (!File.Exists(path)) return;
            Request request = JsonUtility.FromJson<Request>(File.ReadAllText(path));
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

        [MenuItem("Perception/给黑影接入紫红马赛克长条")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式再装配马赛克条带。");
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../ShadowMosaicBands"));
            InstallCore(new Request { backupDirectory = Path.Combine(output, "SceneBackups"), reportPath = Path.Combine(output, "InstallResult.json") });
        }

        /// <summary>只导入新副本，不修改玩家遮挡图或身体 Animator。</summary>
        public static Sprite[] ImportSprites()
        {
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("缺少原版紫红马赛克副本：" + TexturePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 1024f;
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
            var slices = new SpriteMetaData[8];
            for (int i = 0; i < slices.Length; i++)
                slices[i] = new SpriteMetaData
                {
                    name = "MosaicBand_" + i, rect = new Rect(i % 4 * 384, (1 - i / 4) * 256, 384, 256),
                    alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f)
                };
            importer.spritesheet = slices;
            importer.SaveAndReimport();
            return LoadEffectSprites();
        }

        private static Sprite[] LoadEffectSprites()
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(TexturePath).OfType<Sprite>().ToArray();
            return Enumerable.Range(0, 8).Select(i => sprites.Single(sprite => sprite.name == "MosaicBand_" + i)).ToArray();
        }

        /// <summary>正式安装与隔离预览共用同一套锚点和尺寸。</summary>
        public static void ConfigureForBody(SpriteRenderer body, FourDirectionAnimator driver)
        {
            if (body == null || driver == null || driver.VisualAnimator != body.GetComponent<Animator>())
                throw new InvalidOperationException("需要已有四向黑影动画的 Body。");
            Sprite[] all = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimationSetup.ShadowTexturePath).OfType<Sprite>().ToArray();
            Sprite[] frames = Directions.SelectMany(direction => Enumerable.Range(0, 4)
                .Select(pose => all.Single(sprite => sprite.name == "Shadow_" + direction + "_" + pose))).ToArray();
            var upper = new Vector2[16];
            var lower = new Vector2[16];
            Vector2[] upperBases = { new Vector2(535, 625), new Vector2(510, 615), new Vector2(512, 630), new Vector2(512, 630) };
            Vector2[] lowerBases = { new Vector2(535, 1000), new Vector2(510, 1000), new Vector2(555, 1060), new Vector2(469, 1060) };
            // 与原画头部和玩家既有遮挡锚点一致，不再给身体额外叠加上下运动。
            float[][] offsets = { new[] { 0f, -16f, 0f, -16f }, new[] { 0f, -17f, -1f, -17f },
                new[] { 0f, -16f, 0f, -16f }, new[] { 0f, -16f, 0f, -16f } };
            for (int direction = 0; direction < 4; direction++)
            for (int pose = 0; pose < 4; pose++)
            {
                int i = direction * 4 + pose;
                upper[i] = upperBases[direction] + Vector2.up * offsets[direction][pose];
                lower[i] = lowerBases[direction] + Vector2.up * offsets[direction][pose];
            }
            ShadowMosaicBands bands = body.GetComponent<ShadowMosaicBands>();
            if (bands == null) bands = Undo.AddComponent<ShadowMosaicBands>(body.gameObject);
            bands.Configure(body, driver, frames, LoadEffectSprites(), upper, lower, new Vector2(880, 140), new Vector2(580, 120));
            EditorUtility.SetDirty(bands);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bands);
            foreach (SpriteRenderer layer in new[] { bands.UpperRenderer, bands.LowerRenderer })
            {
                EditorUtility.SetDirty(layer);
                EditorUtility.SetDirty(layer.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(layer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(layer.transform);
            }
        }

        private static void InstallCore(Request request)
        {
            ImportSprites();
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterAnimationSetup.ShadowControllerPath);
            if (controller == null) throw new InvalidOperationException("缺少既有黑影状态机。");
            var paths = new List<string> { CharacterAnimationSetup.MainScenePath };
            for (int i = 0; i < GameSceneCatalog.Count; i++) paths.Add(GameSceneCatalog.GetAt(i).Path);
            var reports = new List<SceneReport>();
            int count = 0;
            foreach (string path in paths.Distinct())
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened && !AssetDatabase.GetDependencies(path).Contains(CharacterAnimationSetup.ShadowControllerPath)) continue;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    FourDirectionAnimator[] actors = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FourDirectionAnimator>(true))
                        .Where(actor => actor.VisualAnimator != null && actor.VisualAnimator.runtimeAnimatorController == controller).ToArray();
                    if (actors.Length == 0) continue;
                    SpriteRenderer[] bodies = actors.Select(actor => actor.VisualAnimator.GetComponent<SpriteRenderer>()).ToArray();
                    if (bodies.Any(body => body == null || body.sprite == null)) throw new InvalidOperationException("黑影缺少原图片：" + path);
                    var protectedComponents = new Dictionary<Component, string>();
                    foreach (FourDirectionAnimator actor in actors)
                        foreach (Component component in actor.GetComponents<Component>())
                            if (component != null) protectedComponents[component] = EditorJsonUtility.ToJson(component);
                    foreach (SpriteRenderer body in bodies)
                    {
                        protectedComponents[body] = EditorJsonUtility.ToJson(body);
                        protectedComponents[body.GetComponent<Animator>()] = EditorJsonUtility.ToJson(body.GetComponent<Animator>());
                    }
                    string backup = BackupScene(scene, request.backupDirectory);
                    for (int i = 0; i < actors.Length; i++)
                    {
                        Vector3 position = bodies[i].transform.localPosition;
                        Vector3 scale = bodies[i].transform.localScale;
                        Quaternion rotation = bodies[i].transform.localRotation;
                        ConfigureForBody(bodies[i], actors[i]);
                        if (bodies[i].transform.localPosition != position || bodies[i].transform.localScale != scale || bodies[i].transform.localRotation != rotation)
                            throw new InvalidOperationException("原身体变换被改动，未保存。");
                        if (bodies[i].GetComponent<ShadowMosaicBands>().UpperRenderer == null || bodies[i].GetComponent<ShadowMosaicBands>().LowerRenderer == null)
                            throw new InvalidOperationException("两道马赛克长条接线失败。");
                    }
                    foreach (var pair in protectedComponents)
                        if (EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                            throw new InvalidOperationException("原物理、AI、显隐或动画配置发生变化，未保存：" + pair.Key.name);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("马赛克长条保存失败：" + path);
                    reports.Add(new SceneReport
                    {
                        scene = path, sceneBackup = backup,
                        monsters = actors.Select(actor => HierarchyPath(actor.transform)).ToArray(),
                        bodyWorldSizes = bodies.Select(body => new Vector2(body.sprite.bounds.size.x * body.transform.TransformVector(Vector3.right).magnitude,
                            body.sprite.bounds.size.y * body.transform.TransformVector(Vector3.up).magnitude)).ToArray()
                    });
                    count += actors.Length;
                }
                finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            }
            if (count == 0) throw new InvalidOperationException("没有找到已经接入黑影动画的怪物。");
            WriteReport(request, new Report { success = true, monsterCount = count, scenes = reports.ToArray(), completedUtc = DateTime.UtcNow.ToString("O") });
            Debug.Log("SHADOW_MOSAIC_BANDS_INSTALL_PASS：" + count + " 个黑影已叠加紫红马赛克上下长条，原大小、物理和动画保持。");
        }

        private static string BackupScene(Scene scene, string directory)
        {
            Directory.CreateDirectory(directory);
            string name = "马赛克条带接入前_含未保存编辑_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            string temporary = "Assets/" + name;
            if (!EditorSceneManager.SaveScene(scene, temporary, true)) throw new InvalidOperationException("无法备份当前内存场景。");
            string destination = Path.Combine(directory, name);
            File.Copy(Path.Combine(Application.dataPath, name), destination, false);
            if (File.Exists(Path.Combine(Application.dataPath, name + ".meta"))) File.Copy(Path.Combine(Application.dataPath, name + ".meta"), destination + ".meta", false);
            AssetDatabase.DeleteAsset(temporary);
            return destination;
        }

        private static string HierarchyPath(Transform transform) => transform.parent == null ? transform.name : HierarchyPath(transform.parent) + "/" + transform.name;

        private static void WriteReport(Request request, Report report)
        {
            if (string.IsNullOrEmpty(request.reportPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(request.reportPath));
            File.WriteAllText(request.reportPath, JsonUtility.ToJson(report, true));
        }
    }
}
