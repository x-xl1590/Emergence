using Perception.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class PlayerFoundationScene
    {
        [MenuItem("Perception/创建玩家基础验证场景")]
        public static void Create()
        {
            if (Application.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.05f);
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.tag = "MainCamera";

            // 使用持久化的纹理与精灵资产，保存后重新打开场景也不会丢失图形。
            const string folder = "Assets/Tests/Fixtures";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Tests", "Fixtures");
            string spritePath = AssetDatabase.GenerateUniqueAssetPath(folder + "/FoundationSquare.asset");
            var texture = new Texture2D(2, 2);
            texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            texture.Apply();
            texture.filterMode = FilterMode.Point;
            AssetDatabase.CreateAsset(texture, spritePath);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f, 2f);
            sprite.name = "FoundationSquare";
            AssetDatabase.AddObjectToAsset(sprite, texture);
            var player = MakeVisual("Player", Vector2.zero, Vector2.one * 0.45f, Color.white, sprite);
            // 图形缩放放在子对象，保持刚体根对象的单位缩放。
            var root = new GameObject("Player Root");
            player.transform.SetParent(root.transform, true);
            var collider = root.AddComponent<CircleCollider2D>();
            collider.radius = 0.22f;
            root.AddComponent<PlayerController>();

            MakeWall("Top", new Vector2(0, 4), new Vector2(12, 0.3f), sprite);
            MakeWall("Bottom", new Vector2(0, -4), new Vector2(12, 0.3f), sprite);
            MakeWall("Left", new Vector2(-6, 0), new Vector2(0.3f, 8), sprite);
            MakeWall("Right", new Vector2(6, 0), new Vector2(0.3f, 8), sprite);
            AssetDatabase.SaveAssets();
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/PlayerFoundation.unity");
            EditorSceneManager.SaveScene(scene, path);
            Selection.activeGameObject = root;
            Debug.Log("已创建独立验证场景：" + path + "。WASD/方向键移动；播放时在 SenseController Inspector 解锁，再按 1～4 切换。");
        }

        private static GameObject MakeVisual(string name, Vector2 position, Vector2 size, Color color, Sprite sprite)
        {
            var item = new GameObject(name, typeof(SpriteRenderer));
            item.transform.position = position;
            item.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = item.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            return item;
        }

        private static void MakeWall(string name, Vector2 position, Vector2 size, Sprite sprite)
        {
            var wall = MakeVisual(name, position, size, new Color(0.3f, 0.5f, 0.6f), sprite);
            wall.AddComponent<BoxCollider2D>();
        }

        // 供隔离工程批处理使用；不在现有工程中自动切换场景。
        public static void ValidateAndCreate()
        {
            PlayerFoundationChecks.Run();
            Create();
        }
    }
}
