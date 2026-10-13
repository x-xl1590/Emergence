using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在临时 Play 状态验证天气碰撞与切换，不保存运行时机关、位置或感官。</summary>
    public static class WeatherChecks
    {
        private const string Pending = "Perception.WeatherChecks";
        private static double _started;
        private static bool _checked;
        private static int _samples;
        private static float _frameSeconds;
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Perception/验证/关卡天气弹幕")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveOpenScenes()) return;
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            // 仅修改运行时实例，不覆盖用户的开场测试开关或存档槽。
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            typeof(LevelFlow).GetField("_skipOpening", Private).SetValue(flow, true);
            var prelude = Object.FindObjectOfType<OpeningPrelude>(true);
            if (prelude != null) prelude.enabled = false;
            foreach (var save in Object.FindObjectsOfType<GameSaveController>(true)) save.enabled = false;
            _started = EditorApplication.timeSinceStartup; _checked = false; _samples = 0; _frameSeconds = 0f;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (!_checked)
                {
                    var flow = Object.FindObjectOfType<LevelFlow>();
                    if (flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                    CheckRules();
                    // 留出采样时间，同时让 Game 视图显示已接入的第五关天气，便于检查可读性。
                    var player = Object.FindObjectOfType<PlayerController>();
                    player.GetComponent<Rigidbody2D>().position = new Vector2(198f, 20f);
                    player.GetComponent<Health>().Revive(30f);
                    var senses = player.GetComponent<SenseController>();
                    senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
                    var camera = Camera.main;
                    camera.GetComponent<PlayerCameraFollow>().enabled = false;
                    camera.transform.position = new Vector3(198f, 20f, -10f); camera.orthographicSize = 3f;
                    _checked = true; _started = EditorApplication.timeSinceStartup;
                }
                if (Time.unscaledDeltaTime > 0f) { _samples++; _frameSeconds += Time.unscaledDeltaTime; }
                if (EditorApplication.timeSinceStartup - _started < 12) return;
                var emitters = Object.FindObjectsOfType<AmbientProjectileEmitter>().Where(e => e.enabled).ToArray();
                int alive = emitters.Sum(e => e.AliveCount);
                Check(alive > 0, "天气没有产生在场弹丸");
                string report = "WEATHER_CHECKS_PASS：统一环境挡弹开关、已有与新雨雪花及旧弹幕立即响应、关闭开关仍挡箱、关闭的门挡弹、触觉扣血、闭眼隐藏、范围回收、双向天气切换及旧弹丸保留。\n" +
                    "活动发射器=" + emitters.Length + "，12 秒后弹丸=" + alive + "，编辑器采样平均帧时间=" + (_frameSeconds / Mathf.Max(1, _samples) * 1000f).ToString("F1") + "ms（非发布性能基准）";
                File.WriteAllText("Logs/PresentationIntegration/weather-checks.txt", report);
                Debug.Log(report); Finish();
            }
            catch (Exception ex)
            {
                File.WriteAllText("Logs/PresentationIntegration/weather-checks.txt", ex.ToString());
                Debug.LogException(ex); Finish();
            }
        }

        private static void CheckRules()
        {
            var world = Object.FindObjectOfType<WorldVisualGroup>();
            var environment = world.GetComponent<ProjectileEnvironmentCollision>();
            Check(environment != null && environment.EnvironmentBlocksProjectiles, "缺少默认开启的环境挡弹组件");
            environment.EnvironmentBlocksProjectiles = false;
            var player = Object.FindObjectOfType<PlayerController>();
            player.GetComponent<PlayerInputReader>().enabled = false;
            player.GetComponent<ActorMotor2D>().Stop();
            var senses = player.GetComponent<SenseController>();
            var health = player.GetComponent<Health>();
            var body = player.GetComponent<Rigidbody2D>(); body.position = new Vector2(1000, 1000);
            var wall = new GameObject("Weather Check Wall", typeof(BoxCollider2D));
            wall.transform.position = new Vector3(999.4f, 1000f); wall.GetComponent<BoxCollider2D>().size = new Vector2(.1f, 2f);
            var box = new GameObject("Weather Check Box", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PushableBox));
            box.transform.position = new Vector3(1002f, 1000f); box.GetComponent<BoxCollider2D>().size = new Vector2(.4f, .4f);
            box.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            var controller = Object.FindObjectOfType<PressurePlateWeather>();
            var data = new SerializedObject(controller);
            var source = (DualPlateCharge)data.FindProperty("_source").objectReferenceValue;
            var sourceData = new SerializedObject(source);
            var door = (Door)sourceData.FindProperty("_door").objectReferenceValue;
            var blocker = (Collider2D)new SerializedObject(door).FindProperty("_blocker").objectReferenceValue;
            blocker.transform.position = new Vector3(1001, 1000); blocker.enabled = true;
            Physics2D.SyncTransforms();
            AmbientProjectile Fire(string name, Vector2 origin, Vector2 velocity)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/" + name + ".prefab");
                var p = Object.Instantiate(prefab, origin, Quaternion.identity).GetComponent<AmbientProjectile>();
                p.Launch(velocity, 5, world, null, Color.white, 1, 0); return p;
            }
            senses.TrySetEnabled(SenseKind.Touch, false); health.Revive(0); world.SetVisible(false);
            var bullet = Fire("Weatherrain", new Vector2(998.9f,1000), Vector2.right * 200);
            Check(bullet.GetComponentsInChildren<SpriteRenderer>(true).All(r => r.forceRenderingOff), "闭眼弹丸可见");
            Check(bullet.GetComponentsInChildren<SpriteRenderer>(true).Length == 1, "弹丸预建了碎片");
            bullet.SendMessage("FixedUpdate");
            Check(!bullet.IsFlying && bullet.transform.position.x > 1001.5f && health.CurrentHealth == health.MaxHealth, "未穿过墙、玩家和门击中后方箱子");
            senses.Unlock(SenseKind.Touch); senses.TrySetEnabled(SenseKind.Touch, true);
            bullet = Fire("Weatherrain", new Vector2(999.6f,1000), Vector2.right * 200); bullet.SendMessage("FixedUpdate");
            Check(!bullet.IsFlying && health.CurrentHealth == health.MaxHealth - 1, "触觉开启未扣一点生命");
            senses.TrySetEnabled(SenseKind.Touch, false);
            foreach (string name in new[] { "Weatherrain", "Weathersnow", "Weatherpetal", "AmbientProjectile" })
            {
                // 先生成再切换：证明已在飞的弹丸也读取当前开关，而非只在生成时复制值。
                environment.EnvironmentBlocksProjectiles = false;
                bullet = Fire(name, new Vector2(998.9f,1000), Vector2.right * 200);
                environment.EnvironmentBlocksProjectiles = true; bullet.SendMessage("FixedUpdate");
                Check(!bullet.IsFlying && bullet.transform.position.x < 999.5f, name + " 开启后没有立即挡墙");
                bullet = Fire(name, new Vector2(998.9f,1000), Vector2.right * 200);
                environment.EnvironmentBlocksProjectiles = false; bullet.SendMessage("FixedUpdate");
                Check(!bullet.IsFlying && bullet.transform.position.x > 1001.5f, name + " 关闭后没有穿环境并被箱子挡住");
            }
            environment.EnvironmentBlocksProjectiles = true;
            bullet = Fire("Weatherrain", new Vector2(1000.5f,1000), Vector2.right * 200); bullet.SendMessage("FixedUpdate");
            Check(!bullet.IsFlying && bullet.transform.position.x < 1001.5f, "开启环境碰撞后门未挡弹");
            bullet = Fire("AmbientProjectile", new Vector2(998.9f,1000), Vector2.right * 200); bullet.SendMessage("FixedUpdate");
            Check(!bullet.IsFlying && bullet.transform.position.x < 999.5f, "旧弹幕失去挡墙规则");
            bullet = Fire("Weatherrain", new Vector2(2000.5f,2000.5f), Vector2.right * 200);
            bullet.SetFlightBounds(new Rect(2000,2000,1,1)); bullet.SendMessage("FixedUpdate"); Check(!bullet.IsFlying, "弹丸超出天气区域未回收");
            var rain = (GameObject)data.FindProperty("_rain").objectReferenceValue;
            var snow = (GameObject)data.FindProperty("_snow").objectReferenceValue;
            var petals = (GameObject)data.FindProperty("_petals").objectReferenceValue;
            var a = (PressurePlate)sourceData.FindProperty("_plateA").objectReferenceValue;
            var b = (PressurePlate)sourceData.FindProperty("_plateB").objectReferenceValue;
            var pressed = typeof(PressurePlate).GetField("<IsPressed>k__BackingField", Private);
            var survivor = rain.GetComponentInChildren<AmbientProjectileEmitter>().Emit();
            Check(survivor != null, "无法发射用于检查保留的旧弹丸");
            foreach (int count in new[] { 0, 1, 2, 1, 0 })
            {
                pressed.SetValue(a, count > 0); pressed.SetValue(b, count > 1); controller.SendMessage("Update");
                Check(controller.CurrentWeather == count && rain.activeSelf == (count == 0) && snow.activeSelf == (count == 1) && petals.activeSelf == (count == 2), "天气组切换错误");
                Check(survivor != null && survivor.IsFlying, "换天气清除了旧弹丸");
            }
            Object.Destroy(wall); Object.Destroy(box);
        }

        private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        private static void Finish()
        {
            SessionState.SetBool(Pending, false); EditorApplication.update -= Tick;
            Time.timeScale = 1f; EditorApplication.ExitPlaymode();
        }
    }
}
