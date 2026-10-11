using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Perception.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Editor
{
    /// <summary>将已编辑庭院重铺为简化素材；保留所有墙格、地格和点位，只更新表面表现。</summary>
    public static class SunlitCourtyardSimplify
    {
        private const string Root = SunlitCourtyardAssets.Root;
        private const string MainScene = "Assets/Scenes/PerceptionWatcher.unity";
        private const string PoolScene = "Assets/Scenes/PoolcoreArtPreview.unity";

        public static void ApplyBatch()
        {
            string output = Output();
            Directory.CreateDirectory(output);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("此重铺入口仅用于独立批处理，避免覆盖打开的未保存地图。");
                string mainHash = Hash(MainScene), poolHash = Hash(PoolScene);
                var scene = EditorSceneManager.OpenScene(SunlitCourtyardBuilder.ScenePath, OpenSceneMode.Single);
                File.Copy(SunlitCourtyardBuilder.ScenePath, Path.Combine(output, "重铺前地图.unity"), false);
                var root = scene.GetRootGameObjects().Single(go => go.name == "Sunlit Courtyard Level 01");
                var grid = root.transform.Find("地图（可直接绘制）");
                var maps = root.GetComponentsInChildren<Tilemap>();
                var ground = grid.Find("02 Ground - Pattern Tiles").GetComponent<Tilemap>();
                var walls = grid.Find("04 Walls - Collision").GetComponent<Tilemap>();
                string layoutBefore = CellSignature(maps.Where(map => map.name != "03 Hedge Shadow").ToArray());
                string pointBefore = PointSignature(root);
                SunlitCourtyardAssets.EnsureAssets();
                var shader = Shader.Find("Perception/Sunlit Courtyard Quiet");
                if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("简化表面 Shader 未成功编译。");
                var floorMaterial = Surface(shader, "FloorQuiet", "#D9D7BE", 0.18f, 0.50f);
                var grassMaterial = Surface(shader, "GrassQuiet", "#9BAA81", 0.025f, 0.24f);
                var hedgeMaterial = Surface(shader, "HedgeTopQuiet", "#647848", 0.075f, 0.10f);
                var shadowMaterial = Surface(shader, "HedgeShadeQuiet", "#2E3B27", 0f, 0f);

                Repaint(ground, "FloorSimple", floorMaterial);
                Repaint(grid.Find("00 Grass - Background").GetComponent<Tilemap>(), "GrassDark", grassMaterial);
                Repaint(grid.Find("01 Grass - Courtyard Border").GetComponent<Tilemap>(), "GrassLight", grassMaterial);
                Repaint(walls, "Hedge", hedgeMaterial);
                var shadow = grid.Find("03 Hedge Shadow").GetComponent<Tilemap>();
                shadow.GetComponent<TilemapRenderer>().sharedMaterial = shadowMaterial;
                shadow.color = Color.white;
                shadow.transform.localPosition = new Vector3(0.04f, -0.12f, 0.01f);
                var collider = walls.GetComponent<TilemapCollider2D>();
                var composite = walls.GetComponent<CompositeCollider2D>();
                collider.ProcessTilemapChanges();
                Physics2D.SyncTransforms();
                composite.GenerateGeometry();
                if (composite.pathCount == 0) throw new InvalidOperationException("树墙碰撞生成失败。");
                if (CellSignature(maps.Where(map => map.name != "03 Hedge Shadow").ToArray()) != layoutBefore)
                    throw new InvalidOperationException("重铺改变了原地图格子布局，未保存。");
                if (PointSignature(root) != pointBefore) throw new InvalidOperationException("重铺改变了玩家或点位，未保存。");
                var player = root.GetComponentInChildren<SunlitCourtyardPreviewPlayer>();
                if (player == null || player.PreviewCamera == null) throw new InvalidOperationException("预览玩家或镜头引用缺失。");
                if (player.GetComponent<CircleCollider2D>().Distance(composite).isOverlapped)
                    throw new InvalidOperationException("预览玩家与树墙重叠。");
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("简化庭院保存失败。");
                SunlitCourtyardBuilder.CaptureViews(output);
                // 渲染后再检查，确保图形后端实际编译过使用中的 Shader。
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("实际渲染时 Shader 编译失败。");
                if (Hash(MainScene) != mainHash || Hash(PoolScene) != poolHash)
                    throw new InvalidOperationException("重铺影响了其他关卡文件。");
                int groundCount = Count(ground), wallCount = Count(walls);
                File.WriteAllText(Path.Combine(output, "重铺验证_PASS.txt"),
                    "SUNLIT_SIMPLIFIED_REPAVE_PASS\n" +
                    "地砖格=" + groundCount + "，树墙格=" + wallCount + "；原有布局与点位签名一致。\n" +
                    "所有地面使用新简化地砖，完整图案4×4格/1世界单位；Grid仍为0.25。\n" +
                    "两层草地共用低对比材质；树墙顶部低纹理对比，侧影为不透明硬边。\n" +
                    "实际Unity渲染成功，Shader无编译错误，碰撞轮廓有效，玩家/镜头接线有效。\n" +
                    "正式主场景和池核场景Hash不变。\n", new UTF8Encoding(false));
                Debug.Log("SUNLIT_SIMPLIFIED_REPAVE_PASS");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                File.WriteAllText(Path.Combine(output, "重铺验证_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static Material Surface(Shader shader, string name, string hex, float strength, float center)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            ColorUtility.TryParseHtmlString(hex, out Color color);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_DetailStrength", strength);
            material.SetFloat("_DetailCenter", center);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Repaint(Tilemap map, string key, Material material)
        {
            var cells = OccupiedCells(map).ToArray();
            foreach (var cell in cells) map.SetTile(cell, SunlitCourtyardAssets.Tile(key, cell.x, cell.y));
            map.color = Color.white;
            map.GetComponent<TilemapRenderer>().sharedMaterial = material;
            map.RefreshAllTiles();
        }

        private static IEnumerable<Vector3Int> OccupiedCells(Tilemap map)
        {
            foreach (var cell in map.cellBounds.allPositionsWithin)
                if (map.HasTile(cell)) yield return cell;
        }
        private static int Count(Tilemap map) => OccupiedCells(map).Count();
        private static string CellSignature(Tilemap[] maps) => string.Join("|", maps.OrderBy(map => map.name).Select(map =>
            map.name + ":" + map.transform.position + ":" + string.Join(";", OccupiedCells(map).Select(cell => cell.ToString()))));
        private static string PointSignature(GameObject root) => string.Join("|", root.GetComponentsInChildren<Transform>(true)
            .Where(t => t.GetComponent<MeshRenderer>() != null || t.GetComponent<SunlitCourtyardPreviewPlayer>() != null)
            .OrderBy(t => t.name).Select(t => t.name + ":" + t.position));
        private static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
        }
        private static string Output()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-courtyardOutput");
            return index >= 0 && index + 1 < args.Length ? Path.GetFullPath(args[index + 1]) : Path.GetFullPath("SunlitCourtyardEvidence");
        }
    }
}
