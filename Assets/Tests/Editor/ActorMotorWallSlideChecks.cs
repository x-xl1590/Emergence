using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离空场景运行真实 2D 解算，比较旧摩擦卡墙与修复结果；不保存正式场景。</summary>
    public static class ActorMotorWallSlideChecks
    {
        private static readonly List<string> Results = new List<string>();
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly MethodInfo StepMotor = typeof(ActorMotor2D).GetMethod("FixedUpdate", Private);
        private static double _started;

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("只允许在 Logs 下的隔离批处理工程运行。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Results.Clear();
            _started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying && EditorApplication.timeSinceStartup - _started < 60) return;
            EditorApplication.update -= Tick;
            int exit = 0;
            var oldMode = Physics2D.simulationMode;
            try
            {
                Check(EditorApplication.isPlaying, "成功进入隔离 Play Mode");
                Physics2D.simulationMode = SimulationMode2D.Script;
                float oldDistance = Slide(false, 0, false, false, new Vector2(1, .2f));
                float newDistance = Slide(true, 0, false, false, new Vector2(1, .2f));
                Check(oldDistance < newDistance * .3f, $"复现旧版低角度卡墙：旧 {oldDistance:F4}，新 {newDistance:F4}");
                Slide(true, 0, false, true, Vector2.one);
                Slide(true, 90, false, false, new Vector2(1, -.2f));
                Slide(true, 30, false, true, new Vector2(1, .2f));
                Slide(true, 0, true, false, new Vector2(1, .2f));
                MovementAndCorner();
                PushAndIgnore();
                MaterialLifetime();
                Results.Add("ACTOR_WALL_SLIDE_PASS");
            }
            catch (Exception error)
            {
                exit = 1;
                Results.Add(error.ToString());
                Debug.LogException(error);
            }
            finally { Physics2D.simulationMode = oldMode; }
            Directory.CreateDirectory("Logs/ActorMotorWallSlide");
            File.WriteAllLines("Logs/ActorMotorWallSlide/results.txt", Results);
            Debug.Log(string.Join("\n", Results));
            EditorApplication.Exit(exit);
        }

        private static GameObject Rig(out ActorMotor2D motor, bool prevent = true, bool circle = false)
        {
            var root = new GameObject("Motor Test Rig");
            root.SetActive(false);
            var actor = new GameObject("Actor");
            actor.transform.SetParent(root.transform);
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 0;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (circle) actor.AddComponent<CircleCollider2D>().radius = .5f;
            else actor.AddComponent<BoxCollider2D>().size = Vector2.one;
            motor = actor.AddComponent<ActorMotor2D>();
            typeof(ActorMotor2D).GetField("_preventWallSticking", Private).SetValue(motor, prevent);
            return root;
        }

        private static BoxCollider2D Wall(GameObject root, Vector2 position, Vector2 size)
        {
            var wall = new GameObject("Wall");
            wall.transform.SetParent(root.transform);
            wall.transform.position = position;
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = size;
            return collider;
        }

        private static void Step(ActorMotor2D motor, int count)
        {
            Physics2D.SyncTransforms();
            for (int i = 0; i < count; i++)
            {
                StepMotor.Invoke(motor, null);
                Physics2D.Simulate(.02f);
            }
        }

        private static float Slide(bool prevent, float angle, bool composite, bool circle, Vector2 input)
        {
            var root = Rig(out var motor, prevent, circle);
            try
            {
                var rotation = Quaternion.Euler(0, 0, angle);
                Vector2 normal = rotation * Vector2.right;
                Vector2 tangent = rotation * Vector2.up;
                var wall = Wall(root, normal, new Vector2(1, 40));
                wall.transform.rotation = rotation;
                if (composite)
                {
                    wall.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
                    wall.gameObject.AddComponent<CompositeCollider2D>();
                    wall.usedByComposite = true;
                }
                root.SetActive(true);
                motor.SetMoveIntent(normal);
                Step(motor, 10);
                var body = motor.GetComponent<Rigidbody2D>();
                Vector2 start = body.position;
                Vector2 intent = rotation * input.normalized;
                motor.SetMoveIntent(intent);
                Step(motor, 50);
                float distance = Vector2.Dot(body.position - start, tangent);
                float expected = input.normalized.y * motor.MoveSpeed;
                if (prevent)
                {
                    Check(Mathf.Abs(distance - expected) < .035f,
                        $"沿墙保留切向速度 angle={angle}, composite={composite}, circle={circle}: {distance:F4}/{expected:F4}");
                    Check(Vector2.Dot(body.position, normal) < .025f, "贴墙移动没有穿墙");
                }
                return Mathf.Abs(distance);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void MovementAndCorner()
        {
            var root = Rig(out var motor);
            try
            {
                root.SetActive(true);
                var body = motor.GetComponent<Rigidbody2D>();
                motor.SetMoveIntent(new Vector2(.2f, 0)); Step(motor, 50);
                Check(Mathf.Abs(body.position.x - .8f) < .02f, "摇杆小幅输入不归一化放大");
                body.position = Vector2.zero;
                motor.SetMoveIntent(Vector2.one, 1.6f); Step(motor, 50);
                Check(Mathf.Abs(body.position.magnitude - 6.4f) < .03f, "疾跑与斜向限速保留");
                motor.Stop(); Step(motor, 5);
                Check(body.velocity.sqrMagnitude < .0001f, "松开立即停止，无惯性滑行");
                body.position = Vector2.zero;
                Wall(root, Vector2.right, new Vector2(1, 40));
                Wall(root, Vector2.up, new Vector2(40, 1));
                motor.SetMoveIntent(Vector2.one); Step(motor, 100);
                Check(body.position.magnitude < .04f, "凹墙角双轴阻挡，不挤穿/抖动爬墙");
                motor.SetMoveIntent(Vector2.left); Step(motor, 25);
                Check(body.position.x < -1.9f && Mathf.Abs(body.position.y) < .04f, "反向离墙立即恢复");
                motor.enabled = false;
                Check(body.velocity == Vector2.zero, "禁用电机清零速度");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void PushAndIgnore()
        {
            var root = Rig(out var motor);
            try
            {
                var box = Wall(root, Vector2.right, Vector2.one);
                var boxBody = box.gameObject.AddComponent<Rigidbody2D>();
                boxBody.gravityScale = 0; boxBody.freezeRotation = true; boxBody.mass = 2; boxBody.drag = 8;
                root.SetActive(true);
                var body = motor.GetComponent<Rigidbody2D>();
                motor.SetMoveIntent(Vector2.right); Step(motor, 50);
                Check(boxBody.position.x > 2 && body.position.x > 1, "正面法向作用力保留，仍可推动实体箱子");
                motor.Stop(); body.position = Vector2.zero; boxBody.position = Vector2.right; boxBody.velocity = Vector2.zero;
                Wall(root, new Vector2(2, 0), Vector2.one);
                motor.SetMoveIntent(Vector2.right); Step(motor, 100);
                Check(body.position.x < .08f && boxBody.position.x < 1.08f, "箱子顶墙时玩家和箱子均不能穿过");
                var actorCollider = motor.GetComponent<Collider2D>();
                Physics2D.IgnoreCollision(actorCollider, box, true);
                Step(motor, 8);
                Check(body.position.x > .45f && Physics2D.GetIgnoreCollision(actorCollider, box), "原触觉碰撞忽略仍然有效");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void MaterialLifetime()
        {
            var root = Rig(out var motor);
            var original = new PhysicsMaterial2D("Original") { friction = .6f, bounciness = .25f };
            try
            {
                var body = motor.GetComponent<Rigidbody2D>();
                var collider = motor.GetComponent<Collider2D>();
                body.sharedMaterial = original; collider.sharedMaterial = original;
                var child = new GameObject("Independent Body"); child.transform.SetParent(motor.transform);
                child.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
                var separate = child.AddComponent<BoxCollider2D>(); separate.sharedMaterial = original;
                var trigger = motor.gameObject.AddComponent<CircleCollider2D>(); trigger.isTrigger = true; trigger.sharedMaterial = original;
                root.SetActive(true);
                Check(body.sharedMaterial.friction == 0 && collider.sharedMaterial.friction == 0, "刚体及显式碰撞体材质都生效");
                Check(collider.sharedMaterial.bounciness == .25f && original.friction == .6f, "保留弹性，不修改共享材质资产");
                Check(separate.sharedMaterial == original && trigger.sharedMaterial == original, "子刚体和 Trigger 材质不受覆盖");
                for (int i = 0; i < 3; i++)
                {
                    motor.enabled = false;
                    Check(body.sharedMaterial == original && collider.sharedMaterial == original, "禁用还原原材质");
                    motor.enabled = true;
                    Check(body.sharedMaterial.friction == 0 && collider.sharedMaterial.friction == 0, "重新启用仍可沿墙");
                }
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(original); }
        }

        private static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            Results.Add("PASS " + description);
        }
    }
}
