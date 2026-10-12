using System;
using System.IO;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Editor
{
    /// <summary>临时预览场景内验证材质隔离、保存重应用及一次批量操作的撤销。</summary>
    public static class LevelTilemapStyleValidation
    {
        public static void Run(string outputPath)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            string generatedPath = null;
            Material original = null;
            try
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                Shader lit = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
                Require(unlit != null && lit != null, "URP 2D Shader 不完整。");
                original = new Material(unlit);
                GameObject root = new GameObject("Tilemap Style Validation", typeof(Grid), typeof(LevelTilemapStyleRegistry));
                SceneManager.MoveGameObjectToScene(root, preview);
                LevelTilemapStyleRegistry registry = root.GetComponent<LevelTilemapStyleRegistry>();
                TilemapRenderer first = CreateMap(root.transform, "TilemapStyleValidation_First");
                TilemapRenderer other = CreateMap(root.transform, "TilemapStyleValidation_Other");
                first.sharedMaterial = other.sharedMaterial = original;
                LevelTilemapStyleRegistry.LevelGroup firstGroup = registry.RegisterGroup("first", "第一关测试", new[] { first });
                registry.RegisterGroup("other", "其他关测试", new[] { other, first });
                Require(registry.Groups[1].Tilemaps.Count == 1, "同一图层被重复分配。");
                Require(LevelTilemapStyleWindow.ApplyToGroup(registry, firstGroup, null, lit) == 1, "批量目标数量不正确。");
                generatedPath = AssetDatabase.GetAssetPath(first.sharedMaterial);
                Require(first.sharedMaterial != original && first.sharedMaterial.shader == lit, "第一关没有独立 Lit 材质。");
                Require(other.sharedMaterial == original && original.shader == unlit, "批量操作修改了其他关卡或共享模板。");
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Require(first.sharedMaterial == original, "撤销未恢复渲染器材质。");
                Require(registry.Groups[0].Tilemaps[0].OverrideMaterial == null, "撤销未恢复配置。");
                Undo.PerformRedo();
                Require(first.sharedMaterial != null && first.sharedMaterial.shader == lit, "重做未恢复独立 Lit 材质。");
                first.sharedMaterial = original;
                Require(registry.ApplyConfiguredMaterials() == 1 && first.sharedMaterial.shader == lit, "保存重应用没有恢复配置。");
                registry.Groups[0].Managed = false;
                first.sharedMaterial = original;
                Require(registry.ApplyConfiguredMaterials() == 0 && first.sharedMaterial == original, "取消管理的图层仍被覆写。");
                registry.Groups[0].Managed = true;
                registry.Groups[0].Tilemaps[0].Managed = false;
                Require(LevelTilemapStyleWindow.ApplyToGroup(registry, registry.Groups[0], null, lit) == 0, "未勾选的图层参与了批量更换。");
                Require(registry.ApplyConfiguredMaterials() == 0 && first.sharedMaterial == original, "未勾选图层仍被重应用。");
                Directory.CreateDirectory(outputPath);
                File.WriteAllText(Path.Combine(outputPath, "ShaderManager_PASS.txt"), "PASS\n跨组及共享材质隔离\n重复归属拒绝\n批量材质 Undo / Redo\n派生图层重建后重应用\n取消组管理不覆写\n未勾选图层不参与批量或重应用\n");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (original != null) UnityEngine.Object.DestroyImmediate(original);
                if (!string.IsNullOrEmpty(generatedPath) && generatedPath.StartsWith(LevelTilemapStyleWindow.MaterialRoot + "/", StringComparison.Ordinal)
                    && Path.GetFileName(generatedPath).Contains("TilemapStyleValidation_First"))
                    AssetDatabase.DeleteAsset(generatedPath);
            }
        }

        private static TilemapRenderer CreateMap(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(parent, false);
            return go.GetComponent<TilemapRenderer>();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
