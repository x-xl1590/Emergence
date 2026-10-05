using System;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.EditorTests
{
    public static class TilemapBoundaryChecks
    {
        [MenuItem("Perception/验证接触线平滑")]
        public static void CheckContactSmoothing()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请退出播放模式后验证。");
            var root = new GameObject("接触线平滑检查", typeof(BoxCollider2D), typeof(WallOutline));
            try
            {
                var presenter = root.AddComponent<WallContactPresenter>();
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var tick = typeof(WallContactPresenter).GetMethod("UpdateDisplayContact", flags);
                var position = typeof(WallContactPresenter).GetField("_displayContact", flags);
                var settings = new SerializedObject(presenter);
                presenter.ReportContact(Vector2.zero);
                float lastRaw = 0f, lastDisplay = 0f, rawDelta = 0f, displayDelta = 0f;
                float rawJitter = 0f, displayJitter = 0f;
                // 50 Hz 接触采样、120 Hz 显示；比较相邻画面帧位移的突变总量。
                for (int frame = 1; frame <= 240; frame++)
                {
                    float raw = Mathf.Floor(frame / 120f / 0.02f) * 0.08f;
                    presenter.ReportContact(new Vector2(raw, 0));
                    tick.Invoke(presenter, new object[] { 1f / 120f });
                    float display = ((Vector2)position.GetValue(presenter)).x;
                    if (frame > 30)
                    {
                        rawJitter += Mathf.Abs(raw - lastRaw - rawDelta);
                        displayJitter += Mathf.Abs(display - lastDisplay - displayDelta);
                        Check(display >= lastDisplay && display <= raw + 0.001f, "平滑没有反向移动或越过接触点");
                        Check(raw - display < 0.25f, "默认参数的跟随延迟保持有限");
                    }
                    rawDelta = raw - lastRaw; displayDelta = display - lastDisplay;
                    lastRaw = raw; lastDisplay = display;
                }
                Check(displayJitter < rawJitter * 0.5f, "物理步进造成的位移突变明显减少");
                presenter.ReportContact(new Vector2(20, 0));
                Check((Vector2)position.GetValue(presenter) == new Vector2(20, 0), "大幅跳变直接定位");
                presenter.SetFeedbackAllowed(false);
                presenter.SetFeedbackAllowed(true);
                presenter.ReportContact(new Vector2(20.1f, 0));
                Check((Vector2)position.GetValue(presenter) == new Vector2(20.1f, 0), "重新允许反馈后首次接触直接定位");
                settings.Update();
                settings.FindProperty("_contactSmoothTime").floatValue = 0f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                presenter.ReportContact(new Vector2(20.2f, 0));
                tick.Invoke(presenter, new object[] { 1f / 120f });
                Check((Vector2)position.GetValue(presenter) == new Vector2(20.2f, 0), "零平滑时间恢复原来的直接跟随");
                Debug.Log("CONTACT_SMOOTHING_PASS：步进平滑、跳变定位、反馈恢复与关闭平滑通过。");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [MenuItem("Perception/验证瓦片连续边界")]
        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请退出播放模式后验证。");
            var root = new GameObject("瓦片边界检查", typeof(Grid));
            root.transform.position = new Vector3(1000, 0, 0);
            root.GetComponent<Grid>().cellSize = new Vector3(0.5f, 0.5f, 1);
            var mapObject = new GameObject("测试墙体", typeof(Tilemap));
            mapObject.transform.SetParent(root.transform, false);
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.colliderType = Tile.ColliderType.Grid;
            try
            {
                var map = mapObject.GetComponent<Tilemap>();
                mapObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
                var tileCollider = mapObject.AddComponent<TilemapCollider2D>();
                var composite = mapObject.AddComponent<CompositeCollider2D>();
                composite.geometryType = CompositeCollider2D.GeometryType.Outlines;
                composite.vertexDistance = 0.001f;
                tileCollider.usedByComposite = true;
                for (int x = 0; x < 8; x++)
                    for (int y = 0; y < 8; y++)
                        if (x == 0 || x == 7 || y == 0 || y == 7) map.SetTile(new Vector3Int(x, y, 0), tile);
                map.SetTile(new Vector3Int(4, 4, 0), tile);
                tileCollider.ProcessTilemapChanges();
                composite.GenerateGeometry();
                Physics2D.SyncTransforms();
                Check(composite.pathCount >= 3, "外圈、内圈和独立障碍物具有独立边界");
                var outline = mapObject.AddComponent<WallOutline>();
                var points = new Vector3[outline.RequiredPointCapacity];
                int count = outline.WriteContactSpan(new Vector2(1001.5f, 3.5f), 0.8f, points);
                Check(count >= 2, "生成局部轮廓");
                for (int i = 0; i < count; i++) Check(Mathf.Abs(points[i].y - 3.5f) < 0.002f, "跨瓦片接缝仍沿连续直边");
                Check(Mathf.Abs(PathLength(points, count) - 1.6f) < 0.002f, "局部长度仍为 1.6 世界单位");
                count = outline.WriteContactSpan(new Vector2(1000.5f, 0.5f), 0.8f, points);
                Check(count >= 3, "内拐角保留折点");
                for (int i = 0; i < count; i++)
                    Check(Mathf.Abs(points[i].x - 1000.5f) < 0.002f || Mathf.Abs(points[i].y - 0.5f) < 0.002f, "轮廓不跨越拐角内部");
                count = outline.WriteContactSpan(new Vector2(1002.25f, 2f), 0.3f, points);
                for (int i = 0; i < count; i++)
                    Check(points[i].x >= 1001.999f && points[i].x <= 1002.501f && points[i].y >= 1.999f && points[i].y <= 2.501f, "独立障碍物不与房间边界串线");
                map.SetTile(new Vector3Int(12, 12, 0), tile);
                tileCollider.ProcessTilemapChanges();
                composite.GenerateGeometry();
                points = new Vector3[outline.RequiredPointCapacity];
                count = outline.WriteContactSpan(new Vector2(1006.25f, 6f), 0.2f, points);
                Check(count >= 2 && Mathf.Abs(points[0].y - 6f) < 0.002f, "改绘瓦片后更新轮廓缓存");
                Debug.Log("TILEMAP_BOUNDARY_PASS：半单位瓦片、连续直边、内拐角、独立障碍物、改绘缓存更新通过。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(tile);
            }
        }

        private static float PathLength(Vector3[] points, int count)
        {
            float length = 0;
            for (int i = 1; i < count; i++) length += Vector3.Distance(points[i - 1], points[i]);
            return length;
        }

        private static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException("瓦片边界验证失败：" + description);
        }
    }
}
