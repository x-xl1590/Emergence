using System;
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
    public static class OpeningPreludeSetup
    {
        [MenuItem("Perception/屏幕文字/接入开场前置文字")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            var opening = Object.FindObjectOfType<OpeningSequenceController>(true);
            var source = Object.FindObjectOfType<ScreenTextPresenter>(true);
            if (flow == null || opening == null || source == null) throw new Exception("请在游戏场景接入，需要原字幕与开场组件。");
            if (Object.FindObjectOfType<OpeningPrelude>(true) != null) throw new Exception("已经接入，请直接在 Inspector 调整。");
            if (!EditorSceneManager.SaveOpenScenes()) return;
            var sourceLabel = (TMP_Text)new SerializedObject(source).FindProperty("_label").objectReferenceValue;
            var root = new GameObject("Opening Prelude", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(OpeningPrelude));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 200;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var curtain = new GameObject("Blackout", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            curtain.transform.SetParent(root.transform, false);
            var rect = (RectTransform)curtain.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            curtain.GetComponent<Image>().color = Color.black; curtain.GetComponent<Image>().raycastTarget = false;
            var group = curtain.GetComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
            var diagnostics = Label(sourceLabel, curtain.transform, "Diagnostics", new Vector2(0.12f, 0.55f), new Vector2(1450, 500));
            diagnostics.rectTransform.pivot = new Vector2(0, 0.5f); diagnostics.alignment = TextAlignmentOptions.TopLeft;
            var narration = Label(sourceLabel, curtain.transform, "Narration", new Vector2(0.5f, 0.5f), new Vector2(1600, 220));
            narration.alignment = TextAlignmentOptions.Center;
            var hint = Label(sourceLabel, root.transform, "Movement Hint", new Vector2(0.5f, 0.08f), new Vector2(800, 100));
            hint.alignment = TextAlignmentOptions.Center; hint.text = "按 W"; hint.gameObject.SetActive(false);
            var prelude = root.GetComponent<OpeningPrelude>();
            Set(prelude, "_opening", opening); Set(prelude, "_blackout", group); Set(prelude, "_movementHint", hint);
            Set(prelude, "_diagnosticsPresenter", Presenter(source, diagnostics));
            Set(prelude, "_narrationPresenter", Presenter(source, narration));
            Set(flow, "_prelude", prelude);
            ConfigureHints(prelude);
            curtain.SetActive(false); // 编辑态不遮住 Game 预览，运行时由流程决定是否打开。
            EditorSceneManager.MarkSceneDirty(flow.gameObject.scene); EditorSceneManager.SaveScene(flow.gameObject.scene);
            Selection.activeGameObject = root;
            Debug.Log("OPENING_PRELUDE_SETUP_PASS：已复用原字体、颜色与打字机速度，接入黑场前置字幕及 W 提示。");
        }
        private static TMP_Text Label(TMP_Text source, Transform parent, string name, Vector2 anchor, Vector2 size)
        {
            var label = Object.Instantiate(source, parent); label.name = name;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f); label.rectTransform.anchoredPosition = Vector2.zero; label.rectTransform.sizeDelta = size;
            label.text = ""; label.alpha = 1; label.maxVisibleCharacters = int.MaxValue; label.raycastTarget = false;
            return label;
        }

        public static void ConfigureHints(OpeningPrelude prelude)
        {
            var scene = prelude.gameObject.scene;
            var roots = scene.GetRootGameObjects();
            var cues = System.Linq.Enumerable.Single(System.Linq.Enumerable.SelectMany(roots, g => g.GetComponentsInChildren<OpeningTextCues>(true)));
            var player = System.Linq.Enumerable.Single(System.Linq.Enumerable.SelectMany(roots, g => g.GetComponentsInChildren<Perception.Player.PlayerController>(true)));
            var source = cues.GetComponent<ScreenTextPresenter>();
            var data = new SerializedObject(prelude);
            var hint = (TMP_Text)data.FindProperty("_movementHint").objectReferenceValue;
            var diagnostics = (ScreenTextPresenter)data.FindProperty("_diagnosticsPresenter").objectReferenceValue;
            var diagnosticLabel = (TMP_Text)new SerializedObject(diagnostics).FindProperty("_label").objectReferenceValue;
            var sourceLabel = (TMP_Text)new SerializedObject(source).FindProperty("_label").objectReferenceValue;
            data.FindProperty("_screenText").objectReferenceValue = source;
            data.FindProperty("_player").objectReferenceValue = player;
            data.FindProperty("_senses").objectReferenceValue = player.GetComponent<Perception.Senses.SenseController>();
            data.FindProperty("_unlockFlow").objectReferenceValue = player.GetComponent<SenseUnlockFlow>();
            data.FindProperty("_revealSeconds").floatValue = 3f;
            data.FindProperty("_hintDelay").floatValue = 2f;
            data.ApplyModifiedProperties();
            // 独立材质只收细这两处笔画，不修改共享字库及其他 UI。
            const string materialPath = "Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-OpeningThin.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(diagnosticLabel.fontSharedMaterial) { name = "OpeningThin" };
                material.SetFloat("_FaceDilate", -0.12f);
                material.SetFloat("_OutlineWidth", 0f);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            Undo.RecordObjects(new Object[] { diagnosticLabel, diagnosticLabel.rectTransform, hint, hint.rectTransform }, "调整开场文字与操作提示");
            diagnosticLabel.fontSharedMaterial = material;
            diagnosticLabel.fontStyle = FontStyles.Normal;
            diagnosticLabel.rectTransform.anchorMin = diagnosticLabel.rectTransform.anchorMax = new Vector2(.07f, .60f);
            hint.fontSharedMaterial = material;
            hint.fontStyle = FontStyles.Normal;
            hint.fontSize = sourceLabel.fontSize * .75f;
            hint.enableAutoSizing = false;
            hint.alignment = TextAlignmentOptions.Center;
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(.5f, 0f);
            hint.rectTransform.pivot = new Vector2(.5f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            hint.rectTransform.sizeDelta = new Vector2(240f, hint.fontSize + 20f);
            foreach (string name in new[] { "Top Line", "Bottom Line" })
            {
                var existing = hint.transform.Find(name);
                var line = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
                if (existing == null) { Undo.RegisterCreatedObjectUndo(line, "添加提示细线"); line.transform.SetParent(hint.transform, false); }
                var rect = (RectTransform)line.transform;
                float y = name == "Top Line" ? 1f : 0f;
                rect.anchorMin = new Vector2(0f, y); rect.anchorMax = new Vector2(1f, y);
                rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0f, 1f);
                var image = line.GetComponent<Image>(); image.color = new Color(hint.color.r, hint.color.g, hint.color.b, .55f); image.raycastTarget = false;
            }
            hint.gameObject.SetActive(false);
            EditorUtility.SetDirty(diagnosticLabel); EditorUtility.SetDirty(hint);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
        }
        private static ScreenTextPresenter Presenter(ScreenTextPresenter source, TMP_Text label)
        {
            var presenter = label.gameObject.AddComponent<ScreenTextPresenter>();
            EditorUtility.CopySerialized(source, presenter); Set(presenter, "_label", label); return presenter;
        }
        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target); data.FindProperty(name).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
