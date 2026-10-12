using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;
using Perception.World;

namespace Perception.Editor
{
    /// <summary>在临时 Play 中读取 Tilemap 实际帧索引并拍两时刻；不把运行状态保存回场景。</summary>
    [InitializeOnLoad]
    public static class CartoonCourtyardAnimationValidation
    {
        private const string Prefix = "CartoonCourtyardAnimationValidation.";
        private static string Phase { get => SessionState.GetString(Prefix + "Phase", ""); set => SessionState.SetString(Prefix + "Phase", value); }
        private static string Output => SessionState.GetString(Prefix + "Output", "");
        static CartoonCourtyardAnimationValidation() { EditorApplication.update += Tick; }

        public static void Begin(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Phase.Length != 0) throw new InvalidOperationException("请在编辑模式启动动画验收。");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != CartoonLevel01Migration.TargetPath || SceneManager.sceneCount != 1) throw new InvalidOperationException("动画验收要求只加载正式关卡。");
            Directory.CreateDirectory(output);
            if (scene.isDirty)
            {
                if (!EditorSceneManager.SaveScene(scene, Path.Combine(output, "动画验收前_未保存_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff") + ".unity"), true) || !EditorSceneManager.SaveScene(scene))
                    throw new IOException("动画验收前无法备份并保存编辑内容。");
            }
            SessionState.SetString(Prefix + "Output", output);
            SessionState.SetString(Prefix + "Hash", Hash(scene.path));
            SessionState.SetString(Prefix + "Started", DateTime.UtcNow.Ticks.ToString());
            SessionState.SetString(Prefix + "Error", "");
            SessionState.SetString(Prefix + "Report", "CARTOON_ANIMATION_RUNTIME_PASS\n");
            Phase = "entering";
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (Phase.Length == 0 || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (Phase == "exiting")
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    string error = SessionState.GetString(Prefix + "Error", "");
                    if (Hash(CartoonLevel01Migration.TargetPath) != SessionState.GetString(Prefix + "Hash", "")) error += "\n正式场景磁盘Hash改变。";
                    File.WriteAllText(Path.Combine(Output, error.Length == 0 ? "AnimationValidation_PASS.txt" : "AnimationValidation_ERROR.txt"),
                        error.Length == 0 ? SessionState.GetString(Prefix + "Report", "") + "临时Play已退出，正式场景磁盘Hash保持不变。\n" : error);
                    Phase = ""; return;
                }
                if ((DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Prefix + "Started", "0"))) / (double)TimeSpan.TicksPerSecond > 60d)
                    throw new TimeoutException("动画验收超过60秒。");
                if (!EditorApplication.isPlaying) return;
                if (Phase == "entering")
                {
                    var bootstrap = Object.FindObjectOfType<CourtyardLevelBootstrap>(true);
                    if (bootstrap == null) throw new InvalidOperationException("独立第一关缺少起步接管组件。");
                    if (!bootstrap.IsReady) return;
                    // 临时打开视觉，保证相机内瓦片参与渲染/动画；退出 Play 后回到原无视觉初值。
                    var senses = Object.FindObjectOfType<Perception.Senses.SenseController>();
                    senses.Unlock(Perception.Senses.SenseKind.Vision);
                    senses.TrySetEnabled(Perception.Senses.SenseKind.Vision, true);
                }
                var maps = Maps();
                if (Phase == "entering")
                {
                    SessionState.SetBool(Prefix + "OldBackground", Application.runInBackground); Application.runInBackground = true;
                    foreach (var map in maps)
                    {
                        var tiles = new TileBase[map.GetUsedTilesCount()]; map.GetUsedTilesNonAlloc(tiles);
                        if (tiles.Length == 0) throw new InvalidOperationException("动画Tilemap为空：" + map.name);
                        foreach (var tile in tiles)
                        {
                            if (!(tile is CartoonAnimatedTile)) throw new InvalidOperationException("含非动画Tile：" + map.name + "/" + tile.name);
                            var frames = new SerializedObject(tile).FindProperty("_frames");
                            if (frames == null || frames.arraySize != 4) throw new InvalidOperationException("必须恰好四帧：" + tile.name);
                            var sprites = Enumerable.Range(0, 4).Select(i => frames.GetArrayElementAtIndex(i).objectReferenceValue as Sprite).ToArray();
                            if (sprites.Any(s => s == null) || sprites.Distinct().Count() != 4 || sprites.Any(s => s.texture.width != 256 || s.texture.height != 256))
                                throw new InvalidOperationException("动画必须引用四张不同的256像素Sprite：" + tile.name);
                        }
                    }
                    SessionState.SetFloat(Prefix + "SimStart", Time.time); Phase = "warmup"; return;
                }
                if (Phase == "warmup")
                {
                    if (Time.time - SessionState.GetFloat(Prefix + "SimStart", 0f) < 0.3f) return;
                    for (int i = 0; i < maps.Length; i++)
                    {
                        var cell = Sample(maps[i]); SessionState.SetInt(Prefix + "Frame" + i, maps[i].GetAnimationFrame(cell));
                        Capture(maps[i], i, "A");
                    }
                    SessionState.SetFloat(Prefix + "SimStart", Time.time); Phase = "sample"; return;
                }
                if (Phase == "sample")
                {
                    float elapsed = Time.time - SessionState.GetFloat(Prefix + "SimStart", Time.time);
                    if (elapsed < 0.28f) return;
                    if (!maps.Select((map, i) => map.GetAnimationFrame(Sample(map)) != SessionState.GetInt(Prefix + "Frame" + i, -1)).All(changed => changed))
                    {
                        if (elapsed > 5f) throw new InvalidOperationException("草、叶或水的实际Tilemap动画帧没有推进。");
                        return;
                    }
                    string report = SessionState.GetString(Prefix + "Report", "");
                    for (int i = 0; i < maps.Length; i++)
                    {
                        int after = maps[i].GetAnimationFrame(Sample(maps[i]));
                        report += maps[i].name + ": four distinct 256 sprites; frame " + SessionState.GetInt(Prefix + "Frame" + i, -1) + " -> " + after + ".\n";
                        Capture(maps[i], i, "B");
                    }
                    // 暖机后只补一组真实Play总览，避免把编辑态尚未稳定的Lit画面当作成品效果。
                    CaptureView("运行态_下庭.png", new Vector3(-1.3f, -6.4f, -10f), 7f, 1800, 1200);
                    CaptureView("运行态_上庭.png", new Vector3(3f, 13.3f, -10f), 7f, 1800, 1200);
                    CaptureView("运行态_LT墙角.png", new Vector3(0.335f, 14.595f, -10f), 1.35f, 1800, 1200);
                    report += "真实Play暖机后追加下庭、上庭、L/T墙角三图；保持实际灯光参数与显隐。\n";
                    SessionState.SetString(Prefix + "Report", report); End("");
                }
            }
            catch (Exception error) { Debug.LogException(error); End(error.ToString()); }
        }

        private static void End(string error)
        {
            SessionState.SetString(Prefix + "Error", error);
            if (EditorApplication.isPlaying) Application.runInBackground = SessionState.GetBool(Prefix + "OldBackground", false);
            Phase = "exiting";
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }
        private static Tilemap[] Maps()
        {
            var root = GameObject.Find("World/Room Grid/Sunlit Courtyard Level 01");
            var maps = root.GetComponentsInChildren<Tilemap>(true);
            return new[] { maps.Single(m => m.name == "00 Garden Grass"), maps.Single(m => m.name == "03 Hedge Top"), GameObject.Find("World/Room Grid/Poolcore Level 01/02 Shallow Water - Visual Only").GetComponent<Tilemap>() };
        }
        private static Vector3Int Sample(Tilemap map)
        {
            var target = map.name.Contains("Water") ? new Vector3(-9f, -7f) : new Vector3(-6.5f, -7.5f);
            return Cells(map).OrderBy(c => (map.GetCellCenterWorld(c) - target).sqrMagnitude).First();
        }
        private static IEnumerable<Vector3Int> Cells(Tilemap map) { foreach (var c in map.cellBounds.allPositionsWithin) if (map.HasTile(c)) yield return c; }
        private static void Capture(Tilemap map, int index, string suffix)
        {
            Vector3 position = map.GetCellCenterWorld(Sample(map)); position.z = -10f;
            CaptureView("动画_" + new[] { "草", "树叶", "水" }[index] + "_" + suffix + ".png", position, 1.65f, 1080, 720);
        }
        private static void CaptureView(string filename, Vector3 position, float size, int width, int height)
        {
            var go = new GameObject("Animation validation camera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>(); camera.CopyFrom(Camera.main); camera.enabled = false;
            CartoonCourtyardApply.CopyPipelineCameraData(Camera.main, camera);
            camera.orthographic = true; camera.orthographicSize = size; camera.aspect = (float)width / height;
            camera.transform.SetPositionAndRotation(position, Quaternion.identity);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf); var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                // 动画验收已通过真实感官 API 打开视觉，保持运行时各表现系统的实际显隐。
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(Output, filename), pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active; camera.targetTexture = null; Object.DestroyImmediate(pixels); target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(go);
            }
        }
        private static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
    }
}
