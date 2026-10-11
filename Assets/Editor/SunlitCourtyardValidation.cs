using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>独立阳光庭院的真实物理与镜头验收；仅结束本工具启动的 Play。</summary>
    [InitializeOnLoad]
    public static class SunlitCourtyardValidation
    {
        private const string ScenePath = "Assets/Scenes/SunlitCourtyardLevel01.unity";
        private const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string Key = "SunlitCourtyardValidation.";
        [Serializable]
        private sealed class Job
        {
            public string action = "validate-player";
            public string outputPath = "";
            public bool exitAfterValidation;
        }
        private static string Phase { get => SessionState.GetString(Key + "Phase", ""); set => SessionState.SetString(Key + "Phase", value); }
        private static string Output => SessionState.GetString(Key + "Output", "");

        static SunlitCourtyardValidation() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (Phase.Length == 0)
                {
                    string request = Path.GetFullPath(".SunlitCourtyardValidationRequest.json");
                    if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                    if (job == null) throw new InvalidOperationException("阳光庭院验收作业为空。");
                    SessionState.SetString(Key + "Output", Path.GetFullPath(job.outputPath));
                    SessionState.SetBool(Key + "ExitAfterValidation", job.exitAfterValidation);
                    Directory.CreateDirectory(Output);
                    File.Delete(request);
                    if (job.action != "validate-player") throw new InvalidOperationException("未知阳光庭院验收作业。");
                    var scene = SceneManager.GetActiveScene();
                    if (SceneManager.sceneCount != 1 || scene.path != ScenePath || !scene.isLoaded)
                        throw new InvalidOperationException("验收要求仅载入阳光庭院场景，避免启动其他场景。");
                    Player();
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
                    File.Copy(ScenePath, Path.Combine(Output, "验收前_磁盘_" + stamp + ".unity"));
                    if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(Output, "验收前_未保存_" + stamp + ".unity"), true))
                        throw new IOException("备份未保存庭院失败，停止验收。");
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存当前庭院失败。");
                    SessionState.SetString(Key + "SceneHash", Hash(ScenePath));
                    SessionState.SetString(Key + "MainHash", Hash(MainPath));
                    SessionState.SetString(Key + "Error", "");
                    SessionState.SetString(Key + "Report", "SUNLIT_COURTYARD_PLAYER_RUNTIME_PASS\n");
                    SessionState.SetString(Key + "Started", DateTime.UtcNow.Ticks.ToString());
                    SessionState.SetBool(Key + "BackgroundCaptured", false);
                    SetPhase("entering");
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Phase == "exiting")
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode) Finish();
                    else if (WallElapsed() > 25d)
                    {
                        File.WriteAllText(Path.Combine(Output, "Validation_ERROR.txt"), SessionState.GetString(Key + "Error", "") +
                            "\n阳光庭院验收退出 Play 超过总体 25 秒时限。" + Diagnostics());
                        Phase = "";
                        EditorApplication.ExitPlaymode();
                        ExitIfRequested(false);
                    }
                    return;
                }
                if (WallElapsed() > 25d) throw new TimeoutException("阳光庭院验收超过 25 秒。");
                if (!EditorApplication.isPlaying)
                {
                    if (Phase == "entering" || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    throw new InvalidOperationException("验收 Play 被提前结束。");
                }
                if (Phase == "entering")
                {
                    SessionState.SetBool(Key + "OldRunInBackground", Application.runInBackground);
                    SessionState.SetBool(Key + "BackgroundCaptured", true);
                    Application.runInBackground = true;
                    Player().SetTestMoveIntent(Vector2.zero);
                    SetPhase("warmup");
                    return;
                }
                if (Phase == "warmup" && SimulationElapsed() < 0.3d) return;
                var player = Player();
                var body = player.GetComponent<Rigidbody2D>();
                var circle = player.GetComponent<CircleCollider2D>();
                var wall = SceneManager.GetActiveScene().GetRootGameObjects()
                    .SelectMany(go => go.GetComponentsInChildren<CompositeCollider2D>(true)).Single(c => c.name == "04 Walls - Collision");
                if (Phase == "warmup")
                {
                    ValidateWiring(player, body, circle, wall);
                    player.ResetToStart();
                    SessionState.SetFloat(Key + "X", body.position.x);
                    SessionState.SetFloat(Key + "Y", body.position.y);
                    var data = new SerializedObject(player);
                    float speed = data.FindProperty("_moveSpeed").floatValue;
                    if (speed <= 0f) throw new InvalidOperationException("预览玩家速度必须大于零。");
                    var filter = new ContactFilter2D();
                    filter.SetLayerMask(1 << 0);
                    filter.useTriggers = false;
                    var hits = new RaycastHit2D[32];
                    Vector2 direction = new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down }
                        .FirstOrDefault(candidate => circle.Cast(candidate, filter, hits, speed * 0.25f + 0.05f) == 0);
                    if (direction == Vector2.zero) throw new InvalidOperationException("出生点附近没有安全的 0.25 秒移动验收方向。");
                    player.SetTestMoveIntent(direction);
                    SetPhase("moving");
                    return;
                }
                if (Phase == "moving" && SimulationElapsed() >= 0.25d)
                {
                    var origin = new Vector2(SessionState.GetFloat(Key + "X", 0f), SessionState.GetFloat(Key + "Y", 0f));
                    float distance = Vector2.Distance(body.position, origin);
                    if (distance <= 0.03f) throw new InvalidOperationException("玩家没有实际移动，位移=" + distance.ToString("F4", CultureInfo.InvariantCulture));
                    Physics2D.SyncTransforms();
                    if (circle.Distance(wall).isOverlapped) throw new InvalidOperationException("玩家移动后与墙体重叠。");
                    player.SetTestMoveIntent(Vector2.zero);
                    player.ResetToStart();
                    float error = Vector2.Distance(body.position, origin);
                    if (error >= 0.01f || Vector2.Distance(player.transform.position, origin) >= 0.01f)
                        throw new InvalidOperationException("R 复位误差过大，刚体误差=" + error.ToString("F4", CultureInfo.InvariantCulture));
                    if (Vector3.Distance(player.PreviewCamera.transform.position, player.transform.position + Vector3.back * 10f) >= 0.01f)
                        throw new InvalidOperationException("R 复位后镜头没有同步到玩家。");
                    Capture(player.PreviewCamera, Path.Combine(Output, "04_阳光庭院_玩家近景.png"));
                    SessionState.SetString(Key + "Report", SessionState.GetString(Key + "Report", "") + "真实模拟移动 0.25 秒，位移 " +
                        distance.ToString("F4", CultureInfo.InvariantCulture) + "；未与墙重叠；R 复位误差 " + error.ToString("F4", CultureInfo.InvariantCulture) + "；镜头同步有效。\n");
                    End("");
                }
            }
            catch (Exception exception)
            {
                string error = exception + Diagnostics();
                Debug.LogException(exception);
                if (Phase.Length != 0 && Phase != "exiting") End(error);
                else
                {
                    if (Output.Length != 0) File.WriteAllText(Path.Combine(Output, "Validation_ERROR.txt"), error);
                    Phase = "";
                    ExitIfRequested(false);
                }
            }
        }

        private static void ValidateWiring(SunlitCourtyardPreviewPlayer player, Rigidbody2D body, CircleCollider2D circle, CompositeCollider2D wall)
        {
            var cameras = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Camera>(true)).ToArray();
            if (!player.enabled || body == null || body.bodyType != RigidbodyType2D.Dynamic || !body.simulated || body.gravityScale != 0f || !body.freezeRotation ||
                circle == null || !circle.enabled || circle.isTrigger || circle.radius <= 0f)
                throw new InvalidOperationException("预览玩家或 Dynamic 刚体/实体 CircleCollider2D 配置无效。");
            if (cameras.Length != 1 || player.PreviewCamera != cameras[0] || !cameras[0].enabled || !cameras[0].orthographic)
                throw new InvalidOperationException("庭院需要且仅有一台正交相机，并由玩家显式引用。");
            if (wall == null || !wall.enabled || wall.isTrigger || wall.pathCount == 0 || wall.gameObject.layer != 0 || player.gameObject.layer != 0 ||
                wall.attachedRigidbody == null || wall.attachedRigidbody.bodyType != RigidbodyType2D.Static || Physics2D.GetIgnoreLayerCollision(0, 0))
                throw new InvalidOperationException("庭院墙体 Composite 碰撞或 Default 层关系无效。");
            Physics2D.SyncTransforms();
            if (circle.Distance(wall).isOverlapped) throw new InvalidOperationException("玩家出生点与墙体重叠。");
        }

        private static SunlitCourtyardPreviewPlayer Player() => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<SunlitCourtyardPreviewPlayer>(true)).Single();

        private static void End(string error)
        {
            try { if (EditorApplication.isPlaying) { Player().SetTestMoveIntent(Vector2.zero); Player().TestInputOverride = false; } } catch { }
            if (SessionState.GetBool(Key + "BackgroundCaptured", false))
            {
                if (EditorApplication.isPlaying) Application.runInBackground = SessionState.GetBool(Key + "OldRunInBackground", false);
                SessionState.SetBool(Key + "BackgroundCaptured", false);
            }
            SessionState.SetString(Key + "Error", error);
            SetPhase("exiting");
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }

        private static void Finish()
        {
            string error = SessionState.GetString(Key + "Error", "");
            if (Hash(ScenePath) != SessionState.GetString(Key + "SceneHash", "") || Hash(MainPath) != SessionState.GetString(Key + "MainHash", ""))
                error += "\n独立庭院或正式场景磁盘 Hash 发生改变。";
            bool passed = error.Length == 0;
            File.WriteAllText(Path.Combine(Output, passed ? "Validation_PASS.txt" : "Validation_ERROR.txt"), passed ?
                SessionState.GetString(Key + "Report", "") + "已退出本工具启动的 Play；庭院和正式场景磁盘 Hash 均保持不变。\n" : error);
            Phase = "";
            ExitIfRequested(passed);
        }

        private static void ExitIfRequested(bool passed)
        {
            bool exit = SessionState.GetBool(Key + "ExitAfterValidation", false);
            SessionState.SetBool(Key + "ExitAfterValidation", false);
            if (exit) EditorApplication.Exit(passed ? 0 : 1);
        }

        private static void SetPhase(string phase)
        {
            Phase = phase;
            SessionState.SetString(Key + "SimStarted", Time.timeAsDouble.ToString("R", CultureInfo.InvariantCulture));
        }
        private static double SimulationElapsed() => Time.timeAsDouble - double.Parse(SessionState.GetString(Key + "SimStarted",
            Time.timeAsDouble.ToString("R", CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
        private static double WallElapsed() => (DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Key + "Started", DateTime.UtcNow.Ticks.ToString()))) / (double)TimeSpan.TicksPerSecond;
        private static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }

        private static string Diagnostics()
        {
            string text = "\nphase=" + Phase + ", time=" + Time.timeAsDouble.ToString("F3", CultureInfo.InvariantCulture) + ", timeScale=" + Time.timeScale +
                ", frame=" + Time.frameCount + ", fixedTime=" + Time.fixedTimeAsDouble.ToString("F3", CultureInfo.InvariantCulture) +
                ", paused=" + EditorApplication.isPaused + ", runInBackground=" + Application.runInBackground;
            if (!EditorApplication.isPlaying) return text;
            try
            {
                var body = Player().GetComponent<Rigidbody2D>();
                var origin = new Vector2(SessionState.GetFloat(Key + "X", 0f), SessionState.GetFloat(Key + "Y", 0f));
                text += "\nplayer position=" + body.position.ToString("F4") + ", velocity=" + body.velocity.ToString("F4") + ", displacement=" +
                    Vector2.Distance(body.position, origin).ToString("F4", CultureInfo.InvariantCulture);
            }
            catch (Exception diagnosticError) { text += "\n读取刚体诊断失败：" + diagnosticError.Message; }
            return text;
        }

        private static void Capture(Camera camera, string path)
        {
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            float oldAspect = camera.aspect, oldSize = camera.orthographicSize;
            var target = new RenderTexture(1440, 1000, 24);
            var pixels = new Texture2D(1440, 1000, TextureFormat.RGB24, false);
            try
            {
                camera.orthographicSize = 2.8f;
                camera.aspect = 1.44f;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1440, 1000), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = oldTarget;
                camera.aspect = oldAspect;
                camera.orthographicSize = oldSize;
                RenderTexture.active = oldActive;
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
