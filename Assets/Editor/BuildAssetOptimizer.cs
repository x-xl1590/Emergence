using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Profiling;

namespace Perception.BuildTools
{
    /// <summary>显式执行的编辑器资源整理；不挂场景、不在导入回调中覆盖美术设置。</summary>
    public static class BuildAssetOptimizer
    {
        private const string IconRoot = "Assets/Art/AppIcon/";
        private const string MediumFont = "Assets/Art/fonts/LXGW975Yuan/Resources/Fonts/LXGW975YuanSC-500W.ttf";
        private const string KeptFont = "Assets/Art/fonts/LXGW975Yuan/Source/LXGW975YuanSC-500W.ttf";
        [Serializable] private sealed class Row
        {
            public string path, beforeFormat, afterFormat, guid, spritesBefore, spritesAfter;
            public long beforeBytes, afterBytes;
            public int beforeWidth, beforeHeight, afterWidth, afterHeight;
        }
        [Serializable] private sealed class Report { public List<Row> textures = new List<Row>(); public string status; }

        public static void RunBatch()
        {
            try { Apply(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Perception/构建/应用贴图压缩与应用图标")]
        public static void Apply()
        {
            var report = new Report();
            string[] paths = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art", "Assets/Resources" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in paths)
                {
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (importer == null || texture == null || path.StartsWith(IconRoot) || importer.isReadable ||
                        texture.width * (long)texture.height < 65536 || importer.filterMode == FilterMode.Point ||
                        (importer.textureType != TextureImporterType.Default && importer.textureType != TextureImporterType.Sprite)) continue;
                    var row = new Row { path = path, beforeFormat = texture.format.ToString(),
                        beforeBytes = Profiler.GetRuntimeMemorySizeLong(texture), beforeWidth = texture.width,
                        beforeHeight = texture.height, guid = AssetDatabase.AssetPathToGUID(path), spritesBefore = SpriteLayout(path) };
                    report.textures.Add(row);
                    var defaults = importer.GetDefaultPlatformTextureSettings();
                    int maxSize = defaults.maxTextureSize;
                    // 全屏 CG 原图仍保留；发布端按 1080p 画面使用 2048 上限，不缩减人物/瓦片图集。
                    bool cg = path.StartsWith("Assets/Art/Level01/VisionCG/") && importer.textureType == TextureImporterType.Default;
                    if (cg) { maxSize = Math.Min(2048, maxSize); importer.mipmapEnabled = false; }
                    defaults.textureCompression = TextureImporterCompression.CompressedHQ;
                    defaults.compressionQuality = 60;
                    importer.SetPlatformTextureSettings(defaults);
                    bool aligned = texture.width % 4 == 0 && texture.height % 4 == 0;
                    // Windows 块压缩要求尺寸整除 4；非整除素材保持原画布和切片，避免强行拉伸。
                    SetPlatform(importer, "Standalone", maxSize, aligned ? TextureImporterFormat.BC7 : TextureImporterFormat.RGBA32);
                    SetPlatform(importer, "Android", maxSize, TextureImporterFormat.ASTC_4x4);
                    SetPlatform(importer, "iPhone", maxSize, TextureImporterFormat.ASTC_4x4);
                    AssetDatabase.WriteImportSettingsIfDirty(path);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (var row in report.textures)
                AssetDatabase.ImportAsset(row.path, ImportAssetOptions.ForceSynchronousImport);

            ConfigureIcons();
            if (AssetDatabase.LoadAssetAtPath<Font>(MediumFont) != null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Art/fonts/LXGW975Yuan/Source"))
                    AssetDatabase.CreateFolder("Assets/Art/fonts/LXGW975Yuan", "Source");
                string error = AssetDatabase.MoveAsset(MediumFont, KeptFont);
                if (!string.IsNullOrEmpty(error)) throw new Exception(error);
            }
            AssetDatabase.SaveAssets();
            foreach (var row in report.textures)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(row.path);
                row.afterFormat = tex.format.ToString(); row.afterWidth = tex.width; row.afterHeight = tex.height;
                row.afterBytes = Profiler.GetRuntimeMemorySizeLong(tex); row.spritesAfter = SpriteLayout(row.path);
                if (row.guid != AssetDatabase.AssetPathToGUID(row.path) || row.spritesBefore != row.spritesAfter)
                    throw new Exception("切片或 GUID 被意外改变：" + row.path);
                if (tex.width < 1 || tex.height < 1) throw new Exception("贴图导入失败：" + row.path);
            }
            report.status = "PASS: GUID、Sprite 文件 ID、切片矩形、Pivot、PPU 均保持一致";
            string output = OutputDirectory(); Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "unity-textures.json"), JsonUtility.ToJson(report, true));
            PortraitAtlasOptimizer.Apply();
            Debug.Log("BuildAssetOptimizer: " + report.status + "; textures=" + report.textures.Count);
        }
        private static void SetPlatform(TextureImporter importer, string platform, int maxSize, TextureImporterFormat format)
        {
            var settings = importer.GetPlatformTextureSettings(platform);
            settings.name = platform; settings.overridden = true; settings.maxTextureSize = maxSize;
            settings.format = format; settings.textureCompression = TextureImporterCompression.CompressedHQ;
            settings.compressionQuality = 60; settings.crunchedCompression = false;
            importer.SetPlatformTextureSettings(settings);
        }
        private static string SpriteLayout(string path) => string.Join("\n", AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>().OrderBy(s => s.name).Select(s =>
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(s, out string guid, out long id);
                return $"{s.name}|{id}|{s.rect}|{s.pivot}|{s.pixelsPerUnit}";
            }));
        public static void ConfigureIcons()
        {
            var main = AssetDatabase.LoadAssetAtPath<Texture2D>(IconRoot + "Piror.png");
            var front = AssetDatabase.LoadAssetAtPath<Texture2D>(IconRoot + "PirorAdaptiveForeground.png");
            var back = AssetDatabase.LoadAssetAtPath<Texture2D>(IconRoot + "PirorAdaptiveBackground.png");
            if (main == null || front == null || back == null) throw new Exception("缺少应用图标");
            foreach (var texture in new[] { main, front, back })
            {
                string path = AssetDatabase.GetAssetPath(texture);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default; importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 1024; importer.SaveAndReimport();
            }
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { main });
            int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
            if (sizes.Length > 0) PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, sizes.Select(_ => main).ToArray());
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var icon in icons)
                    icon.SetTextures(icon.maxLayerCount > 1 ? new[] { back, front } : new[] { main });
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }
        private static string OutputDirectory()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-playtestOutput");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : "Logs/AssetOptimization";
        }
    }
}
