using System;
using System.Collections.Generic;
using Perception.Player;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>增量接线，不修改已有提示文案、关卡布局与开场参数。</summary>
    public static class ScreenTextSetup
    {
        [MenuItem("Perception/屏幕文字/接入完整中文补缺字体")]
        public static void InstallChineseFallback()
        {
            if (Application.isPlaying) return;
            const string folder = "Assets/Art/fonts/NotoSansCJK/";
            var source = AssetDatabase.LoadAssetAtPath<Font>(folder + "NotoSansCJKsc-Regular.otf");
            if (source == null) throw new InvalidOperationException("请先导入 Noto Sans CJK SC 原始字体。");
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(folder + "NotoSansCJKsc-Regular Dynamic.asset");
            if (fallback == null)
            {
                fallback = TMP_FontAsset.CreateFontAsset(source, 60, 5,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
                if (fallback == null) throw new InvalidOperationException("无法读取字体，请检查 Include Font Data。");
                fallback.name = "NotoSansCJKsc-Regular Dynamic";
                AssetDatabase.CreateAsset(fallback, folder + fallback.name + ".asset");
                fallback.atlasTexture.name = fallback.name + " Atlas";
                fallback.material.name = fallback.name + " Material";
                AssetDatabase.AddObjectToAsset(fallback.atlasTexture, fallback);
                AssetDatabase.AddObjectToAsset(fallback.material, fallback);
                EditorUtility.SetDirty(fallback);
                AssetDatabase.SaveAssetIfDirty(fallback);
            }

            // 保留主字体与薄字材质；缺字优先用简体字形，再保留原日文字库兜底。
            foreach (string name in new[] { "NotoSansSC-Medium", "NotoSansJP-Regular" })
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/fonts/fonts/" + name + ".asset");
                if (font == null) throw new InvalidOperationException("找不到原字体：" + name);
                if (font.fallbackFontAssetTable == null) font.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (font.fallbackFontAssetTable.Contains(fallback)) continue;
                font.fallbackFontAssetTable.Insert(0, fallback);
                EditorUtility.SetDirty(font);
                AssetDatabase.SaveAssetIfDirty(font);
            }

            // 同时覆盖使用其他主字体的 TMP 标签，不改场景中的字体引用。
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            var serialized = new SerializedObject(settings);
            var list = serialized.FindProperty("m_fallbackFontAssets");
            bool found = false;
            for (int i = 0; i < list.arraySize; i++)
                found |= list.GetArrayElementAtIndex(i).objectReferenceValue == fallback;
            if (!found)
            {
                int index = list.arraySize++;
                list.GetArrayElementAtIndex(index).objectReferenceValue = fallback;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(settings);
            }
            Debug.Log("CHINESE_FONT_INSTALL_PASS");
        }

        public static void ImportEssentialsBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            AssetDatabase.importPackageCompleted += _ => EditorApplication.Exit(0);
            AssetDatabase.importPackageFailed += (_, error) => { Debug.LogError(error); EditorApplication.Exit(1); };
            AssetDatabase.ImportPackage("Library/PackageCache/com.unity.textmeshpro@3.0.7/Package Resources/TMP Essential Resources.unitypackage", false);
        }

        public static void BuildBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Perception/屏幕文字/接入字幕与重生点提示")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            var respawn = Object.FindObjectOfType<PlayerRespawn>(true);
            var opening = Object.FindObjectOfType<OpeningSequenceController>(true);
            if (flow == null || respawn == null || opening == null)
                throw new InvalidOperationException("请在主场景中操作，需要 LevelFlow、PlayerRespawn 和 OpeningSequenceController。");
            var presenter = Object.FindObjectOfType<ScreenTextPresenter>(true);
            if (presenter == null)
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                if (font == null) throw new InvalidOperationException("请先通过 Window/TextMeshPro/Import TMP Essential Resources 导入基础资源。");
                var root = new GameObject("Screen Text", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                Undo.RegisterCreatedObjectUndo(root, "添加屏幕字幕");
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                root.GetComponent<Canvas>().sortingOrder = 100;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                var labelObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObject.transform.SetParent(root.transform, false);
                var rect = (RectTransform)labelObject.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.62f);
                rect.sizeDelta = new Vector2(1300, 240);
                var label = labelObject.GetComponent<TextMeshProUGUI>();
                label.font = font;
                label.fontSize = 30f;
                label.color = new Color(0.86f, 0.82f, 0.61f, 1f);
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.richText = false;
                label.text = string.Empty;
                presenter = root.AddComponent<ScreenTextPresenter>();
                Set(presenter, "_label", label);
                var death = root.AddComponent<DeathTextRelay>();
                Set(death, "_respawn", respawn);
                Set(death, "_health", new SerializedObject(respawn).FindProperty("_health").objectReferenceValue);
                Set(death, "_presenter", presenter);
                var cues = root.AddComponent<OpeningTextCues>();
                Set(cues, "_opening", opening);
                Set(cues, "_flow", flow);
                var data = new SerializedObject(cues);
                var entries = data.FindProperty("_entries");
                var moments = new[] { OpeningTextCues.Moment.OpeningStarted, OpeningTextCues.Moment.Waiting,
                    OpeningTextCues.Moment.Breaking, OpeningTextCues.Moment.FlightStarted,
                    OpeningTextCues.Moment.ReferenceFlightTime, OpeningTextCues.Moment.GameplayStarted };
                entries.arraySize = moments.Length;
                for (int i = 0; i < moments.Length; i++)
                {
                    var child = new GameObject(moments[i].ToString(), typeof(ScreenTextCue));
                    child.transform.SetParent(root.transform, false);
                    Set(child.GetComponent<ScreenTextCue>(), "_presenter", presenter);
                    var entry = entries.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("Moment").enumValueIndex = (int)moments[i];
                    entry.FindPropertyRelative("FlightSeconds").floatValue = moments[i] == OpeningTextCues.Moment.ReferenceFlightTime ? 20f : 0f;
                    entry.FindPropertyRelative("Cue").objectReferenceValue = child.GetComponent<ScreenTextCue>();
                }
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            var points = new HashSet<Transform> { respawn.CurrentRespawnPoint };
            foreach (var end in Object.FindObjectsOfType<LevelEnd>(true))
                if (end.gameObject.scene == respawn.gameObject.scene)
                    points.Add(new SerializedObject(end).FindProperty("_destination").objectReferenceValue as Transform);
            foreach (var trigger in Object.FindObjectsOfType<RespawnPointTrigger>(true))
                if (trigger.gameObject.scene == respawn.gameObject.scene)
                    points.Add(new SerializedObject(trigger).FindProperty("_destination").objectReferenceValue as Transform);
            foreach (var point in points)
                if (point != null && point.GetComponent<RespawnHint>() == null) Undo.AddComponent<RespawnHint>(point.gameObject);
            EditorSceneManager.MarkSceneDirty(respawn.gameObject.scene);
            Selection.activeGameObject = presenter.gameObject;
        }

        [MenuItem("Perception/屏幕文字/添加区域提示")]
        public static void AddArea()
        {
            if (Application.isPlaying) return;
            var presenter = Object.FindObjectOfType<ScreenTextPresenter>(true);
            if (presenter == null) throw new InvalidOperationException("请先接入屏幕字幕。");
            var area = new GameObject("Screen Text Area", typeof(BoxCollider2D), typeof(ScreenTextCue), typeof(ScreenTextTrigger));
            Undo.RegisterCreatedObjectUndo(area, "添加区域提示");
            area.GetComponent<BoxCollider2D>().isTrigger = true;
            area.GetComponent<BoxCollider2D>().size = new Vector2(2, 2);
            Set(area.GetComponent<ScreenTextCue>(), "_presenter", presenter);
            Set(area.GetComponent<ScreenTextTrigger>(), "_cue", area.GetComponent<ScreenTextCue>());
            Selection.activeGameObject = area;
        }

        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
