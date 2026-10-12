using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Editor
{
    /// <summary>在已有第一关接入 URP 阳光、光斑和分关材质配置，不重铺通路或碰撞。</summary>
    [InitializeOnLoad]
    public static class SunlitUrpSetup
    {
        private const string AssetRoot = "Assets/Art/SunlitCourtyard/Lighting";
        [Serializable] private sealed class Job { public string action; public string outputPath; }
        static SunlitUrpSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string request = Path.GetFullPath(".SunlitUrpRequest.json");
            if (!File.Exists(request)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                return;
            }
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                output = Path.GetFullPath(job.outputPath);
                Directory.CreateDirectory(output);
                File.Delete(request);
                if (job.action != "apply-lighting") throw new InvalidOperationException("未知阳光接入请求。");
                Scene scene = SceneManager.GetActiveScene();
                if (scene.path != SunlitPlayableLevel01.MainPath || SceneManager.sceneCount != 1)
                    throw new InvalidOperationException("请只打开正式 PerceptionWatcher 场景。");
                string stamp = DateTime.Now.ToString("HHmmssfff");
                File.Copy(scene.path, Path.Combine(output, "阳光接入前_" + stamp + ".unity"));
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(output, "阳光接入前未保存_" + stamp + ".unity"), true))
                    throw new IOException("备份当前场景失败。");
                string before = PhysicsAndMapSignature(scene);
                Apply(scene);
                if (before != PhysicsAndMapSignature(scene)) throw new InvalidOperationException("阳光接入不应改变地图、玩家或碰撞数据。");
                RespawnEyeOpeningSetup.Install(scene);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存阳光场景。");
                File.WriteAllText(Path.Combine(output, "URP接入_PASS.txt"),
                    "SUNLIT_URP_SETUP_PASS\n地砖/草地/树冠/外池已使用专用 Sprite-Lit 材质；第一关登记入分关材质工具。\n" +
                    "移除人工窄条树影，第一关使用范围环境光、三片暖阳及 30 个叶形 Light2D 光斑。\n" +
                    "轻量 Bloom 随第一关与视觉状态启停；原地图格子、角色位置、刚体、碰撞体一致。\n" +
                    "已接线用户 Eye_Open.anim、死亡字幕完成通知和每次死亡后的首次开启视觉流程。\n");
            }
            catch (Exception error)
            {
                if (output != null) File.WriteAllText(Path.Combine(output, "URP接入_ERROR.txt"), error.ToString());
                Debug.LogException(error);
            }
        }

        public static void Apply(Scene scene)
        {
            var world = scene.GetRootGameObjects().Single(item => item.name == "World");
            var art = world.transform.Find("Room Grid/Sunlit Courtyard Level 01");
            if (art == null) throw new InvalidOperationException("第一关庭院不存在。");
            var lightsRoot = Child(art, "04 URP Sunlight");
            var controller = lightsRoot.GetComponent<CourtyardSunlight>() ?? lightsRoot.gameObject.AddComponent<CourtyardSunlight>();
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("缺少正常编译的 URP 2D Sprite-Lit Shader。");
            EnsureFolder(AssetRoot);
            Material lit = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/CourtyardSpriteLit.mat");
            if (lit == null)
            {
                lit = new Material(shader) { name = "CourtyardSpriteLit" };
                AssetDatabase.CreateAsset(lit, AssetRoot + "/CourtyardSpriteLit.mat");
            }
            lit.shader = shader;
            lit.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(lit);
            var maps = art.GetComponentsInChildren<TilemapRenderer>(true).ToList();
            var water = world.transform.Find("Room Grid/Poolcore Level 01/02 Shallow Water - Visual Only").GetComponent<TilemapRenderer>();
            maps.Add(water);
            var registry = LevelTilemapStyleWindow.GetOrCreateRegistry(scene);
            var group = registry.RegisterGroup("level01", "第一关 · 阳光庭院", maps);
            LevelTilemapStyleWindow.ApplyToGroup(registry, group, lit, null);
            var quiet = Shader.Find("Perception/Sunlit Courtyard Quiet Lit");
            if (quiet == null || ShaderUtil.ShaderHasError(quiet)) throw new InvalidOperationException("柔和瓦片 Lit Shader 编译失败。");
            foreach (var entry in group.Tilemaps)
            {
                bool floorLayer = entry.Renderer.name == "01 Garden Floor";
                bool grassLayer = entry.Renderer.name == "00 Garden Grass";
                if (!floorLayer && !grassLayer) continue;
                // 保留原瓦片轮廓与透明度，只压低地砖和草地纹理的明暗差；随后仍由真实 Light2D 照明。
                var material = entry.OverrideMaterial;
                material.shader = quiet;
                material.SetColor("_BaseColor", floorLayer ? new Color(0.851f, 0.843f, 0.745f) : new Color(0.46f, 0.58f, 0.32f));
                material.SetFloat("_DetailStrength", floorLayer ? 0.12f : 0.04f);
                material.SetFloat("_DetailCenter", floorLayer ? 0.5f : 0.24f);
                material.SetFloat("_BaseMix", 1f);
                EditorUtility.SetDirty(material);
            }
            // 保存钩子仍会重建树冠；新的光照标记使旧窄影不再生成，并恢复分关材质。
            SunlitCourtyardHedgeStyle.Rebuild(scene);
            var shade = art.GetComponentsInChildren<Tilemap>(true).Single(item => item.name == "02 Thin Hedge Shade");
            shade.ClearAllTiles();
            shade.GetComponent<TilemapRenderer>().enabled = false;

            var allLights = new List<Light2D>();
            var environment = Freeform(lightsRoot, "00 Ambient - Courtyard Bounds", new Vector2(0f, -1f),
                new[] { new Vector3(-14.5f,-23.5f), new Vector3(14.5f,-23.5f), new Vector3(14.5f,23.5f), new Vector3(-14.5f,23.5f) },
                new Color(0.98f, 0.99f, 1f), 1.00f, 2f, 0);
            allLights.Add(environment);
            allLights.Add(Sun(lightsRoot, "01 Sun - Lower Courtyard", new Vector2(-5.5f, -2.8f), 14f, 4.5f, 0.20f));
            allLights.Add(Sun(lightsRoot, "02 Sun - Upper Hall", new Vector2(-1.5f, 18f), 12f, 3f, 0.22f));
            allLights.Add(Sun(lightsRoot, "03 Sun - Entrance", new Vector2(-3f, -16f), 7f, 1.5f, 0.16f));
            Transform dappleRoot = Child(lightsRoot, "04 Dappled Sunlight");
            Vector2[] clusters = { new Vector2(-6.1f,-6.3f), new Vector2(-6.3f,-2.6f), new Vector2(2.2f,-2.1f),
                new Vector2(-1.8f,-11.8f), new Vector2(-3.2f,13.8f), new Vector2(5.2f,14.6f) };
            var dapples = new List<Light2D>();
            for (int cluster = 0; cluster < clusters.Length; cluster++)
            {
                for (int leaf = 0; leaf < 5; leaf++)
                {
                    float angle = (leaf * 137.5f + cluster * 19f) * Mathf.Deg2Rad;
                    float radius = 0.28f + leaf * 0.27f;
                    Vector2 center = clusters[cluster] + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.85f);
                    float width = 0.18f + (leaf % 3) * 0.055f;
                    float length = width * 1.55f;
                    Vector3[] outline = {
                        new Vector3(-length,0), new Vector3(-length*0.3f,-width*0.68f), new Vector3(length*0.5f,-width*0.72f),
                        new Vector3(length,0), new Vector3(length*0.24f,width*0.85f), new Vector3(-length*0.65f,width*0.6f) };
                    var light = Freeform(dappleRoot, "Leaf " + (cluster + 1).ToString("00") + "-" + (leaf + 1), center,
                        outline, new Color(1f, 0.93f, 0.70f), 0.08f + leaf % 3 * 0.022f, 0.25f, 1);
                    light.transform.rotation = Quaternion.Euler(0, 0, -32f + leaf * 8f);
                    dapples.Add(light);
                }
            }
            allLights.AddRange(dapples);
            var volumeRoot = Child(lightsRoot, "05 Warm Bloom");
            var volume = volumeRoot.GetComponent<Volume>() ?? volumeRoot.gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.weight = 1;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetRoot + "/SunlightVolume.asset");
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "SunlightVolume";
                AssetDatabase.CreateAsset(profile, AssetRoot + "/SunlightVolume.asset");
            }
            if (!profile.TryGet<Bloom>(out var bloom))
            {
                bloom = profile.Add<Bloom>(true);
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.active = true;
            bloom.threshold.Override(1.02f);
            bloom.intensity.Override(0.10f);
            bloom.scatter.Override(0.4f);
            bloom.tint.Override(new Color(1f, 0.95f, 0.8f));
            if (!profile.TryGet<ColorAdjustments>(out var grading))
            {
                grading = profile.Add<ColorAdjustments>(true);
                AssetDatabase.AddObjectToAsset(grading, profile);
            }
            grading.contrast.Override(0f);
            grading.saturation.Override(-3f);
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(profile);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(grading);
            var camera = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Camera>(true)).Single(item => item.CompareTag("MainCamera"));
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.allowHDR = true;
            var senses = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<SenseController>(true)).Single(item => item.GetComponent<Perception.Player.PlayerController>() != null);
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("_senses").objectReferenceValue = senses;
            serialized.FindProperty("_camera").objectReferenceValue = camera;
            serialized.FindProperty("_volume").objectReferenceValue = volume;
            SetReferences(serialized.FindProperty("_lights"), allLights);
            SetReferences(serialized.FindProperty("_dappleLights"), dapples);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Light2D Sun(Transform parent, string name, Vector2 center, float outer, float inner, float intensity)
        {
            var light = GetLight(parent, name, center);
            light.lightType = Light2D.LightType.Point;
            light.pointLightOuterRadius = outer;
            light.pointLightInnerRadius = inner;
            light.pointLightInnerAngle = light.pointLightOuterAngle = 360f;
            ConfigureLight(light, new Color(1f, 0.91f, 0.65f), intensity, 0);
            light.falloffIntensity = 0.45f;
            return light;
        }
        private static Light2D Freeform(Transform parent, string name, Vector2 center, Vector3[] shape, Color color, float intensity, float falloff, int blend)
        {
            var light = GetLight(parent, name, center);
            light.lightType = Light2D.LightType.Freeform;
            light.SetShapePath(shape);
            light.shapeLightFalloffSize = falloff;
            light.falloffIntensity = 0.5f;
            ConfigureLight(light, color, intensity, blend);
            return light;
        }
        private static Light2D GetLight(Transform parent, string name, Vector2 center)
        {
            Transform child = Child(parent, name);
            child.position = new Vector3(center.x, center.y, 0f);
            child.rotation = Quaternion.identity;
            return child.GetComponent<Light2D>() ?? child.gameObject.AddComponent<Light2D>();
        }
        private static void ConfigureLight(Light2D light, Color color, float intensity, int blend)
        {
            light.enabled = true;
            light.color = color;
            light.intensity = intensity;
            light.blendStyleIndex = blend;
            light.shadowIntensity = 0;
            var serialized = new SerializedObject(light);
            serialized.FindProperty("m_ApplyToSortingLayers").arraySize = 1;
            serialized.FindProperty("m_ApplyToSortingLayers").GetArrayElementAtIndex(0).intValue = 0;
            serialized.FindProperty("m_ShadowIntensityEnabled").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(light);
        }
        private static Transform Child(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
        private static void SetReferences(SerializedProperty property, List<Light2D> values)
        {
            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
        private static string PhysicsAndMapSignature(Scene scene)
        {
            var result = new StringBuilder();
            foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Component>(true))
                .Where(component => component is Collider2D || component is Rigidbody2D || component is Tilemap &&
                    (component.name == "Walls" || component.name == "Walls (1)" || component.name == "Floor" || component.name == "01 Garden Floor"))
                .OrderBy(component => component.GetInstanceID()))
            {
                result.Append(component.GetInstanceID()).Append('|').Append(EditorJsonUtility.ToJson(component)).Append('|')
                    .Append(component.transform.position.ToString("R")).Append('\n');
            }
            return result.ToString();
        }
    }
}
