using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>临时 Play 中检查阳光、分关材质和真实死亡后的睁眼；结束恢复正式场景。</summary>
    [InitializeOnLoad]
    public static class SunlitUrpVerification
    {
        private const string Key = "Perception.SunlitUrpVerification.";
        [Serializable] private sealed class Job { public string outputPath; }
        private static IEnumerator _checks;
        private static int _lastFrame = -1;
        private static string Phase { get => SessionState.GetString(Key + "Phase", ""); set => SessionState.SetString(Key + "Phase", value); }
        private static string Output => SessionState.GetString(Key + "Output", "");
        static SunlitUrpVerification() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (Phase.Length == 0)
                {
                    string request = Path.GetFullPath(".SunlitUrpVerificationRequest.json");
                    if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    SessionState.SetString(Key + "Output", Path.GetFullPath(JsonUtility.FromJson<Job>(File.ReadAllText(request)).outputPath));
                    Directory.CreateDirectory(Output);
                    File.Delete(request);
                    Scene scene = SceneManager.GetActiveScene();
                    Require(scene.path == SunlitPlayableLevel01.MainPath && SceneManager.sceneCount == 1, "请只打开正式主场景。");
                    LevelTilemapStyleValidation.Run(Output);
                    Require(EditorSceneManager.SaveScene(scene), "无法保存已接入场景。");
                    SessionState.SetString(Key + "Hash", Hash(File.ReadAllBytes(scene.path)));
                    SessionState.SetString(Key + "Report", "URP_AND_RESPAWN_EYE_PASS\n");
                    SessionState.SetString(Key + "Error", "");
                    SessionState.SetString(Key + "Started", DateTime.UtcNow.Ticks.ToString());
                    SessionState.SetInt(Key + "EyeCaptures", 0);
                    Phase = "enter";
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Phase == "exit")
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    Require(Hash(File.ReadAllBytes(SunlitPlayableLevel01.MainPath)) == SessionState.GetString(Key + "Hash", ""), "验收改变了正式场景磁盘内容。");
                    string error = SessionState.GetString(Key + "Error", "");
                    File.WriteAllText(Path.Combine(Output, error.Length == 0 ? "URP与睁眼验收_PASS.txt" : "URP与睁眼验收_ERROR.txt"),
                        error.Length == 0 ? SessionState.GetString(Key + "Report", "") + "退出 Play 后正式场景磁盘 Hash 不变。\n" : error);
                    Phase = "";
                    _checks = null;
                    return;
                }
                double elapsed = (DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Key + "Started", "0"))) / (double)TimeSpan.TicksPerSecond;
                Require(elapsed < 120, "阳光和睁眼验收超过 120 秒。");
                if (!EditorApplication.isPlaying) return;
                if (Phase == "enter")
                {
                    SessionState.SetBool(Key + "OldBackground", Application.runInBackground);
                    Application.runInBackground = true;
                    var flow = new SerializedObject(FindOne<LevelFlow>());
                    flow.FindProperty("_skipOpening").boolValue = true;
                    flow.ApplyModifiedPropertiesWithoutUndo();
                    Phase = "flow";
                    var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                    if (type != null) EditorWindow.GetWindow(type).Focus();
                    return;
                }
                if (Phase == "flow")
                {
                    if (FindOne<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing) return;
                    _checks = Checks();
                    _lastFrame = -1;
                    Phase = "checks";
                }
                if (Phase != "checks" || _lastFrame == Time.frameCount) return;
                _lastFrame = Time.frameCount;
                CaptureEyeFrames();
                if (_checks.MoveNext()) return;
                FinishPlay();
            }
            catch (Exception error)
            {
                if (!string.IsNullOrEmpty(Output)) File.WriteAllText(Path.Combine(Output, "URP与睁眼验收_ERROR.txt"), error.ToString());
                SessionState.SetString(Key + "Error", error.ToString());
                Debug.LogException(error);
                if (EditorApplication.isPlayingOrWillChangePlaymode) FinishPlay();
                else { Phase = ""; _checks = null; }
            }
        }

        private static IEnumerator Checks()
        {
            var player = FindOne<PlayerController>();
            var senses = player.GetComponent<SenseController>();
            var sun = FindOne<CourtyardSunlight>();
            Require(!sun.LightingVisible, "初始闭眼不能显露阳光。");
            var lockedChecks = RespawnEyeOpeningChecks.CheckLockedVisionDeath(SceneManager.GetActiveScene(), Append);
            while (lockedChecks.MoveNext()) yield return null;
            var registry = FindOne<LevelTilemapStyleRegistry>();
            var group = registry.Groups.Single(item => item.Key == "level01");
            Require(group.Tilemaps.All(item => item.Renderer.sharedMaterial.shader.name ==
                (item.Renderer.name == "01 Garden Floor" || item.Renderer.name == "00 Garden Grass"
                    ? "Perception/Sunlit Courtyard Quiet Lit" : "Universal Render Pipeline/2D/Sprite-Lit-Default")), "第一关专用 Lit 材质未保留。");
            var art = GameObject.Find(SunlitPlayableLevel01.ArtRootPath).transform;
            var shade = art.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>(true).Single(item => item.name == "02 Thin Hedge Shade");
            Require(shade.GetUsedTilesCount() == 0 && !shade.GetComponent<Renderer>().enabled, "旧人工树影仍在绘制。");
            Require(sun.DappleCount == 30, "叶形光斑缺失。");
            senses.Unlock(SenseKind.Vision);
            senses.TrySetEnabled(SenseKind.Vision, true);
            yield return null;
            yield return null;
            Require(sun.LightingVisible, "开启视觉后 Light2D 未启用。");
            string litHash = Capture("01_URP阳光_下庭.png", new Vector3(-1.3f, -6.4f, -10f), 7f);
            Capture("02_URP阳光_上厅.png", new Vector3(3f, 13.3f, -10f), 7f);
            var local = sun.GetComponentsInChildren<Light2D>(true).Where(light => !light.name.StartsWith("00 Ambient", StringComparison.Ordinal)).ToArray();
            foreach (var light in local) light.enabled = false;
            yield return null;
            string ambientHash = Capture("03_仅环境光对照.png", new Vector3(-1.3f, -6.4f, -10f), 7f);
            Require(litHash != ambientHash, "关闭阳光和光斑后画面未变化，可能没有真正使用 URP Lit。");
            foreach (var light in local) light.enabled = true;
            senses.TrySetEnabled(SenseKind.Vision, false);
            yield return null;
            Require(!sun.LightingVisible && sun.GetComponentsInChildren<Light2D>(true).All(light => !light.enabled), "闭眼后灯光未隐藏。");
            Append("PASS：第一关 Lit 材质保存有效；旧树影清空；30 叶形光斑与局部阳光改变实际相机渲染；视觉开关同步。");
            // 睁眼专项真实走生命、复位、金字和首次视觉入口，不另写一份假流程。
            var eyeChecks = RespawnEyeOpeningChecks.Run(SceneManager.GetActiveScene(), Append);
            while (eyeChecks.MoveNext()) yield return null;
        }

        private static void CaptureEyeFrames()
        {
            var eye = FindOne<RespawnEyeOpening>();
            if (!eye.IsPlaying || eye.PlayCount != 1) return;
            RespawnEyeOpeningChecks.AssertOriginalFrame(eye);
            int count = SessionState.GetInt(Key + "EyeCaptures", 0);
            float[] times = { 0.15f, 1f, 1.8f };
            if (count >= times.Length || eye.AnimationElapsed < times[count]) return;
            Camera camera = Camera.main;
            Capture("04_原睁眼动画_" + (count + 1) + ".png", camera.transform.position, camera.orthographicSize, eye.GetComponent<Canvas>());
            SessionState.SetInt(Key + "EyeCaptures", count + 1);
        }

        private static string Capture(string name, Vector3 position, float size, Canvas overlay = null)
        {
            Camera camera = Camera.main;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Vector3 previousPosition = camera.transform.position;
            Quaternion previousRotation = camera.transform.rotation;
            float previousSize = camera.orthographicSize, previousAspect = camera.aspect;
            RenderMode previousMode = overlay != null ? overlay.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera previousCanvasCamera = overlay != null ? overlay.worldCamera : null;
            float previousDistance = overlay != null ? overlay.planeDistance : 0;
            var target = new RenderTexture(1600, 1100, 24, RenderTextureFormat.ARGBHalf);
            var pixels = new Texture2D(1600, 1100, TextureFormat.RGB24, false);
            try
            {
                camera.transform.SetPositionAndRotation(position, Quaternion.identity);
                camera.orthographicSize = size;
                camera.aspect = 1600f / 1100f;
                camera.targetTexture = target;
                if (overlay != null)
                {
                    overlay.renderMode = RenderMode.ScreenSpaceCamera;
                    overlay.worldCamera = camera;
                    overlay.planeDistance = 1f;
                    Canvas.ForceUpdateCanvases();
                }
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1600, 1100), 0, 0);
                pixels.Apply();
                byte[] png = pixels.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(Output, name), png);
                return Hash(png);
            }
            finally
            {
                if (overlay != null)
                {
                    overlay.renderMode = previousMode;
                    overlay.worldCamera = previousCanvasCamera;
                    overlay.planeDistance = previousDistance;
                    Canvas.ForceUpdateCanvases();
                }
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                camera.orthographicSize = previousSize;
                camera.aspect = previousAspect;
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
        private static void FinishPlay()
        {
            Application.runInBackground = SessionState.GetBool(Key + "OldBackground", false);
            Phase = "exit";
            EditorApplication.ExitPlaymode();
        }
        private static T FindOne<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<T>(true)).Single();
        private static void Append(string text) => SessionState.SetString(Key + "Report", SessionState.GetString(Key + "Report", "") + text + "\n");
        private static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(bytes)); }
        private static void Require(bool value, string text) { if (!value) throw new InvalidOperationException(text); }
    }
}
