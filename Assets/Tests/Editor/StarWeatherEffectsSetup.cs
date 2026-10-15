using System;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTests
{
    public static class StarWeatherEffectsSetup
    {
        public const string PrefabPath = "Assets/Prefabs/World/Weatherstar.prefab";
        public const string MaterialPath = "Assets/Art/Level04Rain/StarDustParticle.mat";
        [MenuItem("Perception/表现接入/第五关星芒尾迹与消散")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play。");
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            var weather = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PressurePlateWeather>(true)).Single();
            var group = (GameObject)new SerializedObject(weather).FindProperty("_petals").objectReferenceValue;
            var sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Level04Rain/Textures/GoldenStarBarrage_Atlas.png")
                .OfType<Sprite>().Where(s => s.name != "GoldenStar_4").OrderBy(s => s.name).ToArray();
            if (sprites.Length != 3) throw new InvalidOperationException("需要前三张星芒切片，第四张只作轨迹参考。");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Level04Rain/StarDustParticle.shader");
                if (shader == null) throw new InvalidOperationException("缺少星尘粒子 Shader。");
                material = new Material(shader) { name = "StarDustParticle" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var star = root.GetComponent<StarProjectileVisual>();
                if (star == null) star = root.AddComponent<StarProjectileVisual>();
                var config = new SerializedObject(star);
                config.FindProperty("_particleMaterial").objectReferenceValue = material;
                config.FindProperty("_trailMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Level04Rain/MeteorTrail.mat");
                config.ApplyModifiedPropertiesWithoutUndo();
                var original = new SerializedObject(root.GetComponent<AmbientProjectileVisual>());
                original.FindProperty("_swayAmplitude").floatValue = 0f;
                original.FindProperty("_initialAngleRange").vector2Value = Vector2.zero;
                original.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            foreach (var emitter in group.GetComponentsInChildren<AmbientProjectileEmitter>(true))
            {
                Undo.RecordObject(emitter, "配置第五关星芒表现");
                var data = new SerializedObject(emitter);
                var array = data.FindProperty("_sprites"); array.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
                data.FindProperty("_spinRange").vector2Value = Vector2.zero;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
