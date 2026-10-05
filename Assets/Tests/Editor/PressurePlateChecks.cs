using System;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离工程中的真实 2D 物理与生命周期检查，不保存测试场景。</summary>
    public static class PressurePlateChecks
    {
        private static double _started;

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离批处理使用。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("World", typeof(WorldVisualGroup));
            Selection.activeGameObject = null;
            PressurePlateSetup.Install();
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
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("机关检查进入 Play Mode 超时。");
                if (!EditorApplication.isPlaying) return;
                RunChecks();
                EditorApplication.update -= Tick;
                Debug.Log("PRESSURE_PLATE_PASS：场景工具接线、真实重叠、多实体多碰撞体、传送、禁用、销毁、防夹、多来源、遮挡和显隐通过。");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static void RunChecks()
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            var plate = Object.FindObjectOfType<PressurePlate>();
            var door = Object.FindObjectOfType<Door>();
            var group = Object.FindObjectOfType<WorldVisualGroup>();
            var doorData = new SerializedObject(door);
            var blocker = (Collider2D)doorData.FindProperty("_blocker").objectReferenceValue;
            var visual = (SpriteRenderer)doorData.FindProperty("_visual").objectReferenceValue;
            var actor = Actor("玩家实体", new Vector2(-3, 0));
            var other = Actor("怪物实体", new Vector2(-4, 0));
            Step(plate, door);
            Check(!plate.IsPressed && !door.IsOpen && blocker.enabled, "空板关门");
            Check(BlocksDoor(), "关闭的门遮挡视觉线段");
            Move(actor, Vector2.zero);
            Step(plate, door);
            Check(plate.IsPressed && door.IsOpen && !blocker.enabled && !visual.enabled, "踩板开门");
            Check(!BlocksDoor(), "打开的门不再遮挡视觉");

            // 一个角色多个碰撞体，移除其中一个不能释放仍被占用的板。
            var secondCollider = actor.gameObject.AddComponent<BoxCollider2D>();
            secondCollider.size = Vector2.one * 0.2f;
            actor.GetComponent<CircleCollider2D>().enabled = false;
            Step(plate, door);
            Check(plate.IsPressed, "多碰撞体仍占用");
            Move(other, new Vector2(0.3f, 0));
            Move(actor, new Vector2(-3, 0));
            Step(plate, door);
            Check(plate.IsPressed && door.IsOpen, "另一实体留在板上仍开门");
            other.simulated = false;
            Step(plate, door);
            Check(!plate.IsPressed && !door.IsOpen, "死亡暂停物理后释放");
            other.simulated = true;
            Step(plate, door);
            Check(door.IsOpen, "恢复物理后重新占用");

            Move(actor, new Vector2(2, 0));
            Move(other, new Vector2(-4, 0));
            Step(plate, door);
            Check(!plate.IsPressed && door.IsOpen, "松板但门洞有人时延迟关闭");
            actor.gameObject.SetActive(false);
            Step(plate, door);
            Check(!door.IsOpen, "门洞实体禁用后关门");
            actor.gameObject.SetActive(true);
            Move(actor, new Vector2(1.65f, 0));
            Step(plate, door);
            Check(!door.IsOpen, "接近关闭的门不能自动开门");
            Move(actor, Vector2.zero);
            Step(plate, door);
            plate.enabled = false;
            Step(plate, door);
            Check(!door.IsOpen, "压力板禁用撤回信号");
            plate.enabled = true;
            Step(plate, door);
            Check(door.IsOpen, "板重新启用时恢复占用");
            Object.DestroyImmediate(actor.gameObject);
            Step(plate, door);
            Check(!door.IsOpen, "实体销毁不留下占用");

            var extra = Object.Instantiate(plate.gameObject, new Vector3(-2, 0, 0), Quaternion.identity).GetComponent<PressurePlate>();
            Move(other, new Vector2(-2, 0));
            Physics2D.SyncTransforms();
            extra.SendMessage("FixedUpdate");
            Step(plate, door);
            Check(door.IsOpen, "第二块板可独立开门");
            group.SetVisible(false);
            Move(other, new Vector2(-4, 0));
            Physics2D.SyncTransforms();
            extra.SendMessage("FixedUpdate");
            Step(plate, door);
            Check(!door.IsOpen && visual.forceRenderingOff && blocker.enabled, "闭眼关门保持隐藏且碰撞有效");
            group.SetVisible(true);
            Check(visual.enabled && !visual.forceRenderingOff, "睁眼显示关闭的门");
            Move(other, Vector2.zero);
            Step(plate, door);
            group.SetVisible(false);
            group.SetVisible(true);
            Check(!visual.enabled && door.IsOpen, "反复显隐不会重新显示打开的门");
            Object.DestroyImmediate(plate.gameObject);
            Step(null, door);
            Check(!door.IsOpen, "压力板销毁撤回信号");

            bool BlocksDoor()
            {
                var filter = new ContactFilter2D { useTriggers = false };
                filter.SetLayerMask(1 << LayerMask.NameToLayer("VisionBlocker"));
                return Physics2D.Linecast(new Vector2(1, 0), new Vector2(3, 0), filter, new RaycastHit2D[1]) > 0;
            }
        }

        private static Rigidbody2D Actor(string name, Vector2 position)
        {
            var item = new GameObject(name, typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(ActorMotor2D));
            item.GetComponent<CircleCollider2D>().radius = 0.1f;
            var body = item.GetComponent<Rigidbody2D>();
            Move(body, position);
            return body;
        }

        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.position = position;
            body.transform.position = position;
        }

        private static void Step(PressurePlate plate, Door door)
        {
            Physics2D.SyncTransforms();
            Physics2D.Simulate(0.02f);
            if (plate != null && plate.enabled) plate.SendMessage("FixedUpdate");
            door.SendMessage("FixedUpdate");
            Physics2D.SyncTransforms();
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("机关验证失败：" + message);
        }
    }
}
