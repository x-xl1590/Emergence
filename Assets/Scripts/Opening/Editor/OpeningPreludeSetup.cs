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
