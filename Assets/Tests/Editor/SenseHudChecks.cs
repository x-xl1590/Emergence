using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class SenseHudChecks
    {
        private static double _started;
        public static void BuildAndRunBatch()
        {
            SenseHudSetup.BuildBatch();
            RunBatch();
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            var data = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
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
                if (!EditorApplication.isPlaying || Object.FindObjectOfType<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing) return;
                var player = Object.FindObjectOfType<PlayerController>();
                var senses = player.GetComponent<SenseController>();
                var views = Object.FindObjectsOfType<SenseToggleButton>();
                Check(views.Length == 4, "四感官槽位存在");
                Check(Object.FindObjectsOfType<EventSystem>().Length == 1, "单一 EventSystem");
                foreach (var view in views)
                {
                    var data = new SerializedObject(view);
                    var kind = (SenseKind)data.FindProperty("_kind").intValue;
                    var button = (Button)data.FindProperty("_button").objectReferenceValue;
                    var off = (Sprite)data.FindProperty("_offSprite").objectReferenceValue;
                    var on = (Sprite)data.FindProperty("_onSprite").objectReferenceValue;
                    view.SendMessage("LateUpdate");
                    Check(!button.gameObject.activeSelf, kind + " 未解锁隐藏");
                    button.onClick.Invoke();
                    Check(!senses.IsUnlocked(kind), "点击不能绕过解锁");
                    senses.Unlock(kind);
                    Check(button.gameObject.activeSelf && button.image.sprite == off, "解锁后显示关闭图片");
                    Check(button.transition == Selectable.Transition.SpriteSwap && button.onClick.GetPersistentEventCount() == 1,
                        "原生 Sprite Swap 和单一持久点击事件");
                    var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    Check(button.image.overrideSprite == button.spriteState.highlightedSprite, "原生悬停图片");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                    Check(button.image.overrideSprite == button.spriteState.pressedSprite, "原生按下图片");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    Check(senses.IsEnabled(kind) && button.image.sprite == on, "点击复用感官开关并同步开启图片");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    Check(button.image.overrideSprite == on, "鼠标离开恢复真实开启状态");
                    player.TryToggleSense(kind);
                    Check(!senses.IsEnabled(kind) && button.image.sprite == off, "共用入口切换后 UI 即时同步");
                    Time.timeScale = 0;
                    view.SendMessage("LateUpdate");
                    Check(button.gameObject.activeSelf && !button.interactable, "暂停时保持可见并禁止操作");
                    button.onClick.Invoke();
                    Check(!senses.IsEnabled(kind), "暂停期间点击无效");
                    Time.timeScale = 1;
                    view.SendMessage("LateUpdate");
                    Check(button.gameObject.activeSelf, "恢复后重新显示");
                    player.enabled = false;
                    view.SendMessage("LateUpdate");
                    Check(button.gameObject.activeSelf && !button.interactable, "临时禁用玩家时保持可见并禁止操作");
                    player.enabled = true;
                    view.SendMessage("LateUpdate");
                    Check(button.gameObject.activeSelf, "玩家重新可控后显示");
                }
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) CapturePreview(senses);
                Debug.Log("SENSE_HUD_CHECKS_PASS");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Time.timeScale = 1;
                Debug.LogException(exception);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("感官 UI 检查失败：" + message);
            Debug.Log("SENSE_HUD_PASS: " + message);
        }

        private static void CapturePreview(SenseController senses)
        {
            senses.TrySetEnabled(SenseKind.Vision, true);
            senses.TrySetEnabled(SenseKind.Touch, true);
            var canvas = GameObject.Find("Sense HUD").GetComponent<Canvas>();
            var camera = new GameObject("UI Preview Camera", typeof(Camera)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.38f, 0.45f, 0.42f);
            camera.cullingMask = 1 << 5;
            camera.orthographic = true;
            camera.transform.position = new Vector3(10000, 10000, -10);
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            pixels.Apply();
            System.IO.File.WriteAllBytes("SenseHud-preview.png", pixels.EncodeToPNG());
            RenderTexture.active = previous;
            camera.targetTexture = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            target.Release();
            Object.Destroy(target);
            Object.Destroy(pixels);
            Object.Destroy(camera.gameObject);
        }
    }
}
