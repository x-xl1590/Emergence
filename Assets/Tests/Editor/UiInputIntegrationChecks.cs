using System;
using System.IO;
using Perception.Player;
using Perception.Senses;
using UnityEditor;
using UnityEngine;

namespace Perception.EditorTests
{
    /// <summary>当前编辑器内的独立回归入口，不切换、保存或关闭用户场景。</summary>
    [InitializeOnLoad]
    public static class UiInputIntegrationChecks
    {
        private const string Folder = "Logs/UIInput20261017";
        static UiInputIntegrationChecks()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/compiled.txt", DateTime.Now.ToString("O"));
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            string request = Folder + "/request.txt";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            string command = File.ReadAllText(request).Trim();
            File.Delete(request);
            try
            {
                if (command != "checks") throw new ArgumentException("未知 UI 回归命令");
                InputChecks();
                SenseUiRecoveryChecks.Run();
                var menuChecks = typeof(UiInputIntegrationChecks).Assembly.GetType("Perception.EditorTests.GamepadMenuChecks");
                if (menuChecks != null) menuChecks.GetMethod("Run").Invoke(null, null);
                int devices = 0;
                foreach (string name in Input.GetJoystickNames()) if (!string.IsNullOrEmpty(name)) devices++;
                File.WriteAllText(Folder + "/result.txt", "PASS " + DateTime.Now.ToString("O") +
                    "\nInput, sense recovery, hover, menu checks completed.\nConnected joystick count: " + devices);
                Debug.Log("UI_INPUT_20261017_CHECKS_PASS");
            }
            catch (Exception error)
            {
                File.WriteAllText(Folder + "/result.txt", error.ToString());
                Debug.LogException(error);
            }
            finally { GamepadInput.ClearEditorSample(); }
        }

        [MenuItem("Perception/检查/Xbox 输入采样")]
        public static void InputChecks()
        {
            try
            {
                Check(GamepadInput.FilterStick(new Vector2(.12f, -.1f)) == Vector2.zero, "摇杆死区阻止漂移");
                Check(GamepadInput.FilterStick(Vector2.one).magnitude <= 1.0001f, "斜向不加速");
                GamepadInput.SetEditorSample(Vector2.up, Vector2.right, true, true, true,
                    SenseKind.Vision | SenseKind.Hearing);
                Check(GamepadInput.OpeningHeld && GamepadInput.Move.y > .9f, "开场与移动读取相同摇杆");
                Check(GamepadInput.ToggleSenses == (SenseKind.Vision | SenseKind.Hearing), "独立感官位互不覆盖");
                Check(GamepadInput.ConsumeConfirm() && !GamepadInput.ConsumeConfirm(), "同帧确认只提交一次");
                Check(GamepadInput.ConsumeCancel() && !GamepadInput.ConsumeCancel(), "同帧返回只分配一次");
                Check(GamepadInput.ConsumePause() && !GamepadInput.ConsumePause(), "同帧暂停只分配一次");
                GamepadInput.SetEditorSample(Vector2.up, Vector2.up, true, true, true, SenseKind.All, false);
                Check(!GamepadInput.Available && GamepadInput.Move == Vector2.zero && !GamepadInput.UsingGamepad &&
                    GamepadInput.ToggleSenses == SenseKind.None && !GamepadInput.ConsumeConfirm(), "断开手柄清除旧输入");
                GamepadInput.SetEditorSample(Vector2.zero, Vector2.zero);
                GamepadInput.NotifyPointer();
                Check(!GamepadInput.UsingGamepad, "鼠标操作归还指针反馈");
                Debug.Log("GAMEPAD_INPUT_CHECKS_PASS");
            }
            finally { GamepadInput.ClearEditorSample(); }
        }

        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Debug.Log("GAMEPAD_INPUT_PASS: " + message);
        }
    }
}
