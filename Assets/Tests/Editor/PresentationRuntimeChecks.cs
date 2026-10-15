using System;
using System.IO;
using System.Linq;
using Perception.Audio;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>临时跳过开场检查表现与混音，不保存运行时场景，不访问用户进度槽。</summary>
    [InitializeOnLoad]
    public static class PresentationRuntimeChecks
    {
        private const string Pending = "Perception.PresentationRuntimeChecks";
        private static int _stage;
        private static int _captureAfterFrame;
        private static double _deadline;
        private static float _musicBefore, _effectsBefore;
        private static bool _captured;
        private static GameObject _owner;
        static PresentationRuntimeChecks() { if (SessionState.GetBool(Pending, false)) Attach(); }
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(Pending, true); Attach(); EditorApplication.EnterPlaymode();
        }
        private static void Attach()
        {
            _stage = 0; _deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }
        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (EditorApplication.timeSinceStartup > _deadline) throw new Exception("运行验证超时");
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (_stage == 0)
                {
                    var data = new SerializedObject(flow); data.FindProperty("_skipOpening").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
                    var prelude = Object.FindObjectOfType<OpeningPrelude>();
                    prelude.StopAllCoroutines(); prelude.Prepare(false); prelude.enabled = false;
                    _stage++; return;
                }
                if (flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var player = Object.FindObjectOfType<PlayerController>();
                var senses = player.GetComponent<SenseController>();
                var world = Object.FindObjectOfType<WorldVisualGroup>();
                var sfx = Object.FindObjectOfType<SfxManager>();
                var music = Object.FindObjectOfType<MusicManager>();
                if (_stage == 1)
                {
                    Check(!world.IsVisible, "无视觉初始隐藏美术");
                    var markers = world.GetComponentsInChildren<CartoonCourtyardMechanismVisual>(true).Select(v => v.PickupMarker).ToArray();
                    foreach (var renderer in world.transform.Find("Integrated Presentation").GetComponentsInChildren<Renderer>(true))
                        if (renderer.gameObject.activeInHierarchy && !markers.Contains(renderer)) Check(renderer.forceRenderingOff || !renderer.enabled, "闭眼隐藏 " + renderer.name);
                    senses.Unlock(SenseKind.Vision); senses.TrySetEnabled(SenseKind.Vision, true);
                    Check(world.IsVisible, "开启视觉显示美术");
                    _musicBefore = AudioPreferences.Music; _effectsBefore = AudioPreferences.Effects; _captured = true;
                    AudioPreferences.SetMusic(0.3f); AudioPreferences.SetEffects(0.4f);
                    _owner = new GameObject("Audio Check Owner");
                    sfx.StopAll();
                    Check(sfx.PlayLoop("BOX_MOVE_LOOP", _owner), "循环音效可播放");
                    Check(sfx.GetComponentsInChildren<AudioSource>().Any(a => a.volume > 0 && a.volume <= sfx.Volume * 0.4f + 0.001f), "音效采用原设置音量");
                    Check(music.Play("BGM01", 0, true), "音乐库可播放");
                    Check(music.GetComponentsInChildren<AudioSource>().Any(a => a.volume > 0 && a.volume <= music.Volume * 0.3f + 0.001f), "音乐采用原设置音量");
                    AudioPreferences.SetMusic(0); AudioPreferences.SetEffects(0);
                    _stage++; return;
                }
                if (_stage == 2)
                {
                    Check(sfx.GetComponentsInChildren<AudioSource>().All(a => a.volume == 0), "运行中音效滑条静音生效");
                    Check(music.GetComponentsInChildren<AudioSource>().All(a => a.volume == 0), "运行中音乐滑条静音生效");
                    senses.TrySetEnabled(SenseKind.Vision, false); Check(!world.IsVisible, "关视觉恢复隐藏");
                    foreach (var light in Object.FindObjectsOfType<CourtyardSunShafts>()) Check(!light.LightingVisible, "关视觉关闭阳光");
                    senses.TrySetEnabled(SenseKind.Vision, true);
                    _captureAfterFrame = Time.frameCount + 2;
                    _stage++; return;
                }
                if (_stage == 3 && Time.frameCount >= _captureAfterFrame)
                {
                    // 只为记录美术接入结果临时取景；不保存相机位置或改变任何检查点。
                    var camera = Camera.main;
                    foreach (var follow in Object.FindObjectsOfType<PlayerCameraFollow>()) follow.enabled = false;
                    var points = new[] { new Vector2(0.2f,-1), new Vector2(59.2f,8.8f), new Vector2(78.7f,64.1f), new Vector2(133.8f,6), new Vector2(198.1f,12) };
                    for (int i = 0; i < points.Length; i++) Capture(camera, points[i], i + 1);
                    Debug.Log("PRESENTATION_RUNTIME_CHECKS_PASS：初始无视觉、开关视觉、阳光门控、音乐音效设置与运行中静音检查通过。");
                    Finish();
                }
            }
            catch (Exception e) { Debug.LogException(e); Finish(); }
        }
        private static void Capture(Camera camera, Vector2 position, int level)
        {
            var previous = camera.targetTexture; var active = RenderTexture.active;
            Vector3 oldPosition = camera.transform.position; float oldSize = camera.orthographicSize;
            var texture = new RenderTexture(1280, 720, 24); var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.transform.position = new Vector3(position.x, position.y, -10); camera.orthographicSize = 14;
                camera.targetTexture = texture; camera.Render(); RenderTexture.active = texture;
                image.ReadPixels(new Rect(0,0,1280,720), 0, 0); image.Apply();
                File.WriteAllBytes("Logs/PresentationIntegration/level-" + level + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous; RenderTexture.active = active;
                camera.transform.position = oldPosition; camera.orthographicSize = oldSize;
                texture.Release(); Object.DestroyImmediate(texture); Object.DestroyImmediate(image);
            }
        }
        private static void Finish()
        {
            if (_captured) { AudioPreferences.SetMusic(_musicBefore); AudioPreferences.SetEffects(_effectsBefore); _captured = false; }
            if (_owner != null) Object.DestroyImmediate(_owner);
            SessionState.SetBool(Pending, false); EditorApplication.update -= Tick; EditorApplication.ExitPlaymode();
        }
        private static void Check(bool condition, string label) { if (!condition) throw new Exception("PRESENTATION_RUNTIME_CHECKS_FAIL：" + label); }
    }
}
