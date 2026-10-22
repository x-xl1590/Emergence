using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Perception.EditorTests
{
    /// <summary>保留得意体 SDF 留白并维护 NPC 纯黑无描边材质；保留旧类名兼容安装器，不修改或保存场景。</summary>
    [InitializeOnLoad]
    public static class SmileyPixelOutlineSetup
    {
        public const string FontPath = "Assets/Resources/UI/SmileySans-Oblique SDF.asset";
        public const string SourceFontPath = "Assets/Resources/UI/SmileySans-Oblique.ttf";
        public const string OutlineMaterialPath = "Assets/Resources/UI/SmileySans-PlainBlack.mat";
        public const string ShaderName = "Perception/UI/SmileySans Pixel Outline";
        public const int AtlasPadding = 48;
        // 用户改用纯黑字；保留原图集 padding，避免重排字体资源。
        public const float OutlinePixels = 0f;

        [Serializable] private sealed class MaterialRequest { public string outputDirectory; }
        [Serializable] private sealed class MaterialReport { public bool passed; public float configuredPixels; public string error; }
        private const string MaterialRequestPath = "Logs/Typography1018/update-material.json";
        private static double _nextMaterialPoll;

        static SmileyPixelOutlineSetup() { EditorApplication.update += PollMaterialRequest; }

        // 仅按明确请求更新两份字体材质，不重新迁移文字、不保存任何场景。
        private static void PollMaterialRequest()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextMaterialPoll) return;
            _nextMaterialPoll = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(MaterialRequestPath)) return;
            var request = JsonUtility.FromJson<MaterialRequest>(File.ReadAllText(MaterialRequestPath));
            if (request == null || string.IsNullOrWhiteSpace(request.outputDirectory)) return;
            File.Move(MaterialRequestPath, MaterialRequestPath + ".running");
            var report = new MaterialReport { configuredPixels = OutlinePixels };
            try
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                var shared = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
                if (font == null || font.material == null || shared == null) throw new InvalidOperationException("NPC 字体材质缺失。");
                foreach (var material in new[] { font.material, shared })
                {
                    material.SetFloat("_OutlinePixels", OutlinePixels);
                    EditorUtility.SetDirty(material);
                    AssetDatabase.SaveAssetIfDirty(material);
                    TMPro_EventManager.ON_MATERIAL_PROPERTY_CHANGED(true, material);
                }
                report.passed = Mathf.Approximately(font.material.GetFloat("_OutlinePixels"), OutlinePixels) && Mathf.Approximately(shared.GetFloat("_OutlinePixels"), OutlinePixels);
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogError(error); }
            finally
            {
                Directory.CreateDirectory(request.outputDirectory);
                File.WriteAllText(Path.Combine(request.outputDirectory, "material-update-report.json"), JsonUtility.ToJson(report, true));
                File.Move(MaterialRequestPath + ".running", MaterialRequestPath + ".completed-" + DateTime.Now.ToString("yyyyMMddHHmmssfff"));
            }
        }

        /// <summary>由现有安装器调用。保留字体主资产及共享材质的 GUID，先在内存验证新图集，再替换子资产。</summary>
        public static TMP_FontAsset RebuildFontWithPixelOutline(string additionalCharacters)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在编辑模式且脚本编译完成后重建得意体。 ");

            TMP_FontAsset target = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            Font source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            Material shared = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            Shader shader = Shader.Find(ShaderName);
            if (target == null || source == null || shared == null || shader == null)
                throw new InvalidOperationException("得意体主资产、源 TTF、纯黑共享材质或字体 Shader 缺失。 ");

            string fontGuid = AssetDatabase.AssetPathToGUID(FontPath);
            string materialGuid = AssetDatabase.AssetPathToGUID(OutlineMaterialPath);
            var required = new HashSet<uint>(target.characterTable.Select(character => character.unicode));
            if (!string.IsNullOrEmpty(additionalCharacters))
                foreach (char character in additionalCharacters) required.Add(character);
            // 换行等由 TMP 排版处理，不请求 FontEngine 栅格化不可见控制字符。
            required.RemoveWhere(code => code < 32 || code == 0x200B || code == 0x200D || code == 0xFEFF);

            int pointSize = Mathf.RoundToInt(target.faceInfo.pointSize);
            if (pointSize <= 0) throw new InvalidOperationException("原字库 pointSize 无效，拒绝改动字号度量。 ");
            TMP_FontAsset replacement = TMP_FontAsset.CreateFontAsset(source, pointSize, AtlasPadding,
                GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (replacement == null) throw new InvalidOperationException("得意体 SDF 重建失败，原资产未修改。 ");

            try
            {
                replacement.name = target.name;
                replacement.normalStyle = target.normalStyle;
                replacement.boldStyle = target.boldStyle;
                replacement.italicStyle = 0;
                replacement.fallbackFontAssetTable = new List<TMP_FontAsset>(target.fallbackFontAssetTable);
                // TMP 3.0.7 的扩展图集分支读取这个缓存，必须先初始化再大量填字。
                Texture2D firstAtlas = replacement.atlasTexture;
                firstAtlas.name = replacement.name + " Atlas";
                replacement.TryAddCharacters(required.OrderBy(code => code).ToArray(), out uint[] missing, true);
                if (missing != null && missing.Length > 0)
                    throw new InvalidOperationException("得意体源文件缺少待迁移字符：" +
                        string.Join(", ", missing.Select(code => "U+" + code.ToString("X4"))));

                Texture2D[] atlases = replacement.atlasTextures.Take(replacement.atlasTextureCount).ToArray();
                if (atlases.Length == 0 || atlases.Any(atlas => atlas == null))
                    throw new InvalidOperationException("新 SDF 图集为空，原资产未修改。 ");
                Material defaultMaterial = replacement.material;
                defaultMaterial.name = replacement.name + " Plain Black Material";
                ConfigureMaterial(defaultMaterial, shader, atlases[0], replacement);

                UnityEngine.Object[] oldParts = AssetDatabase.LoadAllAssetsAtPath(FontPath)
                    .Where(part => part != target && (part is Texture2D || part is Material)).ToArray();
                // 新图集全部先登记为同一主资产的子资产，再复制引用；主资产 GUID 和 fileID 保持原值。
                for (int i = 0; i < atlases.Length; i++)
                {
                    atlases[i].name = replacement.name + " Atlas " + i;
                    AssetDatabase.AddObjectToAsset(atlases[i], target);
                    EditorUtility.SetDirty(atlases[i]);
                }
                AssetDatabase.AddObjectToAsset(defaultMaterial, target);
                EditorUtility.CopySerialized(replacement, target);
                target.atlasTextures = atlases;
                target.material = defaultMaterial;
                target.ReadFontAssetDefinition();

                shared.shader = shader;
                shared.CopyPropertiesFromMaterial(defaultMaterial);
                ConfigureMaterial(shared, shader, atlases[0], target);
                foreach (UnityEngine.Object oldPart in oldParts)
                    UnityEngine.Object.DestroyImmediate(oldPart, true);

                EditorUtility.SetDirty(defaultMaterial);
                EditorUtility.SetDirty(target);
                EditorUtility.SetDirty(shared);
                AssetDatabase.SaveAssetIfDirty(target);
                AssetDatabase.SaveAssetIfDirty(shared);
                AssetDatabase.ImportAsset(FontPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                target = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                target.ReadFontAssetDefinition();
                if (AssetDatabase.AssetPathToGUID(FontPath) != fontGuid ||
                    AssetDatabase.AssetPathToGUID(OutlineMaterialPath) != materialGuid)
                    throw new InvalidOperationException("字体或共享材质 GUID 改变，停止场景迁移。 ");
                if (target.atlasPadding != AtlasPadding || target.faceInfo.pointSize != pointSize ||
                    target.atlasTexture == null || target.material == null)
                    throw new InvalidOperationException("SDF 保存重导入核对失败。 ");

                TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, target);
                TMPro_EventManager.ON_MATERIAL_PROPERTY_CHANGED(true, shared);
                return target;
            }
            finally
            {
                // 已登记的材质和图集归主资产持有；仅销毁未保存的临时字库容器。
                UnityEngine.Object.DestroyImmediate(replacement);
            }
        }

        private static void ConfigureMaterial(Material material, Shader shader, Texture2D atlas, TMP_FontAsset font)
        {
            material.shader = shader;
            material.shaderKeywords = new string[0];
            material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, font.atlasWidth);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, font.atlasHeight);
            material.SetFloat(ShaderUtilities.ID_GradientScale, font.atlasPadding + 1);
            material.SetFloat(ShaderUtilities.ID_WeightNormal, font.normalStyle);
            material.SetFloat(ShaderUtilities.ID_WeightBold, font.boldStyle);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0f);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            material.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);
            material.SetFloat("_OutlinePixels", OutlinePixels);
            material.SetColor(ShaderUtilities.ID_FaceColor, Color.black);
            material.SetColor(ShaderUtilities.ID_OutlineColor, Color.clear);
            ShaderUtilities.UpdateShaderRatios(material);
        }
    }
}
