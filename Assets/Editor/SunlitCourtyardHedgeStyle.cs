using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Editor
{
    /// <summary>从原墙格派生灌木；有 URP 阳光时不再生成旧窄影，保留玩法碰撞与分关材质。</summary>
    [InitializeOnLoad]
    public static class SunlitCourtyardHedgeStyle
    {
        public const string TopMaterialPath = SunlitShrubAssets.Root + "/Materials/ShrubUnlit.mat";
        private static string lastReport;
        [Serializable] private sealed class Job { public string outputPath; }

        static SunlitCourtyardHedgeStyle() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string request = Path.GetFullPath(".SunlitHedgeStyleRequest.json");
            if (!File.Exists(request)) return;
            // 调整发生在编辑态；只退出已获用户授权的试玩，不保存运行中的状态。
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                return;
            }
            string output = null;
            try
            {
                output = Path.GetFullPath(JsonUtility.FromJson<Job>(File.ReadAllText(request)).outputPath);
                Directory.CreateDirectory(output);
                File.Delete(request);
                var scene = SceneManager.GetActiveScene();
                if (scene.path != SunlitPlayableLevel01.MainPath || SceneManager.sceneCount != 1)
                    throw new InvalidOperationException("请只载入正式第一关后重拼绿篱。");
                File.Copy(scene.path, Path.Combine(output, "绿篱重拼前_" + DateTime.Now.ToString("HHmmssfff") + ".unity"));
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(output, "未保存内容备份.unity"), true))
                    throw new IOException("未保存工作备份失败。");
                string before = SunlitPlayableValidation.CaptureGameplaySnapshot(scene);
                SunlitShrubAssets.Import();
                Rebuild(scene);
                SunlitPlayableValidation.AssertGameplayUnchanged(before, SunlitPlayableValidation.CaptureGameplaySnapshot(scene));
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存绿篱重拼场景失败。");
                File.WriteAllText(Path.Combine(output, "绿篱重拼_PASS.txt"),
                    "SHRUB_MAP_REBUILD_PASS\n用户 Shrub_Full.png 切片已实际铺入正式第一关，保留原始 PNG 像素。\n" +
                    lastReport + "\n树冠使用四角、四边、中央与窄墙适配 Tile；阴影只铺向下暴露的外边，用连续纯色短底边连接。\n" +
                    "原玩家、敌人、感官、地砖、草地、水景、机关、出口与碰撞签名一致。\n");
            }
            catch (Exception exception)
            {
                if (output != null) File.WriteAllText(Path.Combine(output, "绿篱重拼_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
            }
        }

        public static void Rebuild(Scene scene)
        {
            var world = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "World");
            var grid = world == null ? null : world.transform.Find("Room Grid");
            var root = grid == null ? null : grid.Find("Sunlit Courtyard Level 01");
            if (root == null) return;
            var source = grid.Find("Walls").GetComponent<Tilemap>();
            var top = root.GetComponentsInChildren<Tilemap>(true).Single(map => map.name == "03 Hedge Top");
            var shade = root.GetComponentsInChildren<Tilemap>(true).Single(map => map.name == "02 Thin Hedge Shade");
            bool usesUrpSunlight = root.GetComponentInChildren<CourtyardSunlight>(true) != null;
            var material = AssetDatabase.LoadAssetAtPath<Material>(TopMaterialPath);
            if (material == null || ShaderUtil.ShaderHasError(material.shader))
                throw new InvalidOperationException("灌木素材或普通 Sprite 材质尚未导入。");
            string[] keys = { "OuterCorner_TopLeft", "OuterCorner_TopRight", "OuterCorner_BottomLeft", "OuterCorner_BottomRight",
                "Edge_Top", "Edge_Right", "Edge_Bottom", "Edge_Left", "Center", "Narrow_Top", "Narrow_Bottom",
                "Narrow_Vertical", "Narrow_Left", "Narrow_Right", "Narrow_Horizontal", "Narrow_Isolated" };
            var tiles = keys.ToDictionary(key => key, key => AssetDatabase.LoadAssetAtPath<Tile>(
                SunlitShrubAssets.Root + "/Tiles/Map/Shrub_" + key + ".asset"));
            if (tiles.Values.Any(tile => tile == null || tile.sprite == null)) throw new InvalidOperationException("缺少灌木拼接 Tile。");
            var shadeTile = AssetDatabase.LoadAssetAtPath<Tile>(SunlitShrubAssets.Root + "/Tiles/Map/Shrub_ShadeContinuous.asset");
            if (shadeTile == null || shadeTile.sprite == null) throw new InvalidOperationException("缺少连续灌木下沿 Tile。");
            // 沿用原格大小，大块叶簇清晰可见；窄墙专用切片同时保留两侧边缘。
            // 只移动已有的两个美术 Tilemap，保留 WorldVisualGroup 对 Renderer 的引用。
            var visualGrid = root.Find("02 Shrub Wall Tiles");
            if (visualGrid == null)
            {
                visualGrid = new GameObject("02 Shrub Wall Tiles", typeof(Grid)).transform;
                visualGrid.SetParent(root, false);
            }
            visualGrid.GetComponent<Grid>().cellSize = new Vector3(0.25f, 0.25f, 1f);
            top.transform.SetParent(visualGrid, false);
            shade.transform.SetParent(visualGrid, false);
            top.transform.localPosition = Vector3.zero;
            shade.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            top.transform.localScale = shade.transform.localScale = Vector3.one;
            top.color = Color.white;
            shade.color = new Color(0.45f, 0.55f, 0.35f, 1f);
            // 保存地图只更新占格；已有材质由关卡工具或用户管理，不能无条件退回 Unlit。
            if (top.GetComponent<TilemapRenderer>().sharedMaterial == null) top.GetComponent<TilemapRenderer>().sharedMaterial = material;
            if (shade.GetComponent<TilemapRenderer>().sharedMaterial == null) shade.GetComponent<TilemapRenderer>().sharedMaterial = material;
            shade.GetComponent<TilemapRenderer>().enabled = !usesUrpSunlight;
            top.GetComponent<TilemapRenderer>().sortingOrder = 3;
            shade.GetComponent<TilemapRenderer>().sortingOrder = 2;
            top.ClearAllTiles(); shade.ClearAllTiles();
            var mask = new HashSet<Vector3Int>();
            int sourceCount = 0;
            foreach (var cell in source.cellBounds.allPositionsWithin)
            {
                if (!source.HasTile(cell)) continue;
                sourceCount++;
                mask.Add(cell);
            }
            var counts = keys.ToDictionary(key => key, key => 0);
            int shadowCount = 0;
            foreach (var cell in mask)
            {
                bool up = !mask.Contains(cell + Vector3Int.up), down = !mask.Contains(cell + Vector3Int.down);
                bool left = !mask.Contains(cell + Vector3Int.left), right = !mask.Contains(cell + Vector3Int.right);
                // 凹角保留中央实心块，避免透明四角切出本不该存在的裂缝。
                string key = up && down && left && right ? "Narrow_Isolated" :
                    left && right ? (up ? "Narrow_Top" : down ? "Narrow_Bottom" : "Narrow_Vertical") :
                    up && down ? (left ? "Narrow_Left" : right ? "Narrow_Right" : "Narrow_Horizontal") :
                    up && left ? "OuterCorner_TopLeft" : up && right ? "OuterCorner_TopRight" :
                    down && left ? "OuterCorner_BottomLeft" : down && right ? "OuterCorner_BottomRight" :
                    up ? "Edge_Top" : right ? "Edge_Right" : down ? "Edge_Bottom" : left ? "Edge_Left" : "Center";
                top.SetTile(cell, tiles[key]);
                counts[key]++;
                if (down && !usesUrpSunlight)
                {
                    // 只沿向下的暴露边拼实心窄条；相邻条重叠 0.002，消除逐片透明叶缘造成的断影。
                    bool joinsLeft = mask.Contains(cell + Vector3Int.left) && !mask.Contains(cell + Vector3Int.left + Vector3Int.down);
                    bool joinsRight = mask.Contains(cell + Vector3Int.right) && !mask.Contains(cell + Vector3Int.right + Vector3Int.down);
                    float leftInset = joinsLeft ? -0.001f : 0.025f;
                    float rightInset = joinsRight ? -0.001f : 0.025f;
                    float width = 0.25f - leftInset - rightInset;
                    shade.SetTile(cell, shadeTile);
                    shade.SetTileFlags(cell, TileFlags.None);
                    shade.SetTransformMatrix(cell, Matrix4x4.TRS(new Vector3((leftInset - rightInset) * 0.5f, -0.105f, 0f),
                        Quaternion.identity, new Vector3(width / 0.025f, 0.12f / 0.025f, 1f)));
                    shadowCount++;
                }
            }
            top.CompressBounds(); shade.CompressBounds();
            top.RefreshAllTiles(); shade.RefreshAllTiles();
            if (sourceCount == 0 || mask.Count != sourceCount || root.GetComponentsInChildren<Collider2D>(true).Length != 0)
                throw new InvalidOperationException("绿篱格子为空或误加了美术层碰撞。");
            lastReport = "原墙体格 " + sourceCount + "；树冠 Tile " + mask.Count + "；连续窄阴影 Tile " + shadowCount + "。\n" +
                string.Join("\n", counts.Select(pair => pair.Key + ": " + pair.Value));
            LevelTilemapStyleWindow.ReapplyScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
