using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>临时物理夹具验证挤出、墙角、薄墙、实体阻挡和配对恢复；退出 Play 后不保留对象。</summary>
    public static class TouchPushChecks
    {
        private const string Pending = "Perception.TouchPushChecks";
        private static double _started;
        private static GameObject _root;
        private static Rigidbody2D _playerBody, _boxBody;
        private static ActorMotor2D _motor;
        private static SenseController _senses;
        private static TouchInteractor _touch;
        private static PushableBox _box;
        private static Collider2D _playerCollider, _boxCollider;
        private static readonly Vector2 Origin = new Vector2(5000, 5000);

        [MenuItem("Perception/触觉/验证箱内挤出 %&b")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(Pending, true);
            Attach();
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        private static void Restore() { if (SessionState.GetBool(Pending, false)) Attach(); }
        private static void Attach()
        {
            _started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }
        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            var flow = Object.FindObjectOfType<LevelFlow>();
            if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing)
            {
                if (EditorApplication.timeSinceStartup - _started > 90) Finish();
                return;
            }
            var mode = Physics2D.simulationMode;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.Script;
                Build();
                StartPush(Vector2.right);
                Steps(90);
                Check(_boxBody.position.x > Origin.x + 0.5f && _boxBody.position.x <= Origin.x + 0.655f, "开阔位置短推有距离上限");
                Check(!_box.IsPushing && _boxBody.velocity.sqrMagnitude < 0.001f, "短推完成不遗留速度");
                Check(Vector2.Distance(_playerBody.position, Origin) < 0.005f, "不弹飞玩家");
                Check(!Physics2D.GetIgnoreCollision(_playerCollider, _boxCollider), "分离后恢复碰撞");

                Reset();
                // 紧贴左边界，向右应能救出；沿上边界平移不应错误判为向墙内推进。
                var corner = Wall(Origin + new Vector2(-0.355f, 0), new Vector2(0.1f, 2));
                var ceiling = Wall(Origin + new Vector2(0.4f, 0.355f), new Vector2(2, 0.1f));
                StartPush(Vector2.left);
                Steps(90);
                Check(_boxBody.position.x > Origin.x + 0.25f && _boxBody.position.y < Origin.y - 0.25f, "面向墙内也自动从左上墙角向右下挤出");
                Object.DestroyImmediate(corner);
                Object.DestroyImmediate(ceiling);

                Reset();
                var wall = Wall(Origin + new Vector2(0.50f, 0), new Vector2(0.03f, 2));
                StartPush(Vector2.right);
                Steps(90);
                Check(_boxBody.position.x < Origin.x - 0.5f, "自动远离右侧墙壁而非沿面向撞墙");
                Check(Vector2.Distance(_playerBody.position, Origin) < 0.005f, "自动选向不弹飞玩家");
                Reset();
                SetFloat(_touch, "_pushSpeed", 100f);
                SetFloat(_touch, "_pushDistance", 2f);
                StartPush(Vector2.right, false);
                Steps(30);
                Check(_boxBody.position.x <= Origin.x + 0.19f, "高速遇薄墙不穿透");
                Check(_boxCollider.Distance(_playerCollider).isOverlapped && Physics2D.GetIgnoreCollision(_playerCollider, _boxCollider), "被挡仍重叠时继续忽略玩家配对");
                Check(Vector2.Distance(_playerBody.position, Origin) < 0.005f, "被挡不把玩家弹走");
                _playerBody.position = Origin + Vector2.left * 2;
                Physics2D.SyncTransforms();
                _touch.Refresh();
                Check(!Physics2D.GetIgnoreCollision(_playerCollider, _boxCollider), "玩家离开后恢复被延迟的配对");
                Object.DestroyImmediate(wall);

                Reset();
                var other = new GameObject("Blocking Box", typeof(Rigidbody2D), typeof(BoxCollider2D));
                other.transform.SetParent(_root.transform);
                other.transform.position = Origin + new Vector2(0.72f, 0);
                other.GetComponent<Rigidbody2D>().gravityScale = 0;
                other.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
                other.GetComponent<BoxCollider2D>().size = new Vector2(0.6f, 0.6f);
                Physics2D.SyncTransforms();
                StartPush(Vector2.right, false);
                Steps(30);
                Check(_boxBody.position.x <= Origin.x + 0.125f, "其他实体箱子阻挡短推");
                Object.DestroyImmediate(other);

                Reset();
                _motor.Face(Vector2.up);
                _motor.Stop();
                Check(_motor.FacingDirection == Vector2.up, "静止保留最后朝向");
                StartPush(_motor.FacingDirection);
                Check(!_box.TryPush(Vector2.left, 100, 5), "快速重复请求不叠加短推");
                Steps(90);
                Check(_boxBody.position.y > Origin.y + 0.5f && Mathf.Abs(_boxBody.position.x - Origin.x) < 0.005f, "沿指定面向而非中心连线推出");
                Reset();
                // 关闭触觉不主动产生推进；普通接触也不应重复触发短推。
                Steps(5);
                Check(!_box.IsPushing && Vector2.Distance(_boxBody.position, Origin) < 0.005f, "关闭触觉保持穿箱且不推箱");
                Debug.Log("TOUCH_PUSH_PASS：朝向/静止、限距短推、墙角脱困、高速薄墙、箱子阻挡、不弹飞玩家、延迟碰撞恢复和重复请求通过。");
            }
            catch (Exception error) { Debug.LogError("TOUCH_PUSH_FAIL：" + error); }
            finally
            {
                if (_root != null) Object.DestroyImmediate(_root);
                Physics2D.simulationMode = mode;
                Finish();
            }
        }
        private static void Build()
        {
            _root = new GameObject("Touch Push Test Objects");
            var player = new GameObject("Test Player");
            player.SetActive(false);
            player.transform.SetParent(_root.transform);
            player.transform.position = Origin;
            _playerBody = player.AddComponent<Rigidbody2D>();
            _playerCollider = player.AddComponent<CircleCollider2D>();
            ((CircleCollider2D)_playerCollider).radius = 0.12f;
            _motor = player.AddComponent<ActorMotor2D>();
            _senses = player.AddComponent<SenseController>();
            _touch = player.AddComponent<TouchInteractor>();
            player.SetActive(true);
            _senses.Unlock(SenseKind.Touch);
            _senses.TrySetEnabled(SenseKind.Touch, false);
            var box = new GameObject("Test Box");
            box.SetActive(false);
            box.transform.SetParent(_root.transform);
            box.transform.position = Origin;
            _boxBody = box.AddComponent<Rigidbody2D>();
            _boxBody.drag = 8;
            _boxCollider = box.AddComponent<BoxCollider2D>();
            ((BoxCollider2D)_boxCollider).size = new Vector2(0.6f, 0.6f);
            _box = box.AddComponent<PushableBox>();
            box.SetActive(true);
            Physics2D.SyncTransforms();
            _touch.Refresh();
        }
        private static void Reset()
        {
            _senses.TrySetEnabled(SenseKind.Touch, false);
            _box.gameObject.SetActive(false);
            _boxBody.transform.position = Origin;
            _boxBody.position = Origin;
            _playerBody.transform.position = Origin;
            _playerBody.position = Origin;
            _playerBody.velocity = Vector2.zero;
            _boxBody.velocity = Vector2.zero;
            _box.gameObject.SetActive(true);
            SetFloat(_touch, "_pushSpeed", 3);
            SetFloat(_touch, "_pushDistance", 0.65f);
            Physics2D.SyncTransforms();
            _touch.Refresh();
        }
        private static void StartPush(Vector2 direction, bool automatic = true)
        {
            _motor.Face(direction);
            Physics2D.SyncTransforms();
            float speed = new SerializedObject(_touch).FindProperty("_pushSpeed").floatValue;
            float distance = new SerializedObject(_touch).FindProperty("_pushDistance").floatValue;
            if (!automatic) SetFloat(_touch, "_pushSpeed", 0);
            _senses.TrySetEnabled(SenseKind.Touch, true);
            if (!automatic)
            {
                SetFloat(_touch, "_pushSpeed", speed);
                _box.TryPush(direction, speed, distance);
            }
            Check(Physics2D.GetIgnoreCollision(_playerCollider, _boxCollider), "启动前保留玩家重叠保护");
        }
        private static void Steps(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _touch.Refresh();
                _motor.SendMessage("FixedUpdate");
                _box.SendMessage("FixedUpdate");
                Physics2D.Simulate(Time.fixedDeltaTime);
            }
            _touch.Refresh();
        }
        private static GameObject Wall(Vector2 position, Vector2 size)
        {
            var wall = new GameObject("Test Obstacle", typeof(BoxCollider2D));
            wall.transform.SetParent(_root.transform);
            wall.transform.position = position;
            wall.GetComponent<BoxCollider2D>().size = size;
            Physics2D.SyncTransforms();
            return wall;
        }
        private static void SetFloat(Object target, string field, float value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        private static void Finish()
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.update -= Tick;
            EditorApplication.ExitPlaymode();
        }
    }
}
