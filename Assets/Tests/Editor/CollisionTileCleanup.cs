using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只清理原碰撞画布中的指定无碰撞地砖；保留对象身份，并以真实合并轮廓验收。</summary>
    public static class CollisionTileCleanup
    {
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("请在编辑模式清理。");
            var map = Object.FindObjectsOfType<Tilemap>(true).Single(t => t.name == "ALL_碰撞墙_全关卡");
            if (map.gameObject.scene.path != SaveSystemSetup.GameScene || map.gameObject.scene.isDirty)
                throw new Exception("主场景未保存，停止清理。");
            var target = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Level03SnowCave/Tiles/Level03_Ground_CompactedSnow.asset");
            var renderer = map.GetComponent<TilemapRenderer>();
            var collider = map.GetComponent<TilemapCollider2D>();
            var composite = map.GetComponent<CompositeCollider2D>();
            if (target == null || target.colliderType != Tile.ColliderType.None || target.gameObject != null ||
                renderer == null || renderer.enabled || collider == null || composite == null)
                throw new Exception("指定瓦片或画布不再符合无显示、无碰撞条件。");
            var positions = new List<Vector3Int>();
            var retained = new Dictionary<Vector3Int, TileBase>();
            foreach (var position in map.cellBounds.allPositionsWithin)
            {
                var tile = map.GetTile(position);
                if (tile == target)
                {
                    if (map.GetColliderType(position) != Tile.ColliderType.None || map.GetInstantiatedObject(position) != null)
                        throw new Exception("目标格子有碰撞或实例对象，停止清理。");
                    positions.Add(position);
                }
                else if (tile != null) retained.Add(position, tile);
            }
            if (positions.Count != 399540) throw new Exception("目标瓦片数量已变化：" + positions.Count + "，停止清理以免误改。");
            collider.ProcessTilemapChanges();
            composite.GenerateGeometry();
            string before = Shape(composite);
            string root = "Logs/StartupLoading";
            string backup = root + "/GameScenes.before-tile-cleanup.unity";
            if (File.Exists(backup)) throw new Exception("备份已存在，拒绝覆盖。");
            File.Copy(map.gameObject.scene.path, backup);
            File.WriteAllText(root + "/collision-before.sha256", before);
            long beforeBytes = new FileInfo(backup).Length;
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.RegisterCompleteObjectUndo(map, "清理无碰撞雪地冗余瓦片");
            try
            {
                map.SetTiles(positions.ToArray(), new TileBase[positions.Count]);
                collider.ProcessTilemapChanges();
                composite.GenerateGeometry();
                if (Shape(composite) != before) throw new Exception("合并碰撞轮廓改变，撤回本次清理。");
                foreach (var item in retained)
                    if (map.GetTile(item.Key) != item.Value) throw new Exception("原有效瓦片改变，撤回本次清理。");
                if (positions.Any(p => map.HasTile(p))) throw new Exception("目标地砖未完全移除。");
                EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
                if (!EditorSceneManager.SaveScene(map.gameObject.scene)) throw new Exception("场景保存失败。");
                long afterBytes = new FileInfo(map.gameObject.scene.path).Length;
                File.WriteAllText(root + "/collision-cleanup.txt",
                    "PASS removed=" + positions.Count + " retained=" + retained.Count +
                    "\nComposite paths=" + composite.pathCount + " points=" + composite.pointCount +
                    "\nGeometry SHA256=" + before + "\nBefore bytes=" + beforeBytes + " after bytes=" + afterBytes +
                    "\nBackup=" + backup + "\n原 Tilemap、静态刚体、碰撞组件、遮挡与金线对象保持。");
                Debug.Log("COLLISION_TILE_CLEANUP_PASS " + positions.Count);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                collider.ProcessTilemapChanges(); composite.GenerateGeometry();
                throw;
            }
        }

        private static string Shape(CompositeCollider2D collider)
        {
            var edges = new List<string>();
            Func<Vector2, string> point = p => p.x.ToString("R", CultureInfo.InvariantCulture) + "," + p.y.ToString("R", CultureInfo.InvariantCulture);
            for (int i = 0; i < collider.pathCount; i++)
            {
                var path = new Vector2[collider.GetPathPointCount(i)];
                collider.GetPath(i, path);
                for (int j = 0; j < path.Length; j++)
                {
                    string a = point(path[j]), b = point(path[(j + 1) % path.Length]);
                    if (a == b) continue;
                    edges.Add(string.CompareOrdinal(a, b) <= 0 ? a + ":" + b : b + ":" + a);
                }
            }
            edges.Sort(StringComparer.Ordinal);
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", edges))));
        }
    }
}
