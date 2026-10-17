using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Perception.BuildTools
{
    /// <summary>仅处理实际对话立绘；保留原图、Sprite 身份和世界尺寸，由图集消除非整四尺寸的未压缩回退。</summary>
    public static class PortraitAtlasOptimizer
    {
        public const string AtlasPath = "Assets/Art/UI/DialoguePortraits.spriteatlasv2";
        public static readonly string[] Portraits =
        {
            "Assets/Art/人物行走/exec-8bf8398c-60fc-48d4-b5c5-41ac8d386bba.png",
            "Assets/Art/人物行走/singing-snowman.png",
            "Assets/Art/Characters/Fox/fox.png"
        };

        public static void RunBatch()
        {
            try { Apply(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Perception/构建/压缩对话立绘图集")]
        public static void Apply()
        {
            var before = Portraits.Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).ToArray();
            if (before.Any(s => s == null)) throw new Exception("对话立绘缺失，不猜测替代素材。");
            var bounds = before.Select(s => s.bounds).ToArray();
            var ids = before.Select(Id).ToArray();
            foreach (string path in Portraits)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                // 当前 UI 立绘显示高度小于 800px；1024 发布上限保留余量，源 PNG 不缩小。
                foreach (string platform in new[] { "DefaultTexturePlatform", "Standalone", "Android", "iPhone" })
                {
                    var settings = importer.GetPlatformTextureSettings(platform);
                    settings.maxTextureSize = 1024;
                    importer.SetPlatformTextureSettings(settings);
                }
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            if (!File.Exists(AtlasPath))
            {
                var source = new SpriteAtlasAsset();
                source.Add(Portraits.Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p)).ToArray());
                SpriteAtlasAsset.Save(source, AtlasPath);
                AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceSynchronousImport);
            }
            var atlasImporter = (SpriteAtlasImporter)AssetImporter.GetAtPath(AtlasPath);
            atlasImporter.includeInBuild = true;
            var packing = atlasImporter.packingSettings;
            packing.enableRotation = false; packing.enableTightPacking = false; packing.padding = 4;
            atlasImporter.packingSettings = packing;
            var texture = atlasImporter.textureSettings;
            texture.generateMipMaps = false; texture.readable = false; texture.sRGB = true; texture.filterMode = FilterMode.Bilinear;
            atlasImporter.textureSettings = texture;
            foreach (string platform in new[] { "DefaultTexturePlatform", "Standalone", "Android", "iPhone" })
            {
                var settings = atlasImporter.GetPlatformSettings(platform);
                settings.name = platform; settings.maxTextureSize = 2048; settings.overridden = platform != "DefaultTexturePlatform";
                settings.format = platform == "Standalone" ? TextureImporterFormat.BC7 :
                    platform == "DefaultTexturePlatform" ? TextureImporterFormat.Automatic : TextureImporterFormat.ASTC_4x4;
                settings.textureCompression = TextureImporterCompression.CompressedHQ;
                settings.compressionQuality = 80;
                atlasImporter.SetPlatformSettings(settings);
            }
            atlasImporter.SaveAndReimport();
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            for (int i = 0; i < Portraits.Length; i++)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Portraits[i]);
                if (Id(sprite) != ids[i] || Vector3.Distance(sprite.bounds.size, bounds[i].size) > .02f ||
                    Vector3.Distance(sprite.bounds.center, bounds[i].center) > .02f || !atlas.CanBindTo(sprite))
                    throw new Exception("立绘身份、尺寸或图集接线异常：" + Portraits[i]);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("PORTRAIT_ATLAS_PASS：3 张立绘，原图和引用保留，发布上限 1024，Windows BC7 / 移动端 ASTC4x4。");
        }

        private static string Id(Sprite sprite)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long fileId);
            return guid + ":" + fileId;
        }
    }
}
