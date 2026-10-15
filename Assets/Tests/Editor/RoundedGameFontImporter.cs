#if UNITY_EDITOR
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
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>编辑器一次性字体迁移。只改字体引用，不增加运行时覆盖器或重建UI。</summary>
    [InitializeOnLoad]
    public static class RoundedGameFontImporter
    {
        public const string FontFolder = "Assets/Art/fonts/LXGW975Yuan";
        public const string SourceFontPath = FontFolder + "/Resources/Fonts/LXGW975YuanSC-400W.ttf";
        public const string MediumSourceFontPath = FontFolder + "/Resources/Fonts/LXGW975YuanSC-500W.ttf";
        public const string FontAssetPath = FontFolder + "/LXGW975YuanSC-Regular SDF.asset";
        public const string ThinMaterialPath = FontFolder + "/LXGW975YuanSC-OpeningThin.mat";
        public const string RequestPath = FontFolder + "/RoundedFontImport.request.json";
        private const string SettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string OldFontPath = "Assets/Art/fonts/fonts/NotoSansSC-Medium.asset";
        private const string OldThinPath = "Assets/Art/fonts/OpeningThin.mat";
        private const string CompleteFallbackPath = "Assets/Art/fonts/NotoSansCJK/NotoSansCJKsc-Regular Dynamic.asset";
        private const string Workspace = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261015_Unity圆角字体导入";
        private const string ExpectedProject = "C:/Users/hecai65647/Documents/GitHub/Emergence";
        private static readonly string[] ScenePaths =
        {
            "Assets/Scenes/Start Scene.unity", "Assets/Scenes/GameScenes.unity", "Assets/Scenes/EndingScene.unity"
        };
        private static bool _running;
        private static double _nextCheck;

        [Serializable] private sealed class Request
        {
            public string requestId;
            public bool generateAssetsOnly;
        }
        [Serializable] private sealed class SceneResult
        {
            public string path;
            public int tmpCount;
            public int legacyCount;
            public int thinMaterialCount;
            public bool wasLoaded;
            public bool wasDirty;
            public string backupPath;
            public string afterBackupPath;
            public string beforeLayoutFingerprint;
            public string afterLayoutFingerprint;
            public string beforeSceneCopySha256;
            public string afterSceneCopySha256;
            public bool fullSceneOnlyFontChanges;
            public long comparedLines;
            public long ignoredFontReferenceLines;
            public string firstNonFontDifference;
            public bool layoutUnchanged;
            public bool saved;
        }
        [Serializable] private sealed class Result
        {
            public string status = "running";
            public string phase;
            public string requestId;
            public string utc;
            public string unityVersion;
            public string error;
            public string fontAssetPath;
            public string fontGuid;
            public long fontLocalFileId;
            public long materialLocalFileId;
            public string thinMaterialGuid;
            public long thinMaterialLocalFileId;
            public string family;
            public int requestedCodepoints;
            public int generatedCharacterCount;
            public int atlasCount;
            public List<string> missingCharacters = new List<string>();
            public List<SceneResult> scenes = new List<SceneResult>();
            public bool tmpSettingsUpdated;
            public bool oldFontAssetsPreserved = true;
            public bool layoutUnchanged;
            public bool runtimePlaybackTested;
            public List<string> warnings = new List<string>();
        }
        private sealed class FontChange
        {
            public Component target;
            public Object oldFont;
            public Object oldMaterial;
            public bool legacy;
        }

        static RoundedGameFontImporter()
        {
            // 无请求文件时保持安静，不在每次编译时改场景。
            _nextCheck = EditorApplication.timeSinceStartup + 3d;
            EditorApplication.update += CheckRequest;
        }

        private static void CheckRequest()
        {
            if (_running || EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + 2d;
            if (!File.Exists(RequestPath) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            _running = true;
            EditorApplication.delayCall += RunRequestedImport;
        }

        [MenuItem("Perception/字体/仅替换全部游戏文字为975圆体")]
        public static void RunFromMenu()
        {
            if (_running) return;
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编译完成、非运行模式下替换字体。");
            _running = true;
            Run(new Request { requestId = "manual-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmss") });
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅用于编辑器批处理。");
            _running = true;
            Run(new Request { requestId = "batch-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmss") });
            var result = JsonUtility.FromJson<Result>(File.ReadAllText(Workspace + "/Validation/Font-import-result.json", Encoding.UTF8));
            EditorApplication.Exit(result.status == "passed" ? 0 : 1);
        }

        public static void GenerateAssetsBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅用于编辑器批处理。");
            _running = true;
            Run(new Request { requestId = "assets-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmss"), generateAssetsOnly = true });
            var result = JsonUtility.FromJson<Result>(File.ReadAllText(Workspace + "/Validation/Font-import-result.json", Encoding.UTF8));
            EditorApplication.Exit(result.status == "assets-ready" ? 0 : 1);
        }

        private static void RunRequestedImport()
        {
            Request request;
            try
            {
                request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8)) ?? new Request();
            }
            catch (Exception error)
            {
                WriteResult(new Result { status = "failed", phase = "read-request", error = error.ToString() });
                ConsumeRequest(); _running = false; return;
            }
            Run(request);
        }

        private static void Run(Request request)
        {
            var result = new Result
            {
                requestId = request.requestId, utc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion, fontAssetPath = FontAssetPath,
                runtimePlaybackTested = false
            };
            var activeBefore = SceneManager.GetActiveScene();
            var openedHere = new List<Scene>();
            var originallyDirty = new List<Scene>();
            var changes = new List<FontChange>();
            bool sceneSaveStarted = false;
            bool successful = false;
            try
            {
                string actualProject = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/');
                if (!string.Equals(actualProject, ExpectedProject, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("本导入请求只用于已指定的Emergence项目。");
                if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("不能在运行或编译中执行字体替换。");
                Directory.CreateDirectory(Workspace + "/Validation");
                Directory.CreateDirectory(Workspace + "/SceneBackups");
                result.phase = "backup-and-open-scenes"; WriteResult(result);
                foreach (string path in ScenePaths)
                {
                    var scene = SceneManager.GetSceneByPath(path);
                    var entry = new SceneResult { path = path, wasLoaded = scene.IsValid() && scene.isLoaded };
                    result.scenes.Add(entry);
                    if (!entry.wasLoaded)
                    {
                        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                        openedHere.Add(scene);
                    }
                    entry.wasDirty = scene.isDirty;
                    if (entry.wasDirty) originallyDirty.Add(scene);
                    // 保存副本不会清除当前场景的未保存改动，也不会替换其路径。
                    entry.backupPath = Workspace + "/SceneBackups/" + Path.GetFileNameWithoutExtension(path) +
                        "_" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + ".unity";
                    if (!EditorSceneManager.SaveScene(scene, entry.backupPath, true))
                        throw new InvalidOperationException("无法安全保存当前场景副本，停止字体替换：" + path);
                    entry.beforeLayoutFingerprint = LayoutFingerprint(scene);
                }

                result.phase = "generate-font-and-prewarm"; WriteResult(result);
                var characters = new HashSet<uint>();
                for (uint c = 32; c <= 126; c++) characters.Add(c);
                foreach (string path in ScenePaths)
                {
                    var scene = SceneManager.GetSceneByPath(path);
                    foreach (var behaviour in All<MonoBehaviour>(scene))
                    {
                        if (behaviour == null) continue;
                        // 包括TMP初始文字、NPC行/姓名、开场、死亡、机关、存档等全部序列化原句。
                        var serialized = new SerializedObject(behaviour);
                        var iterator = serialized.GetIterator();
                        while (iterator.NextVisible(true))
                            if (iterator.propertyType == SerializedPropertyType.String)
                                AddCodepoints(characters, iterator.stringValue);
                    }
                }
                foreach (string source in new[]
                {
                    "Assets/Scripts/UI/SmellHintPresenter.cs", "Assets/Scripts/UI/ChargeProgressPresenter.cs",
                    "Assets/Scripts/Player/HearingNoisePresenter.cs", "Assets/Scripts/Player/PlayerHealthPresenter.cs",
                    "Assets/Scripts/Opening/OpeningSequenceController.cs", "Assets/Scripts/Opening/SymbolPresentationSandbox.cs"
                })
                {
                    if (!File.Exists(source)) continue;
                    // 只预热已有IMGUI字符串字面量，避免把整套代码注释当成游戏文本加入图集。
                    foreach (Match literal in Regex.Matches(File.ReadAllText(source, Encoding.UTF8), "\"(?:\\\\.|[^\"\\\\])*\""))
                    {
                        string content = literal.Value.Substring(1, literal.Value.Length - 2);
                        AddCodepoints(characters, Regex.Unescape(content));
                    }
                }
                var sourceFont = ImportSource(SourceFontPath);
                if (File.Exists(MediumSourceFontPath)) ImportSource(MediumSourceFontPath);
                var font = CreateOrLoadFont(sourceFont);
                result.family = font.faceInfo.familyName;
                result.requestedCodepoints = characters.Count;
                uint[] missing;
                font.TryAddCharacters(characters.OrderBy(c => c).ToArray(), out missing, true);
                if (missing != null)
                    foreach (uint c in missing) result.missingCharacters.Add("U+" + c.ToString("X4") + " " + char.ConvertFromUtf32((int)c));
                SaveFontObjects(font);
                result.generatedCharacterCount = font.characterTable.Count;
                result.atlasCount = font.atlasTextures.Length;
                if (result.missingCharacters.Count != 0)
                    throw new InvalidOperationException("圆体缺少预热字符；场景尚未替换，详见missingCharacters。");

                var oldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OldFontPath);
                var oldThin = AssetDatabase.LoadAssetAtPath<Material>(OldThinPath);
                if (oldFont == null || oldThin == null) throw new InvalidOperationException("找不到需要保留样式的原字体或薄字材质。");
                CopyFontMaterialStyle(oldFont.material, font.material, font);
                var thin = AssetDatabase.LoadAssetAtPath<Material>(ThinMaterialPath);
                if (thin == null)
                {
                    thin = new Material(oldThin) { name = "LXGW975YuanSC-OpeningThin" };
                    AssetDatabase.CreateAsset(thin, ThinMaterialPath);
                }
                else thin.CopyPropertiesFromMaterial(oldThin);
                BindFontAtlas(thin, font);
                EditorUtility.SetDirty(thin);
                AssetDatabase.SaveAssetIfDirty(thin);
                AssetDatabase.SaveAssetIfDirty(font.material);
                AssetDatabase.SaveAssetIfDirty(font);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(font, out result.fontGuid, out result.fontLocalFileId);
                string unused;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(font.material, out unused, out result.materialLocalFileId);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(thin, out result.thinMaterialGuid, out result.thinMaterialLocalFileId);
                if (request.generateAssetsOnly)
                {
                    result.status = "assets-ready"; result.phase = "complete"; successful = true; return;
                }

                result.phase = "replace-font-references"; WriteResult(result);
                foreach (var entry in result.scenes)
                {
                    var scene = SceneManager.GetSceneByPath(entry.path);
                    foreach (var label in All<TMP_Text>(scene))
                    {
                        var data = new SerializedObject(label);
                        var fontProperty = data.FindProperty("m_fontAsset");
                        var materialProperty = data.FindProperty("m_sharedMaterial");
                        if (fontProperty == null || materialProperty == null)
                            throw new InvalidOperationException("TMP序列化字段与当前版本不符：" + label.name);
                        var previousMaterial = materialProperty.objectReferenceValue as Material;
                        if (previousMaterial != oldFont.material && previousMaterial != oldThin &&
                            previousMaterial != thin && previousMaterial != font.material)
                            throw new InvalidOperationException("发现额外自定义TMP材质，停止替换以保留原样式：" +
                                label.name + " / " + (previousMaterial != null ? previousMaterial.name : "null"));
                        changes.Add(new FontChange { target = label, oldFont = fontProperty.objectReferenceValue,
                            oldMaterial = previousMaterial });
                        bool useThin = previousMaterial == oldThin || previousMaterial == thin;
                        fontProperty.objectReferenceValue = font;
                        materialProperty.objectReferenceValue = useThin ? thin : font.material;
                        data.ApplyModifiedPropertiesWithoutUndo();
                        entry.tmpCount++;
                        if (useThin) entry.thinMaterialCount++;
                    }
                    foreach (var label in All<Text>(scene))
                    {
                        var data = new SerializedObject(label);
                        var property = data.FindProperty("m_FontData.m_Font");
                        if (property == null) throw new InvalidOperationException("Legacy Text字体字段缺失。");
                        changes.Add(new FontChange { target = label, oldFont = property.objectReferenceValue, legacy = true });
                        property.objectReferenceValue = sourceFont;
                        data.ApplyModifiedPropertiesWithoutUndo(); entry.legacyCount++;
                    }
                    entry.afterLayoutFingerprint = LayoutFingerprint(scene);
                    entry.layoutUnchanged = entry.beforeLayoutFingerprint == entry.afterLayoutFingerprint;
                    if (!entry.layoutUnchanged)
                        throw new InvalidOperationException("检测到非字体UI字段变化，停止保存：" + entry.path);
                }
                result.layoutUnchanged = result.scenes.All(s => s.layoutUnchanged);
                result.phase = "compare-entire-scene-copies"; WriteResult(result);
                // 先将全部场景另存副本并比较完整YAML；预检全部通过之前不保存任何正式场景。
                foreach (var entry in result.scenes)
                {
                    var scene = SceneManager.GetSceneByPath(entry.path);
                    entry.afterBackupPath = Path.ChangeExtension(entry.backupPath, null) + "_after-font.unity";
                    if (!EditorSceneManager.SaveScene(scene, entry.afterBackupPath, true))
                        throw new InvalidOperationException("字体替换后无法保存场景比较副本：" + entry.path);
                    entry.fullSceneOnlyFontChanges = CompareSceneCopies(entry);
                    WriteResult(result);
                    if (!entry.fullSceneOnlyFontChanges)
                        throw new InvalidOperationException("完整场景YAML存在非字体变化，正式场景未保存：" +
                            entry.path + " / " + entry.firstNonFontDifference);
                }
                result.layoutUnchanged = result.scenes.All(s => s.layoutUnchanged && s.fullSceneOnlyFontChanges);
                result.phase = "save-font-only-scenes"; WriteResult(result);
                foreach (var entry in result.scenes)
                {
                    var scene = SceneManager.GetSceneByPath(entry.path);
                    EditorSceneManager.MarkSceneDirty(scene);
                    sceneSaveStarted = true;
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("场景保存失败：" + entry.path);
                    entry.saved = true; WriteResult(result);
                }
                UpdateSettings(font);
                result.tmpSettingsUpdated = true;
                result.status = "passed"; result.phase = "complete"; successful = true;
                Debug.Log("ROUNDED_FONT_IMPORT_PASS：全部游戏文本字体引用已替换，未改UI布局/颜色/字号/事件。");
            }
            catch (Exception error)
            {
                result.status = "failed"; result.error = error.ToString();
                // 只回滚本工具尚未保存的字体字段，不重载场景，不丢用户的内存修改。
                if (!sceneSaveStarted)
                    foreach (var change in changes)
                    {
                        if (change.target == null) continue;
                        var data = new SerializedObject(change.target);
                        data.FindProperty(change.legacy ? "m_FontData.m_Font" : "m_fontAsset").objectReferenceValue = change.oldFont;
                        if (!change.legacy) data.FindProperty("m_sharedMaterial").objectReferenceValue = change.oldMaterial;
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                else result.warnings.Add("已有部分场景保存；没有自动重载或回滚用户场景。可使用SceneBackups中的副本核对。");
                Debug.LogError("ROUNDED_FONT_IMPORT_FAILED：" + error.Message);
            }
            finally
            {
                // 不调用RestoreSceneManagerSetup，避免重新打开当前场景而丢内存更改。
                if (successful)
                    foreach (var scene in openedHere)
                        if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                else if (openedHere.Count > 0)
                    result.warnings.Add("为保留失败现场，本次临时打开的场景留在编辑器中，没有强制关闭。");
                if (activeBefore.IsValid() && activeBefore.isLoaded) SceneManager.SetActiveScene(activeBefore);
                foreach (var scene in originallyDirty)
                    if (scene.IsValid() && scene.isLoaded) EditorSceneManager.MarkSceneDirty(scene);
                WriteResult(result); ConsumeRequest(); _running = false;
            }
        }

        private static Font ImportSource(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TrueTypeFontImporter;
            if (importer == null) throw new InvalidOperationException("无法导入源TTF：" + path);
            if (!importer.includeFontData) { importer.includeFontData = true; importer.SaveAndReimport(); }
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (font == null) throw new InvalidOperationException("找不到Unity源Font：" + path);
            return font;
        }

        private static TMP_FontAsset CreateOrLoadFont(Font source)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                font = TMP_FontAsset.CreateFontAsset(source, 60, 5, GlyphRenderMode.SDFAA, 2048, 2048,
                    AtlasPopulationMode.Dynamic, true);
                if (font == null) throw new InvalidOperationException("TMP无法创建动态圆体字库。");
                font.name = "LXGW975YuanSC-Regular SDF";
                AssetDatabase.CreateAsset(font, FontAssetPath);
            }
            var data = new SerializedObject(font);
            data.FindProperty("m_SourceFontFile").objectReferenceValue = source;
            data.FindProperty("m_SourceFontFile_EditorRef").objectReferenceValue = source;
            data.FindProperty("m_SourceFontFileGUID").stringValue = AssetDatabase.AssetPathToGUID(SourceFontPath);
            data.ApplyModifiedPropertiesWithoutUndo();
            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            font.isMultiAtlasTexturesEnabled = true;
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CompleteFallbackPath);
            var keep = (font.fallbackFontAssetTable ?? new List<TMP_FontAsset>())
                .Where(asset => asset != null && asset != font).Distinct().ToList();
            if (fallback != null && fallback != font && !keep.Contains(fallback)) keep.Add(fallback);
            font.fallbackFontAssetTable = keep;
            SaveFontObjects(font); return font;
        }

        private static void SaveFontObjects(TMP_FontAsset font)
        {
            if (!AssetDatabase.Contains(font.material))
            {
                font.material.name = font.name + " Material";
                AssetDatabase.AddObjectToAsset(font.material, font);
            }
            for (int i = 0; i < font.atlasTextures.Length; i++)
            {
                var atlas = font.atlasTextures[i];
                if (atlas == null) continue;
                if (!AssetDatabase.Contains(atlas))
                {
                    atlas.name = font.name + " Atlas " + i;
                    AssetDatabase.AddObjectToAsset(atlas, font);
                }
                EditorUtility.SetDirty(atlas); AssetDatabase.SaveAssetIfDirty(atlas);
            }
            EditorUtility.SetDirty(font.material); EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssetIfDirty(font.material); AssetDatabase.SaveAssetIfDirty(font);
        }

        private static void CopyFontMaterialStyle(Material oldStyle, Material destination, TMP_FontAsset font)
        {
            // 新字库的SDF度量必须先缓存，不能复制旧图集尺寸后再从自身读取。
            string[] names = { "_GradientScale", "_TextureWidth", "_TextureHeight", "_WeightNormal", "_WeightBold" };
            var values = names.ToDictionary(n => n, n => destination.HasProperty(n) ? destination.GetFloat(n) : 0f);
            destination.shader = oldStyle.shader;
            destination.CopyPropertiesFromMaterial(oldStyle);
            destination.mainTexture = font.atlasTextures[0];
            foreach (var pair in values) if (destination.HasProperty(pair.Key)) destination.SetFloat(pair.Key, pair.Value);
            ShaderUtilities.UpdateShaderRatios(destination);
        }

        private static void BindFontAtlas(Material material, TMP_FontAsset font)
        {
            material.mainTexture = font.atlasTextures[0];
            foreach (string name in new[] { "_GradientScale", "_TextureWidth", "_TextureHeight", "_WeightNormal", "_WeightBold" })
                if (material.HasProperty(name) && font.material.HasProperty(name))
                    material.SetFloat(name, font.material.GetFloat(name));
            ShaderUtilities.UpdateShaderRatios(material);
        }

        private static void UpdateSettings(TMP_FontAsset font)
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(SettingsPath);
            if (settings == null) throw new InvalidOperationException("TMP Settings缺失。");
            var data = new SerializedObject(settings);
            data.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
            var list = data.FindProperty("m_fallbackFontAssets");
            // 主字体已经是圆体，后备列表保留原链并排除它自身，避免冗余回查。
            var keep = new List<Object>();
            for (int i = 0; i < list.arraySize; i++)
            {
                var asset = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (asset != null && asset != font && !keep.Contains(asset)) keep.Add(asset);
            }
            list.arraySize = keep.Count;
            for (int i = 0; i < keep.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = keep[i];
            data.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssetIfDirty(settings);
        }

        private static IEnumerable<T> All<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        }

        private static void AddCodepoints(HashSet<uint> output, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsWhiteSpace(text[i]) || char.IsControl(text[i])) continue;
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    output.Add((uint)char.ConvertToUtf32(text[i], text[++i]));
                else if (!char.IsSurrogate(text[i])) output.Add(text[i]);
            }
        }

        private static string LayoutFingerprint(Scene scene)
        {
            var records = new List<string>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) continue;
                    if (!(component is RectTransform) && !(component is Canvas) && !(component is CanvasGroup) &&
                        !(component is MonoBehaviour)) continue;
                    string json = EditorJsonUtility.ToJson(component, false);
                    // 唯一允许变化的序列化字段：TMP主字体/材质和Legacy源字体。
                    if (component is TMP_Text || component is Text)
                        json = Regex.Replace(json, "\\\"(m_fontAsset|m_sharedMaterial|m_Font)\\\":\\s*\\{[^}]*\\}",
                            match => "\"" + match.Groups[1].Value + "\":{FONT_REFERENCE}");
                    records.Add(component.GetType().FullName + "|" + component.GetInstanceID() + "|" + json);
                }
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", records))))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static bool CompareSceneCopies(SceneResult entry)
        {
            // 两个副本来自同一内存场景，保留用户原有未保存改动，只允许三种字体引用行不同。
            var fontLine = new Regex(@"^(\s*(?:m_fontAsset|m_sharedMaterial|m_Font)\s*:)\s*\{[^\r\n]*\}\s*$",
                RegexOptions.CultureInvariant);
            using (var input = File.OpenRead(entry.backupPath))
            using (var hash = SHA256.Create())
                entry.beforeSceneCopySha256 = BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            using (var input = File.OpenRead(entry.afterBackupPath))
            using (var hash = SHA256.Create())
                entry.afterSceneCopySha256 = BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            using (var before = new StreamReader(entry.backupPath, Encoding.UTF8, true, 65536))
            using (var after = new StreamReader(entry.afterBackupPath, Encoding.UTF8, true, 65536))
            {
                while (true)
                {
                    string a = before.ReadLine();
                    string b = after.ReadLine();
                    if (a == null && b == null) return true;
                    entry.comparedLines++;
                    if (a == null || b == null)
                    {
                        entry.firstNonFontDifference = "行数不同，第" + entry.comparedLines + "行";
                        return false;
                    }
                    if (string.Equals(a, b, StringComparison.Ordinal)) continue;
                    var ma = fontLine.Match(a);
                    var mb = fontLine.Match(b);
                    if (ma.Success && mb.Success && string.Equals(ma.Groups[1].Value, mb.Groups[1].Value, StringComparison.Ordinal))
                    {
                        entry.ignoredFontReferenceLines++;
                        continue;
                    }
                    entry.firstNonFontDifference = "第" + entry.comparedLines + "行：before=" +
                        a.Substring(0, Math.Min(a.Length, 200)) + " | after=" + b.Substring(0, Math.Min(b.Length, 200));
                    return false;
                }
            }
        }

        private static void WriteResult(Result result)
        {
            Directory.CreateDirectory(Workspace + "/Validation");
            File.WriteAllText(Workspace + "/Validation/Font-import-result.json", JsonUtility.ToJson(result, true), new UTF8Encoding(false));
        }

        private static void ConsumeRequest()
        {
            if (!File.Exists(RequestPath)) return;
            string processed = Workspace + "/Validation/RoundedFontImport.processed-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + ".json";
            File.Move(RequestPath, processed);
        }
    }
}
#endif
