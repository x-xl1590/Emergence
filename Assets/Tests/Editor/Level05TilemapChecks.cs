using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离工程迁移、逐像素渲染对比及显隐/画笔检查；主场景只由最终迁移结果保存。</summary>
    public static class Level05TilemapChecks
    {
        private const string Report = "Logs/Level05Tilemap";

        public static void InstallAndCheck()
        {
            Level05TilemapMigration.RequireIsolated();
            Directory.CreateDirectory(Report);
            try
            {
                EditorSceneManager.OpenScene(Level05TilemapMigration.ScenePath);
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                var root = Level05TilemapMigration.Components(scene).OfType<Transform>().Single(t => t.name == "50_Level05_StarNight");
                var sources = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Level05Ground64_") || r.name.StartsWith("Level05Wall64_")).ToArray();
                var ground = sources.Where(r => r.name.StartsWith("Level05Ground64_")).ToArray();
                Bounds main = Merge(ground.Where(r => r.GetComponent<MeshFilter>().sharedMesh.bounds.center.y < 32f));
                Bounds upper = Merge(ground.Where(r => r.GetComponent<MeshFilter>().sharedMesh.bounds.center.y >= 32f));
                var grid = root.GetComponentInChildren<Grid>();
                var frames = new[] { main, upper,
                    new Bounds(grid.transform.TransformPoint(new Vector3(192f, -8f, 0f)), new Vector3(5f, 3.125f)),
                    new Bounds(grid.transform.TransformPoint(new Vector3(185.5f, -15.5f, 0f)), new Vector3(3f, 1.875f)) };
                var before = frames.Select((bounds, i) => Capture(sources, bounds, "before-" + i)).ToArray();
                Level05TilemapMigration.Install();
                var maps = root.GetComponentsInChildren<Tilemap>(true);
                var renderers = maps.Select(m => m.GetComponent<TilemapRenderer>()).ToArray();
                var report = new List<string>();
                for (int i = 0; i < frames.Length; i++)
                {
                    var after = Capture(renderers, frames[i], "after-" + i);
                    long total = 0; int changed = 0, large = 0;
                    for (int p = 0; p < after.Length; p++)
                    {
                        int delta = Math.Max(Math.Abs(after[p].r - before[i][p].r), Math.Max(Math.Abs(after[p].g - before[i][p].g), Math.Abs(after[p].b - before[i][p].b)));
                        total += delta; if (delta > 2) changed++; if (delta > 16) large++;
                    }
                    float mean = (float)total / after.Length, fraction = (float)large / after.Length;
                    report.Add($"frame {i}: mean max-channel error={mean:F5}/255; >2={changed}; >16={large} ({fraction:P3})");
                    if (mean > 1f || fraction > .01f) throw new Exception("迁移前后渲染差异超过阈值：" + report.Last());
                }
                var group = Level05TilemapMigration.Components(scene).OfType<WorldVisualGroup>().Single(g =>
                {
                    var data = new SerializedObject(g); var array = data.FindProperty("_renderers");
                    return Enumerable.Range(0, array.arraySize).Any(i => array.GetArrayElementAtIndex(i).objectReferenceValue == renderers[0]);
                });
                var allRenderers = Level05TilemapMigration.Components(scene).OfType<Renderer>().ToDictionary(r => r, r => r.forceRenderingOff);
                bool visible = group.IsVisible;
                group.SetVisible(false);
                if (renderers.Any(r => !r.forceRenderingOff)) throw new Exception("关视觉后新地形仍显示。");
                group.SetVisible(true);
                if (renderers.Any(r => r.forceRenderingOff)) throw new Exception("开启视觉未恢复新地形。");
                group.SetVisible(visible);
                foreach (var pair in allRenderers) pair.Key.forceRenderingOff = pair.Value;

                var palette = AssetDatabase.LoadAssetAtPath<GameObject>(Level05TilemapMigration.Palette).GetComponentInChildren<Tilemap>();
                var paletteTiles = new TileBase[palette.GetUsedTilesCount()]; palette.GetUsedTilesNonAlloc(paletteTiles);
                if (paletteTiles.Length != 31) throw new Exception("调色板应有 16 种地面和 15 种墙体。");
                // 同原生画笔一样 SetTile/擦除；不得为新地形生成碰撞或覆盖用户布局。
                foreach (var map in maps)
                {
                    var position = new Vector3Int(2000, 2000, 0);
                    var tile = paletteTiles.First(t => t.name.Contains(map.name == "L05_地面" ? "地面" : "墙体"));
                    if (map.HasTile(position)) throw new Exception("画笔测试点意外占用。");
                    map.SetTile(position, tile);
                    if (map.GetSprite(position) == null || map.GetComponent<Collider2D>() != null) throw new Exception("新画布不能正常绘制或错误添加碰撞。");
                    map.SetTile(position, null); map.CompressBounds();
                }
                Level05TilemapMigration.Validate(scene);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("场景保存失败。");
                EditorSceneManager.OpenScene(Level05TilemapMigration.ScenePath);
                Level05TilemapMigration.Validate(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                report.Add("LEVEL05_TILEMAP_PASS：原网格逐格还原、渲染对比、原组件/变换/碰撞不变、视觉显隐、31 种调色板、画笔及保存重载通过。");
                File.WriteAllLines(Report + "/result.txt", report);
                Debug.Log(string.Join("\n", report));
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                File.WriteAllText(Report + "/result.txt", error.ToString());
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        }

        private static Bounds Merge(IEnumerable<Renderer> items)
        {
            var array = items.ToArray(); var result = array[0].bounds;
            foreach (var item in array.Skip(1)) result.Encapsulate(item.bounds);
            return result;
        }

        private static Color32[] Capture(IEnumerable<Renderer> included, Bounds bounds, string name)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var all = Level05TilemapMigration.Components(scene).OfType<Renderer>().ToDictionary(r => r, r => r.forceRenderingOff);
            var set = new HashSet<Renderer>(included);
            foreach (var pair in all) pair.Key.forceRenderingOff = !set.Contains(pair.Key);
            var go = new GameObject("Level05 temporary comparison camera");
            var camera = go.AddComponent<Camera>(); camera.enabled = false;
            camera.orthographic = true; camera.aspect = 1.6f;
            camera.transform.position = bounds.center + Vector3.back * 10f;
            camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / camera.aspect) * 1.04f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.025f, .03f, .05f);
            camera.allowHDR = false; camera.allowMSAA = false;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            var target = new RenderTexture(1280, 800, 24); target.Create();
            var previous = RenderTexture.active; bool async = ShaderUtil.allowAsyncCompilation;
            Texture2D image = null;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                // 首次提交会完成新材质/Tilemap 的渲染准备，第二次读取实际画面。
                for (int i = 0; i < 2; i++) RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image = new Texture2D(1280, 800, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); image.Apply();
                File.WriteAllBytes(Report + "/" + name + ".png", image.EncodeToPNG());
                return image.GetPixels32();
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target);
                if (image != null) Object.DestroyImmediate(image);
                Object.DestroyImmediate(go);
                foreach (var pair in all) if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
            }
        }
    }
}
