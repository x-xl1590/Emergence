using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>仅在一次临时 Play 中验收第一关光束、人物受光和薄雾，不保存运行状态。</summary>
    [InitializeOnLoad]
    public static class CourtyardBeamVerification
    {
        private const string Key = "Perception.CourtyardBeamVerification.";
        private const string ExistingScene = "Assets/Scenes/PerceptionWatcher.unity";
        private const string CourtyardScene = "Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity";
        private const int Width = 1600;
        private const int Height = 1100;
        [Serializable] private sealed class Job { public string outputPath; }
        private static IEnumerator _checks;
        private static int _lastFrame = -1;
        private static string Phase { get => SessionState.GetString(Key + "Phase", ""); set => SessionState.SetString(Key + "Phase", value); }
        private static string Output => SessionState.GetString(Key + "Output", "");
        private static string TestedScene => SessionState.GetString(Key + "Scene", ExistingScene);

        static CourtyardBeamVerification() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (Phase.Length == 0)
                {
                    string request = Path.GetFullPath(".CourtyardBeamVerificationRequest.json");
                    if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                    SessionState.SetString(Key + "Output", Path.GetFullPath(JsonUtility.FromJson<Job>(File.ReadAllText(request)).outputPath));
                    Directory.CreateDirectory(Output);
                    File.Delete(request);
                    string currentScene = SceneManager.GetActiveScene().path;
                    Require((currentScene == ExistingScene || currentScene == CourtyardScene) && SceneManager.sceneCount == 1,
                        "请单独打开独立第一关或原庭院整合场景。");
                    SessionState.SetString(Key + "Scene", currentScene);
                    SessionState.SetString(Key + "Hash", Hash(File.ReadAllBytes(TestedScene)));
                    SessionState.SetString(Key + "Report", "COURTYARD_BEAM_VERIFICATION_PASS\n");
                    SessionState.SetString(Key + "Error", "");
                    SessionState.SetString(Key + "Started", DateTime.UtcNow.Ticks.ToString());
                    Phase = "enter";
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Phase == "exit")
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    Require(Hash(File.ReadAllBytes(TestedScene)) == SessionState.GetString(Key + "Hash", ""), "光照验收修改了正式场景磁盘文件。");
                    string error = SessionState.GetString(Key + "Error", "");
                    File.WriteAllText(Path.Combine(Output, error.Length == 0 ? "光束验收_PASS.txt" : "光束验收_ERROR.txt"),
                        error.Length == 0 ? SessionState.GetString(Key + "Report", "") + "退出 Play 后原场景磁盘 Hash 一致；没有保存临时感官、位置或灯光状态。\n" : error);
                    Phase = "";
                    _checks = null;
                    return;
                }
                double elapsed = (DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Key + "Started", "0"))) / (double)TimeSpan.TicksPerSecond;
                Require(elapsed < 120, "光束验收超过 120 秒。");
                if (!EditorApplication.isPlaying) return;
                if (Phase == "enter")
                {
                    SessionState.SetBool(Key + "OldBackground", Application.runInBackground);
                    Application.runInBackground = true;
                    if (TestedScene == ExistingScene)
                    {
                        var flow = new SerializedObject(FindOne<LevelFlow>());
                        flow.FindProperty("_skipOpening").boolValue = true;
                        flow.ApplyModifiedPropertiesWithoutUndo();
                    }
                    Phase = "flow";
                    var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                    if (gameView != null) EditorWindow.GetWindow(gameView).Focus();
                    return;
                }
                if (Phase == "flow")
                {
                    if (TestedScene == ExistingScene && FindOne<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing) return;
                    if (TestedScene == CourtyardScene && !FindOne<CourtyardLevelBootstrap>().IsReady) return;
                    _checks = Checks();
                    _lastFrame = -1;
                    Phase = "checks";
                }
                if (Phase != "checks" || _lastFrame == Time.frameCount) return;
                _lastFrame = Time.frameCount;
                if (_checks.MoveNext()) return;
                FinishPlay();
            }
            catch (Exception error)
            {
                if (Output.Length > 0) File.WriteAllText(Path.Combine(Output, "光束验收_ERROR.txt"), error.ToString());
                SessionState.SetString(Key + "Error", error.ToString());
                Debug.LogException(error);
                if (EditorApplication.isPlayingOrWillChangePlaymode) FinishPlay();
                else { Phase = ""; _checks = null; }
            }
        }

        private static IEnumerator Checks()
        {
            Append("验收场景：" + TestedScene);
            var player = FindOne<PlayerController>();
            var appearance = player.GetComponent<PlayerAppearance>();
            var senses = player.GetComponent<SenseController>();
            var shafts = FindOne<CourtyardSunShafts>();
            var respawn = FindOne<PlayerRespawn>();
            var oldSun = FindAll<CourtyardSunlight>().ToArray();
            Require(oldSun.Length > 0 && oldSun.All(item => !item.gameObject.activeInHierarchy), "旧庭院光斑组没有停用。");
            Require(shafts.Ambient != null && shafts.BeamLights != null && shafts.BeamLights.Count(item => item != null) >= 2,
                "新环境底光或平行长光束缺失。");
            Require(appearance != null && appearance.CharacterRenderer != null, "实际玩家人物渲染器未接线。");
            var character = appearance.CharacterRenderer;
            Material configured = new SerializedObject(appearance).FindProperty("_spriteMaterial").objectReferenceValue as Material;
            Require(configured != null && character.sharedMaterial == configured &&
                configured.shader.name == "Universal Render Pipeline/2D/Sprite-Lit-Default",
                "人物 SpriteRenderer 与 PlayerAppearance 的持久材质不是同一份 URP Lit。");
            Renderer fog = shafts.FogRenderer;
            Require(fog != null && fog.sharedMaterial != null && fog.sharedMaterial.shader.isSupported, "上层薄雾缺失或 Shader 不受支持。");
            int fogLayer = SortingLayer.GetLayerValueFromID(fog.sortingLayerID);
            int characterLayer = SortingLayer.GetLayerValueFromID(character.sortingLayerID);
            Require(fog.GetComponentInParent<Canvas>() == null &&
                (fogLayer > characterLayer || fogLayer == characterLayer && fog.sortingOrder > character.sortingOrder),
                "光束薄雾必须位于人物上层，且不能是 UI Canvas。");
            var floor = FindAll<Tilemap>().Single(item => item.name == "01 Garden Floor");
            var grass = FindAll<Tilemap>().Single(item => item.name == "00 Garden Grass");
            foreach (Tilemap map in new[] { floor, grass })
                Require(map.GetComponent<Renderer>().sharedMaterial.shader.name == "Perception/Sunlit Courtyard Quiet Lit", "地砖或草地未保留 Quiet Lit。");
            var shade = FindAll<Tilemap>().Single(item => item.name == "02 Thin Hedge Shade");
            Require(shade.GetUsedTilesCount() == 0 && !shade.GetComponent<Renderer>().enabled, "旧人工树影又被生成。");
            // 仅隔离临时拍摄的接触死亡，避免重生字幕混入光照像素；不保存这个开关。
            foreach (ContactAttack attack in FindAll<ContactAttack>()) attack.enabled = false;
            senses.TrySetEnabled(SenseKind.Vision, false);
            yield return null;
            Require(!shafts.LightingVisible && shafts.Ambient.intensity == 0f && shafts.BeamLights.All(item => item == null || item.intensity == 0f)
                && (!fog.enabled || fog.forceRenderingOff), "闭眼仍显示光束或雾气。");
            senses.Unlock(SenseKind.Vision);
            Require(senses.TrySetEnabled(SenseKind.Vision, true), "临时验收无法通过原感官入口开启视觉。");
            yield return null;
            yield return null;
            Require(shafts.LightingVisible && shafts.Ambient.intensity > 0f && shafts.BeamLights.Count(item => item != null && item.enabled && item.intensity > 0f) >= 2,
                "睁眼后新局部光束未启用。");
            Require(fog.enabled && !fog.forceRenderingOff && character.enabled, "睁眼后雾气或人物未恢复。");

            Vector3 lower = new Vector3(-1.3f, -6.4f, -10f);
            Capture("01_长条阳光_下庭.png", lower, 7f);
            Capture("02_长条阳光_上厅.png", new Vector3(3f, 13.3f, -10f), 7f);
            float[] beamStates = shafts.BeamLights.Select(item => item != null ? item.intensity : 0f).ToArray();
            fog.enabled = false;
            Color32[] litFloor = Capture("03_真实光照_无雾.png", lower, 7f);
            SetBeams(shafts, beamStates, false);
            Require(shafts.Ambient.enabled, "环境底光不能随对照测试关闭。");
            Color32[] ambientFloor = Capture("04_仅暗部底光_无光束无雾.png", lower, 7f);
            AssertFloorDifference(floor, lower, 7f, litFloor, ambientFloor);
            SetBeams(shafts, beamStates, true);
            fog.enabled = true;

            Vector2 target = FindLitFloorPoint(shafts, floor, new Vector2(-1.3f, -6.4f));
            Require(respawn.TryRelocate(player, target), "无法通过原 TryRelocate 把玩家临时移到光束轴线。");
            player.GetComponent<ActorMotor2D>().Stop();
            yield return null;
            Require(!respawn.IsRespawning && !player.GetComponent<Health>().IsDead, "拍摄人物前发生了非预期死亡。");
            Vector3 close = new Vector3(character.bounds.center.x, character.bounds.center.y, -10f);
            Capture("05_光束轴线人物近景.png", close, 1.25f);
            fog.enabled = false;
            Color32[] litPerson = Capture("06_人物真实受光_无雾.png", close, 1.25f);
            SetBeams(shafts, beamStates, false);
            Color32[] ambientPerson = Capture("07_人物仅底光对照.png", close, 1.25f);
            SetBeams(shafts, beamStates, true);
            character.enabled = false;
            Color32[] withoutPerson = Capture(null, close, 1.25f);
            character.enabled = true;
            AssertCharacterDifference(litPerson, ambientPerson, withoutPerson, character.bounds, close, 1.25f);
            fog.enabled = true;
            Append("PASS：旧光斑组停用；新材质接收 Light2D；上层薄雾排序高于人物且不属于 Canvas；光束对地砖与真实人物都有独立像素贡献。");
            Append("人物临时拍摄位置：" + target.ToString("F3") + "，仅通过原 TryRelocate 移动。");

            var shaftData = new SerializedObject(shafts);
            Material outsideMaterial = shaftData.FindProperty("_playerOutsideMaterial").objectReferenceValue as Material;
            Vector4 bounds = shaftData.FindProperty("_bounds").vector4Value;
            Require(outsideMaterial != null && outsideMaterial != configured, "未配置独立的庭院外人物原材质。");
            yield return null;
            Require(respawn.TryRelocate(player, new Vector2(bounds.z + 10000f, bounds.w + 10000f)), "无法临时移到庭院范围外。");
            yield return null;
            yield return null;
            Require(character.sharedMaterial == outsideMaterial, "离开第一关后人物未恢复原材质，会影响其他关卡。");
            Require(respawn.TryRelocate(player, target), "无法返回庭院光束拍摄位置。");
            yield return null;
            yield return null;
            Require(character.sharedMaterial == configured, "返回第一关后人物未恢复专用 Lit 材质。");
            Append("PASS：临时越过庭院边界恢复人物原材质，返回后恢复专用 Lit；未修改重生点或其他关卡对象。");

            var volumeProperty = new SerializedObject(shafts).FindProperty("_volume");
            var volume = volumeProperty != null ? volumeProperty.objectReferenceValue as Volume : null;
            if (volume != null)
            {
                Camera camera = Camera.main;
                var follow = camera.GetComponent<PlayerCameraFollow>();
                bool followEnabled = follow != null && follow.enabled;
                Vector3 previous = camera.transform.position;
                if (follow != null) follow.enabled = false;
                camera.transform.position = new Vector3(10000, 10000, previous.z);
                yield return null;
                Require(volume.weight == 0, "离开第一关范围后仍应用阳光后处理。");
                camera.transform.position = previous;
                if (follow != null) follow.enabled = followEnabled;
                yield return null;
                Append("PASS：主相机离开第一关范围后 Volume 权重归零。");
            }
            senses.TrySetEnabled(SenseKind.Vision, false);
            yield return null;
            Require(!shafts.LightingVisible && shafts.Ambient.intensity == 0f && shafts.BeamLights.All(item => item == null || item.intensity == 0f)
                && (!fog.enabled || fog.forceRenderingOff) && !character.enabled, "再次闭眼后人物、光束或雾气残留。");
            Capture("08_闭眼显隐检查.png", lower, 7f);
            Append("PASS：真实视觉入口关→开→关，人物、Light2D、薄雾显隐同步；本轮不重测死亡睁眼流程。");
        }

        private static Vector2 FindLitFloorPoint(CourtyardSunShafts shafts, Tilemap floor, Vector2 near)
        {
            var data = new SerializedObject(shafts);
            Vector2 direction = data.FindProperty("_direction").vector2Value.normalized;
            Vector2 across = new Vector2(-direction.y, direction.x);
            Vector2 origin = data.FindProperty("_origin").vector2Value;
            float spacing = data.FindProperty("_spacing").floatValue;
            float halfWidth = data.FindProperty("_width").floatValue * 0.3f;
            float best = float.MaxValue;
            Vector2 answer = near;
            var walls = FindAll<Tilemap>().Single(item => item.name == "Walls");
            foreach (Vector3Int cell in floor.cellBounds.allPositionsWithin)
            {
                if (!floor.HasTile(cell)) continue;
                Vector2 world = floor.GetCellCenterWorld(cell);
                if (world.y > 0 || (world - near).sqrMagnitude > 36) continue;
                float acrossPosition = Vector2.Dot(world - origin, across);
                float axis = Mathf.Round(acrossPosition / spacing) * spacing;
                if (Mathf.Abs(acrossPosition - axis) > halfWidth) continue;
                bool clear = true;
                foreach (Vector2 offset in new[] { Vector2.zero, Vector2.up * 0.15f, Vector2.down * 0.15f, Vector2.left * 0.15f, Vector2.right * 0.15f })
                    if (walls.HasTile(walls.WorldToCell(world + offset))) clear = false;
                float score = (world - near).sqrMagnitude;
                if (!clear || score >= best) continue;
                best = score;
                answer = world;
            }
            Require(best < float.MaxValue, "下庭没有找到位于光束轴线内的空地。");
            return answer;
        }

        private static void AssertFloorDifference(Tilemap floor, Vector3 center, float size, Color32[] lit, Color32[] ambient)
        {
            int count = 0, brighter = 0;
            double delta = 0;
            for (int y = 0; y < Height; y += 5)
            for (int x = 0; x < Width; x += 5)
            {
                Vector2 world = PixelWorld(x, y, center, size);
                if (!floor.HasTile(floor.WorldToCell(world))) continue;
                float difference = Luminance(lit[y * Width + x]) - Luminance(ambient[y * Width + x]);
                count++;
                delta += difference;
                if (difference > 0.015f) brighter++;
            }
            Require(count > 100 && brighter > 50 && delta / count > 0.002, "无雾对照中地砖没有被真实光束照亮。");
            Append("地砖同帧无雾像素：样本=" + count + "，变亮=" + brighter + "，平均明度增量=" + (delta / count).ToString("F4"));
        }

        private static void AssertCharacterDifference(Color32[] lit, Color32[] ambient, Color32[] hidden, Bounds bounds, Vector3 center, float size)
        {
            int count = 0, brighter = 0;
            double delta = 0;
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                Vector2 world = PixelWorld(x, y, center, size);
                if (world.x < bounds.min.x || world.x > bounds.max.x || world.y < bounds.min.y || world.y > bounds.max.y) continue;
                int index = y * Width + x;
                Color32 a = lit[index], b = hidden[index];
                if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 12) continue;
                float difference = Luminance(a) - Luminance(ambient[index]);
                count++;
                delta += difference;
                if (difference > 0.01f) brighter++;
            }
            Require(count > 20 && brighter > 10 && delta / count > 0.001, "人物独有像素没有随真实 Light2D 改变，不能只靠上层雾片染色。");
            Append("人物同帧无雾像素：样本=" + count + "，变亮=" + brighter + "，平均明度增量=" + (delta / count).ToString("F4"));
        }

        private static Vector2 PixelWorld(int x, int y, Vector3 center, float size)
            => new Vector2(center.x + ((x + 0.5f) / Width * 2f - 1f) * size * Width / Height,
                center.y + ((y + 0.5f) / Height * 2f - 1f) * size);
        private static float Luminance(Color32 pixel) => (pixel.r * 0.2126f + pixel.g * 0.7152f + pixel.b * 0.0722f) / 255f;
        private static void SetBeams(CourtyardSunShafts shafts, float[] intensity, bool on)
        {
            for (int i = 0; i < shafts.BeamLights.Length; i++) if (shafts.BeamLights[i] != null) shafts.BeamLights[i].intensity = on ? intensity[i] : 0f;
        }

        private static Color32[] Capture(string fileName, Vector3 position, float size)
        {
            Camera camera = Camera.main;
            RenderTexture oldTarget = camera.targetTexture, oldActive = RenderTexture.active;
            Vector3 oldPosition = camera.transform.position;
            Quaternion oldRotation = camera.transform.rotation;
            float oldSize = camera.orthographicSize, oldAspect = camera.aspect;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBHalf);
            var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            try
            {
                camera.transform.SetPositionAndRotation(position, Quaternion.identity);
                camera.orthographicSize = size;
                camera.aspect = Width / (float)Height;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                pixels.Apply();
                if (fileName != null) File.WriteAllBytes(Path.Combine(Output, fileName), pixels.EncodeToPNG());
                return pixels.GetPixels32();
            }
            finally
            {
                camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                camera.orthographicSize = oldSize;
                camera.aspect = oldAspect;
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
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
        private static System.Collections.Generic.IEnumerable<T> FindAll<T>() where T : Component
            => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<T>(true));
        private static T FindOne<T>() where T : Component => FindAll<T>().Single();
        private static void Append(string text) => SessionState.SetString(Key + "Report", SessionState.GetString(Key + "Report", "") + text + "\n");
        private static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(bytes)); }
        private static void Require(bool value, string text) { if (!value) throw new InvalidOperationException(text); }
    }
}
