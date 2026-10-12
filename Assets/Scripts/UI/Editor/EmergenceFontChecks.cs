using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>验证原生斜体源、动态字库、所有场景 TMP 和默认字体；测试预览不保存进场景。</summary>
    public static class EmergenceFontChecks
    {
        public static void RunUIBatch()
        {
            RunBatch();
            EmergenceUIChecks.RunBatch();
        }

        public static void RunBatch()
        {
            EmergenceFontSetup.RequireBatch();
            var report = JsonUtility.FromJson<EmergenceFontSetup.FontInstallReport>(File.ReadAllText(EmergenceFontSetup.ReportPath));
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(EmergenceFontSetup.FontAssetPath);
            Font source = AssetDatabase.LoadAssetAtPath<Font>(EmergenceFontSetup.SourceFontPath);
            Check(font != null && source != null && font.sourceFontFile == source, "完整源字体引用");
            Check(font.atlasPopulationMode == AtlasPopulationMode.Dynamic && font.isMultiAtlasTexturesEnabled, "动态 SDF 与多图集");
            Check(font.material != null && font.material.shader != null && font.atlasTextures.All(atlas => atlas != null), "图集与材质");
            Check(font.italicStyle == 0, "不叠加人工斜体");
            Check(EmergenceFontSetup.Hash(EmergenceFontSetup.SourceFontPath) == report.sourceFontSha256, "源字体文件数据未修改");
            Check(NativeOblique(File.ReadAllBytes(EmergenceFontSetup.SourceFontPath)), "TTF 原生斜体标记与负倾斜角");
            Check(font.fallbackFontAssetTable != null && font.fallbackFontAssetTable.Any(item => item != null && item.name.Contains("NotoSansSC")) &&
                font.fallbackFontAssetTable.Any(item => item != null && item.name.Contains("NotoSansJP")), "保留原中文后备字库");
            Check(TMP_Settings.defaultFontAsset == font, "新建 TMP 默认使用得意黑");
            Check(font.HasCharacters(report.requiredCharacters, out uint[] missing, true, false),
                "场景字幕/NPC/死亡/气味与运行时提示缺字核对 " + EmergenceFontSetup.UnicodeList(missing ?? Array.Empty<uint>()));

            int count = 0;
            foreach (EmergenceFontSetup.SceneRecord scene in report.scenes)
            {
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                TMP_Text[] labels = Object.FindObjectsOfType<TMP_Text>(true).Where(label => label.gameObject.scene.path == scene.path).ToArray();
                Check(labels.Length == scene.tmpCount, "TMP 数量保持 " + scene.path);
                foreach (TMP_Text label in labels)
                {
                    string name = EmergenceFontSetup.HierarchyPath(label.transform);
                    Check(label.font == font && label.fontSharedMaterial == font.material, "字体/材质：" + name);
                    Check((label.fontStyle & FontStyles.Italic) == 0, "无重复 Italic：" + name);
                    count++;
                }
            }
            CaptureSample(font);
            Debug.Log("EMERGENCE_FONT_CHECKS_PASS: " + count + " 个 TMP（含未激活对象），原生斜体、预填文案及默认字体通过。");
        }

        private static bool NativeOblique(byte[] bytes)
        {
            int tableCount = Read16(bytes, 4);
            int head = -1, post = -1, os2 = -1;
            for (int i = 0; i < tableCount; i++)
            {
                int record = 12 + i * 16;
                string tag = System.Text.Encoding.ASCII.GetString(bytes, record, 4);
                int offset = (int)Read32(bytes, record + 8);
                if (tag == "head") head = offset;
                else if (tag == "post") post = offset;
                else if (tag == "OS/2") os2 = offset;
            }
            return head >= 0 && post >= 0 && os2 >= 0 && (Read16(bytes, head + 44) & 2) != 0 &&
                (Read16(bytes, os2 + 62) & 1) != 0 && unchecked((int)Read32(bytes, post + 4)) < 0;
        }

        private static ushort Read16(byte[] data, int offset) => (ushort)((data[offset] << 8) | data[offset + 1]);
        private static uint Read32(byte[] data, int offset) => ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];

        private static void CaptureSample(TMP_FontAsset font)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.Log("EMERGENCE_FONT_PREVIEW_SKIPPED: 无图形设备，不声明渲染检查通过。");
                return;
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Font Validation Camera", typeof(Camera)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.11f, 0.13f);
            camera.orthographic = true;
            camera.transform.position = new Vector3(10000, 10000, -10);
            var canvas = new GameObject("Font Sample", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            string[] samples =
            {
                "涌现 · 得意黑斜体",
                "暂停　继续　重试　返回标题　开始",
                "视觉　听觉　触觉　嗅觉　精神　生命　交互",
                "没有声音，没有方向，仿佛宇宙初开之前的混沌",
                "密码 0123456789  ·  E  Esc  Enter  WASD",
                "关闭感官后，世界依然在流动。"
            };
            for (int i = 0; i < samples.Length; i++)
            {
                var label = new GameObject("Sample " + i, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.transform.SetParent(canvas.transform, false);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                label.rectTransform.pivot = new Vector2(0.5f, 1f);
                label.rectTransform.sizeDelta = new Vector2(1680, 120);
                label.rectTransform.anchoredPosition = new Vector2(0, -80 - i * 150);
                label.font = font;
                label.fontSharedMaterial = font.material;
                label.fontSize = i == 0 ? 64 : i == 3 ? 30 : 42;
                label.fontStyle = FontStyles.Normal;
                label.color = i == 3 ? new Color(0.86f, 0.82f, 0.61f) : new Color(0.9f, 0.9f, 0.91f);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.enableWordWrapping = false;
                label.text = samples[i];
                label.ForceMeshUpdate(true);
            }
            var target = new RenderTexture(1920, 1080, 24);
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            pixels.Apply();
            string preview = Path.Combine(Path.GetDirectoryName(EmergenceFontSetup.ReportPath), "SmileySans_字体预览.png");
            File.WriteAllBytes(preview, pixels.EncodeToPNG());
            RenderTexture.active = previous;
            camera.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(canvas.gameObject);
            Object.DestroyImmediate(camera.gameObject);
            Debug.Log("EMERGENCE_FONT_PREVIEW_RENDERED: " + preview);
        }

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("字体检查失败：" + label);
            Debug.Log("EMERGENCE_FONT_PASS: " + label);
        }
    }
}
