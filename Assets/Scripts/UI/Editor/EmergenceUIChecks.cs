using System;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>隔离场景中检查接入边界，不把测试解锁、临时台词或开场跳过写回正式场景。</summary>
    public static class EmergenceUIChecks
    {
        private static double _started;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程检查。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            var data = new SerializedObject(flow);
            data.FindProperty("_skipOpening").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 90) throw new Exception("UI 检查超时。");
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                EditorApplication.update -= Tick;
                CheckAll();
                Debug.Log("EMERGENCE_UI_CHECKS_PASS");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
                Debug.LogException(exception);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static void CheckAll()
        {
            var player = Object.FindObjectOfType<PlayerController>();
            var senses = player.GetComponent<SenseController>();
            var interaction = player.GetComponent<InteractionController>();
            var hud = Object.FindObjectOfType<EmergenceHudView>();
            var menu = Object.FindObjectOfType<EmergencePauseMenu>();
            var dialogue = Object.FindObjectOfType<EmergenceDialogueView>();
            var presenter = Object.FindObjectOfType<ScreenTextPresenter>();
            var frame = Object.FindObjectOfType<EmergenceNarrationFrame>();
            var views = Object.FindObjectsOfType<SenseToggleButton>(true);
            // 交接可能刚发生在本帧 LevelFlow.LateUpdate，先同步 HUD 再发原生指针事件。
            hud.SendMessage("LateUpdate");
            Check(views.Length == 4 && Object.FindObjectsOfType<EventSystem>().Length == 1, "四感官与单一事件系统");
            Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == player.gameObject.scene.path), "重试主场景已进入构建列表");
            Check(Shader.Find("Perception/UI/Floral Flow") != null, "流光 Shader 存在");
            CheckMenuThemes(hud);
            for (int i = 0; i < views.Length; i++)
            {
                var first = (RectTransform)views[i].transform;
                for (int j = i + 1; j < views.Length; j++)
                {
                    var second = (RectTransform)views[j].transform;
                    float minimum = (first.rect.width + second.rect.width) * 0.5f + 12f;
                    Check(Vector2.Distance(first.anchoredPosition, second.anchoredPosition) >= minimum,
                        "感官圆形间距保留至少 12 像素空隙");
                }
            }
            foreach (var view in views)
            {
                var data = new SerializedObject(view);
                var kind = (SenseKind)data.FindProperty("_kind").intValue;
                var button = (Button)data.FindProperty("_button").objectReferenceValue;
                view.SendMessage("LateUpdate");
                Check(!button.gameObject.activeSelf, kind + " 未获得隐藏");
                button.onClick.Invoke();
                Check(!senses.IsUnlocked(kind), kind + " 不能绕过解锁");
                senses.Unlock(kind);
                Check(button.gameObject.activeSelf, kind + " 解锁显示");
                Check(button.transition == Selectable.Transition.SpriteSwap && button.onClick.GetPersistentEventCount() == 1,
                    kind + " 原生状态与单一接线");
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Check(button.image.overrideSprite == button.spriteState.highlightedSprite, kind + " 悬停图片");
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Check(button.image.overrideSprite == button.spriteState.pressedSprite, kind + " 按下图片");
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Check(senses.IsEnabled(kind), kind + " 点击开启");
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Check(button.image.overrideSprite == button.image.sprite, kind + " 离开恢复真实状态");
                Check(player.TryToggleSense(kind) && !senses.IsEnabled(kind), kind + " 共用玩家入口关闭");
                Check(button.GetComponent<EmergenceCircleRaycast>() != null, kind + " 圆形热区");
                Check(button.image.rectTransform.sizeDelta == Vector2.zero, kind + " 图案不外溢圆形热区");
                var key = button.transform.Find("Key");
                var badge = button.transform.Find("Key Badge");
                Check(key != null && badge != null && key.GetSiblingIndex() > badge.GetSiblingIndex(), kind + " 数字始终位于键位底牌上方");
            }
            senses.TrySetEnabled(SenseKind.Vision, true);
            senses.TrySetEnabled(SenseKind.Touch, true);
            SenseKind before = senses.Enabled;
            hud.ToggleCluster();
            Check(!hud.IsExpanded && senses.Enabled == before, "收起不改变感官状态");
            hud.ToggleCluster();
            Canvas.ForceUpdateCanvases();
            var circle = views[0].GetComponentInChildren<EmergenceCircleRaycast>(true);
            var rect = circle.transform as RectTransform;
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            Vector2 corner = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.max - Vector2.one));
            Check(circle.IsRaycastLocationValid(center, null) && !circle.IsRaycastLocationValid(corner, null), "圆心可点而四角穿透");
            hud.SendMessage("LateUpdate");
            Capture("01_Game", presenter);

            bool audioBefore = AudioListener.pause;
            menu.Open();
            Check(menu.IsOpen && Time.timeScale == 0f && AudioListener.pause, "暂停获得时间与音频所有权");
            foreach (var view in views) view.SendMessage("LateUpdate");
            Check(!player.TryToggleSense(SenseKind.Vision) && senses.Enabled == before, "暂停拒绝切换且保留状态");
            hud.SendMessage("LateUpdate");
            Capture("02_Pause", presenter);
            foreach (var button in hud.GetComponentsInChildren<Button>(true))
                if (button.name == "Resume" || button.name == "Retry" || button.name == "Return Title") CheckMenuPointerStates(button);
            var retryButton = hud.GetComponentsInChildren<Button>(true).First(b => b.name == "Retry");
            var hover = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(retryButton.gameObject, hover, ExecuteEvents.pointerEnterHandler);
            Capture("02b_PauseHover", presenter);
            ExecuteEvents.Execute(retryButton.gameObject, hover, ExecuteEvents.pointerExitHandler);
            menu.Resume();
            Check(!menu.IsOpen && Time.timeScale == 1f && AudioListener.pause == audioBefore && senses.Enabled == before,
                "继续恢复自己的暂停并保留感官");
            Time.timeScale = 0f;
            menu.Open();
            Check(!menu.IsOpen, "外部暂停不能被菜单接管");
            Time.timeScale = 1f;
            player.enabled = false;
            menu.Open();
            Check(!menu.IsOpen && !player.TryToggleSense(SenseKind.Vision), "开场或重生不可控时拒绝菜单和感官");
            player.enabled = true;

            var npcObject = new GameObject("UI Check NPC", typeof(BoxCollider2D), typeof(SingingNpc));
            npcObject.transform.position = player.transform.position;
            var npc = npcObject.GetComponent<SingingNpc>();
            var npcData = new SerializedObject(npc);
            npcData.FindProperty("_displayName").stringValue = "歌者";
            var lines = npcData.FindProperty("_dialogue");
            lines.arraySize = 2;
            string longLine = string.Concat(Enumerable.Repeat("闭上眼睛，也可以循着歌声找到我。留意机关和门传来的声音。", 8));
            lines.GetArrayElementAtIndex(0).stringValue = longLine;
            lines.GetArrayElementAtIndex(1).stringValue = "留意机关和门传来的声音。";
            npcData.ApplyModifiedPropertiesWithoutUndo();
            Physics2D.SyncTransforms();
            senses.TrySetEnabled(SenseKind.Hearing, false);
            player.TryInteract();
            Check(!interaction.IsTalking, "关闭听觉不能用屏幕按键进入 NPC 对话");
            senses.TrySetEnabled(SenseKind.Hearing, true);
            player.TryInteract();
            Check(interaction.IsTalking && interaction.CurrentLine == longLine && Time.timeScale == 1f, "原听觉/距离入口与完整台词");
            dialogue.SendMessage("LateUpdate");
            hud.SendMessage("LateUpdate");
            Check(!hud.IsExpanded, "NPC 自动收起感官");
            var dialogueData = new SerializedObject(dialogue);
            var body = (TMP_Text)dialogueData.FindProperty("_body").objectReferenceValue;
            var scroll = (ScrollRect)dialogueData.FindProperty("_scroll").objectReferenceValue;
            Canvas.ForceUpdateCanvases();
            Check(body.text == longLine && scroll.content.rect.height > scroll.viewport.rect.height && scroll.vertical, "长台词完整保留并能纵向滚动");
            Capture("03_NPC", presenter);
            player.TryInteract();
            Check(interaction.IsTalking && interaction.CurrentLine == lines.GetArrayElementAtIndex(1).stringValue, "继续读取原下一句");
            player.TryInteract();
            Check(!interaction.IsTalking && Time.timeScale == 1f, "原对话完成与世界时间保留");
            hud.SendMessage("LateUpdate");
            dialogue.SendMessage("LateUpdate");
            Check(!hud.IsExpanded && senses.IsEnabled(SenseKind.Hearing), "对话完成不改感官且保持收起");
            Object.Destroy(npcObject);

            presenter.Show("没有声音，没有方向，仿佛宇宙初开之前的混沌。", 1);
            var label = (TMP_Text)new SerializedObject(presenter).FindProperty("_label").objectReferenceValue;
            label.maxVisibleCharacters = int.MaxValue;
            frame.SendMessage("LateUpdate");
            Check(presenter.IsShowing && Time.timeScale == 1f && player.CanToggleSenses && !label.raycastTarget,
                "普通淡金字幕沿用原播放且不暂停/不抢输入");
            CheckPlainNarrationStyle(label, frame);
            Capture("04_Narration", presenter);
            CheckDeathNarration(presenter, frame, player, senses);
            menu.Open();
            var title = (GameObject)new SerializedObject(menu).FindProperty("_titlePanel").objectReferenceValue;
            // 标题卡仅临时显示以验收现成按钮外观，不把视觉模板当成已实现的标题流程。
            title.SetActive(true);
            CheckMenuPointerStates(title.GetComponentsInChildren<Button>(true).First(b => b.name == "Start"));
            title.SetActive(false);
            int sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            foreach (Action request in new Action[] { menu.Retry, menu.ReturnToTitle, menu.StartGame })
            {
                request();
                Check(UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle == sceneHandle &&
                    !title.activeSelf && menu.IsOpen && Time.timeScale == 0f && AudioListener.pause,
                    request.Method.Name + " 未绑定时不改场景、不打开伪标题、不擅自解除暂停");
            }
            menu.Resume();
            presenter.Clear();
        }

        private static void CheckDeathNarration(ScreenTextPresenter presenter, EmergenceNarrationFrame frame,
            PlayerController player, SenseController senses)
        {
            var label = (TMP_Text)new SerializedObject(presenter).FindProperty("_label").objectReferenceValue;
            var border = (CanvasGroup)new SerializedObject(frame).FindProperty("_frame").objectReferenceValue;
            var rect = label.rectTransform;
            Vector2 anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, pivot = rect.pivot;
            Vector2 position = rect.anchoredPosition, size = rect.sizeDelta;
            Color color = label.color;
            TextAlignmentOptions alignment = label.alignment;
            Action checkNormalStyle = () =>
            {
                Check(rect.anchorMin == anchorMin && rect.anchorMax == anchorMax &&
                    rect.pivot == pivot && rect.anchoredPosition == position && rect.sizeDelta == size &&
                    label.alignment == alignment && SameRgb(label.color, color), "恢复普通字幕原布局与颜色");
                CheckPlainNarrationStyle(label, frame);
            };

            float previousScale = Time.timeScale;
            bool previousAudioPause = AudioListener.pause;
            SenseKind previousSenses = senses.Enabled;
            // 临时测试文案不保存到场景，不触发伤害、死亡或重生，只验证原 priority 100 的呈现。
            Check(presenter.Show("这里并非终点。", 100), "死亡提示沿用原优先级入口");
            label.alpha = 0.42f;
            frame.SendMessage("LateUpdate");
            Check(presenter.CurrentPriority == 100 && IsBorderHidden(border) &&
                SameRgb(label.color, new Color(0.86f, 0.82f, 0.61f)) && Mathf.Approximately(label.alpha, 0.42f),
                "死亡提示无花框、淡金且保留播放器的淡出透明度");
            Check(rect.anchorMin == Vector2.one * 0.5f && rect.anchorMax == Vector2.one * 0.5f &&
                rect.pivot == Vector2.one * 0.5f && rect.anchoredPosition == Vector2.zero &&
                rect.sizeDelta == new Vector2(1300f, 240f) && label.alignment == TextAlignmentOptions.Midline,
                "死亡提示使用 1300×240 的正中居中版式");
            Check(Time.timeScale == previousScale && AudioListener.pause == previousAudioPause &&
                player.CanToggleSenses && !label.raycastTarget && (border == null || (!border.blocksRaycasts && !border.interactable)),
                "死亡提示样式不暂停、不遮挡点击、不接管玩家输入");
            Check(player.TryToggleSense(SenseKind.Vision) && player.TryToggleSense(SenseKind.Vision) &&
                senses.Enabled == previousSenses, "死亡提示期间原感官输入仍可用且测试后恢复状态");
            label.alpha = 1f;
            label.maxVisibleCharacters = int.MaxValue;
            Capture("05_DeathHint", presenter);

            label.alpha = 0.37f;
            frame.enabled = false;
            checkNormalStyle();
            Check(IsBorderHidden(border) && Mathf.Approximately(label.alpha, 0.37f) && presenter.CurrentPriority == 100,
                "样式组件停用会恢复布局且不改变字幕播放或透明度");
            frame.enabled = true;
            frame.SendMessage("LateUpdate");
            Check(IsBorderHidden(border) && SameRgb(label.color, new Color(0.86f, 0.82f, 0.61f)),
                "样式组件重新启用后按现有死亡提示恢复无框样式");
            presenter.Clear();
            Check(presenter.Show("没有声音，没有方向，仿佛宇宙初开之前的混沌。"), "死亡提示结束后普通旁白可播放");
            frame.SendMessage("LateUpdate");
            checkNormalStyle();
            Check(presenter.CurrentPriority == 0 && IsBorderHidden(border) && Mathf.Approximately(label.alpha, 1f),
                "后续普通字幕仍为淡金无框，透明度继续由原播放器控制");
            label.maxVisibleCharacters = int.MaxValue;
            Capture("06_NarrationRestored", presenter);
        }

        private static bool SameRgb(Color first, Color second) =>
            Mathf.Approximately(first.r, second.r) && Mathf.Approximately(first.g, second.g) && Mathf.Approximately(first.b, second.b);

        private static bool IsBorderHidden(CanvasGroup border) => border == null || Mathf.Approximately(border.alpha, 0f);

        private static void CheckPlainNarrationStyle(TMP_Text label, EmergenceNarrationFrame frame)
        {
            var rect = label.rectTransform;
            var border = (CanvasGroup)new SerializedObject(frame).FindProperty("_frame").objectReferenceValue;
            Check(rect.anchorMin == new Vector2(0.5f, 0.62f) && rect.anchorMax == new Vector2(0.5f, 0.62f) &&
                rect.pivot == Vector2.one * 0.5f && rect.anchoredPosition == Vector2.zero &&
                rect.sizeDelta == new Vector2(1300f, 240f) && label.alignment == TextAlignmentOptions.Center &&
                Mathf.Approximately(label.fontSize, 30f), "普通字幕恢复原居中偏上版式与字号");
            Check(SameRgb(label.color, new Color(0.86f, 0.82f, 0.61f)) && IsBorderHidden(border) &&
                !label.raycastTarget && (border == null || (!border.blocksRaycasts && !border.interactable)),
                "普通字幕淡金、无框且不遮挡操作");
        }

        private static void CheckMenuThemes(EmergenceHudView hud)
        {
            foreach (string name in new[] { "Resume", "Start", "Retry", "Return Title" })
            {
                var button = hud.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
                bool primary = name == "Resume" || name == "Start";
                string normal = primary ? "Button_Highlighted" : "Button_Normal";
                string pressed = primary ? "Button_Highlighted" : "Button_Pressed";
                var label = button.transform.Find("Label").GetComponent<Image>();
                string labelName = "Label_" + name.Replace(" ", string.Empty);
                Check(label != null && label.sprite != null && label.sprite.name == labelName,
                    name + " 使用原独立艺术字");
                Check(button.image.sprite != null && button.image.sprite.name == normal &&
                    button.spriteState.highlightedSprite.name == normal && button.spriteState.pressedSprite.name == pressed &&
                    button.spriteState.selectedSprite.name == normal, name + " 普通/悬停/按下/选中底色与艺术字成对");
            }
        }

        private static void CheckMenuPointerStates(Button button)
        {
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            Color normal = button.image.color;
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Check(button.image.overrideSprite == button.spriteState.highlightedSprite, button.name + " 实际悬停底板");
            if (button.name == "Retry" || button.name == "Return Title")
                Check(button.image.color.r > normal.r && button.image.color.r <= 1f, button.name + " 悬停在UI颜色有效范围内增亮");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            Check(button.image.overrideSprite == button.spriteState.pressedSprite, button.name + " 实际按下底板");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Check(button.image.color == normal, button.name + " 退出恢复底板亮度");
        }

        private static void Capture(string name, ScreenTextPresenter presenter)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            Directory.CreateDirectory("ValidationPreview");
            var camera = new GameObject("UI Validation Camera", typeof(Camera)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.28f, 0.30f, 0.33f);
            camera.orthographic = true;
            camera.transform.position = new Vector3(10000, 10000, -10);
            var target = new RenderTexture(1920, 1080, 24);
            camera.targetTexture = target;
            var canvases = new[] { Object.FindObjectOfType<EmergenceHudView>().GetComponent<Canvas>(), presenter.GetComponent<Canvas>() };
            int uiLayers = 0;
            foreach (var canvas in canvases)
                foreach (var child in canvas.GetComponentsInChildren<Transform>(true)) uiLayers |= 1 << child.gameObject.layer;
            camera.cullingMask = uiLayers;
            foreach (var canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            pixels.Apply();
            File.WriteAllBytes("ValidationPreview/" + name + ".png", pixels.EncodeToPNG());
            RenderTexture.active = previous;
            camera.targetTexture = null;
            foreach (var canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
            }
            target.Release();
            Object.Destroy(target);
            Object.Destroy(pixels);
            Object.Destroy(camera.gameObject);
        }

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new Exception("UI 接入检查失败：" + label);
            Debug.Log("EMERGENCE_UI_PASS: " + label);
        }
    }
}
