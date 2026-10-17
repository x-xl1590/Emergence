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
    /// <summary>只在临时预览场景验证继续按钮的实际 GPU 输出；不播放、不保存、不提交按钮事件。</summary>
    [InitializeOnLoad]
    public static class ContinueSevenColorChecks
    {
        private const string RequestPath = "Logs/UiReliability/continue-seven-preview.json";
        private const string ScenePath = "Assets/Scenes/Level05_Starfield_Prototype.unity";
        private static bool _running;

        [Serializable] public sealed class Request
        {
            public string outputDirectory = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261017_继续按钮七色描边/Validation";
            public int width = 1280, height = 720;
            public int previewFramesPerColor = 6;
        }
        [Serializable] public sealed class Report
        {
            public string status = "running", error, activeBefore, activeAfter;
            public bool outsideTransparent, centerBlackOpaque, edgeAndTextSameColor, spatiallyUniform,
                sevenDistinctColors, cycleReturnsToRed, actualButtonResources, actualInteriorBlackOpaque, actualOutsideTransparent, actualCoreBlackOpaque, activeRestored,
                dirtyStatesUnchanged, sceneFileUnchanged;
            public List<Sample> samples = new List<Sample>();
            public List<CoreAudit> actualCoreScans = new List<CoreAudit>();
            public List<string> previews = new List<string>();
            public List<string> animatedPreviews = new List<string>();
        }
        [Serializable] public sealed class Sample
        {
            public int second;
            public Color32 edge, text, otherEdge, otherText, outside, center;
        }
        [Serializable] public sealed class CoreAudit
        {
            public int second, samples, coloredPixels, insufficientAlphaPixels, maxRgb, minAlpha = 255;
        }

        static ContinueSevenColorChecks() => EditorApplication.update += Poll;
        private static void Poll()
        {
            if (_running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(RequestPath)) return;
            _running = true;
            string running = RequestPath + ".running";
            try
            {
                if (File.Exists(running)) return;
                File.Move(RequestPath, running);
                Run(JsonUtility.FromJson<Request>(File.ReadAllText(running, Encoding.UTF8)) ?? new Request());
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
            var report = new Report();
            Scene active = SceneManager.GetActiveScene(); report.activeBefore = active.path;
            var dirty = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToDictionary(s => s.handle, s => s.isDirty);
            string sceneHash = Hash(ScenePath);
            Scene target = SceneManager.GetSceneByPath(ScenePath); bool opened = !target.IsValid() || !target.isLoaded;
            var styleField = typeof(TMP_Text).GetField("m_TextStyleHashCode", BindingFlags.Instance | BindingFlags.NonPublic);
            var styles = new Dictionary<TMP_Text, object>();
            Scene preview = default;
            GameObject canvasObject = null, cameraObject = null;
            var materials = new List<Material>();
            Texture2D mask = null;
            try
            {
                if (opened) target = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                if (styleField != null)
                    foreach (TMP_Text text in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded)
                        .SelectMany(s => s.GetRootGameObjects()).SelectMany(g => g.GetComponentsInChildren<TMP_Text>(true))) styles[text] = styleField.GetValue(text);
                EndingView view = target.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EndingView>(true)).Single();
                var serialized = new SerializedObject(view);
                Button source = serialized.FindProperty("_continue").objectReferenceValue as Button;
                if (source == null) throw new MissingReferenceException("第五关缺少原继续按钮引用。");
                Shader shader = Resources.Load<Shader>("EndingContinue/FlowColor");
                if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("流彩 Shader 缺失、不受支持或存在编译错误。");

                preview = EditorSceneManager.NewPreviewScene();
                canvasObject = new GameObject("ReadOnly Continue Preview", typeof(RectTransform), typeof(Canvas));
                MovePreview(canvasObject, preview);
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                cameraObject = new GameObject("ReadOnly Continue Camera", typeof(Camera)); MovePreview(cameraObject, preview);
                Camera camera = cameraObject.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
                camera.scene = preview; camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(preview);
                camera.orthographic = true; camera.orthographicSize = 5;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                camera.cullingMask = 1 << 31; camera.nearClipPlane = .1f; camera.farClipPlane = 100;
                camera.allowHDR = false; camera.allowMSAA = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
                canvas.sortingOrder = 32760; canvas.scaleFactor = 1;

                // 白色遮罩只用于确定性 GPU 断言；原 PNG 与导入设置完全不动。
                mask = new Texture2D(256, 128, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var texels = new Color32[256 * 128];
                for (int y = 24; y < 104; y++) for (int x = 24; x < 232; x++) texels[y * 256 + x] = new Color32(255, 255, 255, 255);
                mask.SetPixels32(texels); mask.Apply();
                RawImage test = NewImage(canvas.transform, mask, new Vector2(512, 256));
                var testMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; materials.Add(testMaterial); test.material = testMaterial;
                testMaterial.SetFloat("_CycleSeconds", 7);
                for (int second = 0; second <= 7; second++)
                {
                    testMaterial.SetFloat("_FlowTime", second); testMaterial.SetFloat("_Mode", 0);
                    Texture2D border = Render(camera, 512, 256);
                    var sample = new Sample { second = second, edge = border.GetPixel(49, 129), otherEdge = border.GetPixel(462, 129), center = border.GetPixel(256, 128), outside = border.GetPixel(4, 4) };
                    Object.DestroyImmediate(border);
                    testMaterial.SetFloat("_Mode", 1);
                    Texture2D text = Render(camera, 512, 256);
                    sample.text = text.GetPixel(256, 128); sample.otherText = text.GetPixel(110, 128); Object.DestroyImmediate(text);
                    report.samples.Add(sample);
                }
                report.outsideTransparent = report.samples.All(s => s.outside.a <= 2);
                report.centerBlackOpaque = report.samples.All(s => s.center.r <= 2 && s.center.g <= 2 && s.center.b <= 2 && s.center.a >= 253);
                report.edgeAndTextSameColor = report.samples.All(s => Close(s.edge, s.text, 3) && s.edge.a >= 250 && s.text.a >= 250);
                report.spatiallyUniform = report.samples.All(s => Close(s.edge, s.otherEdge, 3) && Close(s.text, s.otherText, 3));
                report.sevenDistinctColors = Enumerable.Range(0, 7).All(a => Enumerable.Range(a + 1, 6 - a).All(b => Distance(report.samples[a].text, report.samples[b].text) >= 30));
                report.cycleReturnsToRed = Close(report.samples[0].text, report.samples[7].text, 2) && report.samples[0].text.r > report.samples[0].text.g + 40 && report.samples[0].text.r > report.samples[0].text.b + 40;
                test.gameObject.SetActive(false);

                GameObject clone = Object.Instantiate(source.gameObject, canvas.transform, false);
                foreach (Transform child in clone.GetComponentsInChildren<Transform>(true)) MovePreview(child.gameObject, preview, false);
                foreach (MonoBehaviour script in clone.GetComponentsInChildren<MonoBehaviour>(true)) if (!(script is UnityEngine.EventSystems.UIBehaviour)) script.enabled = false;
                clone.SetActive(true);
                RectTransform root = (RectTransform)clone.transform; root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
                root.anchoredPosition = Vector2.zero; root.localScale = Vector3.one;
                HandwrittenContinueLabel handwritten = clone.GetComponent<HandwrittenContinueLabel>(); if (handwritten != null) handwritten.Apply();
                RawImage[] raw = clone.GetComponentsInChildren<RawImage>(true).Where(i => i.gameObject.activeInHierarchy).ToArray();
                report.actualButtonResources = raw.Length == 2 && raw.All(i => i.material != null && i.material.shader == shader) && raw.Any(i => i.material.GetFloat("_Mode") < .5f) && raw.Any(i => i.material.GetFloat("_Mode") > .5f);
                foreach (RawImage image in raw)
                {
                    var material = new Material(image.material) { hideFlags = HideFlags.HideAndDontSave }; materials.Add(material);
                    material.SetFloat("_CycleSeconds", 7); image.material = material;
                }
                canvas.scaleFactor = request.width / 1920f;
                RawImage actualLabel = raw.Single(i => i.material.GetFloat("_Mode") > .5f);
                RawImage actualBorderImage = raw.Single(i => i.material.GetFloat("_Mode") < .5f);
                actualLabel.gameObject.SetActive(false);
                Texture2D actualBorder = Render(camera, request.width, request.height);
                Color32 actualCenter = actualBorder.GetPixel(request.width / 2, request.height / 2);
                Color32 actualOutside = actualBorder.GetPixel(4, 4);
                report.actualInteriorBlackOpaque = actualCenter.r <= 3 && actualCenter.g <= 3 && actualCenter.b <= 3 && actualCenter.a >= 250;
                report.actualOutsideTransparent = actualOutside.a <= 2;
                Object.DestroyImmediate(actualBorder); actualLabel.gameObject.SetActive(true);
                camera.backgroundColor = new Color32(18, 23, 29, 255);
                report.actualCoreBlackOpaque = true;
                for (int second = 0; second < 7; second++)
                {
                    foreach (RawImage image in raw) image.material.SetFloat("_FlowTime", second);
                    actualLabel.gameObject.SetActive(false); camera.backgroundColor = Color.clear;
                    int sampleSecond = second;
                    Texture2D borderFrame = Render(camera, request.width, request.height, framePixels =>
                    {
                        CoreAudit audit = AuditCore(framePixels, camera, actualBorderImage, sampleSecond);
                        report.actualCoreScans.Add(audit);
                        report.actualCoreBlackOpaque &= audit.samples >= 1000 && audit.coloredPixels == 0 && audit.insufficientAlphaPixels == 0;
                    });
                    Object.DestroyImmediate(borderFrame);
                    actualLabel.gameObject.SetActive(true); camera.backgroundColor = new Color32(18, 23, 29, 255);
                    Texture2D pixels = Render(camera, request.width, request.height);
                    string path = Path.Combine(output, "continue-color-" + second + ".png"); File.WriteAllBytes(path, pixels.EncodeToPNG()); report.previews.Add(path); Object.DestroyImmediate(pixels);
                }
                // 七种基准色证据保持原名；额外取连续插值帧，仅用于顺滑动画预览。
                int framesPerColor = Mathf.Clamp(request.previewFramesPerColor, 0, 12);
                if (framesPerColor > 1)
                {
                    for (int frame = 0; frame < 7 * framesPerColor; frame++)
                    {
                        foreach (RawImage image in raw) image.material.SetFloat("_FlowTime", frame / (float)framesPerColor);
                        Texture2D pixels = Render(camera, request.width, request.height);
                        string path = Path.Combine(output, "continue-color-frame-" + frame.ToString("D3") + ".png");
                        File.WriteAllBytes(path, pixels.EncodeToPNG()); report.animatedPreviews.Add(path); Object.DestroyImmediate(pixels);
                    }
                }
                report.status = report.outsideTransparent && report.centerBlackOpaque && report.edgeAndTextSameColor && report.spatiallyUniform && report.sevenDistinctColors && report.cycleReturnsToRed && report.actualButtonResources && report.actualInteriorBlackOpaque && report.actualOutsideTransparent && report.actualCoreBlackOpaque ? "passed" : "failed";
            }
            catch (Exception error) { report.status = "failed"; report.error = error.ToString(); Debug.LogWarning("CONTINUE_SEVEN_PREVIEW_FAILED: " + error); }
            finally
            {
                if (styleField != null) foreach (var item in styles) if (item.Key != null) styleField.SetValue(item.Key, item.Value);
                if (canvasObject != null) Object.DestroyImmediate(canvasObject);
                if (cameraObject != null) Object.DestroyImmediate(cameraObject);
                foreach (Material material in materials) if (material != null) Object.DestroyImmediate(material);
                if (mask != null) Object.DestroyImmediate(mask);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                if (opened && target.IsValid() && target.isLoaded) EditorSceneManager.CloseScene(target, true);
                if (active.IsValid() && active.isLoaded && SceneManager.GetActiveScene().handle != active.handle) SceneManager.SetActiveScene(active);
                report.activeAfter = SceneManager.GetActiveScene().path; report.activeRestored = SceneManager.GetActiveScene().handle == active.handle;
                report.dirtyStatesUnchanged = dirty.All(pair => Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s.handle == pair.Key && s.isDirty == pair.Value));
                report.sceneFileUnchanged = Hash(ScenePath) == sceneHash;
                if (!report.activeRestored || !report.dirtyStatesUnchanged || !report.sceneFileUnchanged) report.status = "failed";
                File.WriteAllText(Path.Combine(output, "continue-seven-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                Debug.Log("CONTINUE_SEVEN_PREVIEW_" + report.status.ToUpperInvariant() + ": " + output);
            }
        }

        private static void MovePreview(GameObject value, Scene preview, bool move = true)
        {
            value.hideFlags = HideFlags.HideAndDontSave; value.layer = 31;
            if (move) SceneManager.MoveGameObjectToScene(value, preview);
        }
        private static RawImage NewImage(Transform parent, Texture texture, Vector2 size)
        {
            var value = new GameObject("Deterministic GPU Mask", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            value.transform.SetParent(parent, false); value.hideFlags = HideFlags.HideAndDontSave; value.layer = 31;
            RawImage image = value.GetComponent<RawImage>(); image.texture = texture; image.rectTransform.sizeDelta = size; image.raycastTarget = false; return image;
        }
        private static Texture2D Render(Camera camera, int width, int height, Action<Texture2D> inspect = null)
        {
            RenderTexture previous = RenderTexture.active; RenderTexture target = null;
            try
            {
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 }; target.Create(); camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                var pixels = new Texture2D(width, height, TextureFormat.RGBA32, false); pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                // 在 targetTexture 仍绑定时投影，避免编辑器主窗口的像素尺寸影响扫描位置。
                inspect?.Invoke(pixels); return pixels;
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = previous;
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
            }
        }
        private static CoreAudit AuditCore(Texture2D pixels, Camera camera, RawImage border, int second)
        {
            var audit = new CoreAudit { second = second };
            Rect rect = border.rectTransform.rect;
            // 原 Border PNG 的中心安全区，距实际不规则笔刷外沿足够远；原图仅取样，不改导入器。
            for (int sourceY = 480; sourceY < 590; sourceY += 2)
            for (int sourceX = 650; sourceX < 1250; sourceX += 2)
            {
                Vector3 local = new Vector3(rect.xMin + rect.width * (sourceX + .5f) / 1920f,
                    rect.yMin + rect.height * (1f - (sourceY + .5f) / 1080f), 0);
                Vector3 screen = camera.WorldToScreenPoint(border.rectTransform.TransformPoint(local));
                int x = Mathf.FloorToInt(screen.x), y = Mathf.FloorToInt(screen.y);
                if (x < 0 || y < 0 || x >= pixels.width || y >= pixels.height) throw new InvalidOperationException("原按钮核心区投影超出渲染目标。");
                Color32 pixel = pixels.GetPixel(x, y);
                int max = Mathf.Max(pixel.r, pixel.g, pixel.b);
                audit.samples++; audit.maxRgb = Mathf.Max(audit.maxRgb, max); audit.minAlpha = Mathf.Min(audit.minAlpha, pixel.a);
                if (max > 3) audit.coloredPixels++;
                // 原 PNG 中心 alpha 在252~255，普通透明混合后的alpha最小约249。
                if (pixel.a < 248) audit.insufficientAlphaPixels++;
            }
            return audit;
        }
        private static bool Close(Color32 a, Color32 b, int tolerance) => Mathf.Abs(a.r - b.r) <= tolerance && Mathf.Abs(a.g - b.g) <= tolerance && Mathf.Abs(a.b - b.b) <= tolerance && Mathf.Abs(a.a - b.a) <= tolerance;
        private static int Distance(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
        private static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
    }
}
#endif
