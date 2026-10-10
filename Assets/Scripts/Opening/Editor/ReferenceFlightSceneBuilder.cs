using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class ReferenceFlightSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/SymbolFlightReferenceTest.unity";

        [MenuItem("Perception/符号演出/创建参考视频镜头修订场景")]
        public static void Build()
        {
            if (Application.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string path = AssetDatabase.GenerateUniqueAssetPath(ScenePath);
            if (!AssetDatabase.CopyAsset(SymbolPresentationSceneBuilder.ScenePath, path))
                throw new System.InvalidOperationException("无法复制已有测试场景。");
            var scene = EditorSceneManager.OpenScene(path);
            var sandbox = Object.FindObjectOfType<SymbolPresentationSandbox>(true);
            var so = new SerializedObject(sandbox);
            var camera = (Camera)so.FindProperty("_viewCamera").objectReferenceValue;
            var visual = (OpeningSuspendedDiamond)so.FindProperty("_openingVisual").objectReferenceValue;
            var symbols = (OpeningSymbolSequence)so.FindProperty("_flightSymbols").objectReferenceValue;
            sandbox.gameObject.SetActive(true);
            visual.gameObject.SetActive(true);
            symbols.gameObject.SetActive(true);
            // 修订在副本中建立参考构图，原测试场景的用户排布完全保留。
            visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            visual.transform.localScale = Vector3.one;
            var vs = new SerializedObject(visual);
            vs.FindProperty("_ringRadius").floatValue = 8.2f;
            vs.FindProperty("_ringSpacing").floatValue = .23f;
            vs.FindProperty("_layoutHeight").floatValue = 10f;
            vs.FindProperty("_minimumDiamondPixelWidth").floatValue = 1.2f;
            vs.FindProperty("_minimumDiamondPixelRadius").floatValue = 3f;
            vs.FindProperty("_fillDiamondBackground").boolValue = true;
            vs.ApplyModifiedPropertiesWithoutUndo();
            Vector3 origin = visual.OriginWorldPosition;
            camera.transform.position = origin + Vector3.back * 10f;
            symbols.transform.SetPositionAndRotation(origin, Quaternion.identity);
            symbols.transform.localScale = Vector3.one;
            var seq = new SerializedObject(symbols);
            seq.FindProperty("_startDelay").floatValue = 13f;
            seq.FindProperty("_stagger").floatValue = 2f;
            seq.FindProperty("_drawDuration").floatValue = 6f;
            seq.FindProperty("_fadeStart").floatValue = 53f;
            Vector3[] positions = { new Vector3(-26f,65f), new Vector3(0f,60f), new Vector3(26f,65f), new Vector3(20f,94f) };
            var array = seq.FindProperty("_symbols");
            for (int i = 0; i < 4; i++)
            {
                var item = (Component)array.GetArrayElementAtIndex(i).objectReferenceValue;
                item.gameObject.SetActive(true);
                item.transform.localPosition = positions[i];
                item.transform.localScale = Vector3.one * (i == 3 ? 16f : 20f) / 5.12f;
            }
            seq.ApplyModifiedPropertiesWithoutUndo();
            var guides = new GameObject("Flight Guides").AddComponent<FlightGuideVisual>();
            guides.transform.position = origin;
            var gs = new SerializedObject(guides);
            gs.FindProperty("_lineMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            gs.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("_referenceFlight").boolValue = true;
            so.FindProperty("_guides").objectReferenceValue = guides;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log("REFERENCE_FLIGHT_SCENE: " + path);
        }
    }
}
