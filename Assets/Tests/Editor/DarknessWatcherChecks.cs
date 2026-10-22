using System;
using System.Collections.Generic;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class DarknessWatcherChecks
    {
        private static DarknessWatcher _watcher;
        private static PlayerController _player;
        private static SenseController _senses;
        private static Health _health;
        private static SoundField _field;
        private static int _stage;
        private static float _until;
        private static double _started;
        private static long _idleSequence;
        private static readonly Vector2 Home = new Vector2(1000f, 1000f);

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            _player = Object.FindObjectOfType<PlayerController>();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DarknessWatcherSetup.PrefabPath));
            instance.transform.position = Home;
            Selection.activeGameObject = instance;
            DarknessWatcherSetup.BindSelected();
            _stage = 0;
            _until = 0;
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
                if (EditorApplication.timeSinceStartup - _started > 90) throw new Exception("暗视觉怪物检查超时：" + _stage);
                if (!EditorApplication.isPlaying || Time.time < _until) return;
                if (Object.FindObjectOfType<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        _player = Object.FindObjectOfType<PlayerController>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        Object.FindObjectOfType<PlayerRespawn>().enabled = false;
                        _watcher = Object.FindObjectOfType<DarknessWatcher>();
                        _senses = _player.GetComponent<SenseController>();
                        _health = _player.GetComponent<Health>();
                        _field = Object.FindObjectOfType<SoundField>();
                        var sensor = new SerializedObject(_player.GetComponent<VisionSensor>());
                        sensor.FindProperty("_range").floatValue = 1f;
                        sensor.ApplyModifiedPropertiesWithoutUndo();
                        _senses.Unlock(SenseKind.Vision);
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        Move(Home + Vector2.right * 3f);
                        break;
                    case 1:
                        Check(!_watcher.IsActivated && !_health.IsDead, "开视觉进入矩形安全");
                        _idleSequence = FindSound().Sequence;
                        Check(FindSound().IndicatorColor.HasValue && FindSound().IndicatorColor.Value.r > 0.9f, "待机声纹为红色");
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        break;
                    case 2:
                        Check(_watcher.IsActivated && _watcher.GetComponent<EnemyBrain>().CurrentState == EnemyBrain.State.Chase, "无视觉激活并复用追逐");
                        Check(_watcher.GetComponent<Rigidbody2D>().velocity.x > 0, "既有 Motor 实际驱动移动");
                        Check(FindSound().Sequence != _idleSequence, "激活切换声音快照");
                        Check(!_watcher.GetComponentInChildren<SpriteRenderer>().enabled, "无视觉怪物图片隐藏但继续行动");
                        var heard = new List<HeardSound>();
                        _senses.TrySetEnabled(SenseKind.Hearing, false);
                        _player.GetComponent<HearingSensor>().Collect(heard);
                        Check(heard.Count == 0, "关闭听觉不接收怪物声音");
                        _senses.Unlock(SenseKind.Hearing);
                        _senses.TrySetEnabled(SenseKind.Hearing, true);
                        _player.GetComponent<HearingSensor>().Collect(heard);
                        Check(heard.Exists(h => h.Sound.SourceId == _watcher.GetComponent<SoundEmitter>().SourceId && h.Sound.IndicatorColor.HasValue), "开启听觉接收带颜色的声源");
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        break;
                    case 3:
                        Check(_watcher.IsActivated && !_health.IsDead, "范围外开视觉不解除激活也不致死");
                        Move(Home + Vector2.right * 6f);
                        break;
                    case 4:
                        Check(!_watcher.IsActivated && _watcher.GetComponent<Rigidbody2D>().velocity.sqrMagnitude < 0.001f, "离开矩形停止追逐");
                        Move(Home + Vector2.right * 3f);
                        break;
                    case 5:
                        Check(!_watcher.IsActivated, "开视觉再次进入保持未激活");
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        _senses.TrySetEnabled(SenseKind.Vision, true);
                        var enemyPosition = (Vector2)_watcher.transform.position;
                        var wall = new GameObject("Occlusion Test", typeof(BoxCollider2D));
                        wall.layer = LayerMask.NameToLayer("VisionBlocker");
                        wall.transform.position = enemyPosition + Vector2.right * 0.4f;
                        wall.GetComponent<BoxCollider2D>().size = new Vector2(0.05f, 2f);
                        Move(enemyPosition + Vector2.right * 0.8f);
                        Check(!_player.GetComponent<VisionSensor>().CanSee(_watcher.transform), "普通视觉仍被墙遮挡");
                        Check(_player.GetComponent<VisionSensor>().CanSee(_watcher.transform, true), "特殊检测复用距离并忽略墙体");
                        break;
                    case 6:
                        Check(!_health.IsDead && _watcher.IsActivated, "已激活怪物在视觉距离内隔墙不伤害，仍保持追逐");
                        Object.Destroy(GameObject.Find("Occlusion Test"));
                        _health.Revive(0f);
                        Move(Home + Vector2.right * 0.05f);
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        break;
                    case 7:
                        Check(_health.IsDead, "无视觉真实碰撞致死");
                        Check(!_watcher.IsActivated && Vector2.Distance(_watcher.transform.position, Home) < 0.001f, "接触致死后解除激活并复位到初始位置");
                        Move(Home + Vector2.right * 6f);
                        _health.Revive(0f);
                        Object.FindObjectOfType<PlayerRespawn>(true).enabled = true;
                        Check(_health.TryApplyDamage(_health.CurrentHealth), "触发实际重生流程");
                        _stage++;
                        _until = Time.time + 1f;
                        return;
                    case 8:
                        Check(!_health.IsDead && !_watcher.IsActivated && Vector2.Distance(_watcher.transform.position, Home) < 0.001f,
                            "新旧怪物复位机制可与实际玩家重生共存");
                        Debug.Log("DARKNESS_WATCHER_PASS：进入、激活锁存、离区、视野内隔墙安全、实体接触、声音颜色与听觉许可、死亡复位通过。");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        return;
                }
                _stage++;
                _until = Time.time + 0.15f;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static SoundEvent FindSound()
        {
            int id = _watcher.GetComponent<SoundEmitter>().SourceId;
            foreach (var sound in _field.Events) if (sound.SourceId == id) return sound;
            var emitter = _watcher.GetComponent<SoundEmitter>();
            var field = new SerializedObject(emitter).FindProperty("_field").objectReferenceValue as SoundField;
            throw new Exception($"缺少怪物循环声音：loop={emitter.IsLooping}, field={field}, active={field != null && field.isActiveAndEnabled}, events={field?.Events.Count}, presenter={_watcher.GetComponent<DarknessWatcherPresenter>().enabled}, stage={_stage}");
        }

        private static void Move(Vector2 position)
        {
            var body = _player.GetComponent<Rigidbody2D>();
            body.position = position;
            body.transform.position = position;
            body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
