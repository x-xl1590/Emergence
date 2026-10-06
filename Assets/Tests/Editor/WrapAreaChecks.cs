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
    public static class WrapAreaChecks
    {
        private static int _stage;
        private static double _started;
        private static float _until;
        private static RectangularWrapArea _area;
        private static PlayerController _player;
        private static Rigidbody2D _body;
        private static PlayerRespawn _relocation;
        private static Transform _checkpoint;
        private static int _health;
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
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("边界循环测试超时：" + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                if (Time.time < _until) return;
                switch (_stage)
                {
                    case 0:
                        _player = Object.FindObjectOfType<PlayerController>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        _body = _player.GetComponent<Rigidbody2D>();
                        _relocation = Object.FindObjectOfType<PlayerRespawn>();
                        _checkpoint = _relocation.CurrentRespawnPoint;
                        _health = _player.GetComponent<Health>().CurrentHealth;
                        _area = Object.FindObjectOfType<RectangularWrapArea>(true);
                        _area.transform.position = new Vector3(1000, 1000);
                        _area.GetComponent<BoxCollider2D>().size = new Vector2(8, 6);
                        Move(new Vector2(1000, 1000));
                        _area.gameObject.SetActive(true);
                        _area.SendMessage("FixedUpdate");
                        break;
                    case 1:
                        Cross(new Vector2(995.8f, 1001.25f), new Vector2(1003.8f, 1001.25f), Vector2.left);
                        break;
                    case 2:
                        Cross(new Vector2(1004.2f, 999.25f), new Vector2(996.2f, 999.25f), Vector2.right);
                        break;
                    case 3:
                        Cross(new Vector2(1001.25f, 996.8f), new Vector2(1001.25f, 1002.8f), Vector2.down);
                        break;
                    case 4:
                        Cross(new Vector2(998.75f, 1003.2f), new Vector2(998.75f, 997.2f), Vector2.up);
                        break;
                    case 5:
                        Cross(new Vector2(995.8f, 996.8f), new Vector2(1003.8f, 1002.8f), new Vector2(-1, -1));
                        Check(_relocation.CurrentRespawnPoint == _checkpoint && _player.GetComponent<Health>().CurrentHealth == _health, "不改变重生点或生命");
                        Check(!_player.GetComponent<SenseController>().IsEnabled(SenseKind.Vision), "不强制开启感官");
                        break;
                    case 6:
                        Check(_relocation.TryRelocate(_player, new Vector2(1020, 1020)), "其他显式传送成功");
                        _area.SendMessage("FixedUpdate");
                        Check(Vector2.Distance(_body.position, new Vector2(1020, 1020)) < 0.001f, "显式离开区域不拉回");
                        break;
                    case 7:
                        Move(new Vector2(1005, 1000));
                        _area.SendMessage("FixedUpdate");
                        Check(_body.position.x > 1004, "区域外经过不触发");
                        Move(new Vector2(1000, 1000));
                        _area.SendMessage("FixedUpdate");
                        break;
                    case 8:
                        Cross(new Vector2(1004.2f, 1000), new Vector2(996.2f, 1000), Vector2.right);
                        var trail = Object.FindObjectOfType<ScentTrail>();
                        int count = trail.Samples.Count;
                        _player.GetComponent<ScentTrailEmitter>().SendMessage("LateUpdate");
                        Check(trail.Samples.Count == count, "循环传送显式断开气味轨迹");
                        _area.gameObject.SetActive(false);
                        break;
                    case 9:
                        Debug.Log("WRAP_PASS：四边双向、另一轴坐标、越界余量、拐角、速度、生命重生点、外部传送过滤和气味断线通过。");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        return;
                }
                _stage++;
                _until = Time.time + 0.08f;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }
        private static void Cross(Vector2 position, Vector2 expected, Vector2 velocity)
        {
            Move(new Vector2(1000, 1000));
            _area.SendMessage("FixedUpdate");
            Move(position);
            _body.velocity = velocity;
            _area.SendMessage("FixedUpdate");
            Check(Vector2.Distance(_body.position, expected) < 0.002f, "边界位置映射 " + expected + " 实际 " + _body.position);
            Check(Vector2.Distance(_body.velocity, velocity) < 0.001f, "保留移动方向与速度");
            Vector2 landed = _body.position;
            _area.SendMessage("FixedUpdate");
            Check(_body.position == landed, "落点不立即二次传送");
            _body.velocity = Vector2.zero;
        }
        private static void Move(Vector2 position)
        {
            _body.position = position;
            _body.transform.position = position;
            _body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    }
}
