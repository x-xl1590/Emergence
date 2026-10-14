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
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class StarWeatherEffectsChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static double _start, _next;
        private static int _stage, _exit;
        private static bool _done;
        private static AmbientProjectile _star;
        private static WorldVisualGroup _world;
        private static ParticleSystem _particles;
        private static Vector3 _position;
        private static Color _color;

        public static void Run()
        {
            Level05TilemapMigration.RequireIsolated();
            Directory.CreateDirectory("Logs/StarEffects");
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            StarWeatherEffectsSetup.Install();
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("场景保存失败");
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            var data = new SerializedObject(flow); data.FindProperty("_skipOpening").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
            _start = EditorApplication.timeSinceStartup; _stage = 0; _done = false; _exit = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick; EditorApplication.playModeStateChanged += OnState;
            EditorApplication.EnterPlaymode();
        }

        private static AmbientProjectile Fire(Vector3 position, Vector2 velocity, float lifetime = 10f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StarWeatherEffectsSetup.PrefabPath);
            var star = Object.Instantiate(prefab, position, Quaternion.identity).GetComponent<AmbientProjectile>();
            star.Launch(velocity, lifetime, _world, null, Color.white, 1f, 0f);
            return star;
        }

        private static void Tick()
        {
            if (_done || EditorApplication.timeSinceStartup < _next) return;
            try
            {
                if (EditorApplication.timeSinceStartup - _start > 90) throw new Exception("星芒检查超时：" + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        // 复用既有雨雪花瓣的碰撞、触觉伤害与天气切换回归，防止共同结束入口受影响。
                        typeof(WeatherChecks).GetMethod("CheckRules", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                        _world = Object.FindObjectOfType<WorldVisualGroup>(); _world.SetVisible(true);
                        CheckDisabledTailRelease();
                        foreach (var e in Object.FindObjectsOfType<AmbientProjectileEmitter>(true)) e.enabled = false;
                        _star = Fire(new Vector3(3000, 3000), new Vector2(.2f, -1.2f));
                        _position = _star.transform.position;
                        _color = _star.GetComponentInChildren<SpriteRenderer>().color;
                        _next = EditorApplication.timeSinceStartup + .55;
                        break;
                    case 1:
                        _particles = Object.FindObjectOfType<StarParticleField>().GetComponent<ParticleSystem>();
                        Check(_particles.particleCount > 3, "真实飞行产生尾迹与闪点");
                        Check(Object.FindObjectsOfType<StarParticleField>().Length == 1, "全局只创建一个共享粒子系统");
                        Check(_particles.main.simulationSpace == ParticleSystemSimulationSpace.World && !_particles.collision.enabled, "粒子世界空间且无伤害碰撞");
                        Check(_star.transform.position.y < _position.y && _star.transform.position.x > _position.x, "保留原直线运动");
                        var image = _star.GetComponentInChildren<SpriteRenderer>();
                        Check(image.transform.localPosition == Vector3.zero && image.transform.localRotation == Quaternion.identity, "星核无花瓣横摆或自转");
                        Check(image.color != _color, "主体亮度闪烁");
                        var tails = _star.GetComponentsInChildren<TrailRenderer>();
                        Check(tails.Length == 2 && tails.All(t => t.positionCount > 2), "双层连续流星尾迹沿真实路径生成");
                        Check(tails.All(t => t.widthCurve.Evaluate(0) > t.widthCurve.Evaluate(1)), "光尾从亮核向尾端收尖");
                        _world.SetVisible(false);
                        Check(image.forceRenderingOff && _particles.GetComponent<Renderer>().forceRenderingOff, "闭眼主体与粒子同时隐藏");
                        Check(tails.All(t => t.forceRenderingOff), "闭眼连续光尾同时隐藏");
                        _world.SetVisible(true);
                        Check(!image.forceRenderingOff && !_particles.GetComponent<Renderer>().forceRenderingOff, "睁眼恢复");
                        Time.timeScale = 0; _position = _star.transform.position; _color = image.color;
                        _next = EditorApplication.timeSinceStartup + .2;
                        break;
                    case 2:
                        Check(_star.transform.position == _position && _star.GetComponentInChildren<SpriteRenderer>().color == _color, "暂停冻结移动与闪烁");
                        Time.timeScale = 1;
                        // 实体碰撞仍由原 CircleCast 决定，消散粒子不会再次伤害。
                        var wall = new GameObject("Star check wall", typeof(BoxCollider2D)); wall.transform.position = new Vector3(3101, 3000);
                        wall.GetComponent<BoxCollider2D>().size = new Vector2(.1f, 2f); Physics2D.SyncTransforms();
                        _world.GetComponent<ProjectileEnvironmentCollision>().EnvironmentBlocksProjectiles = true;
                        var hit = Fire(new Vector3(3100, 3000), Vector2.right * 200);
                        int count = _particles.particleCount; hit.SendMessage("FixedUpdate");
                        Check(!hit.IsFlying && hit.transform.position.x < 3101, "星芒保留高速扫掠挡墙");
                        Check(_particles.particleCount >= count + 6 && !hit.GetComponentInChildren<SpriteRenderer>().enabled, "碰撞消散并隐藏危险星核");
                        Check(hit.GetComponentsInChildren<SpriteRenderer>().Length == 1, "不创建旧花瓣碎片");
                        Object.Destroy(wall);
                        var dying = Fire(new Vector3(3200, 3000), Vector2.zero, .001f); count = _particles.particleCount;
                        dying.SendMessage("FixedUpdate"); Check(!dying.IsFlying && _particles.particleCount >= count + 3, "寿命结束自然消散");
                        // 三种图形分别真实发射，录制实际移动尾迹。
                        var sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Level04Rain/Textures/GoldenStarBarrage_Atlas.png")
                            .OfType<Sprite>().Where(s => s.name != "GoldenStar_4").OrderBy(s => s.name).ToArray();
                        for (int i = 0; i < sprites.Length; i++)
                        {
                            var p = Fire(new Vector3(195.4f + i * .65f, 23.5f), new Vector2(.14f, -1.2f));
                            p.Launch(new Vector2(.14f, -1.2f), 5f, _world, sprites[i], Color.white, 1f, 0f);
                        }
                        _next = EditorApplication.timeSinceStartup + .35;
                        break;
                    case 3:
                        Capture("stars-effects");
                        _star.GetComponent<AmbientProjectileVisual>().Finish(true); Object.Destroy(_star.gameObject);
                        _next = EditorApplication.timeSinceStartup + .1;
                        break;
                    case 4:
                        Check(_star == null && _particles.particleCount > 0, "弹丸销毁后粒子继续衰减");
                        Check(Object.FindObjectsOfType<TrailRenderer>().Any(t => t.name == "Meteor Tail" && !t.emitting && t.positionCount > 0), "弹丸销毁后残余光尾自然消退");
                        // 密集发射只复用一个系统，所有图片仍受视觉统一管理。
                        for (int i = 0; i < 250; i++) Fire(new Vector3(3300 + i % 25 * .25f, 3300 + i / 25 * .25f), Vector2.down * 1.2f, 1f);
                        _next = EditorApplication.timeSinceStartup + .65;
                        break;
                    case 5:
                        Check(Object.FindObjectsOfType<StarParticleField>().Length == 1 && _particles.particleCount <= 4096, "密集星芒共享系统及容量上限");
                        Check(!Object.FindObjectsOfType<TrailRenderer>().Any(t => t.name == "Meteor Tail" && !t.emitting), "残余光尾按寿命清理");
                        File.WriteAllText("Logs/StarEffects/result.txt", "STAR_EFFECTS_PASS：原雨雪花瓣碰撞/触觉伤害/天气回归，星芒双层连续收尖尾迹、闭眼显隐及残余清理、闪烁、世界空间粒子、无花瓣横摆自转、碰撞与寿命消散、闭眼显隐、暂停、弹丸销毁后衰减及250颗共享系统检查通过。");
                        _done = true; EditorApplication.ExitPlaymode(); return;
                }
                _stage++;
            }
            catch (Exception e)
            {
                _done = true; _exit = 1; File.WriteAllText("Logs/StarEffects/result.txt", e.ToString()); Debug.LogException(e);
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); else EditorApplication.Exit(1);
            }
        }

        private static void CheckDisabledTailRelease()
        {
            var star = Fire(new Vector3(3400, 3400), Vector2.zero);
            var tails = star.GetComponentsInChildren<TrailRenderer>();
            Check(tails.Length == 2, "停用回归必须实际创建双层尾迹");
            string error = null;
            Application.LogCallback capture = (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) error = message;
            };
            Application.logMessageReceived += capture;
            try
            {
                // SetActive 同步触发 OnDisable，覆盖退出运行时同样的层级停用限制。
                star.gameObject.SetActive(false);
                Check(error == null, "停用星芒不得报错：" + error);
                Check(tails.All(t => !t.emitting && t.positionCount == 0 && t.transform.parent == star.transform),
                    "层级停用时清空尾迹，不在 OnDisable 改父对象");
                Object.FindObjectOfType<StarParticleField>().SendMessage("LateUpdate");
            }
            finally
            {
                Application.logMessageReceived -= capture;
                Object.Destroy(star.gameObject);
            }
        }

        private static void Capture(string name)
        {
            var terrain = Object.FindObjectsOfType<Tilemap>(true).Where(m => m.name == "L05_地面" || m.name == "L05_墙体外观").Select(m => (Renderer)m.GetComponent<TilemapRenderer>());
            var stars = Object.FindObjectsOfType<StarProjectileVisual>().Where(s => s.transform.position.x < 2000).SelectMany(s => s.GetComponentsInChildren<Renderer>());
            typeof(Level05TilemapChecks).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
                new object[] { terrain.Concat(stars).Concat(new[] { (Renderer)_particles.GetComponent<ParticleSystemRenderer>() }),
                    new Bounds(new Vector3(196.1f, 22.9f, 0), new Vector3(2.5f, 1.5625f, 0)), name });
        }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !_done) return;
            EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= OnState; EditorApplication.Exit(_exit);
        }
    }
}
