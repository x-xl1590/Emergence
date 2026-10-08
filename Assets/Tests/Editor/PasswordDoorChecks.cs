using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class PasswordDoorChecks
    {
        private static int _stage;
        private static double _started, _until;
        private static PasswordTerminal _terminal;
        private static PasswordPanel _panel;
        private static PlayerController _player;
        private static Door _door;
        private static float _pausedAt;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            PasswordDoorSetup.Install();
            Selection.activeGameObject.transform.position = new Vector3(1000, 1000);
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            _stage = 0; _until = 0; _started = EditorApplication.timeSinceStartup;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 90) throw new Exception("密码门测试超时：" + _stage);
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _until) return;
                if (Object.FindObjectOfType<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        _player = Object.FindObjectOfType<PlayerController>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        _terminal = Object.FindObjectOfType<PasswordTerminal>();
                        _panel = _player.GetComponent<PasswordPanel>();
                        _door = _terminal.transform.parent.GetComponentInChildren<Door>();
                        Move(_terminal.transform.position);
                        break;
                    case 1:
                        Check(_terminal.EnteredCode == "0000" && !_door.IsOpen, "默认四个零，未解锁时门关闭");
                        Check(_terminal.GetComponentInChildren<SpriteRenderer>().forceRenderingOff, "无视觉终端图片隐藏");
                        _player.GetComponent<InteractionController>().HandleInput(true, false);
                        Check(_panel.IsOpen && Time.timeScale == 0f && AudioListener.pause, "无感官也可通过 E 入口打开并暂停世界音频");
                        _pausedAt = Time.time;
                        break;
                    case 2:
                        Check(Mathf.Abs(Time.time - _pausedAt) < 0.001f, "面板期间世界时间冻结");
                        Check(!_panel.Confirm() && _panel.Message == "密码错误，请重试" && _panel.IsOpen, "错误允许继续修改");
                        _terminal.StepDigit(0, -1);
                        Check(_terminal.EnteredCode == "9000", "滚轮向下支持 0 到 9 循环");
                        _panel.Close();
                        Check(Time.timeScale == 1f && !AudioListener.pause, "关闭恢复原暂停状态");
                        Check(_panel.Open(_terminal) && _terminal.EnteredCode == "9000", "重新打开保留输入");
                        _panel.enabled = false;
                        Check(Time.timeScale == 1f && !_panel.IsOpen, "禁用面板不会留下暂停");
                        _panel.enabled = true;
                        _panel.Open(_terminal);
                        // 从 9000 调整成默认密码 1234，实际调用校验与永久开门。
                        _terminal.StepDigit(0, 2);
                        _terminal.StepDigit(1, 2);
                        _terminal.StepDigit(2, 3);
                        _terminal.StepDigit(3, 4);
                        Check(_panel.Confirm() && _door.IsOpen && _terminal.IsUnlocked && !_panel.IsOpen, "正确密码永久开门并恢复世界");
                        _door.SetSignal(null, false);
                        break;
                    case 3:
                        Check(_door.IsOpen && !_panel.Open(_terminal), "物理更新不会重新关门，已解锁不再开面板");
                        _player.GetComponent<Health>().Revive(0f);
                        Check(_player.GetComponent<Health>().TryApplyDamage(3), "触发真实死亡");
                        _until = EditorApplication.timeSinceStartup + 1.1f;
                        _stage++;
                        return;
                    case 4:
                        Check(_terminal.IsUnlocked && _door.IsOpen && !_player.GetComponent<Health>().IsDead, "死亡重生保持解锁");
                        // 新终端测试前导零、死亡强制退出与进入前非默认时间状态恢复。
                        var fresh = Object.Instantiate(_terminal.transform.parent.gameObject, new Vector3(1020, 1000), Quaternion.identity);
                        _terminal = fresh.GetComponentInChildren<PasswordTerminal>();
                        var data = new SerializedObject(_terminal);
                        data.FindProperty("_password").stringValue = "0012";
                        data.ApplyModifiedPropertiesWithoutUndo();
                        Move(_terminal.transform.position);
                        Time.timeScale = 0.5f;
                        AudioListener.pause = true;
                        Check(_panel.Open(_terminal), "非默认速度仍可打开");
                        _panel.Close();
                        Check(Time.timeScale == 0.5f && AudioListener.pause, "恢复原时间速度和音频状态");
                        Time.timeScale = 1f;
                        AudioListener.pause = false;
                        _panel.Open(_terminal);
                        _player.GetComponent<Health>().Revive(0f);
                        _player.GetComponent<Health>().TryApplyDamage(3);
                        Check(!_panel.IsOpen && Time.timeScale == 1f, "外部死亡事件强制关闭并解除暂停");
                        _until = EditorApplication.timeSinceStartup + 1.1f;
                        _stage++;
                        return;
                    case 5:
                        Move(_terminal.transform.position);
                        Check(!_terminal.IsUnlocked && _terminal.EnteredCode == "0000", "新实例恢复初始未解锁状态");
                        _panel.Open(_terminal);
                        _terminal.StepDigit(2, 1); _terminal.StepDigit(3, 2);
                        Check(_panel.Confirm() && _terminal.IsUnlocked, "前导零密码正常校验");
                        Debug.Log("PASSWORD_DOOR_PASS：E 入口、无感官交互、无视觉隐藏、0000、循环数字、错误修改、输入保留、暂停恢复、永久开门、真实死亡和前导零通过。");
                        Finish(0);
                        return;
                }
                _stage++;
                _until = EditorApplication.timeSinceStartup + 0.3f;
            }
            catch (Exception error) { Debug.LogException(error); Finish(1); }
        }

        private static void Move(Vector2 point)
        {
            var body = _player.GetComponent<Rigidbody2D>();
            body.position = point; body.transform.position = point; body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static void Finish(int code)
        {
            if (_panel != null) _panel.Close();
            Time.timeScale = 1f; AudioListener.pause = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    }
}
