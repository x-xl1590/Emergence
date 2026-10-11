using System;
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
    /// <summary>将正式第一关池水移到庭院外作为造景，撤去所有池核摆件。</summary>
    [InitializeOnLoad]
    public static class SunlitCourtyardExteriorPonds
    {
        [Serializable] private sealed class Job { public string outputPath; }
        static SunlitCourtyardExteriorPonds() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string request = Path.GetFullPath(".SunlitExteriorPondsRequest.json");
            if (!File.Exists(request)) return;
            string output = null;
            try
            {
                output = Path.GetFullPath(JsonUtility.FromJson<Job>(File.ReadAllText(request)).outputPath);
                Directory.CreateDirectory(output);
                File.Delete(request);
                Scene scene = SceneManager.GetActiveScene();
                if (scene.path != SunlitPlayableLevel01.MainPath || SceneManager.sceneCount != 1)
                    throw new InvalidOperationException("请只加载正式第一关。");
                File.Copy(scene.path, Path.Combine(output, "外部水景前_" + DateTime.Now.ToString("HHmmssfff") + ".unity"));
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(output, "外部水景前_未保存.unity"), true))
                    throw new IOException("未保存场景备份失败。");
                string before = SunlitPlayableValidation.CaptureGameplaySnapshot(scene, true);
                int count = Arrange(scene);
                SunlitPlayableValidation.AssertGameplayUnchanged(before, SunlitPlayableValidation.CaptureGameplaySnapshot(scene, true));
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("正式庭院保存失败。");
                File.WriteAllText(Path.Combine(output, "外部水景_PASS.txt"),
                    "EXTERIOR_PONDS_PASS\n小黄鸭、救生圈和鱼均已从正式场景移除。庭院内水格为 0，保留连续地砖。\n" +
                    "两处少量池水仅位于树墙外草地，共 " + count + " 格；不包含浮物或临时物理组件。\n" +
                    "原玩家、敌人、感官、机关、出口、墙体与地面格子签名一致。\n");
            }
            catch (Exception exception)
            {
                if (output != null) File.WriteAllText(Path.Combine(output, "外部水景_ERROR.txt"), exception.ToString());
                Debug.LogException(exception);
            }
        }

        public static int Arrange(Scene scene)
        {
            var world = scene.GetRootGameObjects().Single(go => go.name == "World");
            var grid = world.transform.Find("Room Grid");
            var art = grid.Find("Sunlit Courtyard Level 01");
            var pool = grid.Find("Poolcore Level 01");
            var water = pool.Find("02 Shallow Water - Visual Only").GetComponent<Tilemap>();
            var floor = art.Find("01 Garden Floor").GetComponent<Tilemap>();
            var grass = art.Find("00 Garden Grass").GetComponent<Tilemap>();
            var walls = grid.Find("Walls").GetComponent<Tilemap>();
            var laterWalls = grid.Find("Walls (1)").GetComponent<Tilemap>();
            var decorations = new[] { "07 Duck - Decoration", "06 Ring - Decoration", "08 Fish - Decoration" }
                .Select(name => pool.Find(name)).Where(item => item != null).ToArray();
            var removedRenderers = decorations.Select(item => item.GetComponent<Renderer>()).ToArray();
            var data = new SerializedObject(world.GetComponent<WorldVisualGroup>());
            var refs = data.FindProperty("_renderers");
            for (int i = refs.arraySize - 1; i >= 0; i--)
            {
                var item = refs.GetArrayElementAtIndex(i);
                if (item.objectReferenceValue != null && !removedRenderers.Contains(item.objectReferenceValue as Renderer)) continue;
                item.objectReferenceValue = null;
                refs.DeleteArrayElementAtIndex(i);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (var decoration in decorations) Undo.DestroyObjectImmediate(decoration.gameObject);
            var tiles = new TileBase[8, 8];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
            {
                tiles[x, y] = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/PoolcoreLevel01/Tiles/WaterA_" + x + "_" + y + ".asset");
                if (tiles[x, y] == null) throw new InvalidOperationException("缺少原水瓦片。");
            }
            water.ClearAllTiles();
            Vector2 lower = new Vector2(8.2f, -7.8f), upper = new Vector2(0.5f, 19.3f);
            int count = 0;
            foreach (var cell in grass.cellBounds.allPositionsWithin)
            {
                Vector2 point = grass.GetCellCenterWorld(cell);
                if (!Ellipse(point, lower, new Vector2(1.25f, 1.7f)) && !Ellipse(point, upper, new Vector2(1.7f, 0.7f))) continue;
                if (floor.HasTile(cell) || walls.HasTile(cell) || laterWalls.HasTile(cell)) continue;
                if (walls.HasTile(cell + Vector3Int.left) || walls.HasTile(cell + Vector3Int.right) ||
                    walls.HasTile(cell + Vector3Int.up) || walls.HasTile(cell + Vector3Int.down)) continue;
                water.SetTile(cell, tiles[(cell.x % 8 + 8) % 8, (cell.y % 8 + 8) % 8]);
                count++;
            }
            if (count < 20) throw new InvalidOperationException("外部造景水格异常。");
            foreach (var renderer in pool.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = renderer.gameObject == water.gameObject;
            water.CompressBounds(); water.RefreshAllTiles();
            return count;
        }

        private static bool Ellipse(Vector2 point, Vector2 center, Vector2 radius)
        {
            Vector2 delta = point - center;
            return delta.x * delta.x / (radius.x * radius.x) + delta.y * delta.y / (radius.y * radius.y) <= 1f;
        }
    }
}
