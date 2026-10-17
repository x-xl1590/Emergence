using System;
using System.IO;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只接受已由外部安全启动的主场景测试；不切场景、不保存、不调用磁盘存档入口。</summary>
    public static class MainSenseHudRuntimeProbe
    {
        private const string MainPath = "Assets/Scenes/GameScenes.unity";
        private const string Output = "C:/Users/hecai65647/Desktop/5人聚光灯/工作材料/20261017_UI可见性与手柄/Validation/Main-sense-hud-runtime.json";

        [Serializable] private sealed class Report
        {
            public string status;
            public string failure;
            public int slot;
            public int buttons;
            public int checkedButtons;
            public bool disabledSaveControllers;
            public bool canvasEnabled;
            public bool canvasRoot;
            public float canvasScaleFactor;
            public Vector2 canvasRect;
            public Vector3 canvasLocalScale;
            public int screenWidth;
            public int screenHeight;
            public bool geometryValid;
            public bool noProductionButtonEventsInvoked = true;
            public string completedUtc;
        }

        [MenuItem("Perception/检查/已隔离主场景的感官 HUD Runtime Probe")]
        public static void Run()
        {
            var report = new Report { status = "rejected" };
            if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != MainPath)
                throw new InvalidOperationException("此检查只接受已经安全启动的 GameScenes 运行实例。");
            report.slot = SaveSession.Slot;
            report.disabledSaveControllers = true;
            foreach (GameSaveController save in Object.FindObjectsOfType<GameSaveController>(true))
                if (save.isActiveAndEnabled) report.disabledSaveControllers = false;
            if (report.slot != 0 || !report.disabledSaveControllers)
            {
                report.failure = "测试未隔离存档；拒绝更改任何运行时感官状态。";
                Write(report);
                throw new InvalidOperationException(report.failure);
            }

            PlayerController player = Object.FindObjectOfType<PlayerController>(true);
            SenseController senses = player != null ? player.GetComponent<SenseController>() : null;
            if (player == null || senses == null || !player.isActiveAndEnabled)
                throw new InvalidOperationException("尚未完成主场景控制交接；没有改动任何感官。");
            SenseKind originalUnlocked = senses.Unlocked, originalEnabled = senses.Enabled;
            float originalTime = Time.timeScale;
            bool playerEnabled = player.enabled;
            GameObject originalSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            try
            {
                Time.timeScale = 1f;
                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero, connected: false);
                var views = Object.FindObjectsOfType<SenseToggleButton>(true);
                report.buttons = views.Length;
                Check(views.Length == 4, "主场景必须保留四个实际感官槽位");
                Canvas canvas = views[0].GetComponentInParent<Canvas>();
                Check(canvas != null, "感官按钮必须属于实际 UGUI Canvas");
                foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
                {
                    senses.Unlock(kind);
                    senses.TrySetEnabled(kind, false);
                }
                foreach (SenseToggleButton view in views) Refresh(view);
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)canvas.transform;
                report.canvasEnabled = canvas.isActiveAndEnabled;
                report.canvasRoot = canvas.isRootCanvas;
                report.canvasScaleFactor = canvas.scaleFactor;
                report.canvasRect = rect.rect.size;
                report.canvasLocalScale = rect.localScale;
                report.screenWidth = Screen.width; report.screenHeight = Screen.height;
                report.geometryValid = canvas.isActiveAndEnabled && canvas.isRootCanvas && canvas.scaleFactor > 0f &&
                    rect.rect.width > 0f && rect.rect.height > 0f && rect.lossyScale.x > 0f && rect.lossyScale.y > 0f;
                Check(report.geometryValid, "真实 Overlay Canvas 在渲染前必须具有有效正尺寸和比例");
                var events = EventSystem.current;
                Check(events != null, "必须有可用 EventSystem");
                var pointer = new PointerEventData(events) { pointerId = -1, button = PointerEventData.InputButton.Left };
                foreach (SenseToggleButton view in views)
                {
                    var data = new SerializedObject(view);
                    var button = data.FindProperty("_button").objectReferenceValue as Button;
                    SenseKind kind = (SenseKind)data.FindProperty("_kind").intValue;
                    Sprite on = data.FindProperty("_onSprite").objectReferenceValue as Sprite;
                    Check(button != null && button.gameObject.activeInHierarchy && button.IsInteractable(), kind + " 解锁后可见可操作");
                    Check(((RectTransform)button.transform).rect.width > 0f && ((RectTransform)button.transform).rect.height > 0f,
                        kind + " 实际按钮有非零尺寸");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    Check(button.image.overrideSprite == button.spriteState.highlightedSprite, kind + " 原生悬停");
                    player.TryToggleSense(kind); Refresh(view);
                    Check(button.image.sprite == on && button.image.overrideSprite == button.spriteState.highlightedSprite,
                        kind + " 悬停时切换实际开关不破坏反馈");
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    Check(button.image.overrideSprite == on, kind + " 移出恢复真实开启图");
                    Time.timeScale = 0f; Refresh(view);
                    Check(button.gameObject.activeInHierarchy && !button.interactable && button.image.overrideSprite == on,
                        kind + " 暂停仍可读且不可操作");
                    Time.timeScale = 1f; Refresh(view);
                    Check(button.gameObject.activeInHierarchy && button.interactable, kind + " 恢复后可操作");
                    player.enabled = false; Refresh(view);
                    Check(button.gameObject.activeInHierarchy && !button.interactable, kind + " 临时禁用玩家仍可读");
                    player.enabled = true; Refresh(view);
                    Check(button.interactable, kind + " 玩家恢复后可操作");
                    report.checkedButtons++;
                }
                report.status = "pass";
                Debug.Log("MAIN_SENSE_HUD_RUNTIME_PASS");
            }
            catch (Exception error)
            {
                report.status = "fail";
                report.failure = error.Message;
                throw;
            }
            finally
            {
                player.enabled = playerEnabled;
                senses.RestoreUnlocked(originalUnlocked);
                foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
                    if ((originalEnabled & kind) != 0) senses.TrySetEnabled(kind, true);
                Time.timeScale = originalTime;
                GamepadInput.ClearEditorSample();
                foreach (SenseToggleButton view in Object.FindObjectsOfType<SenseToggleButton>(true)) Refresh(view);
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(originalSelection);
                Write(report);
            }
        }

        private static void Refresh(SenseToggleButton view) => typeof(SenseToggleButton)
            .GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);

        private static void Write(Report report)
        {
            report.completedUtc = DateTime.UtcNow.ToString("O");
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            File.WriteAllText(Output, JsonUtility.ToJson(report, true));
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("真实主场景 HUD：" + message);
        }
    }
}
