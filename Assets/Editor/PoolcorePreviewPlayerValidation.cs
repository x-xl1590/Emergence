using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>临时Editor验收工具，仅操作自己启动的独立场景Play。</summary>
    [InitializeOnLoad]
    public static class PoolcorePreviewPlayerValidation
    {
        private const string EditPath = "Assets/Scenes/PoolcoreArtPreview.unity", MainPath = "Assets/Scenes/PerceptionWatcher.unity", Key = "PoolcorePlayerValidation.";
        [Serializable] private sealed class Job { public string action = "validate-player", outputPath = ""; }
        private static string Phase { get => SessionState.GetString(Key + "Phase", ""); set => SessionState.SetString(Key + "Phase", value); }
        private static string Output => SessionState.GetString(Key + "Output", "");
        static PoolcorePreviewPlayerValidation() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (Phase.Length == 0)
                {
                    string request = Path.GetFullPath(".PoolcorePreviewPlayerValidationRequest.json");
                    if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                    SessionState.SetString(Key + "Output", Path.GetFullPath(job.outputPath));
                    Directory.CreateDirectory(Output);
                    File.Delete(request);
                    if (job.action != "validate-player") throw new InvalidOperationException("未知试玩验收作业。");
                    var scene = SceneManager.GetActiveScene();
                    if (SceneManager.sceneCount != 1 || scene.path != EditPath || !scene.isLoaded) throw new InvalidOperationException("验收要求只载入独立地图场景。");
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存用户当前地图失败。");
                    SessionState.SetString(Key + "SceneHash", Hash(EditPath));
                    SessionState.SetString(Key + "MainHash", Hash(MainPath));
                    SessionState.SetString(Key + "Error", "");
                    SessionState.SetBool(Key + "HasRunInBackground", false);
                    SessionState.SetString(Key + "Started", DateTime.UtcNow.Ticks.ToString());
                    SetPhase("entering");
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Phase == "exiting")
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        if (Elapsed("Started") > 20d) { SessionState.SetString(Key + "Error", "试玩退出超过20秒。"); EditorApplication.ExitPlaymode(); }
                        return;
                    }
                    string error = SessionState.GetString(Key + "Error", "");
                    if (Hash(EditPath) != SessionState.GetString(Key + "SceneHash", "") || Hash(MainPath) != SessionState.GetString(Key + "MainHash", "")) error += "\n场景磁盘Hash发生改变。";
                    File.WriteAllText(Path.Combine(Output, error.Length == 0 ? "Validation_PASS.txt" : "Validation_ERROR.txt"), error.Length == 0 ?
                        "POOLCORE_PREVIEW_PLAYER_RUNTIME_PASS\n独立玩家与相机接线正常；真实物理移动超过0.03，无墙体重叠；ResetToStart误差小于0.01。\n已生成试玩近景，已退出本工具启动的Play；独立场景与主场景磁盘Hash保持不变。\n" : error);
                    Phase = "";
                    return;
                }
                if (Elapsed("Started") > 20d) throw new TimeoutException("试玩验收超过20秒。");
                if (!EditorApplication.isPlaying)
                {
                    if (Phase == "entering" || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    throw new InvalidOperationException("验收Play被提前结束。");
                }
                if (Phase == "entering")
                {
                    SessionState.SetBool(Key + "RunInBackground", Application.runInBackground);
                    SessionState.SetBool(Key + "HasRunInBackground", true);
                    Application.runInBackground = true;
                    SetPhase("warmup"); return;
                }
                if (Phase == "warmup" && SimulationElapsed() < 0.3d) return;
                var walker = Walker();
                var body = walker.GetComponent<Rigidbody2D>();
                var motor = walker.GetComponent<ActorMotor2D>();
                var circle = walker.GetComponent<CircleCollider2D>();
                var wall = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<CompositeCollider2D>(true)).Single(c => c.name == "Walls - Collision Layout");
                if (Phase == "warmup")
                {
                    var camera = walker.PreviewCamera;
                    var data = new SerializedObject(walker);
                    if (!walker.enabled || camera == null || !camera.enabled || !camera.orthographic || !camera.CompareTag("MainCamera") || camera.name != "Art Preview Camera" || camera.gameObject.scene != walker.gameObject.scene || camera.GetComponent<PlayerCameraFollow>() == null ||
                        data.FindProperty("_cameraFollow").objectReferenceValue != camera.GetComponent<PlayerCameraFollow>() || !motor.enabled || !body.simulated)
                        throw new InvalidOperationException("运行时玩家、相机或跟随接线无效。");
                    walker.ResetToStart();
                    SessionState.SetFloat(Key + "X", body.position.x); SessionState.SetFloat(Key + "Y", body.position.y);
                    var filter = new ContactFilter2D(); filter.SetLayerMask(1 << 0); filter.useTriggers = false;
                    var hits = new RaycastHit2D[16];
                    Vector2 direction = new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down }.FirstOrDefault(d => circle.Cast(d, filter, hits, motor.MoveSpeed * 0.2f + 0.05f) == 0);
                    if (direction == Vector2.zero) throw new InvalidOperationException("出生点附近没有安全的移动验收方向。");
                    walker.enabled = false;
                    motor.SetMoveIntent(direction);
                    SetPhase("moving");
                    return;
                }
                if (Phase == "moving" && SimulationElapsed() >= 0.2d)
                {
                    var origin = new Vector2(SessionState.GetFloat(Key + "X", 0f), SessionState.GetFloat(Key + "Y", 0f));
                    if (Vector2.Distance(body.position, origin) <= 0.03f || circle.Distance(wall).isOverlapped) throw new InvalidOperationException("玩家未实际移动或与墙体重叠。");
                    walker.ResetToStart();
                    if (Vector2.Distance(body.position, origin) >= 0.01f) throw new InvalidOperationException("R回起点验收失败。");
                    walker.enabled = true;
                    Capture(walker.PreviewCamera, Path.Combine(Output, "04_试玩玩家_近景.png"));
                    End("");
                }
            }
            catch (Exception exception)
            {
                string diagnostic = exception.ToString();
                try { if (EditorApplication.isPlaying) diagnostic += "\n" + RuntimeDetails(); } catch { }
                if (Phase.Length != 0) End(diagnostic);
                else if (Output.Length != 0) File.WriteAllText(Path.Combine(Output, "Validation_ERROR.txt"), exception.ToString());
                Debug.LogError(diagnostic);
            }
        }
        private static PoolcorePreviewWalker Walker() => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<PoolcorePreviewWalker>(true)).Single();
        private static void End(string error)
        {
            try { if (EditorApplication.isPlaying) { var walker = Walker(); walker.GetComponent<ActorMotor2D>().Stop(); walker.enabled = true; } } catch { }
            if (SessionState.GetBool(Key + "HasRunInBackground", false))
            {
                Application.runInBackground = SessionState.GetBool(Key + "RunInBackground", false);
                SessionState.SetBool(Key + "HasRunInBackground", false);
            }
            SessionState.SetString(Key + "Error", error); SetPhase("exiting");
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }
        private static void SetPhase(string phase)
        {
            Phase = phase; SessionState.SetString(Key + "PhaseStarted", DateTime.UtcNow.Ticks.ToString());
            SessionState.SetString(Key + "PhaseSimulationTime", (EditorApplication.isPlaying ? Time.timeAsDouble : 0d).ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        }
        private static double SimulationElapsed() => Time.timeAsDouble - double.Parse(SessionState.GetString(Key + "PhaseSimulationTime", "0"), System.Globalization.CultureInfo.InvariantCulture);
        private static string RuntimeDetails()
        {
            var walker = Walker(); var body = walker.GetComponent<Rigidbody2D>(); var motor = walker.GetComponent<ActorMotor2D>();
            var circle = walker.GetComponent<CircleCollider2D>();
            var wall = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<CompositeCollider2D>(true)).Single(c => c.name == "Walls - Collision Layout");
            var origin = new Vector2(SessionState.GetFloat(Key + "X", 0f), SessionState.GetFloat(Key + "Y", 0f));
            return "phase=" + Phase + ", displacement=" + Vector2.Distance(body.position, origin).ToString("F4") + ", overlap=" + circle.Distance(wall).isOverlapped +
                ", timeScale=" + Time.timeScale + ", frameCount=" + Time.frameCount + ", fixedTime=" + Time.fixedTime.ToString("F4") + ", motorSpeed=" + motor.MoveSpeed +
                ", bodyVelocity=" + body.velocity.ToString("F4") + ", simulationElapsed=" + SimulationElapsed().ToString("F4") + ", runInBackground=" + Application.runInBackground;
        }
        private static double Elapsed(string name) => (DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Key + name, DateTime.UtcNow.Ticks.ToString()))) / (double)TimeSpan.TicksPerSecond;
        private static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
        private static void Capture(Camera camera, string path)
        {
            var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active; float oldAspect = camera.aspect;
            var target = new RenderTexture(1440, 1000, 24); var pixels = new Texture2D(1440, 1000, TextureFormat.RGB24, false);
            try { camera.aspect = 1.44f; camera.targetTexture = target; camera.Render(); RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, 1440, 1000), 0, 0); pixels.Apply(); File.WriteAllBytes(path, pixels.EncodeToPNG()); }
            finally { camera.targetTexture = oldTarget; camera.aspect = oldAspect; RenderTexture.active = oldActive; Object.DestroyImmediate(pixels); target.Release(); Object.DestroyImmediate(target); }
        }
    }
}
