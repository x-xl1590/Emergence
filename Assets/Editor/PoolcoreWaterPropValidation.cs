using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>临时 Editor 真实物理验收；只退出本工具自己启动的 Play，不保存运行时位置。</summary>
    [InitializeOnLoad]
    public static class PoolcoreWaterPropValidation
    {
        private const string EditPath = "Assets/Scenes/PoolcoreArtPreview.unity";
        private const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string Key = "PoolcoreWaterPropValidation.";
        private static readonly Vector2[] Directions = { Vector2.right, Vector2.left, Vector2.up, Vector2.down };
        [Serializable] private sealed class Job { public string action = "validate-props", outputPath = ""; }
        private static string Phase { get => SessionState.GetString(Key + "Phase", ""); set => SessionState.SetString(Key + "Phase", value); }
        private static string Output => SessionState.GetString(Key + "Output", "");

        static PoolcoreWaterPropValidation() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (Phase.Length == 0)
                {
                    string request = Path.GetFullPath(".PoolcoreWaterPropValidationRequest.json");
                    if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                    SessionState.SetString(Key + "Output", Path.GetFullPath(job.outputPath));
                    Directory.CreateDirectory(Output);
                    File.Delete(request);
                    if (job.action != "validate-props") throw new InvalidOperationException("未知浮物验收作业。");
                    var scene = SceneManager.GetActiveScene();
                    if (SceneManager.sceneCount != 1 || scene.path != EditPath || !scene.isLoaded)
                        throw new InvalidOperationException("浮物验收要求只载入独立地图场景，以免启动正式关卡。");
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
                    File.Copy(EditPath, Path.Combine(Output, "浮物验收前_磁盘_" + stamp + ".unity"));
                    if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(Output, "浮物验收前_未保存_" + stamp + ".unity"), true))
                        throw new IOException("保存未保存地图副本失败，停止验收。");
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存当前独立地图失败。");
                    SessionState.SetString(Key + "SceneHash", Hash(EditPath));
                    SessionState.SetString(Key + "MainHash", Hash(MainPath));
                    SessionState.SetString(Key + "Error", "");
                    SessionState.SetString(Key + "Report", "POOLCORE_WATER_PROPS_RUNTIME_PASS\n");
                    SessionState.SetString(Key + "Started", DateTime.UtcNow.Ticks.ToString());
                    SessionState.SetInt(Key + "Index", 0);
                    SessionState.SetBool(Key + "BackgroundCaptured", false);
                    SetPhase("entering");
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Phase == "exiting")
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    string error = SessionState.GetString(Key + "Error", "");
                    if (Hash(EditPath) != SessionState.GetString(Key + "SceneHash", "") || Hash(MainPath) != SessionState.GetString(Key + "MainHash", ""))
                        error += "\n场景磁盘 Hash 发生改变。";
                    File.WriteAllText(Path.Combine(Output, error.Length == 0 ? "Validation_PASS.txt" : "Validation_ERROR.txt"), error.Length == 0 ?
                        SessionState.GetString(Key + "Report", "") + "两物件均被预览玩家真实推动并产生水花；超速被限制，停推后水花自然衰减。\n已退出本工具启动的 Play；独立地图和正式场景磁盘 Hash 保持不变。\n" : error);
                    Phase = "";
                    return;
                }
                if (Elapsed("Started") > 25d) throw new TimeoutException("浮物验收超过 25 秒。");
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
                    SetPhase("warmup");
                    return;
                }
                if (Phase == "warmup" && SimulationElapsed() < 0.3d) return;
                var sceneProps = Props();
                if (sceneProps.Length != 2) throw new InvalidOperationException("独立地图必须恰有鸭子和救生圈两个浮物。");
                var walker = Walker();
                var motor = walker.GetComponent<ActorMotor2D>();
                if (Phase == "warmup" || Phase == "next")
                {
                    walker.enabled = false;
                    int index = SessionState.GetInt(Key + "Index", 0);
                    PreparePush(sceneProps[index], walker);
                    SetPhase("pushing");
                    return;
                }
                if (Phase == "pushing" && SimulationElapsed() >= 0.75d)
                {
                    int index = SessionState.GetInt(Key + "Index", 0);
                    var prop = sceneProps[index];
                    var splash = prop.GetComponent<WaterPropSplash>();
                    var origin = new Vector2(SessionState.GetFloat(Key + "X", 0f), SessionState.GetFloat(Key + "Y", 0f));
                    float distance = Vector2.Distance(prop.Body.position, origin);
                    if (distance <= 0.03f) throw new InvalidOperationException(prop.name + " 没有被玩家实际推动，位移：" + distance);
                    if (splash.EmittedSplashCount <= SessionState.GetInt(Key + "Emitted", 0))
                        throw new InvalidOperationException(prop.name + " 推动后没有产生水花。");
                    if (!prop.IsFootprintOnWater(prop.Body.position)) throw new InvalidOperationException(prop.name + " 推动后越过水岸。");
                    if (splash.SplashRenderer == null || splash.SplashRenderer.sortingOrder != 5 ||
                        splash.SplashRenderer.sortingOrder >= prop.GetComponent<SpriteRenderer>().sortingOrder)
                        throw new InvalidOperationException(prop.name + " 的水花渲染器或上下关系无效。");
                    SessionState.SetString(Key + "Report", SessionState.GetString(Key + "Report", "") + prop.name +
                        "：真实推动 " + distance.ToString("F3") + "，水花 " + splash.EmittedSplashCount + " 次，边界范围有效。\n");
                    motor.Stop();
                    foreach (var item in sceneProps) item.Body.velocity = Vector2.zero;
                    if (index == 0)
                    {
                        SessionState.SetInt(Key + "Index", 1);
                        SetPhase("next");
                    }
                    else
                    {
                        Capture(walker.PreviewCamera, sceneProps[index], Path.Combine(Output, "05_救生圈_推动水花.png"));
                        walker.ResetToStart();
                        walker.enabled = false;
                        motor.Stop();
                        foreach (var item in sceneProps) item.Body.velocity = new Vector2(10f, 0f);
                        SetPhase("speed");
                    }
                    if (index == 0) Capture(walker.PreviewCamera, prop, Path.Combine(Output, "06_小黄鸭_推动水花.png"));
                    return;
                }
                if (Phase == "speed" && SimulationElapsed() >= 0.12d)
                {
                    foreach (var prop in sceneProps)
                    {
                        var data = new SerializedObject(prop);
                        float maxSpeed = data.FindProperty("_maxSpeed").floatValue;
                        if (prop.Body.velocity.magnitude > maxSpeed + 0.05f) throw new InvalidOperationException(prop.name + " 漂移限速失效。");
                        if (!prop.IsFootprintOnWater(prop.Body.position)) throw new InvalidOperationException(prop.name + " 超速测试后越岸。");
                        prop.Body.velocity = Vector2.zero;
                    }
                    SessionState.SetString(Key + "Report", SessionState.GetString(Key + "Report", "") + "两物件 10 单位/秒测试速度均被限制至配置速度。\n");
                    for (int i = 0; i < sceneProps.Length; i++) PrepareShore(sceneProps[i], i);
                    SetPhase("shore");
                    return;
                }
                if (Phase == "shore")
                {
                    for (int i = 0; i < sceneProps.Length; i++)
                    {
                        Vector2 direction = new Vector2(SessionState.GetFloat(Key + "ShoreX" + i, 0f), SessionState.GetFloat(Key + "ShoreY" + i, 0f));
                        sceneProps[i].Body.velocity = direction * 10f;
                    }
                    if (SimulationElapsed() < 0.8d) return;
                    foreach (var prop in sceneProps)
                    {
                        if (!prop.IsFootprintOnWater(prop.Body.position)) throw new InvalidOperationException(prop.name + " 持续向岸推动后越界。");
                        prop.Body.velocity = Vector2.zero;
                    }
                    SessionState.SetString(Key + "Report", SessionState.GetString(Key + "Report", "") + "两物件从岸边 0.05 单位处持续向岸施加速度 0.8 秒，碰撞圆保持在水域。\n");
                    SetPhase("decay");
                    return;
                }
                if (Phase == "decay" && SimulationElapsed() >= 1.1d)
                {
                    if (sceneProps.Any(prop => prop.GetComponent<WaterPropSplash>().ActiveSplashCount != 0))
                        throw new InvalidOperationException("停止推动 1.1 秒后仍有未消失水花。");
                    walker.ResetToStart();
                    walker.enabled = true;
                    End("");
                }
            }
            catch (Exception exception)
            {
                string error = exception + Diagnostics();
                if (Phase.Length != 0) End(error);
                else if (Output.Length != 0) File.WriteAllText(Path.Combine(Output, "Validation_ERROR.txt"), error);
                Debug.LogException(exception);
            }
        }

        private static void PreparePush(FloatingWaterProp prop, PoolcorePreviewWalker walker)
        {
            var body = walker.GetComponent<Rigidbody2D>();
            var circle = walker.GetComponent<CircleCollider2D>();
            var motor = walker.GetComponent<ActorMotor2D>();
            var propCircle = prop.GetComponent<CircleCollider2D>();
            if (!prop.enabled || prop.GetComponent<WaterPropSplash>() == null || !prop.GetComponent<WaterPropSplash>().enabled ||
                circle == null || propCircle == null || prop.Body == null || !prop.Body.simulated || prop.Body.bodyType != RigidbodyType2D.Dynamic)
                throw new InvalidOperationException(prop.name + " 运行时组件未启用。");
            motor.Stop();
            prop.Body.velocity = Vector2.zero;
            Vector2 center = prop.transform.TransformPoint(propCircle.offset);
            Vector2 playerOffset = walker.transform.TransformVector(circle.offset);
            float radius = Mathf.Max(circle.bounds.extents.x, circle.bounds.extents.y);
            float propRadius = Mathf.Max(propCircle.bounds.extents.x, propCircle.bounds.extents.y);
            Vector2 direction = Vector2.zero;
            Vector2 playerPoint = Vector2.zero;
            foreach (Vector2 candidate in Directions)
            {
                Vector2 point = center - candidate * (radius + propRadius + 0.035f) - playerOffset;
                if (!WaterDisc(point + playerOffset, radius + 0.015f, prop.WaterTiles) || !prop.IsFootprintOnWater(prop.Body.position + candidate * 0.35f)) continue;
                direction = candidate;
                playerPoint = point;
                break;
            }
            if (direction == Vector2.zero) throw new InvalidOperationException(prop.name + " 附近没有安全的真实推动验收方向。");
            body.position = playerPoint;
            // 插值刚体临时换测试位置时同时同步 Transform，再让物理刷新碰撞体。
            body.transform.position = new Vector3(playerPoint.x, playerPoint.y, body.transform.position.z);
            Physics2D.SyncTransforms();
            if (circle.Distance(propCircle).isOverlapped) throw new InvalidOperationException("推动验收起点的玩家与浮物已经重叠。");
            SessionState.SetFloat(Key + "X", prop.Body.position.x);
            SessionState.SetFloat(Key + "Y", prop.Body.position.y);
            SessionState.SetInt(Key + "Emitted", prop.GetComponent<WaterPropSplash>().EmittedSplashCount);
            motor.SetMoveIntent(direction * Mathf.Min(1f, 0.8f / Mathf.Max(0.01f, motor.MoveSpeed)));
        }

        private static bool WaterDisc(Vector2 center, float radius, Tilemap water)
        {
            if (!water.HasTile(water.WorldToCell(center))) return false;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                if (!water.HasTile(water.WorldToCell(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius))) return false;
            }
            return true;
        }

        private static void PrepareShore(FloatingWaterProp prop, int index)
        {
            Vector2 origin = prop.Body.position;
            Vector2 bestDirection = Vector2.zero;
            float nearest = float.PositiveInfinity;
            foreach (Vector2 direction in Directions)
            {
                for (int step = 1; step <= 160; step++)
                {
                    float distance = step * 0.025f;
                    if (prop.IsFootprintOnWater(origin + direction * distance)) continue;
                    if (distance < nearest) { nearest = distance; bestDirection = direction; }
                    break;
                }
            }
            if (bestDirection == Vector2.zero) throw new InvalidOperationException(prop.name + " 周围 4 单位内找不到可验收的水岸。");
            Vector2 start = origin + bestDirection * Mathf.Max(0f, nearest - 0.05f);
            if (!prop.IsFootprintOnWater(start)) throw new InvalidOperationException(prop.name + " 岸边测试起点无效。");
            prop.Body.position = start;
            prop.Body.transform.position = new Vector3(start.x, start.y, prop.Body.transform.position.z);
            prop.Body.velocity = bestDirection * 10f;
            SessionState.SetFloat(Key + "ShoreX" + index, bestDirection.x);
            SessionState.SetFloat(Key + "ShoreY" + index, bestDirection.y);
            Physics2D.SyncTransforms();
        }

        private static FloatingWaterProp[] Props() => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<FloatingWaterProp>(true)).OrderByDescending(prop => prop.name).ToArray();
        private static PoolcorePreviewWalker Walker() => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<PoolcorePreviewWalker>(true)).Single();
        private static void End(string error)
        {
            try { if (EditorApplication.isPlaying) { Walker().GetComponent<ActorMotor2D>().Stop(); Walker().enabled = true; } } catch { }
            if (SessionState.GetBool(Key + "BackgroundCaptured", false))
            {
                if (EditorApplication.isPlaying) Application.runInBackground = SessionState.GetBool(Key + "OldRunInBackground", false);
                SessionState.SetBool(Key + "BackgroundCaptured", false);
            }
            SessionState.SetString(Key + "Error", error);
            SetPhase("exiting");
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }
        private static void SetPhase(string phase)
        {
            Phase = phase;
            // 阶段等待使用真实游戏模拟时间；编辑器后台继续 tick 并不意味着物理推进。
            SessionState.SetString(Key + "PhaseSimStarted", Time.timeAsDouble.ToString("R", CultureInfo.InvariantCulture));
        }
        private static double SimulationElapsed() => Time.timeAsDouble - double.Parse(
            SessionState.GetString(Key + "PhaseSimStarted", Time.timeAsDouble.ToString("R", CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
        private static double Elapsed(string name) => (DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Key + name, DateTime.UtcNow.Ticks.ToString()))) / (double)TimeSpan.TicksPerSecond;
        private static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }

        private static string Diagnostics()
        {
            string text = "\n验收诊断：phase=" + Phase + ", time=" + Time.timeAsDouble.ToString("F3", CultureInfo.InvariantCulture) +
                ", timeScale=" + Time.timeScale + ", frame=" + Time.frameCount + ", fixedTime=" + Time.fixedTimeAsDouble.ToString("F3", CultureInfo.InvariantCulture) +
                ", paused=" + EditorApplication.isPaused + ", runInBackground=" + Application.runInBackground;
            if (!EditorApplication.isPlaying) return text;
            try
            {
                var props = Props();
                int index = SessionState.GetInt(Key + "Index", 0);
                var origin = new Vector2(SessionState.GetFloat(Key + "X", 0f), SessionState.GetFloat(Key + "Y", 0f));
                for (int i = 0; i < props.Length; i++)
                {
                    var body = props[i].Body;
                    text += "\n" + props[i].name + ": position=" + body.position.ToString("F4") + ", velocity=" + body.velocity.ToString("F4");
                    if (i == index) text += ", 位移=" + Vector2.Distance(body.position, origin).ToString("F4", CultureInfo.InvariantCulture);
                }
                var player = Walker().GetComponent<Rigidbody2D>();
                text += "\nPreview Player: position=" + player.position.ToString("F4") + ", velocity=" + player.velocity.ToString("F4");
            }
            catch (Exception diagnosticError) { text += "\n读取刚体诊断失败：" + diagnosticError.Message; }
            return text;
        }

        private static void Capture(Camera camera, FloatingWaterProp prop, string path)
        {
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            Vector3 oldPosition = camera.transform.position;
            float oldAspect = camera.aspect, oldSize = camera.orthographicSize;
            var target = new RenderTexture(1200, 900, 24);
            var pixels = new Texture2D(1200, 900, TextureFormat.RGB24, false);
            try
            {
                camera.transform.position = prop.transform.position + new Vector3(0f, 0f, -10f);
                camera.orthographicSize = 1.5f;
                camera.aspect = 4f / 3f;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.transform.position = oldPosition;
                camera.orthographicSize = oldSize;
                camera.targetTexture = oldTarget;
                camera.aspect = oldAspect;
                RenderTexture.active = oldActive;
                Object.DestroyImmediate(pixels);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
