using System;
using System.Collections;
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
    /// <summary>隔离工程中的摄像机视觉、碰撞许可及例外回归，不改正式场景或存档。</summary>
    public static class WatcherChecks
    {
        private static IEnumerator _routine;
        private static double _started;
        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("请在隔离批处理工程运行。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            _started = EditorApplication.timeSinceStartup;
            _routine = null;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 120) throw new Exception("摄像机视觉检查超时");
                if (!EditorApplication.isPlaying) return;
                if (_routine == null) _routine = CheckAll();
                if (_routine.MoveNext()) return;
                Debug.Log("WATCHER_CAMERA_PASS：摄像机矩形/缩放/比例/离屏/背面、无墙体遮挡、普通与巡逻怪物无视觉穿透免伤、重叠开启伤害/保护/分离恢复、陷阱与石天使例外、生命周期通过。");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }
        private static IEnumerator CheckAll()
        {
            var camera = new GameObject("Test Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 3; camera.aspect = 2;
            var player = new GameObject("Test Player", typeof(PlayerController), typeof(VisionSensor), typeof(Health), typeof(CircleCollider2D));
            player.GetComponent<PlayerInputReader>().enabled = false;
            player.GetComponent<CircleCollider2D>().radius = .25f;
            var body = player.GetComponent<Rigidbody2D>();
            var senses = player.GetComponent<SenseController>();
            var sensor = player.GetComponent<VisionSensor>();
            var health = player.GetComponent<Health>();
            var target = new GameObject("Target");
            target.transform.position = new Vector3(5, 2, 0);
            Check(!sensor.CanSee(target.transform), "未获得不可见");
            senses.Unlock(SenseKind.Vision);
            Check(!sensor.CanSee(target.transform), "已获得但关闭不可见");
            senses.TrySetEnabled(SenseKind.Vision, true);
            Check(sensor.CanSee(target.transform), "矩形角落可见");
            target.transform.position = new Vector3(0, 3.1f, 0);
            Check(!sensor.CanSee(target.transform), "上方离屏不可见");
            target.transform.position = new Vector3(6.1f, 0, 0);
            Check(!sensor.CanSee(target.transform), "右方离屏不可见");
            camera.aspect = 3;
            Check(sensor.CanSee(target.transform), "比例拓宽后可见");
            camera.orthographicSize = 1;
            Check(!sensor.CanSee(target.transform), "镜头放大缩小检测范围");
            camera.transform.position = new Vector3(6, 0, -10);
            Check(sensor.CanSee(target.transform), "检测中心随镜头而非玩家");
            target.transform.position = new Vector3(6, 0, -11);
            Check(!sensor.CanSee(target.transform), "镜头背面不可见");
            camera.transform.position = new Vector3(0, 0, -10); camera.orthographicSize = 3; camera.aspect = 2;
            target.transform.position = new Vector3(2, 0, 0);
            var wall = new GameObject("Wall", typeof(BoxCollider2D));
            wall.transform.position = Vector3.right;
            wall.GetComponent<BoxCollider2D>().size = new Vector2(.2f, 2);
            Physics2D.SyncTransforms();
            Check(sensor.CanSee(target.transform), "实体墙不遮挡");

            var enemy = Spawn("Watcher", sensor, Vector2.right * 2);
            var brain = enemy.GetComponent<EnemyBrain>();
            enemy.GetComponent<ActorMotor2D>().enabled = false;
            var attack = enemy.GetComponent<ContactAttack>();
            var collider = enemy.GetComponent<Collider2D>();
            var pc = player.GetComponent<Collider2D>();
            foreach (var step in Wait(.08f)) yield return step;
            Check(brain.CurrentState == EnemyBrain.State.Chase, "隔墙建立追逐");
            senses.TrySetEnabled(SenseKind.Vision, false);
            Move(enemy.GetComponent<Rigidbody2D>(), Vector2.zero);
            foreach (var step in Wait(.08f)) yield return step;
            Check(Physics2D.GetIgnoreCollision(collider, pc) && !health.IsDead, "无视觉重叠不挡路不受伤");
            Check(!Physics2D.GetIgnoreCollision(collider, wall.GetComponent<Collider2D>()), "怪物仍与墙碰撞");
            Check(brain.CurrentState == EnemyBrain.State.Idle, "关闭视觉失联");
            health.Revive(.2f);
            senses.TrySetEnabled(SenseKind.Vision, true);
            foreach (var step in Wait(.08f)) yield return step;
            Check(!health.IsDead && Physics2D.GetIgnoreCollision(collider, pc), "保护中重叠开眼不弹飞");
            Check(body.position.sqrMagnitude < .01f, "重叠不引起位置弹出");
            foreach (var step in Wait(.25f)) yield return step;
            Check(health.IsDead, "保护结束后重叠接触致死");
            Move(enemy.GetComponent<Rigidbody2D>(), Vector2.right * 2);
            health.Revive(0);
            foreach (var step in Wait(.08f)) yield return step;
            Check(!Physics2D.GetIgnoreCollision(collider, pc), "分离后恢复碰撞");
            for (int i = 0; i < 3; i++)
            {
                senses.TrySetEnabled(SenseKind.Vision, false);
                foreach (var step in Wait(.04f)) yield return step;
                Check(Physics2D.GetIgnoreCollision(collider, pc), "反复关闭穿透");
                attack.enabled = false;
                Check(!Physics2D.GetIgnoreCollision(collider, pc), "停用释放自己设置的碰撞对");
                attack.enabled = true;
            }
            enemy.SetActive(false);
            var patrolRoot = Spawn("PatrollingWatcher", sensor, new Vector2(-2, 0));
            var patrol = patrolRoot.GetComponentInChildren<ContactAttack>();
            foreach (var step in Wait(.08f)) yield return step;
            Check(Physics2D.GetIgnoreCollision(patrol.GetComponent<Collider2D>(), pc), "巡逻预制体继承视觉穿透");
            patrolRoot.SetActive(false);

            enemy.SetActive(true);
            Set(attack, "_requiresVision", false);
            Move(enemy.GetComponent<Rigidbody2D>(), Vector2.zero);
            foreach (var step in Wait(.08f)) yield return step;
            Check(!Physics2D.GetIgnoreCollision(collider, pc) && health.IsDead, "固定陷阱无视觉仍阻挡致死");
            enemy.SetActive(false); health.Revive(0);
            Object.Destroy(wall);

            var stoneRoot = Spawn("DarknessWatcher", sensor, new Vector2(10, 0), false);
            stoneRoot.SetActive(false);
            var stone = stoneRoot.GetComponentInChildren<DarknessWatcher>(true);
            var area = new GameObject("Fixed Area", typeof(BoxCollider2D)).GetComponent<BoxCollider2D>();
            area.transform.position = new Vector2(10, 0); area.size = new Vector2(8, 8); area.isTrigger = true;
            Set(stone, "_activityArea", area); Set(stone, "_observer", sensor);
            stone.GetComponent<DarknessWatcherPresenter>().enabled = false;
            stone.enabled = true;
            stoneRoot.SetActive(true);
            stone.GetComponent<ActorMotor2D>().enabled = false;
            Move(body, new Vector2(12, 0)); camera.transform.position = new Vector3(12, 0, -10);
            foreach (var step in Wait(.06f)) yield return step;
            Check(stone.IsActivated && !health.IsDead, "无视觉进入区域激活石天使");
            Check(!Physics2D.GetIgnoreCollision(stone.GetComponent<Collider2D>(), pc), "石天使无视觉保留实体");
            Move(body, stone.transform.position);
            foreach (var step in Wait(.08f)) yield return step;
            Check(health.IsDead, "石天使无视觉接触致死");
            Move(body, new Vector2(12, 0)); health.Revive(0);
            foreach (var step in Wait(.08f)) yield return step;
            senses.TrySetEnabled(SenseKind.Vision, true);
            Check(health.IsDead, "激活石天使在画面内开眼致死");
            Object.Destroy(target);
        }
        private static GameObject Spawn(string name, VisionSensor sensor, Vector2 position, bool activate = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/" + name + ".prefab");
            var holder = new GameObject("Inactive Spawn");
            holder.SetActive(false);
            var root = Object.Instantiate(prefab, position, Quaternion.identity, holder.transform);
            root.SetActive(false);
            root.transform.SetParent(null, true);
            foreach (var link in root.GetComponentsInChildren<VisionLink>(true)) link.Bind(sensor);
            Object.Destroy(holder);
            root.SetActive(activate);
            return root;
        }
        private static IEnumerable Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }
        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.position = position; body.transform.position = position; body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target); data.FindProperty(property).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Set(Object target, string property, bool value)
        {
            var data = new SerializedObject(target); data.FindProperty(property).boolValue = value; data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("视觉怪物验证失败：" + message);
        }
    }
}
