using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>读取真实场景的排版，在无玩法副本中验证安全区和教学；不保存场景或存档。</summary>
    public static class MobileUiLayoutChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly List<string> Results = new List<string>();

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许在 Logs 下的隔离工程检查手机布局。");
            int exit = 0;
            try
            {
                Check(PlayerSettings.defaultInterfaceOrientation == UIOrientation.AutoRotation &&
                    !PlayerSettings.allowedAutorotateToPortrait && !PlayerSettings.allowedAutorotateToPortraitUpsideDown &&
                    PlayerSettings.allowedAutorotateToLandscapeLeft && PlayerSettings.allowedAutorotateToLandscapeRight,
                    "只允许左右横屏");
                Check(PlayerSettings.Android.autoRotationBehavior == AndroidAutoRotationBehavior.Sensor, "Android 横屏不被系统竖屏锁定覆盖");
                foreach (string sceneName in new[] { "Start Scene", "GameScenes", "EndingScene" })
                {
                    var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + sceneName + ".unity", OpenSceneMode.Single);
                    var layouts = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SafeAreaLayout>(true)).ToArray();
                    Check(layouts.Length == 1, sceneName + " 安全区组件已接线");
                    foreach (var layout in layouts)
                    {
                        var targets = (RectTransform[])typeof(SafeAreaLayout).GetField("_targets", Private).GetValue(layout);
                        Check(targets.Length > 0 && targets.All(t => t != null && t.parent == layout.transform) && targets.Distinct().Count() == targets.Length,
                            sceneName + " 安全区引用有效且没有重复/嵌套缩进");
                        foreach (var size in new[] { new Vector2(1280, 720), new Vector2(2340, 1080), new Vector2(2400, 1080), new Vector2(2048, 1536) })
                            CheckGeometry(layout, targets, size);
                    }
                    if (sceneName == "GameScenes")
                    {
                        var prelude = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<OpeningPrelude>(true)).Single();
                        var method = typeof(OpeningPrelude).GetMethod("SenseHintForPlatform", Private);
                        string[] names = { "视觉", "听觉", "触觉", "嗅觉" };
                        for (int i = 0; i < 4; i++)
                            foreach (bool closing in new[] { false, true })
                            {
                                string mobile = (string)method.Invoke(prelude, new object[] { i, closing, true });
                                string desktop = (string)method.Invoke(prelude, new object[] { i, closing, false });
                                Check(mobile == "点击" + names[i] + "按钮，" + (closing ? "关闭" : "开启") + names[i] && desktop.Contains("按 " + (i + 1)),
                                    names[i] + (closing ? "关闭" : "开启") + " 按平台选择文案");
                            }
                        Check(Mathf.Approximately(new SerializedObject(prelude).FindProperty("_senseHintSeconds").floatValue, 6f), "教学上限仍为六秒");
                    }
                }
            }
            catch (Exception error) { exit = 1; Results.Add(error.ToString()); Debug.LogException(error); }
            Directory.CreateDirectory("Logs/MobileUiLayout");
            File.WriteAllLines("Logs/MobileUiLayout/checks.txt", Results);
            Debug.Log(exit == 0 ? "MOBILE_UI_LAYOUT_PASS " + Results.Count : "MOBILE_UI_LAYOUT_FAIL");
            EditorApplication.Exit(exit);
        }

        private static void CheckGeometry(SafeAreaLayout source, RectTransform[] targets, Vector2 screen)
        {
            var scaler = source.GetComponentInParent<Canvas>(true).rootCanvas.GetComponent<CanvasScaler>();
            float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(screen.x / scaler.referenceResolution.x, 2f),
                Mathf.Log(screen.y / scaler.referenceResolution.y, 2f), scaler.matchWidthOrHeight));
            var root = new GameObject("安全区隔离矩形", typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = screen / scale;
            var copies = new Dictionary<RectTransform, RectTransform>();
            try
            {
                foreach (var target in targets) CopyRects(target, rect, copies);
                var layout = root.AddComponent<SafeAreaLayout>();
                typeof(SafeAreaLayout).GetField("_targets", Private).SetValue(layout, targets.Select(t => copies[t]).ToArray());
                Invoke(layout, "OnEnable");
                foreach (Rect safe in new[] { new Rect(0, 0, screen.x, screen.y), new Rect(100, 24, screen.x - 120, screen.y - 24), new Rect(20, 24, screen.x - 120, screen.y - 24) })
                {
                    float previousTime = Time.timeScale;
                    try
                    {
                        Time.timeScale = 0f;
                        Invoke(layout, "ApplySafeArea", safe, screen);
                        foreach (var group in root.GetComponentsInChildren<LayoutGroup>())
                            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)group.transform);
                    }
                    finally { Time.timeScale = previousTime; }
                    foreach (var target in targets)
                        foreach (var button in target.GetComponentsInChildren<Button>(true))
                        {
                            var copy = copies[(RectTransform)button.transform];
                            var corners = new Vector3[4]; copy.GetWorldCorners(corners);
                            Vector2 min = (Vector2)corners[0] * scale, max = (Vector2)corners[2] * scale;
                            Check(copy.rect.width > 0 && copy.rect.height > 0 && min.x >= safe.xMin - 1 && min.y >= safe.yMin - 1 && max.x <= safe.xMax + 1 && max.y <= safe.yMax + 1,
                                source.gameObject.scene.name + " " + screen + " " + safe.x + " " + button.name + " 可点击矩形位于安全区 " + min + ".." + max);
                        }
                }
                Invoke(layout, "OnDisable");
                Check(targets.All(t => copies[t].anchorMin == t.anchorMin && copies[t].anchorMax == t.anchorMax), "禁用恢复原锚点");
                Invoke(layout, "OnEnable");
                Invoke(layout, "ApplySafeArea", new Rect(0, 0, screen.x, screen.y), screen);
                Check(targets.All(t => copies[t].anchorMin == t.anchorMin && copies[t].anchorMax == t.anchorMax), "重启和无缺口屏幕没有累计偏移");
                Invoke(layout, "OnDisable");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void CopyRects(RectTransform source, RectTransform parent, Dictionary<RectTransform, RectTransform> copies)
        {
            var copy = (RectTransform)new GameObject(source.name, typeof(RectTransform)).transform;
            copy.SetParent(parent, false); copy.anchorMin = source.anchorMin; copy.anchorMax = source.anchorMax;
            copy.pivot = source.pivot; copy.sizeDelta = source.sizeDelta; copy.anchoredPosition = source.anchoredPosition;
            copy.localScale = source.localScale; copy.localRotation = source.localRotation;
            copies.Add(source, copy);
            foreach (Transform child in source) if (child is RectTransform childRect) CopyRects(childRect, copy, copies);
            // 感官槽由原 HorizontalLayoutGroup 定位，不能把磁盘上的未布局坐标当成运行时位置。
            foreach (var group in source.GetComponents<LayoutGroup>())
                EditorUtility.CopySerialized(group, copy.gameObject.AddComponent(group.GetType()));
            foreach (var element in source.GetComponents<LayoutElement>())
                EditorUtility.CopySerialized(element, copy.gameObject.AddComponent<LayoutElement>());
        }

        private static void Invoke(object value, string method, params object[] args) => value.GetType().GetMethod(method, Private).Invoke(value, args);
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            Results.Add("PASS " + message);
        }
    }
}
