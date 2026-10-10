using System;
using System.Reflection;
using Perception.Player;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离工程批处理：验证打字机、死亡优先级、检查点切换、区域与开场跳过。</summary>
    public static class ScreenTextChecks
    {
        private static int _stage;
        private static double _started, _until;
        private static ScreenTextPresenter _presenter;
        private static TMP_Text _label;
        private static PlayerRespawn _respawn;
        private static PlayerController _player;
        private static Health _health;
        private static Transform _pointA, _pointB;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Set(Object.FindObjectOfType<LevelFlow>(), "_skipOpening", true);
            foreach (var cue in Object.FindObjectsOfType<ScreenTextCue>(true)) Set(cue, "_text", "INTRO");
            _stage = 0;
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
                if (EditorApplication.timeSinceStartup - _started > 100) throw new Exception("字幕检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _until ||
                    Object.FindObjectOfType<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing) return;
                float delay = 0.25f;
                switch (_stage)
                {
                    case 0:
                        _presenter = Object.FindObjectOfType<ScreenTextPresenter>();
                        _label = _presenter.GetComponentInChildren<TMP_Text>();
                        _respawn = Object.FindObjectOfType<PlayerRespawn>();
                        _player = Object.FindObjectOfType<PlayerController>();
                        _health = _player.GetComponent<Health>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        Check(!_presenter.IsShowing, "跳过开场不会播放开场字幕");
                        Check(!_label.raycastTarget, "字幕不拦截 UI 操作");
                        Check(!_presenter.Show("  "), "空文案不播放");
                        Check(_respawn.TryRelocate(_player, new Vector2(1000, 1000)), "测试移到安全区域");
                        Set(_presenter, "_charactersPerSecond", 10f);
                        Set(_presenter, "_holdSeconds", 0.2f);
                        Set(_presenter, "_fadeSeconds", 0.2f);
                        Check(_presenter.Show("ABCDEFGHIJ"), "普通字幕可播放");
                        Check(_label.maxVisibleCharacters == 0, "初始没有提前显示整句");
                        break;
                    case 1:
                        Check(_label.maxVisibleCharacters > 0 && _label.maxVisibleCharacters < 10, "文字逐字出现");
                        Check(_player.enabled && Time.timeScale == 1f, "提示不锁移动也不暂停世界");
                        delay = 1.4f;
                        break;
                    case 2:
                        Check(!_presenter.IsShowing && _label.text == string.Empty, "停留并淡出后清理");
                        _pointA = Point("A", "DEATH A", new Vector2(1000, 1000));
                        _pointB = Point("B", "DEATH B", new Vector2(1002, 1000));
                        Check(_respawn.TrySetRespawnPoint(_player, _pointA), "设置第一个检查点");
                        Set(_presenter, "_holdSeconds", 4f);
                        _presenter.Show("ordinary");
                        Check(_health.TryApplyDamage(_health.CurrentHealth), "触发真实死亡事件");
                        Check(_label.text == "DEATH A", "死亡抢占普通文字，使用当前点文案");
                        Check(!_presenter.Show("must not replace"), "死亡期间拒绝普通字幕");
                        delay = 1.8f;
                        break;
                    case 3:
                        Check(!_respawn.IsRespawning && _player.enabled && _presenter.IsShowing, "复活不等待字幕结束");
                        Check(_respawn.TrySetRespawnPoint(_player, _pointB), "切换检查点");
                        Check(_health.TryApplyDamage(_health.CurrentHealth), "第二次死亡");
                        Check(_label.text == "DEATH B", "重新读取新检查点，不缓存旧文字");
                        delay = 1.8f;
                        break;
                    case 4:
                        Set(_pointB.GetComponent<RespawnHint>(), "_deathText", "");
                        Set(Object.FindObjectOfType<DeathTextRelay>(), "_defaultDeathText", "DEFAULT");
                        Check(_health.TryApplyDamage(_health.CurrentHealth), "默认提示死亡");
                        Check(_label.text == "DEFAULT", "空检查点文字使用默认提示");
                        delay = 1.8f;
                        break;
                    case 5:
                        CheckQueue();
                        _presenter.Clear();
                        var area = new GameObject("Test Text Area");
                        area.SetActive(false);
                        area.transform.position = _player.transform.position;
                        area.AddComponent<BoxCollider2D>().isTrigger = true;
                        var cue = area.AddComponent<ScreenTextCue>();
                        var trigger = area.AddComponent<ScreenTextTrigger>();
                        Set(cue, "_presenter", _presenter);
                        Set(cue, "_text", "AREA");
                        Set(trigger, "_cue", cue);
                        area.SetActive(true);
                        Physics2D.SyncTransforms();
                        var collider = _player.GetComponent<Collider2D>();
                        trigger.SendMessage("OnTriggerEnter2D", collider);
                        Check(_label.text == "AREA", "区域进入播放");
                        _presenter.Clear();
                        trigger.SendMessage("OnTriggerExit2D", collider);
                        trigger.SendMessage("OnTriggerEnter2D", collider);
                        Check(!_presenter.IsShowing, "一次性区域不会重复播放");
                        Object.Destroy(area);
                        CheckOpeningCues();
                        Debug.Log("SCREEN_TEXT_CHECKS_PASS");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        return;
                }
                _stage++;
                _until = EditorApplication.timeSinceStartup + delay;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static void CheckOpeningCues()
        {
            var flow = Object.FindObjectOfType<LevelFlow>();
            var opening = Object.FindObjectOfType<OpeningSequenceController>();
            var adapter = Object.FindObjectOfType<OpeningTextCues>();
            Set(adapter, "_finished", false);
            Set(adapter, "_sawOpening", false);
            typeof(LevelFlow).GetProperty("CurrentPhase").SetValue(flow, LevelFlow.Phase.Opening);
            adapter.SendMessage("LateUpdate");
            Check(_label.text == "INTRO", "正常开场按阶段触发");
            _presenter.Clear();
            adapter.SendMessage("LateUpdate");
            Check(!_presenter.IsShowing, "同一开场阶段只播放一次");
            typeof(LevelFlow).GetProperty("CurrentPhase").SetValue(flow, LevelFlow.Phase.Playing);
        }

        private static void CheckQueue()
        {
            _presenter.Clear();
            Set(_presenter, "_charactersPerSecond", 100f);
            Set(_presenter, "_holdSeconds", 0f);
            Set(_presenter, "_fadeSeconds", 0f);
            Set(_presenter, "_messageGapSeconds", 1f);
            _presenter.Show("FIRST");
            _presenter.Show("SECOND");
            _presenter.Show("THIRD");
            Check(_label.text == "FIRST", "连续触发不覆盖第一句");
            Set(_presenter, "_elapsed", 1f);
            _presenter.SendMessage("Update");
            Check(!_presenter.IsShowing && _label.text == "", "前句结束后进入空白间隔");
            _presenter.SendMessage("Update");
            Check(!_presenter.IsShowing, "间隔未结束不提前播放");
            Set(_presenter, "_gapRemaining", 0f);
            _presenter.SendMessage("Update");
            Check(_label.text == "SECOND", "间隔结束按先后顺序播放第二句");
            Set(_presenter, "_elapsed", 1f);
            _presenter.SendMessage("Update");
            _presenter.Show("DEATH", 100);
            Check(_label.text == "DEATH", "死亡跳过句间等待立即显示");
            Check(!_presenter.Show("IGNORED"), "死亡期间不接受普通排队");
            Set(_presenter, "_elapsed", 1f);
            _presenter.SendMessage("Update");
            Set(_presenter, "_gapRemaining", 0f);
            _presenter.SendMessage("Update");
            Check(!_presenter.IsShowing, "死亡清空第三句，不在死亡提示结束后补播");
            _presenter.Show("FIRST");
            _presenter.Show("SECOND");
            _presenter.enabled = false;
            _presenter.enabled = true;
            _presenter.SendMessage("Update");
            Check(!_presenter.IsShowing, "禁用组件清空队列");
            _presenter.Clear();
        }

        private static Transform Point(string name, string text, Vector2 position)
        {
            var point = new GameObject(name, typeof(RespawnHint));
            point.transform.position = position;
            Set(point.GetComponent<RespawnHint>(), "_deathText", text);
            return point.transform;
        }

        private static void Set(object target, string field, object value) => target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("字幕检查失败：" + message);
            Debug.Log("SCREEN_TEXT_PASS: " + message);
        }
    }
}
