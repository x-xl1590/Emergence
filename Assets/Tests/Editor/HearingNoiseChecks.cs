using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离主场景验证负荷、区域边界、开关、音频、显隐和真实死亡重生。</summary>
    public static class HearingNoiseChecks
    {
        private static int _stage;
        private static double _started;
        private static float _until, _before, _sampleTime;
        private static HearingNoiseArea _area, _second;
        private static PlayerController _player;
        private static HearingNoiseLoad _load;
        private static SenseController _senses;
        private static Health _health;
        private static int _deaths;
        private static AudioClip _clip;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            _deaths = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("噪声测试超时：" + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        AudioListener.volume = 0f;
                        _player = Object.FindObjectOfType<PlayerController>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        _load = _player.GetComponent<HearingNoiseLoad>();
                        _senses = _player.GetComponent<SenseController>();
                        _health = _player.GetComponent<Health>();
                        Require(_load != null && _player.GetComponent<HearingNoisePresenter>() != null, "玩家接线");
                        _health.Died += CountDeath;
                        foreach (var area in Object.FindObjectsOfType<HearingNoiseArea>()) area.enabled = false;
                        _area = NewArea("Noise Test", 8f);
                        _second = NewArea("Overlapping Noise Test", 16f);
                        Move(new Vector2(1000, 1000));
                        _senses.TrySetEnabled(SenseKind.Hearing, false);
                        Wait(0.2f);
                        break;
                    case 1:
                        if (!Ready()) return;
                        Require(_load.Load == 0f, "关闭或未获得听觉时不积累");
                        _senses.Unlock(SenseKind.Hearing);
                        _senses.TrySetEnabled(SenseKind.Hearing, true);
                        _sampleTime = Time.time;
                        Wait(0.6f);
                        break;
                    case 2:
                        if (!Ready()) return;
                        float expected = (Time.time - _sampleTime) / 8f;
                        Require(Mathf.Abs(_load.Load - expected) < 0.025f, "重叠区域取最强而不叠加");
                        _before = _load.Load;
                        for (int i = 0; i < 10; i++)
                        {
                            _senses.TrySetEnabled(SenseKind.Hearing, false);
                            _senses.TrySetEnabled(SenseKind.Hearing, true);
                        }
                        Require(Mathf.Approximately(_before, _load.Load), "快速切换不清空负荷");
                        _senses.TrySetEnabled(SenseKind.Hearing, false);
                        Wait(0.15f);
                        break;
                    case 3:
                        if (!Ready()) return;
                        Require(_load.Load > 0f && _load.Load < _before, "关闭后渐进恢复");
                        Require(VisibleArcs() > 0, "关闭听觉后残留红弧仍可见");
                        _senses.TrySetEnabled(SenseKind.Hearing, true);
                        _clip = AudioClip.Create("Noise Test Clip", 44100, 1, 44100, false);
                        Set(_area, "_clip", _clip);
                        Wait(0.2f);
                        break;
                    case 4:
                        if (!Ready()) return;
                        var audio = _player.transform.Find("Hearing Noise Audio").GetComponent<AudioSource>();
                        Require(audio.isPlaying && audio.volume <= 0.35f, "噪声播放且音量封顶");
                        Require(!_senses.IsEnabled(SenseKind.Vision) && VisibleArcs() > 0, "无视觉仍显示危险反馈");
                        _before = _load.Load;
                        Move(new Vector2(1020, 1000));
                        Wait(0.15f);
                        break;
                    case 5:
                        if (!Ready()) return;
                        Require(_load.Load < _before && _load.Load > 0f && !_load.IsExposed, "传送离开区域后恢复且无陈旧接触");
                        Require(!_player.transform.Find("Hearing Noise Audio").GetComponent<AudioSource>().isPlaying, "离区停噪声");
                        Move(new Vector2(1000, 1000));
                        Wait(0.15f);
                        break;
                    case 6:
                        if (!Ready()) return;
                        _before = _load.Load;
                        _area.enabled = false;
                        _second.enabled = false;
                        Wait(0.15f);
                        break;
                    case 7:
                        if (!Ready()) return;
                        Require(!_load.IsExposed && _load.Load < _before, "区域禁用后清除影响");
                        _area.enabled = true;
                        SetFloat(_area, "_overloadSeconds", 0.6f);
                        Wait(0.1f);
                        break;
                    case 8:
                        if (!_health.IsDead) return;
                        Require(_deaths == 1 && !_senses.IsEnabled(SenseKind.Touch), "不依赖触觉触发一次死亡");
                        Require(flow.GetComponent<PlayerRespawn>().IsRespawning, "进入现有重生流程");
                        _stage++;
                        break;
                    case 9:
                        if (flow.GetComponent<PlayerRespawn>().IsRespawning) return;
                        Require(!_health.IsDead && _load.Load == 0f, "重生清零负荷并恢复生命");
                        Require(_senses.IsUnlocked(SenseKind.Hearing) && !_senses.IsEnabled(SenseKind.Hearing), "重生保留解锁关闭听觉");
                        _health.Died -= CountDeath;
                        Debug.Log("HEARING_NOISE_PASS：重叠取强、快速切换、离区与关闭恢复、区域禁用、红弧残留、音量上限、死亡与重生通过。");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }
        private static HearingNoiseArea NewArea(string name, float seconds)
        {
            var root = new GameObject(name);
            root.transform.position = new Vector3(1000, 1000);
            var box = root.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = Vector2.one * 4f;
            var area = root.AddComponent<HearingNoiseArea>();
            SetFloat(area, "_overloadSeconds", seconds);
            return area;
        }
        private static void Move(Vector2 point)
        {
            var body = _player.GetComponent<Rigidbody2D>();
            body.position = point;
            body.transform.position = point;
            body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static int VisibleArcs()
        {
            int count = 0;
            foreach (var line in _player.GetComponentsInChildren<LineRenderer>())
                if (line.name.StartsWith("Noise Arc ") && line.enabled) count++;
            return count;
        }
        private static void CountDeath() => _deaths++;
        private static void Wait(float seconds) { _until = Time.time + seconds; _stage++; }
        private static bool Ready() => Time.time >= _until;
        private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
        private static void SetFloat(Object target, string name, float value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
