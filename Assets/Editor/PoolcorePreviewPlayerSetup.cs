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
    /// <summary>为独立美术场景添加最小移动玩家；不复制正式关卡玩法。</summary>
    [InitializeOnLoad]
    public static class PoolcorePreviewPlayerSetup
    {
        private const string EditPath = "Assets/Scenes/PoolcoreArtPreview.unity";
        private const string MainPath = "Assets/Scenes/PerceptionWatcher.unity";
        private const string RootName = "试玩（玩家与镜头）";
        private const string PlayerName = "Preview Player - WASD";
        private static double _nextPoll;
        [Serializable] private sealed class Job { public string action = ""; public string outputPath = ""; }
        [Serializable] private sealed class SceneState { public string path; public bool isDirty; public bool isLoaded; }
        [Serializable] private sealed class EditorState
        {
            public bool isPlaying, isPaused, isPlayingOrWillChange;
            public string activeScenePath;
            public SceneState[] loadedScenes;
        }

        static PoolcorePreviewPlayerSetup() { EditorApplication.update += Poll; }

        [MenuItem("Perception/第一关地图编辑/添加预览玩家")]
        public static void AddPreviewPlayer() => SetupCurrentScene(Path.GetFullPath("PoolcorePreviewEvidence/PreviewPlayer"));

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string request = Path.GetFullPath(".PoolcorePreviewPlayerRequest.json");
            if (!File.Exists(request)) return;
            string output = null;
            try
            {
                var job = JsonUtility.FromJson<Job>(File.ReadAllText(request));
                if (job == null) throw new InvalidOperationException("预览玩家作业为空。");
                // 只读检查可以在Play中运行；设置作业在退出Play之前保持排队，不能消费请求。
                if (job.action == "setup-player" && EditorApplication.isPlayingOrWillChangePlaymode) return;
                output = Path.GetFullPath(job.outputPath);
                if (job.action != "setup-player" && job.action != "inspect-state") throw new InvalidOperationException("未知预览玩家作业。");
                File.Delete(request);
                Directory.CreateDirectory(output);
                if (job.action == "inspect-state") WriteState(output);
                else SetupCurrentScene(output);
            }
            catch (Exception exception)
            {
                if (output != null) { Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, "Validation_ERROR.txt"), exception.ToString()); }
                Debug.LogException(exception);
            }
        }

        private static void WriteState(string output)
        {
            var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i)).ToArray();
            var state = new EditorState
            {
                isPlaying = EditorApplication.isPlaying,
                isPaused = EditorApplication.isPaused,
                isPlayingOrWillChange = EditorApplication.isPlayingOrWillChangePlaymode,
                activeScenePath = SceneManager.GetActiveScene().path,
                loadedScenes = scenes.Select(s => new SceneState { path = s.path, isDirty = s.isDirty, isLoaded = s.isLoaded }).ToArray()
            };
            File.WriteAllText(Path.Combine(output, "EditorState.json"), JsonUtility.ToJson(state, true));
        }

        public static void SetupCurrentScene(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出Play，再添加预览玩家。");
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(output);
            string mainHash = Hash(File.ReadAllBytes(MainPath));
            Scene edit = SceneManager.GetSceneByPath(EditPath);
            if (!edit.IsValid() || !edit.isLoaded) edit = EditorSceneManager.OpenScene(EditPath, OpenSceneMode.Additive);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            File.Copy(EditPath, Path.Combine(output, "添加玩家前_磁盘_" + stamp + ".unity"));
            if (edit.isDirty && !EditorSceneManager.SaveScene(edit, Path.Combine(output, "添加玩家前_未保存_" + stamp + ".unity"), true))
                throw new IOException("未保存地图备份失败。");
            Scene main = SceneManager.GetSceneByPath(MainPath);
            bool openedMain = !main.IsValid() || !main.isLoaded;
            if (openedMain) main = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Additive);
            bool mainWasDirty = main.isDirty;
            string mainMemory = MemorySignature(main);
            try
            {
                var sourcePlayer = main.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<PlayerController>(true)).Single();
                var appearance = sourcePlayer.GetComponent<PlayerAppearance>();
                var sourceMotor = sourcePlayer.GetComponent<ActorMotor2D>();
                if (appearance == null || sourceMotor == null) throw new InvalidOperationException("正式玩家缺少外观或移动组件。");
                var appearanceData = new SerializedObject(appearance);
                var sprite = appearanceData.FindProperty("_visionSprite").objectReferenceValue as Sprite;
                if (sprite == null) throw new InvalidOperationException("正式玩家未设置视觉Sprite。");
                float spriteScale = appearanceData.FindProperty("_spriteScale").floatValue;
                Vector2 spriteOffset = appearanceData.FindProperty("_spriteOffset").vector2Value;
                var sourceCircle = sourcePlayer.GetComponent<CircleCollider2D>();
                float radius = sourceCircle == null ? 0.12f : sourceCircle.radius;
                Vector2 colliderOffset = sourceCircle == null ? Vector2.zero : sourceCircle.offset;
                var grid = edit.GetRootGameObjects().Single(go => go.name == "Poolcore Preview Grid");
                var walls = grid.transform.Find("Walls - Collision Layout").GetComponent<Tilemap>();
                var art = grid.transform.Find("Poolcore Level 01");
                var floor = Leaf(art, "01 Ceramic Floor").GetComponent<Tilemap>();
                var water = Leaf(art, "02 Shallow Water - Visual Only").GetComponent<Tilemap>();
                var camera = edit.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Camera>(true)).Single(c => c.name == "Art Preview Camera");
                var runtimeRoot = edit.GetRootGameObjects().SingleOrDefault(go => go.name == RootName);
                if (runtimeRoot == null)
                {
                    runtimeRoot = new GameObject(RootName);
                    SceneManager.MoveGameObjectToScene(runtimeRoot, edit);
                }
                camera.transform.SetParent(runtimeRoot.transform, true);
                camera.orthographic = true;
                camera.orthographicSize = 4f;
                camera.enabled = true;
                camera.tag = "MainCamera";
                if (camera.GetComponent<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
                var follow = GetOrAdd<PlayerCameraFollow>(camera.gameObject);
                var playerTransform = runtimeRoot.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == PlayerName);
                bool created = playerTransform == null;
                GameObject player;
                if (created)
                {
                    player = new GameObject(PlayerName);
                    SceneManager.MoveGameObjectToScene(player, edit);
                    player.transform.SetParent(runtimeRoot.transform, false);
                    Vector2 preferred = new Vector2(-1.3f, -9.8f);
                    Vector2 original = sourcePlayer.transform.position;
                    if (original.x > -11f && original.x < 7f && original.y > -12.5f && original.y < -1f &&
                        SafePoint(original, radius, colliderOffset, walls, floor, water)) preferred = original;
                    player.transform.position = FindSpawn(preferred, radius, colliderOffset, walls, floor, water);
                    camera.transform.position = player.transform.position + new Vector3(0f, 0f, -10f);
                }
                else player = playerTransform.gameObject;
                bool configured = player.GetComponent<PoolcorePreviewWalker>() != null;
                player.layer = 0;
                var body = GetOrAdd<Rigidbody2D>(player);
                body.bodyType = RigidbodyType2D.Dynamic;
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.simulated = true;
                var circle = GetOrAdd<CircleCollider2D>(player);
                if (created || !configured) { circle.radius = Mathf.Max(0.01f, radius); circle.offset = colliderOffset; }
                circle.enabled = true;
                circle.isTrigger = false;
                GetOrAdd<PlayerInputReader>(player);
                var motor = GetOrAdd<ActorMotor2D>(player);
                if (created || !configured)
                {
                    var motorData = new SerializedObject(motor);
                    motorData.FindProperty("_moveSpeed").floatValue = sourceMotor.MoveSpeed;
                    motorData.ApplyModifiedPropertiesWithoutUndo();
                }
                var visual = player.transform.Find("Character Sprite");
                if (visual == null)
                {
                    visual = new GameObject("Character Sprite", typeof(SpriteRenderer)).transform;
                    visual.SetParent(player.transform, false);
                    visual.localPosition = spriteOffset;
                    visual.localScale = Vector3.one * Mathf.Max(0.01f, spriteScale);
                    var renderer = visual.GetComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    var materialProperty = appearanceData.FindProperty("_spriteMaterial");
                    if (materialProperty != null && materialProperty.objectReferenceValue is Material material) renderer.sharedMaterial = material;
                }
                visual.GetComponent<SpriteRenderer>().sortingOrder = 12;
                visual.GetComponent<SpriteRenderer>().color = new Color(0.12f, 0.78f, 0.74f, 1f);
                // 预览用青色标记与深色描边，亮地砖上也能看清玩家尺寸与位置。
                var border = player.transform.Find("Observation Border");
                if (border == null)
                {
                    border = new GameObject("Observation Border", typeof(SpriteRenderer)).transform;
                    border.SetParent(player.transform, false);
                }
                border.localPosition = visual.localPosition;
                border.localScale = visual.localScale * 1.3f;
                var borderRenderer = border.GetComponent<SpriteRenderer>();
                borderRenderer.sprite = visual.GetComponent<SpriteRenderer>().sprite;
                borderRenderer.sharedMaterial = visual.GetComponent<SpriteRenderer>().sharedMaterial;
                borderRenderer.color = new Color(0.12f, 0.28f, 0.28f, 1f);
                borderRenderer.sortingOrder = 11;
                var walker = GetOrAdd<PoolcorePreviewWalker>(player);
                var walkerData = new SerializedObject(walker);
                SetReference(walkerData, "_camera", camera);
                SetReference(walkerData, "_cameraFollow", follow);
                walkerData.ApplyModifiedPropertiesWithoutUndo();
                walls.gameObject.layer = 0;
                var wallBody = GetOrAdd<Rigidbody2D>(walls.gameObject);
                wallBody.bodyType = RigidbodyType2D.Static;
                wallBody.simulated = true;
                var tileCollider = GetOrAdd<TilemapCollider2D>(walls.gameObject);
                var composite = GetOrAdd<CompositeCollider2D>(walls.gameObject);
                tileCollider.enabled = composite.enabled = true;
                composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
                composite.generationType = CompositeCollider2D.GenerationType.Manual;
                composite.isTrigger = false;
                tileCollider.usedByComposite = true;
                tileCollider.ProcessTilemapChanges();
                composite.GenerateGeometry();
                if (composite.pathCount == 0) throw new InvalidOperationException("预览碰撞墙没有生成有效Composite几何。");
                composite.generationType = CompositeCollider2D.GenerationType.Synchronous;
                walls.GetComponent<TilemapRenderer>().enabled = false;
                Physics2D.SyncTransforms();
                if (circle.Distance(composite).isOverlapped) throw new InvalidOperationException("预览玩家与碰撞墙重叠；保留当前位置，请先挪到地砖空地。");
                if (player.scene != edit || camera.gameObject.scene != edit || walkerData.FindProperty("_camera").objectReferenceValue != camera ||
                    walkerData.FindProperty("_cameraFollow").objectReferenceValue != follow || player.GetComponent<PlayerInputReader>() == null || motor == null)
                    throw new InvalidOperationException("预览玩家场景或组件接线无效。");
                if (Physics2D.GetIgnoreLayerCollision(0, 0)) throw new InvalidOperationException("项目关闭了Default层自身碰撞，预览玩家无法阻挡墙体。");
                EditorSceneManager.MarkSceneDirty(edit);
                if (!EditorSceneManager.SaveScene(edit)) throw new IOException("保存预览玩家场景失败。");
                if (Hash(File.ReadAllBytes(MainPath)) != mainHash || MemorySignature(main) != mainMemory || main.isDirty != mainWasDirty)
                    throw new InvalidOperationException("正式场景磁盘或内存发生了变更。");
                File.WriteAllText(Path.Combine(output, "Validation_PASS.txt"), "POOLCORE_PREVIEW_PLAYER_PASS\n" + EditPath +
                    "\n独立玩家仅包含输入、ActorMotor2D与预览Walker，复用正式玩家Sprite和速度。\n镜头、输入与跟随引用有效；预览墙体Composite碰撞有效，玩家未与墙重叠。\n" +
                    (created ? "首次创建出生点：" : "复用已有玩家并保留世界位置：") + player.transform.position.ToString("F3") +
                    "\n正式场景磁盘、内存和dirty状态未变。SHA256：" + mainHash + "\nWASD/方向键移动；滚轮缩放；R回到试玩起点。\n");
                SceneManager.SetActiveScene(edit);
            }
            finally { if (openedMain) EditorSceneManager.CloseScene(main, true); }
        }

        private static Vector3 FindSpawn(Vector2 preferred, float radius, Vector2 offset, Tilemap walls, Tilemap floor, Tilemap water)
        {
            for (int ring = 0; ring <= 32; ring++)
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (ring != 0 && Mathf.Abs(x) != ring && Mathf.Abs(y) != ring) continue;
                        Vector2 point = preferred + new Vector2(x, y) * 0.125f;
                        if (SafePoint(point, radius, offset, walls, floor, water)) return new Vector3(point.x, point.y, 0f);
                    }
            throw new InvalidOperationException("下庭附近找不到无墙、无水的地砖出生点。");
        }

        private static bool SafePoint(Vector2 point, float radius, Vector2 offset, Tilemap walls, Tilemap floor, Tilemap water)
        {
            for (int i = -1; i < 16; i++)
            {
                Vector2 probe = point + offset;
                if (i >= 0) probe += new Vector2(Mathf.Cos(i * Mathf.PI / 8f), Mathf.Sin(i * Mathf.PI / 8f)) * (radius + 0.025f);
                if (walls.HasTile(walls.WorldToCell(probe)) || !floor.HasTile(floor.WorldToCell(probe)) || water.HasTile(water.WorldToCell(probe))) return false;
            }
            return true;
        }

        private static Transform Leaf(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var component = go.GetComponent<T>();
            if (component == null) component = go.AddComponent<T>();
            return component;
        }
        private static void SetReference(SerializedObject data, string name, Object value)
        {
            var property = data.FindProperty(name);
            if (property == null) throw new InvalidOperationException("预览Walker缺少字段：" + name);
            property.objectReferenceValue = value;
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
