using System;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTests
{
    public static class ChargeAreaVisualSetup
    {
        [MenuItem("Perception/表现接入/第五关蓄力区域金线")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play。");
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            var charge = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DualPlateCharge>(true))
                .Single(c => c.name.StartsWith("L05_DualPlateCharge", StringComparison.Ordinal));
            if (charge.GetComponent<ChargeAreaVisual>() != null) throw new InvalidOperationException("区域金线已存在，不覆盖当前参数。");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            if (material == null) throw new InvalidOperationException("缺少原开场线条材质。");
            var visual = Undo.AddComponent<ChargeAreaVisual>(charge.gameObject);
            var data = new SerializedObject(visual);
            data.FindProperty("_lineMaterial").objectReferenceValue = material;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = charge.gameObject;
        }
    }
}
