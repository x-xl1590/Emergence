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
    public static class SmellChecks
    {
        private static int _stage, _count;
        private static double _started;
        private static float _until;
        private static PlayerController _player;
        private static Rigidbody2D _body;
        private static ScentTrail _trail;
        private static ScentTrailEmitter _emitter;
        private static SenseController _senses;
        private static ParticleSystem _smoke;
        private static Vector2 _startPoint;
        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("嗅觉测试超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        _player = Object.FindObjectOfType<PlayerController>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        _body = _player.GetComponent<Rigidbody2D>();
                        _emitter = _player.GetComponent<ScentTrailEmitter>();
                        _senses = _player.GetComponent<SenseController>();
                        _trail = Object.FindObjectOfType<ScentTrail>();
                        _smoke = _player.transform.Find("Scent Smoke").GetComponent<ParticleSystem>();
                        // 本检查专注玩家临时轨迹，永久标记由 ScentMarkerChecks 单独验证。
                        foreach (var marker in Object.FindObjectsOfType<ScentMarker>()) marker.enabled = false;
                        Check(!_senses.TrySetEnabled(SenseKind.Smell, true), "未获得不能开启嗅觉");
                        Move(new Vector2(1000, 1000));
                        _emitter.BreakTrail();
                        _count = _trail.Samples.Count;
                        Move(new Vector2(1001, 1000));
                        Wait(0.15f);
                        break;
                    case 1:
                        if (!Ready()) return;
                        Check(_trail.Samples.Count > _count && _smoke.particleCount == 0, "未获得时仍留下不可见轨迹");
                        var last = _trail.Samples[_trail.Samples.Count - 1];
                        Check(last.Direction.x > 0.99f && Mathf.Abs(last.Position.y - 1000f) < 0.001f, "记录实际位置与行进方向");
                        _count = _trail.Samples.Count;
                        Wait(0.2f);
                        break;
                    case 2:
                        if (!Ready()) return;
                        Check(_trail.Samples.Count == _count, "站立不持续堆积");
                        SensePickup smell = null;
                        foreach (var pickup in Object.FindObjectsOfType<SensePickup>())
                            if (new SerializedObject(pickup).FindProperty("_sense").intValue == (int)SenseKind.Smell) smell = pickup;
                        Check(smell != null, "已配置嗅觉拾取物");
                        smell.transform.position = _body.position;
                        Physics2D.SyncTransforms();
                        Wait(0.2f);
                        break;
                    case 3:
                        if (!Ready()) return;
                        Check(_senses.IsUnlocked(SenseKind.Smell) && _senses.IsEnabled(SenseKind.Smell), "真实拾取自动开启");
                        Check(!_senses.IsEnabled(SenseKind.Vision) && _smoke.particleCount > 0 && _smoke.GetComponent<ParticleSystemRenderer>().enabled, "无视觉时重现旧轨迹");
                        _senses.TrySetEnabled(SenseKind.Smell, false);
                        Check(_trail.Samples.Count == _count, "关闭不清除数据");
                        Move(new Vector2(1001, 1001));
                        Wait(0.4f);
                        break;
                    case 4:
                        if (!Ready()) return;
                        Check(_smoke.particleCount == 0, "关闭后完成淡出");
                        Check(_trail.Samples.Count > _count && _trail.Samples[_trail.Samples.Count - 1].Direction.y > 0.99f, "关闭嗅觉继续记录转向");
                        _senses.TrySetEnabled(SenseKind.Smell, true);
                        _count = _trail.Samples.Count;
                        _startPoint = _body.position;
                        // 使用真实 Teleport 路径，短距离也必须显式断线。
                        var teleport = typeof(PlayerRespawn).GetMethod("Teleport", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                        teleport.Invoke(null, new object[] { _body, (Vector3)(_startPoint + Vector2.right), Quaternion.identity });
                        Wait(0.15f);
                        break;
                    case 5:
                        if (!Ready()) return;
                        Check(_trail.Samples.Count == _count, "一米传送不画连接线");
                        CheckCompactMist();
                        Move(new Vector2(1020, 1000));
                        Wait(0.15f);
                        break;
                    case 6:
                        if (!Ready()) return;
                        Check(_trail.Samples.Count == _count, "未显式通知的大幅跳变也断线");
                        var health = _player.GetComponent<Health>();
                        health.Revive(0f);
                        Check(health.TryApplyDamage(health.CurrentHealth), "触发真实死亡");
                        Check(_trail.Samples.Count == _count, "死亡保留旧轨迹");
                        _stage++;
                        break;
                    case 7:
                        if (flow.GetComponent<PlayerRespawn>().IsRespawning) return;
                        Check(_trail.Samples.Count == _count && !_senses.IsEnabled(SenseKind.Smell), "重生不连接轨迹且关闭嗅觉");
                        for (int i = 0; i < _trail.Capacity + 20; i++) _trail.Record(new Vector2(i, 2000), Vector2.right);
                        Check(_trail.Samples.Count == _trail.Capacity, "数量有上限，淘汰最旧轨迹");
                        var data = new SerializedObject(_trail);
                        data.FindProperty("_lifetime").floatValue = 0.2f;
                        data.ApplyModifiedPropertiesWithoutUndo();
                        Wait(0.3f);
                        break;
                    case 8:
                        if (!Ready()) return;
                        Check(_trail.Samples.Count == 0, "关闭嗅觉期间仍正常过期");
                        _senses.TrySetEnabled(SenseKind.Smell, true);
                        Wait(0.1f);
                        break;
                    case 9:
                        if (!Ready()) return;
                        Check(_smoke.particleCount == 0, "重新开启不复活过期轨迹");
                        Debug.Log("SMELL_PASS：真实拾取、隐藏记录、旧迹重现、方向、静止、传送断线、死亡保留、容量与过期通过。");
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
        private static void CheckCompactMist()
        {
            var particles = new ParticleSystem.Particle[_smoke.particleCount];
            int count = _smoke.GetParticles(particles);
            Check(count > 0, "转弯旧轨迹仍可见");
            var presenter = new SerializedObject(_player.GetComponent<SmellPresenter>());
            float width = presenter.FindProperty("_width").floatValue * presenter.FindProperty("_mistSpread").floatValue;
            foreach (var particle in particles)
            {
                Vector3 size = particle.startSize3D;
                Check(Mathf.Max(size.x, size.y) / Mathf.Min(size.x, size.y) < 1.5f, "拐角不能残留长条烟片");
                float nearest = float.PositiveInfinity;
                foreach (var sample in _trail.Samples)
                    nearest = Mathf.Min(nearest, Vector2.Distance(particle.position, sample.Position));
                Check(nearest <= width * 0.13f + 0.001f, "烟团漂移不能远离真实路径形成突出尖刺");
            }
        }
        private static void Move(Vector2 position)
        {
            _body.position = position;
            _body.transform.position = position;
            _body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
            Object.FindObjectOfType<PlayerCameraFollow>().SnapToTarget();
        }
        private static void Wait(float seconds) { _until = Time.time + seconds; _stage++; }
        private static bool Ready() => Time.time >= _until;
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    }
}
