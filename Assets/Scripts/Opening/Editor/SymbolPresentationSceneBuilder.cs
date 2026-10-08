using System;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class SymbolPresentationSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/SymbolPresentationTest.unity";
        private static readonly string[] Names = { "vision", "hearing", "smell", "touch" };

        [MenuItem("Perception/符号演出/新建独立测试场景")]
        public static void Build()
        {
            if (Application.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            // 重复运行创建新文件，绝不覆盖用户调好的测试场景或正式主场景。
            string path = AssetDatabase.GenerateUniqueAssetPath(ScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Study Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.backgroundColor = new Color(.17f, .19f, .19f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = new Vector3(0, 0, -10);
            camera.farClipPlane = 1000f;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/SymbolReveal/SymbolStroke.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Perception/Symbol Stroke"));
                AssetDatabase.CreateAsset(material, "Assets/Art/SymbolReveal/SymbolStroke.mat");
            }
            var visualHost = new GameObject("Opening Visual (isolated)");
            visualHost.SetActive(false);
            var visual = visualHost.AddComponent<OpeningSuspendedDiamond>();
            Set(visual, "_viewCamera", camera);
            Set(visual, "_lineMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat"));
            Set(visual, "_backgroundMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningBackground.mat"));
            visualHost.SetActive(true);
            var flight = new GameObject("Flight Symbols - Vision Hearing Smell Touch").AddComponent<OpeningSymbolSequence>();
            // 图一布局：上排左、中、右，下排右；固定在世界中，随真实变焦自然进入视野。
            Vector3[] positions = { new Vector3(-65, 75), new Vector3(0, 90), new Vector3(65, 75), new Vector3(48, 18) };
            var flightSymbols = new SymbolStrokeReveal[4];
            var unlockSymbols = new SymbolStrokeReveal[4];
            var unlock = new GameObject("Unlock Presentation").AddComponent<SenseUnlockPresentation>();
            for (int i = 0; i < 4; i++)
            {
                flightSymbols[i] = MakeSymbol(Names[i], flight.transform, material);
                flightSymbols[i].transform.position = positions[i];
                flightSymbols[i].transform.localScale = Vector3.one * (i == 3 ? 34f : 44f) / 5.12f;
                unlockSymbols[i] = MakeSymbol(Names[i], unlock.transform, material);
                unlockSymbols[i].GetComponent<SpriteRenderer>().sortingOrder = 50;
                unlockSymbols[i].SetProgress(0f);
            }
            SetArray(flight, "_symbols", flightSymbols);
            Set(unlock, "_viewCamera", camera);
            SetArray(unlock, "_symbols", unlockSymbols);
            var sandbox = new GameObject("Sandbox Controls").AddComponent<SymbolPresentationSandbox>();
            Set(sandbox, "_viewCamera", camera);
            Set(sandbox, "_openingVisual", visual);
            Set(sandbox, "_flightSymbols", flight);
            Set(sandbox, "_unlock", unlock);
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            Debug.Log("独立符号测试场景已保存：" + path);
        }

        private static SymbolStrokeReveal MakeSymbol(string name, Transform parent, Material material)
        {
            string mapPath = "Assets/Art/SymbolReveal/" + name + "-time.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(mapPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            var go = new GameObject(name + " - Stroke Reveal");
            go.transform.SetParent(parent, false);
            var reveal = go.AddComponent<SymbolStrokeReveal>();
            reveal.Configure(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/ui_symbol/icons/" + name + ".png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>(mapPath), material);
            go.GetComponent<SpriteRenderer>().sortingOrder = 10;
            return reveal;
        }

        private static void Set(UnityEngine.Object target, string name, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(name).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(UnityEngine.Object target, string name, SymbolStrokeReveal[] values)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
