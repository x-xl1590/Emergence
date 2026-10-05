using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class VisionSceneBuilder
    {
        [MenuItem("Perception/创建开场与视觉整合场景")]
        public static void Build()
        {
            if (Application.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            const string source = "Assets/Scenes/OpeningActOne.unity";
            string destination = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/PerceptionStart.unity");
            if (!AssetDatabase.CopyAsset(source, destination)) throw new System.InvalidOperationException("无法复制开场场景。");
            var scene = EditorSceneManager.OpenScene(destination, OpenSceneMode.Single);
            var opening = Object.FindObjectOfType<OpeningSequenceController>();
            var camera = Object.FindObjectOfType<Camera>();
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            if (opening == null || camera == null || material == null)
                throw new System.InvalidOperationException("开场场景缺少控制器、镜头或材质。");

            var world = new GameObject("World");
            world.SetActive(false);
            var renderers = new List<Renderer>();
            var feedback = new List<WallContactPresenter>();
            var top = MakeWall(world.transform, "Arrival Wall", new Vector2(0f, 1.5f), new Vector2(12f, 0.3f), material, renderers, feedback);
            MakeWall(world.transform, "Left Wall", new Vector2(-6f, -2.75f), new Vector2(0.3f, 8.5f), material, renderers, feedback);
            MakeWall(world.transform, "Right Wall", new Vector2(6f, -2.75f), new Vector2(0.3f, 8.5f), material, renderers, feedback);
            MakeWall(world.transform, "Bottom Wall", new Vector2(0f, -7f), new Vector2(12f, 0.3f), material, renderers, feedback);
            MakeWall(world.transform, "Inner Wall", new Vector2(2.5f, -3.5f), new Vector2(2.5f, 0.35f), material, renderers, feedback);

            // 简单地面线只用于让原型中的视觉开启有可辨认的空间信息。
            for (int i = -5; i <= 5; i++)
            {
                var grid = MakeLine(world.transform, "Floor Mark", material, new Color(0.21f, 0.31f, 0.32f, 0.18f), 0.012f, -5);
                grid.positionCount = 2;
                grid.SetPosition(0, new Vector3(i, -6.8f));
                grid.SetPosition(1, new Vector3(i, 1.2f));
                renderers.Add(grid);
            }
            var worldGroup = world.AddComponent<WorldVisualGroup>();
            SetArray(worldGroup, "_renderers", renderers.ToArray());
            worldGroup.SetVisible(false);

            var player = new GameObject("Player");
            player.SetActive(false);
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            var collider = player.AddComponent<CircleCollider2D>();
            collider.radius = 0.2f;
            var controller = player.AddComponent<PlayerController>();
            controller.enabled = false;
            var motor = player.GetComponent<ActorMotor2D>();
            var senses = player.GetComponent<SenseController>();
            var probe = player.AddComponent<WallContactProbe>();
            foreach (WallContactPresenter wall in feedback) SetObject(wall, "_probe", probe);
            var diamond = player.AddComponent<DiamondVisual>();
            diamond.Configure(material, 0.2f, 0.024f, new Color(0.79f, 0.76f, 0.62f, 0.9f), 4.8f, 0.07f);
            var vision = player.AddComponent<VisionPresenter>();
            SetObject(vision, "_senses", senses);
            SetArray(vision, "_worldGroups", new Object[] { worldGroup });
            SetArray(vision, "_wallFeedback", feedback.ToArray());

            var pickup = new GameObject("Vision Pickup");
            pickup.transform.SetParent(world.transform, false);
            pickup.transform.localPosition = new Vector3(-1.7f, -1.4f);
            var trigger = pickup.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 0.42f;
            pickup.AddComponent<SensePickup>();
            var pickupVisual = pickup.AddComponent<DiamondVisual>();
            pickupVisual.Configure(material, 0.15f, 0.028f, new Color(1f, 0.8f, 0.4f, 0.95f), 2.8f, 0.16f);

            var follow = camera.gameObject.AddComponent<PlayerCameraFollow>();
            var flow = new GameObject("Level Flow").AddComponent<LevelFlow>();
            SetObject(flow, "_opening", opening);
            SetObject(flow, "_worldRoot", world.transform);
            SetObject(flow, "_player", controller);
            SetObject(flow, "_diamond", diamond);
            SetObject(flow, "_motor", motor);
            SetObject(flow, "_probe", probe);
            SetObject(flow, "_arrivalWall", top);
            SetObject(flow, "_cameraFollow", follow);
            EditorSceneManager.SaveScene(scene, destination);
            Debug.Log("开场视觉整合场景生成成功：" + destination);
        }

        private static WallOutline MakeWall(Transform parent, string name, Vector2 position, Vector2 size,
            Material material, List<Renderer> renderers, List<WallContactPresenter> feedback)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = position;
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = size;
            var outline = wall.AddComponent<WallOutline>();
            var full = MakeLine(wall.transform, "World Outline", material, new Color(0.65f, 0.6f, 0.39f, 0.65f), 0.035f, 0);
            full.loop = true;
            full.positionCount = 4;
            Vector2 half = size * 0.5f;
            full.SetPositions(new[] { new Vector3(-half.x, -half.y), new Vector3(half.x, -half.y),
                new Vector3(half.x, half.y), new Vector3(-half.x, half.y) });
            renderers.Add(full);
            var local = MakeLine(wall.transform, "Contact Gold", material, Color.white, 0.045f, 8);
            local.useWorldSpace = true;
            local.enabled = false;
            var presenter = wall.AddComponent<WallContactPresenter>();
            SetObject(presenter, "_line", local);
            feedback.Add(presenter);
            return outline;
        }

        private static LineRenderer MakeLine(Transform parent, string name, Material material, Color color, float width, int order)
        {
            var obj = new GameObject(name, typeof(LineRenderer));
            obj.transform.SetParent(parent, false);
            var line = obj.GetComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.widthMultiplier = width;
            line.startColor = color;
            line.endColor = color;
            line.numCapVertices = 3;
            line.numCornerVertices = 3;
            line.sortingOrder = order;
            return line;
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string property, Object[] values)
        {
            var serialized = new SerializedObject(target);
            var array = serialized.FindProperty(property);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
