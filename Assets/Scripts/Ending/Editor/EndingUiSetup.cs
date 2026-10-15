using System;
using System.IO;
using System.Linq;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.Ending.Editor
{
    /// <summary>仅编辑器使用：原位整理结局 UI，保留原按钮与流程引用。</summary>
    public static class EndingUiSetup
    {
        [MenuItem("Perception/结局/简化为黑底弹幕界面")]
        public static void Simplify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetSceneByPath(EndingSceneSetup.ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                scene = EditorSceneManager.OpenScene(EndingSceneSetup.ScenePath, OpenSceneMode.Additive);
            Directory.CreateDirectory("Logs/Ending");
            if (!EditorSceneManager.SaveScene(scene, "Logs/Ending/before-minimal-ui.unity", true))
                throw new InvalidOperationException("无法备份结局场景。");
            var view = All<EndingView>(scene).Single();
            foreach (string field in new[] { "_pause", "_resume", "_retry" })
                Read<Button>(view, field).gameObject.SetActive(false);
            Read<TMP_Text>(view, "_hud").gameObject.SetActive(false);
            Read<CanvasGroup>(view, "_curtain").alpha = 0f;
            Read<CanvasGroup>(view, "_curtain").GetComponent<Image>().color = Color.black;
            var battle = All<EndingBattle>(scene).Single();
            var data = new SerializedObject(battle);
            data.FindProperty("_openingBackground").objectReferenceValue = null;
            var lines = data.FindProperty("_worldLines");
            for (int i = 0; i < lines.arraySize; i++)
                if (lines.GetArrayElementAtIndex(i).objectReferenceValue is Renderer line) line.enabled = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            Read<Camera>(battle, "_camera").backgroundColor = Color.black;
            Read<Camera>(battle, "_camera").clearFlags = CameraClearFlags.SolidColor;
            view.HideMenu();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("简化场景保存失败。");
        }

        public static void SimplifyAndCheck()
        {
            Simplify();
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(EndingSceneSetup.ScenePath));
            EndingChecks.Run();
        }

        private static readonly Color Gold = new Color(.86f, .82f, .61f, 1f);
        private static T Read<T>(Object obj, string field) where T : Object =>
            new SerializedObject(obj).FindProperty(field).objectReferenceValue as T;
        private static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        public static void UpgradeAndPreview()
        {
            Upgrade();
            var scene = SceneManager.GetSceneByPath(EndingSceneSetup.ScenePath);
            var original = All<EndingView>(scene).Single();
            var preview = EditorSceneManager.NewPreviewScene();
            var root = Object.Instantiate(original.gameObject);
            SceneManager.MoveGameObjectToScene(root, preview);
            var cameraObject = new GameObject("UI Preview Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, preview);
            var camera = cameraObject.GetComponent<Camera>(); camera.scene = preview;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.transform.position = new Vector3(0, 0, -10);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 1;
            var view = root.GetComponent<EndingView>();
            // 编辑态预览复现 Awake 隐藏媒体层和非战斗 HUD 的结果，不启动战斗或写存档。
            Read<RawImage>(view, "_videoImage").gameObject.SetActive(false);
            Read<Button>(view, "_pause").gameObject.SetActive(false);
            Read<TMP_Text>(view, "_hud").gameObject.SetActive(false);
            var texture = new RenderTexture(1920, 1080, 24); texture.Create(); camera.targetTexture = texture;
            try
            {
                view.ShowSenses(Perception.Senses.SenseKind.Vision | Perception.Senses.SenseKind.Hearing |
                    Perception.Senses.SenseKind.Touch | Perception.Senses.SenseKind.Smell);
                Capture(camera, texture, "ui-senses");
                var sensePanel = Read<GameObject>(view, "_sensePanel");
                if (!sensePanel.activeSelf || sensePanel.GetComponentsInChildren<Button>().Length != 4)
                    throw new InvalidOperationException("四宫格显示失败。");
                view.ShowSenses(Perception.Senses.SenseKind.Vision | Perception.Senses.SenseKind.Smell);
                if (sensePanel.GetComponentsInChildren<Button>().Length != 2)
                    throw new InvalidOperationException("已放弃感官未隐藏。");
                view.ShowResult(EndingBattle.Outcome.True);
                if (sensePanel.activeSelf) throw new InvalidOperationException("暂停面板残留感官选择。");
                view.ShowResult(EndingBattle.Outcome.True); Capture(camera, texture, "ui-result");
                view.HideMenu();
                if (Read<GameObject>(view, "_menu").activeSelf) throw new InvalidOperationException("菜单未关闭。");
                File.AppendAllText("Logs/Ending/ui-upgrade.txt", "UI_STATE_PASS：暂停、四感官、部分感官、结局、隐藏切换通过。\n");
            }
            finally
            {
                camera.targetTexture = null; texture.Release(); Object.DestroyImmediate(texture);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void Capture(Camera camera, RenderTexture target, string name)
        {
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
                File.WriteAllBytes("Logs/Ending/" + name + ".png", image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; Object.DestroyImmediate(image); }
        }

        [MenuItem("Perception/结局/整理黑金界面与感官四宫格")]
        public static void Upgrade()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出运行模式。");
            var originalActive = SceneManager.GetActiveScene();
            var game = SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity");
            bool openedGame = !game.IsValid() || !game.isLoaded;
            if (openedGame) game = EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity", OpenSceneMode.Additive);
            var ending = SceneManager.GetSceneByPath(EndingSceneSetup.ScenePath);
            if (!ending.IsValid() || !ending.isLoaded) ending = EditorSceneManager.OpenScene(EndingSceneSetup.ScenePath, OpenSceneMode.Additive);
            Directory.CreateDirectory("Logs/Ending");
            // 保留内存里尚未保存的调整，不重新载入或替换整个场景。
            if (!EditorSceneManager.SaveScene(ending, "Logs/Ending/before-ui-upgrade.unity", true))
                throw new InvalidOperationException("无法备份结局场景。");
            SceneManager.SetActiveScene(ending);
            var view = All<EndingView>(ending).Single();
            var pauseSource = All<PauseMenuController>(game).Single();
            var sourcePanel = Read<GameObject>(pauseSource, "_panelRoot");
            var sourceTexts = sourcePanel.GetComponentsInChildren<TMP_Text>(true);
            var headingSource = sourceTexts.OrderByDescending(t => t.fontSize).First();
            var buttonSource = sourcePanel.GetComponentsInChildren<Button>(true)
                .Select(b => b.GetComponentInChildren<TMP_Text>(true)).First(t => t != null);
            var narrationSource = Read<TMP_Text>(Read<ScreenTextPresenter>(All<DeathTextRelay>(game).First(), "_presenter"), "_label");
            foreach (var label in view.GetComponentsInChildren<TMP_Text>(true)) Style(label, buttonSource);
            Style(Read<TMP_Text>(view, "_heading"), headingSource);
            Style(Read<TMP_Text>(view, "_description"), buttonSource);
            Style(Read<TMP_Text>(view, "_hud"), buttonSource);
            Style(Read<TMP_Text>(Read<ScreenTextPresenter>(view, "_text"), "_label"), narrationSource);
            var sourceCanvas = pauseSource.GetComponentInParent<Canvas>();
            if (sourceCanvas != null && sourceCanvas.TryGetComponent<CanvasScaler>(out var sourceScaler))
                EditorUtility.CopySerialized(sourceScaler, view.GetComponent<CanvasScaler>());

            var menu = (RectTransform)Read<GameObject>(view, "_menu").transform;
            menu.name = "MenuOverlay 菜单遮罩";
            menu.GetComponent<Image>().color = new Color(0, 0, 0, .94f);
            var header = Panel(menu, "HeaderPanel 标题与说明", new Vector2(0, 250), new Vector2(1360, 220));
            Move(Read<TMP_Text>(view, "_heading").rectTransform, header, new Vector2(0, 70), new Vector2(1300, 100));
            Move(Read<TMP_Text>(view, "_description").rectTransform, header, new Vector2(0, -45), new Vector2(1300, 140));
            var death = Panel(menu, "DeathPanel 继续或放弃", new Vector2(0, -35), new Vector2(560, 200));
            var pause = Panel(menu, "PausePanel 暂停操作", new Vector2(0, -35), new Vector2(560, 200));
            var senses = Panel(menu, "SensePanel 感官四宫格", new Vector2(0, -50), new Vector2(500, 400));
            var confirm = Panel(menu, "ConfirmPanel 放弃确认", new Vector2(0, -35), new Vector2(560, 120));
            var footer = Panel(menu, "NavigationPanel 返回与标题", new Vector2(0, -350), new Vector2(560, 80));
            Place(view, "_continue", death, 45); Place(view, "_abandon", death, -45);
            Place(view, "_resume", pause, 45); Place(view, "_retry", pause, -45);
            Place(view, "_confirm", confirm, 0); Place(view, "_back", footer, 0); Place(view, "_title", footer, 0);
            var data = new SerializedObject(view);
            var buttons = data.FindProperty("_senseButtons");
            string[] names = { "vision", "hearing", "touch", "smell" };
            for (int i = 0; i < 4; i++)
            {
                var button = (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                // 固定锚点保留空槽；隐藏已放弃感官时，其他按钮不会重新排位。
                Move((RectTransform)button.transform, senses, new Vector2(i % 2 == 0 ? -125 : 125, i < 2 ? 100 : -100), new Vector2(140, 140));
                button.name = "Sense " + names[i];
                button.image.sprite = Sprite(names[i], "on"); button.image.color = Color.white;
                button.image.preserveAspect = true; button.image.type = Image.Type.Simple;
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { highlightedSprite = Sprite(names[i], "focused"), selectedSprite = Sprite(names[i], "focused"), pressedSprite = Sprite(names[i], "pressed") };
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.text = data.FindProperty("_senseNames").GetArrayElementAtIndex(i).stringValue;
                Move(label.rectTransform, button.transform, new Vector2(0, -88), new Vector2(220, 44));
            }
            var panels = data.FindProperty("_actionPanels"); panels.arraySize = 4;
            var roots = new[] { death, pause, senses, confirm };
            for (int i = 0; i < roots.Length; i++) panels.GetArrayElementAtIndex(i).objectReferenceValue = roots[i].gameObject;
            data.FindProperty("_sensePanel").objectReferenceValue = senses.gameObject;
            data.ApplyModifiedPropertiesWithoutUndo();
            var old = menu.Find("Buttons 原生UGUI");
            if (old != null && old.childCount == 0) Object.DestroyImmediate(old.gameObject);
            CopyPause(Read<Button>(pauseSource, "_pauseButton"), Read<Button>(view, "_pause"));
            // 编辑态保留完整结构但不遮挡画面，运行时由 EndingView 切换。
            foreach (var panel in roots) panel.gameObject.SetActive(false);
            menu.gameObject.SetActive(false);
            Validate(view);
            EditorSceneManager.MarkSceneDirty(ending);
            if (!EditorSceneManager.SaveScene(ending)) throw new InvalidOperationException("结局场景保存失败。");
            File.WriteAllText("Logs/Ending/ui-upgrade.txt", $"ENDING_UI_PASS\n标题 {headingSource.fontSize}，按钮 {buttonSource.fontSize}，字幕 {narrationSource.fontSize}\n字体 {AssetDatabase.GetAssetPath(buttonSource.font)}\n四宫格引用、黑金按钮和分区验证通过。\n");
            if (openedGame) EditorSceneManager.CloseScene(game, true);
            if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
            Debug.Log("ENDING_UI_PASS：已整理结局界面，未保存或修改 GameScenes。");
        }

        private static void Style(TMP_Text target, TMP_Text source)
        {
            target.font = source.font; target.fontSharedMaterial = source.fontSharedMaterial;
            target.fontSize = source.fontSize; target.fontStyle = source.fontStyle;
            target.enableAutoSizing = false; target.color = source.color;
            target.raycastTarget = false;
        }
        private static Sprite Sprite(string sense, string state) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/ui_symbol/states/{sense}_{state}.png");
        private static RectTransform Panel(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var found = parent.Find(name) as RectTransform;
            var rect = found != null ? found : new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            Move(rect, parent, position, size); return rect;
        }
        private static void Move(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
            rect.anchoredPosition = position; rect.sizeDelta = size;
        }
        private static void Place(EndingView view, string field, RectTransform parent, float y)
        {
            var button = Read<Button>(view, field);
            Move((RectTransform)button.transform, parent, new Vector2(0, y), new Vector2(520, 64));
            var background = button.GetComponent<Image>();
            background.sprite = null; background.color = Color.black;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(.65f, .65f, .65f); button.colors = colors;
            // 四条独立细线不扩大点击区域，文字和描边均不拦截按钮事件。
            Border(button.transform, "Top", new Vector2(.5f, 1), new Vector2(0, -1), new Vector2(520, 1));
            Border(button.transform, "Bottom", new Vector2(.5f, 0), new Vector2(0, 1), new Vector2(520, 1));
            Border(button.transform, "Left", new Vector2(0, .5f), new Vector2(1, 0), new Vector2(1, 64));
            Border(button.transform, "Right", new Vector2(1, .5f), new Vector2(-1, 0), new Vector2(1, 64));
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.color = Gold; button.targetGraphic = label;
            label.text = new SerializedObject(view).FindProperty(field + "Label").stringValue;
        }
        private static void Border(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = Panel(parent, "Gold Line " + name, position, size);
            rect.anchorMin = rect.anchorMax = anchor;
            var image = rect.GetComponent<Image>(); if (image == null) image = rect.gameObject.AddComponent<Image>();
            image.color = Gold; image.raycastTarget = false;
        }
        private static void CopyPause(Button source, Button target)
        {
            EditorUtility.CopySerialized(source.image, target.image);
            target.transition = source.transition; target.colors = source.colors; target.spriteState = source.spriteState;
            var from = (RectTransform)source.transform; var to = (RectTransform)target.transform;
            to.anchorMin = from.anchorMin; to.anchorMax = from.anchorMax; to.pivot = from.pivot;
            to.anchoredPosition = from.anchoredPosition; to.sizeDelta = from.sizeDelta;
            to.localScale = from.localScale;
            var label = target.GetComponentInChildren<TMP_Text>(true); if (label != null) label.gameObject.SetActive(false);
        }
        private static void Validate(EndingView view)
        {
            var data = new SerializedObject(view);
            for (int i = 0; i < 4; i++)
            {
                var button = (Button)data.FindProperty("_senseButtons").GetArrayElementAtIndex(i).objectReferenceValue;
                if (button.image.sprite == null || button.spriteState.pressedSprite == null || button.spriteState.highlightedSprite == null)
                    throw new InvalidOperationException("感官图片引用缺失：" + button.name);
            }
            if (Read<Button>(view, "_pause").image.sprite == null) throw new InvalidOperationException("暂停图标为空。");
        }
    }
}
