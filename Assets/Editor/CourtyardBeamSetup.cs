using System;
using System.IO;
using System.Linq;
using System.Text;
using Perception.Player;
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
    /// <summary>只替换现有庭院的光照组和人物受光材质；不搬动其他关卡内容。</summary>
    [InitializeOnLoad]
    public static class CourtyardBeamSetup
    {
        private const string Root = "Assets/Art/SunlitCourtyard/Lighting";
        [Serializable] private sealed class Job { public string action; public string outputPath; }
        static CourtyardBeamSetup() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string request = Path.GetFullPath(".CourtyardBeamRequest.json");
            if (!File.Exists(request)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); return; }
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                output = Path.GetFullPath(job.outputPath);
                Directory.CreateDirectory(output);
                File.Delete(request);
                var scene = SceneManager.GetActiveScene();
                if (job.action == "audit")
                {
                    File.WriteAllText(Path.Combine(output,"SceneAudit.txt"), scene.path + "\n" +
                        string.Join("\n", scene.GetRootGameObjects().Select(go => go.name)));
                    return;
                }
                if (job.action == "apply-existing" && scene.path != "Assets/Scenes/PerceptionWatcher.unity")
                {
                    // 正在编辑别关时先保存并备份其未保存工作，再打开确实已有庭院内容的场景。
                    for (int index=0; index<SceneManager.sceneCount; index++)
                    {
                        var loaded=SceneManager.GetSceneAt(index);
                        if (!loaded.isDirty) continue;
                        string savedCopy=Path.Combine(output,"切场景前_"+loaded.name+"_"+DateTime.Now.ToString("HHmmssfff")+".unity");
                        if (string.IsNullOrEmpty(loaded.path) || !EditorSceneManager.SaveScene(loaded,savedCopy,true) || !EditorSceneManager.SaveScene(loaded))
                            throw new IOException("当前场景未保存工作无法安全保留，停止切换。");
                    }
                    scene=EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity",OpenSceneMode.Single);
                }
                if (job.action != "apply" && job.action != "apply-existing") throw new InvalidOperationException("未知光束任务。");
                if (SceneManager.sceneCount != 1) throw new InvalidOperationException("光照安装要求只打开当前庭院场景。");
                var art = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true))
                    .SingleOrDefault(t => t.name == "Sunlit Courtyard Level 01");
                if (art == null) throw new InvalidOperationException("当前场景没有现有庭院地图。未对空场景或其他关卡作修改。");
                string stamp = DateTime.Now.ToString("HHmmssfff");
                File.Copy(scene.path, Path.Combine(output,"光束接入前_"+stamp+".unity"));
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene,Path.Combine(output,"光束接入前未保存_"+stamp+".unity"),true))
                    throw new IOException("未保存场景备份失败。");
                string before = PhysicalSignature(scene);
                Apply(scene, art);
                if (before != PhysicalSignature(scene)) throw new InvalidOperationException("光照不应改变关卡格子、人物位置或物理。");
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存光束场景失败。");
                File.WriteAllText(Path.Combine(output,"BeamSetup_PASS.txt"),
                    "BEAM_SETUP_PASS\n" + scene.path + "\n旧光斑组停用；单一方向长光束+上层薄雾；第一关暗部底光0.54。\n人物实例已接专用Sprite-Lit，人物动画、尺寸、位置及原物理和瓦片签名不变。\n");
            }
            catch(Exception e) { if(output != null) File.WriteAllText(Path.Combine(output,"BeamSetup_ERROR.txt"),e.ToString()); Debug.LogException(e); }
        }

        private static void Apply(Scene scene, Transform art)
        {
            Shader spriteLit = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            Shader fogShader = Shader.Find("Perception/Courtyard Shaft Fog");
            if(spriteLit == null || fogShader == null || ShaderUtil.ShaderHasError(spriteLit) || ShaderUtil.ShaderHasError(fogShader))
                throw new InvalidOperationException("光束或人物 Lit Shader 编译失败。");
            var player = All<PlayerController>(scene).Single();
            var appearance = player.GetComponent<PlayerAppearance>();
            if (appearance == null || appearance.CharacterRenderer == null) throw new InvalidOperationException("玩家图片引用缺失。");
            var playerMaterial = MaterialAt(Root+"/PlayerSunlit.mat",spriteLit);
            var appearanceData = new SerializedObject(appearance);
            var originalPlayerMaterial = appearanceData.FindProperty("_spriteMaterial").objectReferenceValue as Material;
            if (originalPlayerMaterial == playerMaterial) originalPlayerMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
            appearanceData.FindProperty("_spriteMaterial").objectReferenceValue = playerMaterial;
            appearanceData.ApplyModifiedPropertiesWithoutUndo();
            appearance.CharacterRenderer.sharedMaterial = playerMaterial;
            EditorUtility.SetDirty(appearance.CharacterRenderer);

            var previous = art.Find("04 URP Sunlight");
            if (previous != null) previous.gameObject.SetActive(false);
            var root = Child(art,"90 Top Sun Shafts");
            root.position = Vector3.zero;
            root.rotation = Quaternion.identity;
            root.localScale = Vector3.one;
            var controller = root.GetComponent<CourtyardSunShafts>() ?? root.gameObject.AddComponent<CourtyardSunShafts>();
            int[] sorting = art.GetComponentsInChildren<TilemapRenderer>(true).Select(r => r.sortingLayerID)
                .Append(appearance.CharacterRenderer.sortingLayerID).Distinct().ToArray();
            var ambient = Light(Child(root,"00 Environment Fill"),sorting);
            ambient.shapeLightFalloffSize = 2f;
            var beamParent = Child(root,"10 Long Sun Shafts");
            var beams = new Light2D[13];
            for(int i=0;i<beams.Length;i++) beams[i] = Light(Child(beamParent,"Sun Shaft "+(i+1).ToString("00")),sorting);

            var fog = Child(root,"20 Upper Air - Above Characters");
            var meshFilter = fog.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = fog.gameObject.AddComponent<MeshFilter>();
            var renderer = fog.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = fog.gameObject.AddComponent<MeshRenderer>();
            string meshPath=Root+"/CourtyardAirPlane.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(mesh == null) { mesh=new Mesh { name="CourtyardAirPlane" }; AssetDatabase.CreateAsset(mesh,meshPath); }
            mesh.Clear();
            mesh.vertices=new[] {new Vector3(-17,-27,0),new Vector3(17,-27,0),new Vector3(17,26,0),new Vector3(-17,26,0)};
            mesh.uv=new[] {Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            mesh.triangles=new[] {0,2,1,0,3,2};
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
            meshFilter.sharedMesh=mesh;
            renderer.sharedMaterial=MaterialAt(Root+"/CourtyardShaftFog.mat",fogShader);
            renderer.sharedMaterial.SetColor("_BeamColor",new Color(1f,0.94f,0.82f,1f));
            renderer.sortingLayerID=appearance.CharacterRenderer.sortingLayerID;
            renderer.sortingOrder=30000;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;

            var volumeObject=Child(root,"30 Sun Bloom");
            var volume=volumeObject.GetComponent<Volume>() ?? volumeObject.gameObject.AddComponent<Volume>();
            volume.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root+"/SunlightVolume.asset");
            if (volume.sharedProfile != null && volume.sharedProfile.TryGet<Bloom>(out var bloom))
            {
                bloom.intensity.Override(0.03f);
                bloom.threshold.Override(1.1f);
                EditorUtility.SetDirty(bloom);
            }
            volume.isGlobal=true; volume.priority=10; volume.weight=1;
            var camera=All<Camera>(scene).Single(c=>c.CompareTag("MainCamera"));
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            camera.allowHDR=true;
            var data=new SerializedObject(controller);
            data.FindProperty("_senses").objectReferenceValue=player.GetComponent<SenseController>();
            data.FindProperty("_worldVisuals").objectReferenceValue=All<WorldVisualGroup>(scene).Single();
            data.FindProperty("_camera").objectReferenceValue=camera;
            data.FindProperty("_ambient").objectReferenceValue=ambient;
            data.FindProperty("_fogRenderer").objectReferenceValue=renderer;
            data.FindProperty("_volume").objectReferenceValue=volume;
            data.FindProperty("_playerRenderer").objectReferenceValue=appearance.CharacterRenderer;
            data.FindProperty("_playerLitMaterial").objectReferenceValue=playerMaterial;
            // 光束明暗由真实灯光形成，薄雾仅增加空气感，避免亮区丢失瓦片纹理。
            data.FindProperty("_ambientIntensity").floatValue=0.54f;
            data.FindProperty("_sunIntensity").floatValue=0.30f;
            data.FindProperty("_shaftOpacity").floatValue=0.05f;
            data.FindProperty("_mistOpacity").floatValue=0.005f;
            if (data.FindProperty("_playerOutsideMaterial").objectReferenceValue == null)
                data.FindProperty("_playerOutsideMaterial").objectReferenceValue=originalPlayerMaterial;
            var beamRefs=data.FindProperty("_beams"); beamRefs.arraySize=beams.Length;
            for(int i=0;i<beams.Length;i++) beamRefs.GetArrayElementAtIndex(i).objectReferenceValue=beams[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            controller.ApplySettings();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
        }
        private static Light2D Light(Transform target,int[] sorting)
        {
            target.position=Vector3.zero; target.rotation=Quaternion.identity;
            var light=target.GetComponent<Light2D>() ?? target.gameObject.AddComponent<Light2D>();
            light.lightType=Light2D.LightType.Freeform;
            light.enabled=true;
            light.blendStyleIndex=0; light.falloffIntensity=0.5f; light.shadowIntensity=0;
            var data=new SerializedObject(light);
            var ids=data.FindProperty("m_ApplyToSortingLayers");ids.arraySize=sorting.Length;
            for(int i=0;i<sorting.Length;i++) ids.GetArrayElementAtIndex(i).intValue=sorting[i];
            data.FindProperty("m_ShadowIntensityEnabled").boolValue=false;
            data.ApplyModifiedPropertiesWithoutUndo();
            return light;
        }
        private static Material MaterialAt(string path,Shader shader)
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null) {material=new Material(shader);AssetDatabase.CreateAsset(material,path);}
            material.shader=shader; EditorUtility.SetDirty(material);return material;
        }
        private static Transform Child(Transform parent,string name)
        {
            var found=parent.Find(name);if(found!=null)return found;
            var go=new GameObject(name);go.transform.SetParent(parent,false);return go.transform;
        }
        private static T[] All<T>(Scene scene) where T:Component => scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<T>(true)).ToArray();
        private static string PhysicalSignature(Scene scene)
        {
            var result=new StringBuilder();
            foreach(var item in All<Component>(scene).Where(c=>c is Rigidbody2D || c is Collider2D || c is Tilemap).OrderBy(c=>c.GetInstanceID()))
                result.Append(item.GetInstanceID()).Append('|').Append(EditorJsonUtility.ToJson(item)).Append('|').Append(item.transform.position.ToString("R")).Append('\n');
            return result.ToString();
        }
    }
}
