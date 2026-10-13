using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在 Play Mode 的远处临时对象上检查真实 UI 事件与暂停优先级，不保存测试对象。</summary>
    public static class InteractionUiChecks
    {
        private const string Running = "Perception.InteractionUiChecks.Running";
        private static int _stage;
        private static double _started, _next;
        private static PlayerController _player;
        private static InteractionController _interaction;
        private static PasswordPanel _password;
        private static PauseMenuController _pause;
        private static Transform _hud;
        private static SingingNpc _npc;
        private static PasswordTerminal _terminal;
        private static float _pausedAt;
        private static PlayerRespawn _respawn;
        private static Rigidbody2D _retryBox;
        private static Vector2 _retryBoxPosition, _checkpointPosition;
        private static int _deaths;

        [MenuItem("Perception/UI/验证对话密码与暂停 %&t")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(Running, true);
            Attach();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Restore()
        {
            if (SessionState.GetBool(Running, false)) Attach();
        }

        private static void Attach()
        {
            _stage = 0;
            _started = EditorApplication.timeSinceStartup;
            _next = 0;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 90) throw new Exception("验证超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _next) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow != null && flow.CurrentPhase == LevelFlow.Phase.Opening)
                {
                    // 测试仅在 Play 内跳过演出，避免依赖人工按 W；不保存场景设置。
                    var setup = new SerializedObject(flow); setup.FindProperty("_skipOpening").boolValue = true; setup.ApplyModifiedPropertiesWithoutUndo();
                    var prelude = Object.FindObjectOfType<OpeningPrelude>();
                    if (prelude != null) { prelude.StopAllCoroutines(); prelude.Prepare(false); prelude.enabled = false; }
                }
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        _player = Object.FindObjectOfType<PlayerController>();
                        _interaction = _player.GetComponent<InteractionController>();
                        _password = _player.GetComponent<PasswordPanel>();
                        _pause = Object.FindObjectOfType<PauseMenuController>();
                        _hud = _pause.transform;
                        Check(!_hud.Find("Pause Panel").gameObject.activeSelf && !_hud.Find("Password Panel").gameObject.activeSelf, "启动时模态面板隐藏");
                        Move(new Vector2(10000, 10000));
                        var npcObject = new GameObject("UI Check NPC");
                        npcObject.SetActive(false);
                        npcObject.transform.position = new Vector2(10000.6f, 10000);
                        npcObject.AddComponent<CircleCollider2D>().radius = 0.15f;
                        var emitter = npcObject.AddComponent<SoundEmitter>();
                        Set(emitter, "_field", Object.FindObjectOfType<SoundField>());
                        _npc = npcObject.AddComponent<SingingNpc>();
                        npcObject.SetActive(true);
                        var senses = _player.GetComponent<SenseController>();
                        senses.Unlock(SenseKind.Hearing);
                        senses.TrySetEnabled(SenseKind.Hearing, true);
                        Physics2D.SyncTransforms();
                        _interaction.HandleInput(true, false);
                        Check(_interaction.IsTalking && _npc.IsTalking && Time.timeScale == 1f, "NPC 开始交流、不暂停世界");
                        break;
                    case 1:
                        Check(_hud.Find("NPC Dialogue").gameObject.activeInHierarchy, "UGUI 对话显示");
                        Check(_hud.Find("NPC Dialogue/Dialogue Text").GetComponent<TMP_Text>().text == _npc.GetLine(0), "UGUI 正文读取 NPC 内容");
                        _interaction.HandleInput(true, false);
                        break;
                    case 2:
                        Check(_hud.Find("NPC Dialogue/Dialogue Text").GetComponent<TMP_Text>().text == _npc.GetLine(1), "继续显示下一句");
                        _pause.HandleEscape();
                        Check(!_interaction.IsTalking && !_pause.IsOpen && !_npc.IsTalking, "Esc 优先结束对话，不打开菜单");
                        _npc.gameObject.SetActive(false);
                        var doorObject = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/PasswordDoor.prefab"), new Vector3(10000, 10004), Quaternion.identity);
                        _terminal = doorObject.GetComponentInChildren<PasswordTerminal>();
                        var terminalData = new SerializedObject(_terminal);
                        terminalData.FindProperty("_password").stringValue = "1234";
                        terminalData.ApplyModifiedPropertiesWithoutUndo();
                        Move((Vector2)_terminal.transform.position + Vector2.right * 0.6f);
                        _player.GetComponent<SenseController>().TrySetEnabled(SenseKind.Hearing, false);
                        break;
                    case 3:
                        _interaction.HandleInput(true, false);
                        Check(_password.IsOpen && Time.timeScale == 0f && AudioListener.pause, "无感官 E 打开密码并暂停");
                        Check(_hud.Find("Password Panel").gameObject.activeInHierarchy, "常驻密码面板显示");
                        _pausedAt = Time.time;
                        break;
                    case 4:
                        Check(Mathf.Approximately(Time.time, _pausedAt), "密码面板期间世界时间不推进");
                        var slot = _hud.Find("Password Panel/Frame/Digit 1");
                        var pointer = new PointerEventData(EventSystem.current) { scrollDelta = Vector2.up, button = PointerEventData.InputButton.Left };
                        ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.scrollHandler);
                        Check(_terminal.GetDigit(0) == 1, "UGUI 滚轮改变数字");
                        ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.beginDragHandler);
                        pointer.delta = new Vector2(0, _password.DragPixelsPerStep * slot.GetComponentInParent<Canvas>().scaleFactor);
                        ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.dragHandler);
                        ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.endDragHandler);
                        Check(_terminal.GetDigit(0) == 2, "UGUI 拖拽按 Canvas 比例改变数字");
                        _hud.Find("Password Panel/Frame/Confirm").GetComponent<Button>().onClick.Invoke();
                        Check(_password.IsOpen && _password.Message == "密码错误，请重试", "错误不关闭面板");
                        Check(_hud.Find("Password Panel/Frame/Message").GetComponent<TMP_Text>().text == _password.Message, "错误文本已同步 UGUI");
                        _pause.Open();
                        Check(!_pause.IsOpen, "密码期间不叠加暂停所有者");
                        _pause.HandleEscape();
                        Check(!_password.IsOpen && !_pause.IsOpen && Time.timeScale == 1f && !AudioListener.pause, "Esc 只关密码并恢复");
                        break;
                    case 5:
                        Check(_terminal.EnteredCode == "2000", "关闭保留输入");
                        Check(_password.Open(_terminal), "重新打开密码");
                        _password.StepDigit(0, -1);
                        _password.StepDigit(1, 2);
                        _password.StepDigit(2, 3);
                        _password.StepDigit(3, 4);
                        _hud.Find("Password Panel/Frame/Confirm").GetComponent<Button>().onClick.Invoke();
                        Check(_terminal.IsUnlocked && !_password.IsOpen && Time.timeScale == 1f, "正确密码永久解锁并恢复世界");
                        _hud.Find("Pause Button").GetComponent<Button>().onClick.Invoke();
                        Check(_pause.IsOpen && Time.timeScale == 0f && AudioListener.pause, "用户暂停按钮接入菜单");
                        _pausedAt = Time.time;
                        break;
                    case 6:
                        Check(Mathf.Approximately(Time.time, _pausedAt), "暂停菜单冻结世界");
                        _hud.Find("Pause Panel/Continue Button").GetComponent<Button>().onClick.Invoke();
                        Check(!_pause.IsOpen && Time.timeScale == 1f && !AudioListener.pause, "继续按钮恢复");
                        Time.timeScale = 0.5f;
                        AudioListener.pause = true;
                        _pause.HandleEscape();
                        Check(_pause.IsOpen, "正常游玩 Esc 打开菜单");
                        _pause.HandleEscape();
                        Check(!_pause.IsOpen && Time.timeScale == 0.5f && AudioListener.pause, "Esc 恢复原时间音频状态");
                        _pause.Open();
                        _pause.enabled = false;
                        Check(Time.timeScale == 0.5f && !_pause.IsOpen, "禁用控制器不遗留暂停");
                        _pause.enabled = true;
                        Time.timeScale = 1f;
                        AudioListener.pause = false;
                        break;
                    case 7:
                        Time.timeScale = 0f;
                        _pause.HandleEscape();
                        Check(!_pause.IsOpen && Time.timeScale == 0f, "不抢占其他演出持有的暂停");
                        Time.timeScale = 1f;
                        Check(_terminal.IsUnlocked, "暂停操作保留解锁结果");
                        _respawn = Object.FindObjectOfType<PlayerRespawn>();
                        var point = new GameObject("Retry Test Checkpoint");
                        _checkpointPosition = new Vector2(10003, 10008);
                        point.transform.position = _checkpointPosition;
                        Check(_respawn.TrySetRespawnPoint(_player, point.transform), "配置当前重试检查点");
                        var boxObject = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/PushableBox.prefab"), new Vector3(10010, 10010), Quaternion.identity);
                        _retryBox = boxObject.GetComponent<Rigidbody2D>();
                        _retryBoxPosition = new Vector2(10011, 10012);
                        _retryBox.position = _retryBoxPosition;
                        _retryBox.velocity = Vector2.zero;
                        var health = _player.GetComponent<Health>();
                        health.Revive(30f);
                        Check(!health.TryApplyDamage(1), "普通伤害仍尊重保护");
                        _player.GetComponent<SenseController>().TrySetEnabled(SenseKind.Hearing, true);
                        _deaths = 0;
                        health.Died += CountDeath;
                        _pause.Open();
                        _hud.Find("Pause Panel/Retry Button").GetComponent<Button>().onClick.Invoke();
                        Check(!_pause.IsOpen && Time.timeScale == 1f && !AudioListener.pause && health.IsDead && _respawn.IsRespawning, "重试解除暂停并在保护期内进入原死亡流程");
                        _pause.Retry();
                        Check(_deaths == 1, "重试不重复派发死亡");
                        break;
                    case 8:
                        if (_respawn.IsRespawning) return;
                        Check(Vector2.Distance(_player.GetComponent<Rigidbody2D>().position, _checkpointPosition) < 0.03f, "重试回当前检查点");
                        Check(_player.GetComponent<Health>().CurrentHealth == _player.GetComponent<Health>().MaxHealth, "重试回满生命");
                        Check(_player.GetComponent<SenseController>().IsUnlocked(SenseKind.Hearing) && !_player.GetComponent<SenseController>().IsEnabled(SenseKind.Hearing), "重试保留能力并关闭");
                        Check(Vector2.Distance(_retryBox.position, _retryBoxPosition) < 0.01f, "重试不复位箱子");
                        Check(_terminal.IsUnlocked, "重试保留永久开门");
                        _player.GetComponent<Health>().Died -= CountDeath;
                        Debug.Log("INTERACTION_UI_PASS：UGUI 与 Esc 回归、重试按钮、保护期主动死亡、当前检查点复活、能力与永久门保留、箱子不复位通过。");
                        Finish();
                        return;
                }
                _stage++;
                _next = EditorApplication.timeSinceStartup + 0.2;
            }
            catch (Exception error)
            {
                Debug.LogError("INTERACTION_UI_FAIL 阶段 " + _stage + "：" + error);
                Finish();
            }
        }

        private static void Move(Vector2 position)
        {
            Object.FindObjectOfType<PlayerRespawn>().TryRelocate(_player, position);
            Physics2D.SyncTransforms();
        }
        private static void CountDeath() => _deaths++;
        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Check(bool result, string message)
        {
            if (!result) throw new InvalidOperationException(message);
        }
        private static void Finish()
        {
            SessionState.SetBool(Running, false);
            EditorApplication.update -= Tick;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            EditorApplication.ExitPlaymode();
        }
    }
}
