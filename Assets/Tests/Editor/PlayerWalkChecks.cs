using System;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在临时角色上验证真实 Animator 与感官切换，不修改场景或存档。</summary>
    public static class PlayerWalkChecks
    {
        private const string Pending = "Perception.PlayerWalkChecks";
        [MenuItem("Perception/人物/验证四方向行走动画")]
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
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }
        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            EditorApplication.update -= Tick;
            GameObject root = null;
            float oldTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 1;
                var original = Object.FindObjectOfType<PlayerAppearance>(true);
                var data = new SerializedObject(original);
                var sprite = (Sprite)data.FindProperty("_visionSprite").objectReferenceValue;
                root = new GameObject("Walk Checks"); root.SetActive(false);
                var motor = root.AddComponent<ActorMotor2D>();
                var senses = root.AddComponent<SenseController>();
                var diamond = root.AddComponent<DiamondVisual>();
                var appearance = root.AddComponent<PlayerAppearance>();
                var child = new GameObject("Sprite"); child.transform.SetParent(root.transform);
                var renderer = child.AddComponent<SpriteRenderer>(); renderer.sprite = sprite;
                var animator = child.AddComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerWalkSetup.Controller);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var driver = root.AddComponent<PlayerWalkAnimator>();
                Set(appearance, "_senses", senses); Set(appearance, "_diamond", diamond);
                Set(appearance, "_visionSprite", sprite); Set(appearance, "_renderer", renderer);
                Set(driver, "_motor", motor); Set(driver, "_animator", animator);
                root.SetActive(true);
                Check(!renderer.enabled && diamond.enabled, "无视觉显示菱形");
                senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
                Check(renderer.enabled && !diamond.enabled, "开启视觉显示角色");
                var update = typeof(PlayerWalkAnimator).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                var sample = typeof(PlayerWalkAnimator).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                var body = root.GetComponent<Rigidbody2D>();
                var inputs = new[] { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
                var names = new[] { "Down", "Up", "Left", "Right" };
                for (int i = 0; i < 4; i++)
                {
                    motor.SetMoveIntent(inputs[i]);
                    body.velocity = inputs[i] * 4f;
                    sample.Invoke(driver, null); update.Invoke(driver, null);
                    Check(!animator.GetBool("Walking"), "有输入但顶墙时停步 " + names[i]);
                    body.position += inputs[i] * 0.08f;
                    sample.Invoke(driver, null);
                    update.Invoke(driver, null); animator.Update(0); animator.Update(0.01f);
                    Check(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk" + names[i]), "真实位移决定方向 " + names[i]);
                    animator.Update(0.21f);
                    Check(renderer.sprite.name == names[i] + "_1", "真实动画推进帧 " + names[i]);
                    motor.Stop(); sample.Invoke(driver, null); update.Invoke(driver, null); animator.Update(0); animator.Update(0.01f);
                    Check(renderer.sprite.name == names[i] + "_0", "停步站立 " + names[i]);
                }
                body.position += new Vector2(-0.08f, 0.08f); sample.Invoke(driver, null); update.Invoke(driver, null);
                Check(animator.GetInteger("Direction") == 3, "等分量沿用上次右朝向");
                body.position += new Vector2(-0.016f, 0.08f); sample.Invoke(driver, null); update.Invoke(driver, null);
                Check(animator.GetInteger("Direction") == 1, "较大竖直分量优先");
                body.position += new Vector2(-0.08f, 0.016f); sample.Invoke(driver, null); update.Invoke(driver, null);
                Check(animator.GetInteger("Direction") == 2, "较大水平分量优先");
                animator.Update(0); animator.Update(0.21f);
                var frame = renderer.sprite;
                senses.TrySetEnabled(SenseKind.Vision, false);
                senses.TrySetEnabled(SenseKind.Vision, true);
                Check(renderer.sprite == frame, "视觉切换不覆盖动画帧");
                Time.timeScale = 0; motor.Stop(); update.Invoke(driver, null);
                Check(animator.GetBool("Walking"), "暂停不改变当前动画参数");
                Time.timeScale = 1; body.position += Vector2.right * 20;
                sample.Invoke(driver, null); update.Invoke(driver, null);
                Check(!animator.GetBool("Walking") && animator.GetInteger("Direction") == 2, "传送不走路且保留朝向");
                Debug.Log("PLAYER_WALK_CHECKS_PASS：真实位移、顶墙停步、四向帧推进、斜向、传送、感官显隐与暂停检查通过。");
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                Time.timeScale = oldTimeScale;
                SessionState.SetBool(Pending, false);
                EditorApplication.ExitPlaymode();
            }
        }
        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Check(bool result, string label)
        {
            if (!result) throw new Exception("PLAYER_WALK_CHECKS_FAIL：" + label);
        }
    }
}
