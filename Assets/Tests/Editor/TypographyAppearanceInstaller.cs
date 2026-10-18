#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Perception.Ending;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>一次性迁移当前游戏文字与结局按钮外观；保存前对比场景，禁止改动其它对象。</summary>
    [InitializeOnLoad]
    public static class TypographyAppearanceInstaller
    {
        private const string RequestPath = "Logs/Typography1018/apply.json";
        private const string FontPath = "Assets/Resources/UI/SmileySans-Oblique SDF.asset";
        private const string MaterialPath = "Assets/Resources/UI/SmileySans-PlainBlack.mat";
        private static bool _running;
        private static double _editReadyAfter;
        private static string _lastState;
        private static readonly string[] Scenes = { "Assets/Scenes/Start Scene.unity", "Assets/Scenes/GameScenes.unity", "Assets/Scenes/EndingScene.unity" };
        [Serializable] public sealed class Request { public string outputDirectory; public string styleSnapshotPath; }
        [Serializable] private sealed class AssetReference { public string guid; public long localId; }
        [Serializable] private sealed class OriginalStyle
        {
            public long id; public string kind; public AssetReference font, material; public Color color;
            public int fontStyle; public bool extraPadding, vertexGradient, overrideColors;
        }
        [Serializable] private sealed class OriginalScene { public string path; public OriginalStyle[] styles; }
        [Serializable] private sealed class OriginalStyles { public OriginalScene[] scenes; }
        [Serializable] private sealed class Report
        {
            public string status = "running", error, activeBefore, activeAfter;
            public int tmpTexts, legacyTexts, npcStyledTexts, restoredTexts, missingCharacters;
            public List<string> scenes = new List<string>();
            public List<string> appearanceChanges = new List<string>();
        }
        private static string RequestFile => Path.GetFullPath(Path.Combine(Application.dataPath, "../", RequestPath));
        static TypographyAppearanceInstaller()
        {
            EditorApplication.update += Poll;
            _editReadyAfter = EditorApplication.timeSinceStartup + 3;
            EditorApplication.playModeStateChanged += state =>
            {
                _editReadyAfter = EditorApplication.timeSinceStartup + 3;
                if (_running && state == PlayModeStateChange.ExitingEditMode) EditorApplication.isPlaying = false;
            };
            Directory.CreateDirectory(Path.GetDirectoryName(RequestFile));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestFile), "compiled-status.json"),
                "{\"playing\":" + EditorApplication.isPlaying.ToString().ToLowerInvariant() + ",\"updating\":" + EditorApplication.isUpdating.ToString().ToLowerInvariant() + "}");
        }
        private static void Poll()
        {
            if (_running || !File.Exists(RequestFile)) return;
            string state = "{\"playing\":" + EditorApplication.isPlaying.ToString().ToLowerInvariant() + ",\"willChange\":" + EditorApplication.isPlayingOrWillChangePlaymode.ToString().ToLowerInvariant() + ",\"compiling\":" + EditorApplication.isCompiling.ToString().ToLowerInvariant() + ",\"updating\":" + EditorApplication.isUpdating.ToString().ToLowerInvariant() + "}";
            if (_lastState != state) { _lastState = state; File.WriteAllText(Path.Combine(Path.GetDirectoryName(RequestFile), "waiting-state.json"), state); }
            // 此队列是用户要求的编辑器迁移；先退出试玩，再等编辑模式稳定后保存。
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorApplication.isPlaying = false; _editReadyAfter = EditorApplication.timeSinceStartup + 3; return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating)
            { _editReadyAfter = EditorApplication.timeSinceStartup + 3; return; }
            if (EditorApplication.timeSinceStartup < _editReadyAfter) return;
            _running = true;
            string running = RequestFile + ".running";
            try
            {
                if (File.Exists(running)) throw new InvalidOperationException("上一次外观迁移尚未结束。");
                File.Move(RequestFile, running);
                Apply(JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8)));
            }
            finally
            {
                if (File.Exists(running)) File.Move(running, RequestFile + ".completed-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                _running = false;
            }
        }
        public static void Apply(Request request)
        {
            string output = Path.GetFullPath(request.outputDirectory);
            Directory.CreateDirectory(output);
            var report = new Report();
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            var opened = new List<Scene>();
            try
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/UI/SmileySans-Oblique.ttf");
                if (font == null || source == null || font.material == null) throw new InvalidOperationException("得意黑源字体或 TMP 字库未导入。");
                if (string.IsNullOrEmpty(request.styleSnapshotPath) || !File.Exists(request.styleSnapshotPath)) throw new InvalidOperationException("缺少原文字样式快照，拒绝继续全局改色。");
                var originals = JsonUtility.FromJson<OriginalStyles>(File.ReadAllText(request.styleSnapshotPath, Encoding.UTF8));
                font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                font.isMultiAtlasTexturesEnabled = true;
                var completeFallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/NotoSansCJK/NotoSansCJKsc-Regular Dynamic.asset");
                if (completeFallback != null && !font.fallbackFontAssetTable.Contains(completeFallback)) font.fallbackFontAssetTable.Add(completeFallback);
                StyleMaterial(font.material);
                var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                if (material == null)
                {
                    material = new Material(font.material) { name = "SmileySans Plain Black" };
                    AssetDatabase.CreateAsset(material, MaterialPath);
                }
                StyleMaterial(material);
                if (font.atlasPadding != SmileyPixelOutlineSetup.AtlasPadding || !font.material.HasProperty("_OutlinePixels"))
                    font = SmileyPixelOutlineSetup.RebuildFontWithPixelOutline("");
                material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                StyleMaterial(font.material); StyleMaterial(material);
                EditorUtility.SetDirty(font); EditorUtility.SetDirty(font.material); EditorUtility.SetDirty(material);
                var allText = new StringBuilder();
                foreach (string path in Scenes)
                {
                    Scene scene = SceneManager.GetSceneByPath(path);
                    if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened.Add(scene); }
                    string before = Path.Combine(output, "MemoryBefore", Path.GetFileName(path));
                    if (File.Exists(before)) before = Path.Combine(output, "MemoryBeforeRetry-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), Path.GetFileName(path));
                    Directory.CreateDirectory(Path.GetDirectoryName(before));
                    if (!EditorSceneManager.SaveScene(scene, before, true)) throw new IOException("无法备份当前内存场景：" + path);
                    var allowed = new HashSet<long>();
                    var originalById = originals.scenes.Single(s => s.path == path).styles.ToDictionary(s => s.id);
                    var npcLabels = new HashSet<TMP_Text>();
                    foreach (var npcView in All<NpcDialogueView>(scene))
                    {
                        var data = new SerializedObject(npcView);
                        foreach (string field in new[] { "_speakerName", "_line" })
                        {
                            var label = data.FindProperty(field)?.objectReferenceValue as TMP_Text;
                            if (label != null) npcLabels.Add(label);
                        }
                    }
                    foreach (Canvas canvas in All<Canvas>(scene))
                    {
                        if (canvas.GetComponentInChildren<TMP_Text>(true) == null) continue;
                        Allow(allowed, canvas);
                        canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
                    }
                    foreach (TMP_Text text in All<TMP_Text>(scene))
                    {
                        Allow(allowed, text);
                        long id = unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(text).targetObjectId);
                        if (!originalById.TryGetValue(id, out OriginalStyle old)) throw new InvalidOperationException("原样式快照缺少文字对象：" + id);
                        text.font = Resolve<TMP_FontAsset>(old.font);
                        text.fontSharedMaterial = Resolve<Material>(old.material);
                        text.color = old.color; text.fontStyle = (FontStyles)old.fontStyle;
                        text.enableVertexGradient = old.vertexGradient; text.overrideColorTags = old.overrideColors; text.extraPadding = old.extraPadding;
                        if (npcLabels.Contains(text))
                        {
                            GameTypography.Apply(text); allText.Append(text.text); report.npcStyledTexts++;
                        }
                        else report.restoredTexts++;
                        text.UpdateMeshPadding();
                        report.tmpTexts++;
                    }
                    foreach (Text text in All<Text>(scene))
                    {
                        Allow(allowed, text); Allow(allowed, text.gameObject); Allow(allowed, text.GetComponent<Outline>());
                        long id = unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(text).targetObjectId);
                        OriginalStyle old = originalById[id];
                        text.font = Resolve<Font>(old.font); text.color = old.color; text.fontStyle = (FontStyle)old.fontStyle;
                        var addedOutline = text.GetComponent<Outline>(); if (addedOutline != null) addedOutline.enabled = false;
                        report.legacyTexts++; report.restoredTexts++;
                    }
                    var view = All<EndingView>(scene).SingleOrDefault();
                    if (view != null) StyleEnding(view, allowed);
                    string after = Path.Combine(output, "MemoryAfter", Path.GetFileName(path)); Directory.CreateDirectory(Path.GetDirectoryName(after));
                    if (!EditorSceneManager.SaveScene(scene, after, true)) throw new IOException("无法验证修改后场景：" + path);
                    CheckChanges(before, after, allowed, report);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存文字外观：" + path);
                    report.scenes.Add(path);
                }
                // 字符预热只扩充字库，不删字、不截断文本。罕见字仍由完整 Noto 后备补齐。
                string chars = new string(allText.ToString().Distinct().Where(c => !char.IsControl(c)).ToArray());
                font.TryAddCharacters(chars, out string missing);
                report.missingCharacters = string.IsNullOrEmpty(missing) ? 0 : missing.Length;
                AssetDatabase.SaveAssetIfDirty(font); AssetDatabase.SaveAssetIfDirty(font.material); AssetDatabase.SaveAssetIfDirty(material);
                report.status = "passed";
            }
            catch (Exception error) { report.status = "failed"; report.error = error.ToString(); Debug.LogError("TYPOGRAPHY_APPLY_FAILED: " + error); }
            finally
            {
                foreach (Scene scene in opened.AsEnumerable().Reverse())
                    if (scene.IsValid() && scene.isLoaded && !scene.isDirty) EditorSceneManager.CloseScene(scene, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                report.activeAfter = SceneManager.GetActiveScene().path;
                File.WriteAllText(Path.Combine(output, "apply-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                Debug.Log("TYPOGRAPHY_APPLY_" + report.status.ToUpperInvariant() + ": " + output);
            }
        }
        private static void StyleMaterial(Material material)
        {
            material.SetColor("_FaceColor", Color.black); material.SetColor("_OutlineColor", Color.clear);
            material.SetFloat("_OutlineWidth", 0f); material.SetFloat("_OutlineSoftness", 0f); material.SetFloat("_FaceDilate", 0f);
            if (material.HasProperty("_OutlinePixels")) material.SetFloat("_OutlinePixels", SmileyPixelOutlineSetup.OutlinePixels);
        }
        private static T Resolve<T>(AssetReference reference) where T : Object
        {
            string path = AssetDatabase.GUIDToAssetPath(reference.guid);
            foreach (Object candidate in AssetDatabase.LoadAllAssetsAtPath(path))
                if (candidate is T typed && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate, out string _, out long id) && id == reference.localId) return typed;
            throw new InvalidOperationException("原文字资源尚未恢复：" + typeof(T).Name + " / " + reference.guid + " / " + reference.localId);
        }
        private static void StyleEnding(EndingView view, HashSet<long> allowed)
        {
            var data = new SerializedObject(view);
            var continuing = (Button)data.FindProperty("_continue").objectReferenceValue;
            var abandon = (Button)data.FindProperty("_abandon").objectReferenceValue;
            var reference = (Button)data.FindProperty("_resume").objectReferenceValue;
            if (continuing == null || abandon == null || reference == null) throw new InvalidOperationException("结局原按钮引用缺失。");
            var continueBackground = continuing.GetComponent<Image>();
            var abandonBackground = abandon.GetComponent<Image>();
            if (continueBackground == null || abandonBackground == null) throw new InvalidOperationException("结局按钮缺少原背景 Image。");
            Allow(allowed, continuing.transform); Allow(allowed, continuing); Allow(allowed, continueBackground);
            continueBackground.color = Color.black;
            foreach (Transform line in reference.transform)
            {
                if (!line.name.StartsWith("Gold Line ", StringComparison.Ordinal) || continuing.transform.Find(line.name) != null) continue;
                var copy = Object.Instantiate(line.gameObject, continuing.transform, false); copy.name = line.name;
            }
            // 1 个参考像素在 1280 宽窗口仅剩 0.667 屏幕像素，可能落在像素中心之间而整条消失。
            foreach (Transform line in continuing.transform)
            {
                if (!line.name.StartsWith("Gold Line ", StringComparison.Ordinal)) continue;
                var rect = line as RectTransform;
                if (rect == null) continue;
                Allow(allowed, rect);
                Vector2 size = rect.sizeDelta;
                if (line.name.EndsWith("Top", StringComparison.Ordinal) || line.name.EndsWith("Bottom", StringComparison.Ordinal)) size.y = 2f;
                else size.x = 2f;
                rect.sizeDelta = size;
            }
            var label = continuing.GetComponentInChildren<TMP_Text>(true);
            Allow(allowed, label.gameObject);
            if (label.GetComponent<EndingContinueTextFlow>() == null) label.gameObject.AddComponent<EndingContinueTextFlow>();
            continuing.targetGraphic = label;
            var colors = continuing.colors; colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.72f, .72f, .72f, 1); continuing.colors = colors;
            // 原生 Button 反馈在 CanvasRenderer 上乘色，不修改流彩文本的基础 RGB。
            Allow(allowed, abandon.transform); Allow(allowed, abandonBackground);
            abandonBackground.color = Color.black;
            foreach (Transform child in abandon.transform)
                if (child.name.StartsWith("Gold Line ", StringComparison.Ordinal)) { Allow(allowed, child.gameObject); child.gameObject.SetActive(false); }
            var edge = abandon.transform.Find("Blood Edge 流血边缘") as RectTransform;
            if (edge == null)
            {
                edge = new GameObject("Blood Edge 流血边缘", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<RectTransform>();
                edge.SetParent(abandon.transform, false); edge.anchorMin = Vector2.zero; edge.anchorMax = Vector2.one;
                edge.offsetMin = edge.offsetMax = Vector2.zero; edge.SetSiblingIndex(0);
                var image = edge.GetComponent<Image>(); image.color = Color.white; image.raycastTarget = false;
                // 未启用菜单在编辑态不创建实例材质；运行/隔离预览由组件自行创建。
                edge.gameObject.AddComponent<EndingBloodBorder>();
            }
        }
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        private static void Allow(HashSet<long> allowed, Object obj)
        {
            if (obj == null) return;
            long id = unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(obj).targetObjectId);
            if (id != 0) allowed.Add(id);
        }
        private static Dictionary<long, string> Blocks(string path)
        {
            string source = File.ReadAllText(path); var result = new Dictionary<long, string>();
            var matches = Regex.Matches(source, @"(?m)^--- !u!\d+ &(-?\d+).*$");
            for (int i = 0; i < matches.Count; i++)
            {
                int end = i + 1 < matches.Count ? matches[i + 1].Index : source.Length;
                result.Add(long.Parse(matches[i].Groups[1].Value), source.Substring(matches[i].Index, end - matches[i].Index));
            }
            return result;
        }
        private static void CheckChanges(string before, string after, HashSet<long> allowed, Report report)
        {
            var old = Blocks(before); var current = Blocks(after);
            foreach (var pair in old)
            {
                if (!current.TryGetValue(pair.Key, out string block)) throw new InvalidOperationException("外观迁移删除了旧对象：" + pair.Key);
                if (pair.Value == block) continue;
                if (!allowed.Contains(pair.Key)) throw new InvalidOperationException("外观范围以外的对象发生变化，未保存源场景：" + pair.Key);
                report.appearanceChanges.Add(Path.GetFileName(before) + ":" + pair.Key);
            }
        }
    }
}
#endif
