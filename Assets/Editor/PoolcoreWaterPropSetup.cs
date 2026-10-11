using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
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
    /// <summary>仅为独立编辑场景中已有的鸭子、救生圈接入浮动碰撞和水花。</summary>
    [InitializeOnLoad]
    public static class PoolcoreWaterPropSetup
    {
        private const string EditPath = "Assets/Scenes/PoolcoreArtPreview.unity";
        private const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        private static readonly string[] PropNames = { "06 Ring - Decoration", "07 Duck - Decoration" };
        private static double _nextPoll;

        [Serializable]
        private sealed class Job
        {
            public string action = "";
            public string outputPath = "";
        }

        static PoolcoreWaterPropSetup()
        {
            EditorApplication.update += Poll;
        }

        [MenuItem("Perception/第一关地图编辑/添加浮动物件碰撞与水花")]
        public static void AddWaterProps()
        {
            Setup(Path.GetFullPath("PoolcorePreviewEvidence/WaterProps"));
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string request = Path.GetFullPath(".PoolcoreWaterPropRequest.json");
            if (!File.Exists(request)) return;
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                if (job == null || job.action != "setup-props") throw new InvalidOperationException("未知浮动物件设置作业。");
                // Play 中不消费请求，避免把运行时位移或临时水花写入地图。
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                output = Path.GetFullPath(job.outputPath);
                File.Delete(request);
                Directory.CreateDirectory(output);
                Setup(output);
            }
            catch (Exception exception)
            {
                if (output != null)
                {
                    Directory.CreateDirectory(output);
                    File.WriteAllText(Path.Combine(output, "Validation_ERROR.txt"), exception.ToString());
                }
                Debug.LogException(exception);
            }
        }

        public static void Setup(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play，再设置浮动物件。");
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(output);
            string mainHash = Hash(File.ReadAllBytes(MainPath));
            Scene previousActive = SceneManager.GetActiveScene();
            Scene edit = SceneManager.GetSceneByPath(EditPath);
            if (!edit.IsValid() || !edit.isLoaded) edit = EditorSceneManager.OpenScene(EditPath, OpenSceneMode.Additive);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            File.Copy(EditPath, Path.Combine(output, "浮动物件前_磁盘_" + stamp + ".unity"));
            if (edit.isDirty && !EditorSceneManager.SaveScene(edit, Path.Combine(output, "浮动物件前_未保存_" + stamp + ".unity"), true))
                throw new IOException("未保存地图备份失败，停止添加浮动物件。");

            Scene main = SceneManager.GetSceneByPath(MainPath);
            bool openedMain = !main.IsValid() || !main.isLoaded;
            if (openedMain) main = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Additive);
            bool mainWasDirty = main.isDirty;
            string mainMemory = MemorySignature(main);
            try
            {
                var source = main.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<PlayerWaterSplash>(true)).Single();
                var sourceData = new SerializedObject(source);
                var foam = Property(sourceData, "_foamMaterial").objectReferenceValue as Material;
                var sourceSprites = Property(sourceData, "_waterSprites");
                var sprites = new Sprite[sourceSprites.arraySize];
                for (int i = 0; i < sprites.Length; i++) sprites[i] = sourceSprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                if (foam == null || foam.shader == null || sprites.Length < 6 || sprites.Any(sprite => sprite == null))
                    throw new InvalidOperationException("正式玩家缺少已配置的水花材质或 WaterTileSplash 裁片。");
                if (sprites.Any(sprite => sprite.texture != sprites[0].texture))
                    throw new InvalidOperationException("所有浮动物件水花裁片必须来自同一图集。");

                var grid = edit.GetRootGameObjects().Single(go => go.name == "Poolcore Preview Grid");
                var art = grid.transform.Find("Poolcore Level 01");
                if (art == null) throw new InvalidOperationException("独立地图缺少美术根物体。");
                var water = Leaf(art, "02 Shallow Water - Visual Only").GetComponent<Tilemap>();
                if (water == null || water.GetUsedTilesCount() == 0) throw new InvalidOperationException("独立地图缺少可采样的水面瓦片。");
                var props = PropNames.Select(name => Leaf(art, name).gameObject).ToArray();
                int[] originalIds = props.Select(go => go.GetInstanceID()).ToArray();
                string layoutBefore = LayoutSignature(art);
                var report = new StringBuilder("POOLCORE_WATER_PROPS_PASS\n").AppendLine(EditPath);
                report.AppendLine("复用原鸭子与救生圈，未实例化或替换装饰对象；只添加 2D 浮动碰撞和原图裁片水花。");

                for (int i = 0; i < props.Length; i++)
                {
                    GameObject prop = props[i];
                    bool ring = i == 0;
                    var renderer = prop.GetComponent<SpriteRenderer>();
                    if (renderer == null || renderer.sprite == null) throw new InvalidOperationException(prop.name + " 没有 Sprite。");
                    if (renderer.drawMode != SpriteDrawMode.Simple) throw new InvalidOperationException(prop.name + " 应为普通 Sprite，不能直接按平铺尺寸创建圆碰撞。");
                    // Sprite.bounds 可能包含整张透明画布；碰撞只按实际可见像素估算。
                    var spriteBounds = VisibleSpriteBounds(renderer.sprite);
                    Vector3 visibleCenter = spriteBounds.center;
                    if (renderer.flipX) visibleCenter.x = -visibleCenter.x;
                    if (renderer.flipY) visibleCenter.y = -visibleCenter.y;
                    Vector3 worldScale = renderer.transform.lossyScale;
                    float maxScale = Mathf.Max(Mathf.Abs(worldScale.x), Mathf.Abs(worldScale.y));
                    if (maxScale < 0.0001f) throw new InvalidOperationException(prop.name + " 的世界缩放为零。");
                    float localRadius = Mathf.Max(0.01f, Mathf.Max(spriteBounds.extents.x, spriteBounds.extents.y) * 0.8f);
                    float shoreRadius = localRadius * maxScale + 0.015f;
                    Vector2 centerOffset = renderer.transform.TransformVector(visibleCenter);
                    Vector3 before = prop.transform.position;
                    Vector2 desiredCenter = (Vector2)before + centerOffset;
                    Vector2 safeCenter = FindWaterPoint(desiredCenter, shoreRadius, water);
                    Vector2 shift = safeCenter - desiredCenter;
                    if (shift.sqrMagnitude > 0.0000001f)
                        prop.transform.position = before + new Vector3(shift.x, shift.y, 0f);

                    prop.layer = 0;
                    var body = GetOrAdd<Rigidbody2D>(prop);
                    body.bodyType = RigidbodyType2D.Dynamic;
                    body.gravityScale = 0f;
                    body.freezeRotation = true;
                    body.mass = ring ? 0.4f : 0.25f;
                    body.drag = 3f;
                    body.angularDrag = 3f;
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    body.simulated = true;
                    var circle = GetOrAdd<CircleCollider2D>(prop);
                    circle.offset = visibleCenter;
                    circle.radius = localRadius;
                    circle.enabled = true;
                    circle.isTrigger = false;
                    var floating = GetOrAdd<FloatingWaterProp>(prop);
                    var floatData = new SerializedObject(floating);
                    SetReference(floatData, "_waterTiles", water);
                    SetReference(floatData, "_body", body);
                    Property(floatData, "_shoreRadius").floatValue = shoreRadius;
                    Property(floatData, "_maxSpeed").floatValue = 1.8f;
                    Property(floatData, "_waterDrag").floatValue = 3f;
                    floatData.ApplyModifiedPropertiesWithoutUndo();
                    var splash = GetOrAdd<WaterPropSplash>(prop);
                    var splashData = new SerializedObject(splash);
                    SetReference(splashData, "_waterTiles", water);
                    SetReference(splashData, "_body", body);
                    SetReference(splashData, "_worldVisuals", null);
                    SetReference(splashData, "_foamMaterial", foam);
                    var spriteArray = Property(splashData, "_waterSprites");
                    spriteArray.arraySize = sprites.Length;
                    for (int j = 0; j < sprites.Length; j++) spriteArray.GetArrayElementAtIndex(j).objectReferenceValue = sprites[j];
                    Property(splashData, "_stepDistance").floatValue = 0.10f;
                    Property(splashData, "_lifetime").floatValue = 0.68f;
                    Property(splashData, "_radius").floatValue = Mathf.Clamp(shoreRadius * 0.8f, 0.10f, 0.14f);
                    Property(splashData, "_sortingOrder").intValue = 5;
                    splashData.ApplyModifiedPropertiesWithoutUndo();
                    floating.enabled = splash.enabled = true;
                    renderer.sortingOrder = 6;
                    Physics2D.SyncTransforms();
                    Validate(prop, water, foam, sprites.Length, shoreRadius);
                    report.Append(prop.name).Append("：原位置 ").Append(before.ToString("F3"));
                    report.Append("；现位置 ").Append(prop.transform.position.ToString("F3"));
                    report.Append("；Sprite 世界大小 ").Append(renderer.bounds.size.ToString("F3"));
                    report.Append("；alpha 可见区域本地大小 ").Append(spriteBounds.size.ToString("F3"));
                    report.Append("；碰撞本地偏移 ").Append(circle.offset.ToString("F3"));
                    report.Append("；碰撞世界半径 ").Append((localRadius * maxScale).ToString("F3"));
                    report.Append("；水岸检测半径 ").Append(shoreRadius.ToString("F3"));
                    report.Append("；质量 ").Append(body.mass.ToString("F2")).AppendLine();
                }

                for (int i = 0; i < props.Length; i++)
                    if (props[i].GetInstanceID() != originalIds[i]) throw new InvalidOperationException("浮动物件对象身份发生变化。");
                if (LayoutSignature(art) != layoutBefore) throw new InvalidOperationException("添加浮动物件改变了地图瓦片布局。");
                if (Physics2D.GetIgnoreLayerCollision(0, 0)) throw new InvalidOperationException("Default 层自身碰撞被关闭，玩家不能推动浮物。");
                EditorSceneManager.MarkSceneDirty(edit);
                if (!EditorSceneManager.SaveScene(edit)) throw new IOException("保存浮动物件配置失败。");
                if (Hash(File.ReadAllBytes(MainPath)) != mainHash || MemorySignature(main) != mainMemory || main.isDirty != mainWasDirty)
                    throw new InvalidOperationException("正式场景磁盘、内存或 dirty 状态发生变化。");
                report.AppendLine("图层：水面 1，墙投影 2，池沿 3，墙顶 4，立面/泡沫 5，鸭子/救生圈 6，玩家 12。泡沫只画在水域。");
                report.AppendLine("正式场景磁盘、内存和 dirty 状态保持不变。SHA256：" + mainHash);
                report.AppendLine("此报告验证序列化接线；真实推动和涟漪请结合 Play Mode 物理验证报告。");
                File.WriteAllText(Path.Combine(output, "Validation_PASS.txt"), report.ToString());
                SceneManager.SetActiveScene(edit);
            }
            finally
            {
                if (openedMain) EditorSceneManager.CloseScene(main, true);
                if (SceneManager.GetActiveScene() == main && previousActive.IsValid() && previousActive.isLoaded)
                    SceneManager.SetActiveScene(previousActive);
            }
        }

        private static Vector2 FindWaterPoint(Vector2 preferred, float radius, Tilemap water)
        {
            if (IsWaterDisc(preferred, radius, water)) return preferred;
            // 装饰原本可能压着岸边，只在原位置附近寻找完整水域，不改水面或迷宫布局。
            for (int ring = 1; ring <= 8; ring++)
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Mathf.Abs(x) != ring && Mathf.Abs(y) != ring) continue;
                        Vector2 offset = new Vector2(x, y) * 0.125f;
                        if (offset.magnitude > 1f) continue;
                        Vector2 point = preferred + offset;
                        if (IsWaterDisc(point, radius, water)) return point;
                    }
            throw new InvalidOperationException("浮动物件原位置 1 个世界单位内没有可容纳碰撞半径的水域。");
        }

        private static Bounds VisibleSpriteBounds(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null || sprite.pixelsPerUnit <= 0f)
                throw new InvalidOperationException("无法计算缺失 Sprite 的可见碰撞区域。");
            if (sprite.packed)
                throw new InvalidOperationException(sprite.name + " 已打入 SpriteAtlas，请先使用源 Sprite 计算可见碰撞区域。");
            Texture2D texture = sprite.texture;
            Rect source = sprite.rect;
            int x = Mathf.FloorToInt(source.xMin), y = Mathf.FloorToInt(source.yMin);
            int width = Mathf.CeilToInt(source.xMax) - x, height = Mathf.CeilToInt(source.yMax) - y;
            if (x < 0 || y < 0 || width <= 0 || height <= 0 || x + width > texture.width || y + height > texture.height)
                throw new InvalidOperationException(sprite.name + " 的 Sprite 像素区域超出源纹理。");
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var pixels = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            try
            {
                // GPU 副本可读取未启用 Read/Write 的纹理，不修改 TextureImporter 或源资源。
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(x, y, width, height), 0, 0, false);
                pixels.Apply(false, false);
                Color32[] colors = pixels.GetPixels32();
                int minX = width, minY = height, maxX = -1, maxY = -1;
                for (int row = 0; row < height; row++)
                    for (int column = 0; column < width; column++)
                    {
                        if (colors[row * width + column].a <= 25) continue;
                        minX = Mathf.Min(minX, column);
                        minY = Mathf.Min(minY, row);
                        maxX = Mathf.Max(maxX, column);
                        maxY = Mathf.Max(maxY, row);
                    }
                if (maxX < minX || maxY < minY) throw new InvalidOperationException(sprite.name + " 没有 alpha 大于 0.1 的可见像素。");
                Vector2 pivot = sprite.pivot;
                float ppu = sprite.pixelsPerUnit;
                Vector2 min = new Vector2(x + minX - source.x - pivot.x, y + minY - source.y - pivot.y) / ppu;
                Vector2 max = new Vector2(x + maxX + 1 - source.x - pivot.x, y + maxY + 1 - source.y - pivot.y) / ppu;
                return new Bounds((min + max) * 0.5f, max - min);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pixels);
            }
        }

        private static bool IsWaterDisc(Vector2 center, float radius, Tilemap water)
        {
            if (!water.HasTile(water.WorldToCell(center))) return false;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                if (!water.HasTile(water.WorldToCell(point))) return false;
            }
            return true;
        }

        private static void Validate(GameObject prop, Tilemap water, Material foam, int spriteCount, float shoreRadius)
        {
            var body = prop.GetComponent<Rigidbody2D>();
            var collider = prop.GetComponent<CircleCollider2D>();
            var floating = prop.GetComponent<FloatingWaterProp>();
            var splash = prop.GetComponent<WaterPropSplash>();
            if (body == null || body.bodyType != RigidbodyType2D.Dynamic || !body.simulated || body.gravityScale != 0f || !body.freezeRotation ||
                collider == null || !collider.enabled || collider.isTrigger || floating == null || !floating.enabled || splash == null || !splash.enabled)
                throw new InvalidOperationException(prop.name + " 的浮动碰撞组件无效。");
            var floatData = new SerializedObject(floating);
            var splashData = new SerializedObject(splash);
            if (Property(floatData, "_waterTiles").objectReferenceValue != water || Property(floatData, "_body").objectReferenceValue != body ||
                Property(splashData, "_waterTiles").objectReferenceValue != water || Property(splashData, "_body").objectReferenceValue != body ||
                Property(splashData, "_foamMaterial").objectReferenceValue != foam || Property(splashData, "_waterSprites").arraySize != spriteCount ||
                Property(splashData, "_worldVisuals").objectReferenceValue != null)
                throw new InvalidOperationException(prop.name + " 的水面、刚体或水花引用无效。");
            Vector2 center = prop.transform.TransformPoint(collider.offset);
            if (!IsWaterDisc(center, shoreRadius, water)) throw new InvalidOperationException(prop.name + " 的碰撞范围没有完整落在水域。");
        }

        private static Transform Leaf(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var component = go.GetComponent<T>();
            if (component == null) component = go.AddComponent<T>();
            return component;
        }

        private static SerializedProperty Property(SerializedObject data, string name)
        {
            var property = data.FindProperty(name);
            if (property == null) throw new InvalidOperationException(data.targetObject.GetType().Name + " 缺少字段：" + name);
            return property;
        }

        private static void SetReference(SerializedObject data, string name, Object value)
        {
            Property(data, name).objectReferenceValue = value;
        }

        private static string LayoutSignature(Transform art)
        {
            var text = new StringBuilder();
            foreach (var map in art.GetComponentsInChildren<Tilemap>(true).OrderBy(map => map.name))
            {
                text.Append(map.GetInstanceID()).Append(EditorJsonUtility.ToJson(map));
                text.Append(EditorJsonUtility.ToJson(map.transform));
            }
            return Hash(Encoding.UTF8.GetBytes(text.ToString()));
        }

        private static string MemorySignature(Scene scene)
        {
            var text = new StringBuilder();
            foreach (var component in scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Component>(true)).Where(c => c != null))
                text.Append(component.GetInstanceID()).Append(EditorJsonUtility.ToJson(component));
            return Hash(Encoding.UTF8.GetBytes(text.ToString()));
        }

        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }
    }
}
