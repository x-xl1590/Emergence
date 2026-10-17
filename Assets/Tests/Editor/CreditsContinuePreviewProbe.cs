#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Perception.Ending;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只读克隆渲染：不保存场景，不在正式 EndingView 上调用流程方法。</summary>
    [InitializeOnLoad]
    public static class CreditsContinuePreviewProbe
    {
        private const string RequestPath = "Logs/UiReliability/credits-preview.json";
        private const string TitlePath = "Assets/Scenes/Start Scene.unity";
        private const string FinalPath = "Assets/Scenes/Level05_Starfield_Prototype.unity";
        private static bool _running;

        [Serializable] public sealed class Request
        {
            public string outputDirectory = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261017_UI可见性与手柄/Validation/CreditsPreview";
            public int width = 1280, height = 720;
        }
        [Serializable] public sealed class Report
        {
            public string status, error, activeBefore, activeAfter;
            public bool activeRestored, dirtyStatesUnchanged, diskFilesUnchanged, namesPresent, creditsOverflow;
            public float creditsPreferredHeight, creditsAvailableHeight, creditsFontSize;
            public List<string> previews = new List<string>();
            public List<PixelAudit> imageAudits = new List<PixelAudit>();
        }
        [Serializable] public sealed class PixelAudit
        {
            public string name;
            public int totalPixels, nonBackgroundPixels, distinctColors;
            public float nonBackgroundFraction;
            public bool nonBlank;
        }
        static CreditsContinuePreviewProbe() => EditorApplication.update += Poll;
        private static void Poll()
        {
            if (_running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(RequestPath)) return;
            _running = true;
            string running = RequestPath + ".running";
            try
            {
                if (File.Exists(running)) return;
                File.Move(RequestPath, running);
                Run(JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8)));
            }
            finally
            {
                if (File.Exists(running)) File.Move(running, RequestPath + ".completed-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                _running = false;
            }
        }

        public static void Run(Request request)
        {
            string output = Path.GetFullPath(request.outputDirectory); Directory.CreateDirectory(output);
            var report = new Report { status = "running" };
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            var dirty = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToDictionary(s => s.handle, s => s.isDirty);
            var hashes = new Dictionary<string, string> { [TitlePath] = Hash(TitlePath), [FinalPath] = Hash(FinalPath) };
            var opened = new List<Scene>();
            // ForceUpdateCanvases 会缓存 TMP 的默认 style；只用反射还原该缓存，不触发 Undo/场景保存。
            FieldInfo styleField = typeof(TMP_Text).GetField("m_TextStyleHashCode", BindingFlags.Instance | BindingFlags.NonPublic);
            var styles = new Dictionary<TMP_Text, object>();
            try
            {
                Scene title = Open(TitlePath, opened); Scene final = Open(FinalPath, opened);
                if (styleField != null)
                    foreach (TMP_Text text in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                        .Where(s => s.isLoaded).SelectMany(All<TMP_Text>)) styles[text] = styleField.GetValue(text);
                Canvas titleCanvas = All<Canvas>(title).Single(c => c.name == "UI");
                report.previews.Add(Render(titleCanvas, output, "title-normal", request, false, null, report));
                report.previews.Add(Render(titleCanvas, output, "title-credits", request, true, null, report));
                EndingView view = All<EndingView>(final).Single();
                var viewData = new SerializedObject(view);
                GameObject menu = viewData.FindProperty("_menu").objectReferenceValue as GameObject;
                if (menu == null) throw new MissingReferenceException("实际第五关缺少菜单引用。");
                Canvas finalCanvas = menu.GetComponentInParent<Canvas>(true);
                if (finalCanvas == null) throw new MissingReferenceException("实际第五关菜单没有 Canvas。");
                report.previews.Add(Render(finalCanvas, output, "level05-death-continue", request, false, viewData, report));
                report.status = report.imageAudits.Count == 3 && report.imageAudits.All(a => a.nonBlank)
                    ? (report.namesPresent && !report.creditsOverflow ? "passed" : "layout-review") : "failed";
            }
            catch (Exception error) { report.status = "failed"; report.error = error.ToString(); Debug.LogWarning("CREDITS_PREVIEW_FAILED: " + error); }
            finally
            {
                if (styleField != null) foreach (var item in styles) if (item.Key != null) styleField.SetValue(item.Key, item.Value);
                foreach (Scene scene in opened) if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (active.IsValid() && active.isLoaded && SceneManager.GetActiveScene().handle != active.handle) SceneManager.SetActiveScene(active);
                report.activeAfter = SceneManager.GetActiveScene().path;
                report.activeRestored = SceneManager.GetActiveScene().handle == active.handle;
                report.dirtyStatesUnchanged = dirty.All(pair => Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s.handle == pair.Key && s.isDirty == pair.Value));
                report.diskFilesUnchanged = hashes.All(pair => Hash(pair.Key) == pair.Value);
                if (!report.activeRestored || !report.dirtyStatesUnchanged || !report.diskFilesUnchanged) report.status = "failed";
                File.WriteAllText(Path.Combine(output, "credits-preview-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                Debug.Log("CREDITS_PREVIEW_" + report.status.ToUpperInvariant() + ": " + output);
            }
        }

        private static string Render(Canvas original, string output, string name, Request request, bool credits, SerializedObject ending, Report report)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject clone = null, cameraObject = null; RenderTexture renderTexture = null; Texture2D pixels = null;
            var materials = new List<Material>(); RenderTexture previous = RenderTexture.active;
            try
            {
                clone = Object.Instantiate(original.gameObject); clone.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(clone, preview);
                foreach (Transform child in clone.GetComponentsInChildren<Transform>(true))
                { child.gameObject.layer = 31; child.gameObject.hideFlags = HideFlags.HideAndDontSave; }
                foreach (CanvasScaler scaler in clone.GetComponentsInChildren<CanvasScaler>(true)) scaler.enabled = false;
                foreach (GraphicRaycaster raycaster in clone.GetComponentsInChildren<GraphicRaycaster>(true)) raycaster.enabled = false;
                // 克隆中的业务脚本不需要 Update 或输入。UGUI/TMP 组件正常负责布局与绘制。
                foreach (MonoBehaviour script in clone.GetComponentsInChildren<MonoBehaviour>(true))
                    if (!(script is UnityEngine.EventSystems.UIBehaviour)) script.enabled = false;
                clone.SetActive(true);
                if (ending == null)
                {
                    Transform overlay = clone.transform.Find("CreditsOverlay");
                    if (overlay == null) throw new MissingReferenceException("标题没有已安装的 CreditsOverlay。");
                    overlay.gameObject.SetActive(credits);
                    if (credits)
                    {
                        TMP_Text people = overlay.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name.StartsWith("People ", StringComparison.Ordinal));
                        people.ForceMeshUpdate(true, true);
                        report.creditsFontSize = people.fontSize; report.creditsPreferredHeight = people.preferredHeight;
                        report.creditsAvailableHeight = people.rectTransform.rect.height;
                        report.creditsOverflow = people.isTextOverflowing || people.preferredHeight > people.rectTransform.rect.height + 1f;
                        report.namesPresent = new[] { "尊下一式", "阿妍", "喝彩", "热风", "芥岛", "飞机" }.All(people.text.Contains);
                    }
                }
                else PrepareDeathClone(original, clone, ending);

                cameraObject = new GameObject("ReadOnly UI Preview Camera", typeof(Camera)); cameraObject.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(cameraObject, preview);
                Camera camera = cameraObject.GetComponent<Camera>(); camera.transform.position = new Vector3(0f, 0f, -10f);
                // URP 也需要预览场景的剔除掩码；只有普通 Layer 掩码会把 PreviewScene 全部剔除。
                camera.scene = preview;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(preview);
                camera.orthographic = true; camera.orthographicSize = 5f; camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(5, 11, 15, 255); camera.cullingMask = 1 << 31;
                camera.nearClipPlane = .1f; camera.farClipPlane = 100f;
                renderTexture = new RenderTexture(request.width, request.height, 24, RenderTextureFormat.ARGB32); renderTexture.Create(); camera.targetTexture = renderTexture;
                Canvas canvas = clone.GetComponent<Canvas>(); canvas.enabled = true; canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera; canvas.planeDistance = 1f; canvas.sortingOrder = 32760; canvas.scaleFactor = request.width / 1920f;
                foreach (Graphic graphic in clone.GetComponentsInChildren<Graphic>(true))
                {
                    if (graphic.material != null && graphic.material.shader != null && graphic.material.shader.name.Contains("ContinueFlow"))
                    {
                        var material = new Material(graphic.material) { hideFlags = HideFlags.HideAndDontSave };
                        materials.Add(material); material.SetFloat("_FlowTime", 2.3f); graphic.material = material;
                    }
                    if (graphic is TMP_Text text && text.isActiveAndEnabled) text.ForceMeshUpdate(true, true);
                }
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = renderTexture });
                RenderTexture.active = renderTexture; pixels = new Texture2D(request.width, request.height, TextureFormat.RGBA32, false);
                pixels.ReadPixels(new Rect(0f, 0f, request.width, request.height), 0, 0); pixels.Apply();
                string path = Path.Combine(output, name + "-" + request.width + "x" + request.height + ".png");
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                PixelAudit audit = AuditPixels(name, pixels); report.imageAudits.Add(audit);
                if (!audit.nonBlank) throw new InvalidOperationException(name + " 渲染为空白；非背景像素 " + audit.nonBackgroundPixels + "/" + audit.totalPixels + "，不能当作视觉验收通过。");
                return path;
            }
            finally
            {
                RenderTexture.active = previous;
                if (pixels != null) Object.DestroyImmediate(pixels);
                if (clone != null) Object.DestroyImmediate(clone);
                if (cameraObject != null) Object.DestroyImmediate(cameraObject);
                foreach (Material material in materials) if (material != null) Object.DestroyImmediate(material);
                if (renderTexture != null) { renderTexture.Release(); Object.DestroyImmediate(renderTexture); }
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void PrepareDeathClone(Canvas original, GameObject clone, SerializedObject view)
        {
            GameObject menu = Map(view.FindProperty("_menu").objectReferenceValue as GameObject, original.transform, clone.transform);
            menu.SetActive(true);
            foreach (string field in new[] { "_continue", "_abandon", "_back", "_confirm", "_resume", "_retry", "_title", "_pause" })
            {
                Button source = view.FindProperty(field).objectReferenceValue as Button;
                Button target = Map(source, original.transform, clone.transform);
                if (target != null) target.gameObject.SetActive(false);
            }
            foreach (string field in new[] { "_actionPanels", "_senseButtons" })
            {
                SerializedProperty array = view.FindProperty(field);
                for (int index = 0; index < array.arraySize; index++)
                {
                    Object value = array.GetArrayElementAtIndex(index).objectReferenceValue;
                    GameObject source = value is GameObject go ? go : (value as Component)?.gameObject;
                    GameObject target = Map(source, original.transform, clone.transform); if (target != null) target.SetActive(false);
                }
            }
            foreach (string field in new[] { "_continue", "_abandon" })
            {
                Button target = Map(view.FindProperty(field).objectReferenceValue as Button, original.transform, clone.transform);
                if (target == null) throw new MissingReferenceException("克隆中找不到死亡菜单按钮 " + field);
                for (Transform parent = target.transform.parent; parent != clone.transform; parent = parent.parent) parent.gameObject.SetActive(true);
                target.gameObject.SetActive(true);
                var hand = target.GetComponent<HandwrittenContinueLabel>(); if (hand != null) hand.Apply();
            }
            TMP_Text heading = Map(view.FindProperty("_heading").objectReferenceValue as TMP_Text, original.transform, clone.transform);
            TMP_Text description = Map(view.FindProperty("_description").objectReferenceValue as TMP_Text, original.transform, clone.transform);
            SerializedProperty questions = view.FindProperty("_deathQuestions");
            if (heading != null) { heading.text = questions.arraySize > 0 ? questions.GetArrayElementAtIndex(0).stringValue : ""; heading.rectTransform.localScale = Vector3.one; }
            if (description != null) { description.text = view.FindProperty("_deathDescription").stringValue; description.rectTransform.localScale = Vector3.one; }
            foreach (string field in new[] { "_hud", "_videoImage" })
            {
                Component source = view.FindProperty(field).objectReferenceValue as Component;
                GameObject target = Map(source != null ? source.gameObject : null, original.transform, clone.transform); if (target != null) target.SetActive(false);
            }
            CanvasGroup curtain = Map(view.FindProperty("_curtain").objectReferenceValue as CanvasGroup, original.transform, clone.transform);
            if (curtain != null) curtain.alpha = 0f;
        }

        // 用兄弟索引映射重复名字，外部世界对象不映射、不调用。
        private static Transform MapTransform(Transform source, Transform original, Transform clone)
        {
            if (source == null || (source != original && !source.IsChildOf(original))) return null;
            var indices = new Stack<int>(); for (Transform item = source; item != original; item = item.parent) indices.Push(item.GetSiblingIndex());
            Transform target = clone; while (indices.Count > 0) target = target.GetChild(indices.Pop()); return target;
        }
        private static GameObject Map(GameObject source, Transform original, Transform clone) => MapTransform(source != null ? source.transform : null, original, clone)?.gameObject;
        private static T Map<T>(T source, Transform original, Transform clone) where T : Component => MapTransform(source != null ? source.transform : null, original, clone)?.GetComponent<T>();
        private static PixelAudit AuditPixels(string name, Texture2D image)
        {
            Color32[] pixels = image.GetPixels32(); Color32 background = pixels[0];
            int different = 0; var colors = new HashSet<int>();
            foreach (Color32 pixel in pixels)
            {
                if (Mathf.Abs(pixel.r - background.r) + Mathf.Abs(pixel.g - background.g) + Mathf.Abs(pixel.b - background.b) > 12) different++;
                if (colors.Count < 4096) colors.Add(pixel.r | (pixel.g << 8) | (pixel.b << 16) | (pixel.a << 24));
            }
            return new PixelAudit { name = name, totalPixels = pixels.Length, nonBackgroundPixels = different,
                distinctColors = colors.Count, nonBackgroundFraction = (float)different / pixels.Length,
                nonBlank = different >= Mathf.Max(256, pixels.Length / 500) && colors.Count >= 16 };
        }
        private static Scene Open(string path, List<Scene> opened)
        { Scene scene = SceneManager.GetSceneByPath(path); if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened.Add(scene); } return scene; }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        private static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
    }
}
#endif
