using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>隔离工程生成完整源字体的动态 TMP 字库，并导出字体字段；不保存或重建场景。</summary>
    public static class EmergenceFontSetup
    {
        public const string SourceFontPath = "Assets/Resources/UI/SmileySans-Oblique.ttf";
        public const string FontAssetPath = "Assets/Art/fonts/SmileySans-Oblique SDF.asset";
        public const string SettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string InterfaceWords = "涌现 暂停 继续 重试 返回标题 开始 视觉 听觉 触觉 嗅觉 精神 生命 移动 交互 确认 关闭 输入四位密码 上下拖拽或滚轮调整数字 密码错误 开启 关闭 保护 蓄力 危险 与交流 结束";

        [Serializable]
        public sealed class FontTarget
        {
            public string scenePath;
            public string hierarchyPath;
            public long fileId;
            public int oldFontStyle;
            public int fontStyle;
            public string oldFontGuid;
            public long oldFontFileId;
            public string oldMaterialGuid;
            public long oldMaterialFileId;
            public bool prefabInstance;
        }

        [Serializable]
        public sealed class SceneRecord
        {
            public string path;
            public string sha256;
            public int tmpCount;
        }

        [Serializable]
        public sealed class FontInstallReport
        {
            public string createdUtc;
            public string sourceFontPath;
            public string sourceFontSha256;
            public string fontAssetPath;
            public string fontGuid;
            public long fontFileId;
            public string materialGuid;
            public long materialFileId;
            public string faceFamily;
            public string faceStyle;
            public int atlasCount;
            public int requiredCharacterCount;
            public string requiredCharacters;
            public uint[] primaryMissingCharacters;
            public FontTarget[] targets;
            public SceneRecord[] scenes;
        }

        public static void InstallBatch()
        {
            RequireBatch();
            var characters = new HashSet<uint>();
            for (uint code = 32; code <= 126; code++) characters.Add(code);
            AddCharacters(characters, InterfaceWords);
            AddRuntimeSourceLiterals(characters);
            var targets = new List<FontTarget>();
            SceneRecord[] scenes = CollectSceneContent(characters, targets);

            AssetDatabase.ImportAsset(SourceFontPath, ImportAssetOptions.ForceSynchronousImport);
            Font source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null) throw new InvalidOperationException("缺少官方得意黑斜体源文件：" + SourceFontPath);
            var importer = AssetImporter.GetAtPath(SourceFontPath) as TrueTypeFontImporter;
            if (importer != null && !importer.includeFontData)
            {
                importer.includeFontData = true;
                importer.SaveAndReimport();
                source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            bool isNewAsset = font == null;
            if (isNewAsset)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FontAssetPath));
                AssetDatabase.Refresh();
                font = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048,
                    AtlasPopulationMode.Dynamic, true);
                if (font == null) throw new InvalidOperationException("得意黑动态 SDF 创建失败。");
                font.name = "SmileySans-Oblique SDF";
                font.material.name = "SmileySans-Oblique SDF Material";
                font.atlasTextures[0].name = "SmileySans-Oblique SDF Atlas";
            }
            else if (font.sourceFontFile != source)
            {
                throw new InvalidOperationException("目标字体资产已存在但源文件不同，拒绝覆盖。");
            }

            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            font.isMultiAtlasTexturesEnabled = true;
            // 源文件本身已是斜体；<i> 或误设 Italic 也不应再施加人工倾斜。
            font.italicStyle = 0;
            font.fallbackFontAssetTable = LoadFallbacks();
            // TMP 3.0.7 的扩充图集分支直接读取 m_AtlasTexture.name；此 getter 初始化该缓存。
            // 新字库先在内存中填字，避免未保存的子资产在扩充图集时被提前重导入。
            if (font.atlasTexture == null || font.material == null)
                throw new InvalidOperationException("已有字体的首图集或材质丢失，请先移走隔离工程中的失败资产再重试。");
            uint[] required = characters.OrderBy(code => code).ToArray();
            font.TryAddCharacters(required, out uint[] primaryMissing, true);
            string requiredText = UnicodeString(required);
            if (!font.HasCharacters(requiredText, out uint[] unresolved, true, true))
                throw new InvalidOperationException("得意黑及已有后备字库仍缺字：" + UnicodeList(unresolved));
            // 保存前留住原对象引用。多图集数组按倍数扩容，尾部可能有空槽，不能作为子资产添加。
            Material material = font.material;
            Texture2D[] atlases = font.atlasTextures.Take(font.atlasTextureCount).ToArray();
            if (atlases.Length == 0 || atlases.Any(atlas => atlas == null))
                throw new InvalidOperationException("字体生成产生空图集，停止保存。");
            if (isNewAsset) AssetDatabase.CreateAsset(font, FontAssetPath);
            for (int i = 0; i < atlases.Length; i++)
            {
                Texture2D atlas = atlases[i];
                atlas.name = "SmileySans-Oblique SDF Atlas" + (i == 0 ? string.Empty : " " + i);
                if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, font);
                EditorUtility.SetDirty(atlas);
            }
            if (!AssetDatabase.Contains(material)) AssetDatabase.AddObjectToAsset(material, font);
            font.atlasTextures = atlases;
            font.material = material;
            material.SetTexture(ShaderUtilities.ID_MainTex, atlases[0]);
            EditorUtility.SetDirty(font);
            EditorUtility.SetDirty(material);

            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(SettingsPath);
            if (settings == null) throw new InvalidOperationException("项目 TMP Settings 不存在。");
            var settingsData = new SerializedObject(settings);
            settingsData.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
            settingsData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            ValidatePersistentParts(font);

            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(font, out string fontGuid, out long fontId);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(font.material, out string materialGuid, out long materialId);
            var report = new FontInstallReport
            {
                createdUtc = DateTime.UtcNow.ToString("o"),
                sourceFontPath = SourceFontPath,
                sourceFontSha256 = Hash(SourceFontPath),
                fontAssetPath = FontAssetPath,
                fontGuid = fontGuid,
                fontFileId = fontId,
                materialGuid = materialGuid,
                materialFileId = materialId,
                faceFamily = font.faceInfo.familyName,
                faceStyle = font.faceInfo.styleName,
                atlasCount = font.atlasTextureCount,
                requiredCharacterCount = required.Length,
                requiredCharacters = requiredText,
                primaryMissingCharacters = primaryMissing ?? Array.Empty<uint>(),
                targets = targets.ToArray(),
                scenes = scenes
            };
            foreach (SceneRecord scene in scenes)
                if (scene.sha256 != Hash(scene.path)) throw new InvalidOperationException("字体生成期间场景文件被修改：" + scene.path);
            string reportPath = ReportPath;
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            Debug.Log("EMERGENCE_FONT_INSTALL_PASS: " + targets.Count + " TMP，" + required.Length +
                " 个预填字符，" + font.atlasTextureCount + " 张图集；场景文件未保存。报告：" + reportPath);
        }

        public static string ReportPath
        {
            get
            {
                string configured = Environment.GetEnvironmentVariable("CODEX_FONT_REPORT_PATH");
                return Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ? "FontInstallReport.json" : configured);
            }
        }

        public static void RequireBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅在隔离工程中批处理运行；不直接保存正在编辑的正式工程。");
        }

        private static SceneRecord[] CollectSceneContent(HashSet<uint> characters, List<FontTarget> targets)
        {
            var records = new List<SceneRecord>();
            foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path))
            {
                var record = new SceneRecord { path = path, sha256 = Hash(path) };
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (MonoBehaviour behaviour in Object.FindObjectsOfType<MonoBehaviour>(true))
                {
                    if (behaviour == null || behaviour.gameObject.scene.path != path) continue;
                    var iterator = new SerializedObject(behaviour).GetIterator();
                    while (iterator.Next(true))
                        if (iterator.propertyType == SerializedPropertyType.String)
                            AddCharacters(characters, iterator.stringValue);
                }
                foreach (TMP_Text label in Object.FindObjectsOfType<TMP_Text>(true))
                {
                    if (label.gameObject.scene.path != path) continue;
                    AssetIdentity(label.font, out string oldFontGuid, out long oldFontId);
                    AssetIdentity(label.fontSharedMaterial, out string oldMaterialGuid, out long oldMaterialId);
                    targets.Add(new FontTarget
                    {
                        scenePath = path,
                        hierarchyPath = HierarchyPath(label.transform),
                        fileId = (long)GlobalObjectId.GetGlobalObjectIdSlow(label).targetObjectId,
                        oldFontStyle = (int)label.fontStyle,
                        fontStyle = (int)(label.fontStyle & ~FontStyles.Italic),
                        oldFontGuid = oldFontGuid,
                        oldFontFileId = oldFontId,
                        oldMaterialGuid = oldMaterialGuid,
                        oldMaterialFileId = oldMaterialId,
                        prefabInstance = PrefabUtility.IsPartOfPrefabInstance(label)
                    });
                    record.tmpCount++;
                }
                records.Add(record);
            }
            return records.ToArray();
        }

        private static List<TMP_FontAsset> LoadFallbacks()
        {
            var result = new List<TMP_FontAsset>();
            foreach (string path in new[] { "Assets/Art/fonts/fonts/NotoSansSC-Medium.asset", "Assets/Art/fonts/fonts/NotoSansJP-Regular.asset" })
            {
                TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (fallback != null && !result.Contains(fallback)) result.Add(fallback);
            }
            if (result.Count == 0) throw new InvalidOperationException("原 Noto 后备字库缺失，拒绝丢弃缺字保护。");
            return result;
        }

        private static void AddRuntimeSourceLiterals(HashSet<uint> characters)
        {
            // 补上 IMGUI 固定提示和运行时拼接字样，不把开发说明添加到游戏中。
            var literals = new Regex("@\"(?:\"\"|[^\"])*\"|\"(?:\\\\.|[^\"\\\\])*\"", RegexOptions.Singleline);
            foreach (string path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                if (path.Replace('\\', '/').Contains("/Editor/")) continue;
                foreach (Match match in literals.Matches(File.ReadAllText(path)))
                {
                    string value = match.Value;
                    if (value.StartsWith("@\"", StringComparison.Ordinal)) value = value.Substring(2, value.Length - 3).Replace("\"\"", "\"");
                    else
                    {
                        value = value.Substring(1, value.Length - 2);
                        try { value = Regex.Unescape(value); }
                        catch (ArgumentException) { continue; }
                    }
                    AddCharacters(characters, value);
                }
            }
        }

        private static void AddCharacters(HashSet<uint> characters, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsControl(text[i])) continue;
                uint code;
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    code = (uint)char.ConvertToUtf32(text[i++], text[i]);
                else if (char.IsSurrogate(text[i])) continue;
                else code = text[i];
                characters.Add(code);
            }
        }

        public static string UnicodeString(IEnumerable<uint> values)
        {
            var text = new StringBuilder();
            foreach (uint value in values) text.Append(char.ConvertFromUtf32((int)value));
            return text.ToString();
        }

        public static string UnicodeList(IEnumerable<uint> values) => string.Join(", ", values.Select(value => "U+" + value.ToString("X4")));
        public static string HierarchyPath(Transform target) => target.parent == null ? target.name : HierarchyPath(target.parent) + "/" + target.name;
        private static void AssetIdentity(Object asset, out string guid, out long fileId)
        {
            guid = string.Empty;
            fileId = 0;
            if (asset != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out guid, out fileId);
        }

        private static void ValidatePersistentParts(TMP_FontAsset font)
        {
            if (font == null || font.material == null || font.atlasTextures == null || font.atlasTextures.Length == 0)
                throw new InvalidOperationException("保存后字体、材质或图集引用缺失。");
            var parts = new List<Object> { font.material };
            parts.AddRange(font.atlasTextures.Cast<Object>());
            foreach (Object part in parts)
            {
                if (part == null || AssetDatabase.GetAssetPath(part) != FontAssetPath ||
                    !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(part, out string guid, out long fileId) ||
                    string.IsNullOrEmpty(guid) || fileId == 0)
                    throw new InvalidOperationException("保存后材质/图集不是有效字体子资产。");
            }
            if (font.material.GetTexture(ShaderUtilities.ID_MainTex) != font.atlasTextures[0])
                throw new InvalidOperationException("保存后字体材质没有引用首图集。");
            // 重导入后同样初始化缓存，验证仍可安全动态扩展字库。
            if (font.atlasTexture == null) throw new InvalidOperationException("保存后首图集缓存无法初始化。");
        }

        public static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
    }
}
