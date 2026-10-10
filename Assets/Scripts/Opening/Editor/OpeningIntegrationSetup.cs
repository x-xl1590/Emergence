using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在当前主场景中追加已确认的演出接线，不生成或移动玩家、墙体和关卡对象。</summary>
    public static class OpeningIntegrationSetup
    {
        [MenuItem("Perception/符号演出/接入主场景演出")]
        public static void Run()
        {
            if (Application.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var main = EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var opening = Object.FindObjectOfType<OpeningSequenceController>(true);
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            var fs = new SerializedObject(flow);
            var player = (PlayerController)fs.FindProperty("_player").objectReferenceValue;
            var os = new SerializedObject(opening);
            var visual = (OpeningSuspendedDiamond)os.FindProperty("_visuals").objectReferenceValue;
            var camera = (Camera)os.FindProperty("_viewCamera").objectReferenceValue;
            if (os.FindProperty("_symbols").objectReferenceValue != null || player.GetComponent<SenseUnlockFlow>() != null)
                throw new InvalidOperationException("主场景已包含演出接线，停止重复创建；请直接调整现有组件。");
            Vector2 direction = fs.FindProperty("_approachDirection").vector2Value;
            float speed = player.GetComponent<ActorMotor2D>().MoveSpeed * Mathf.Clamp01(direction.magnitude * fs.FindProperty("_approachInput").floatValue);
            if (Vector2.Dot(direction.normalized, Vector2.up) < .999f || speed <= 0f || speed > 4f)
                throw new InvalidOperationException("当前自动靠墙方向或速度无法与向上飞行无缝衔接，需要先确认。");
            var source = EditorSceneManager.OpenScene(ReferenceFlightSceneBuilder.ScenePath, OpenSceneMode.Additive);
            OpeningSymbolSequence sourceSymbols = null;
            FlightGuideVisual sourceGuides = null;
            SenseUnlockPresentation sourceUnlock = null;
            foreach (var root in source.GetRootGameObjects())
            {
                if (sourceSymbols == null) sourceSymbols = root.GetComponentInChildren<OpeningSymbolSequence>(true);
                if (sourceGuides == null) sourceGuides = root.GetComponentInChildren<FlightGuideVisual>(true);
                if (sourceUnlock == null) sourceUnlock = root.GetComponentInChildren<SenseUnlockPresentation>(true);
            }
            if (sourceSymbols == null || sourceGuides == null || sourceUnlock == null) throw new InvalidOperationException("参考测试场景缺少演出组件。");
            var symbols = Copy(sourceSymbols, main);
            var guides = Copy(sourceGuides, main);
            var unlock = Copy(sourceUnlock, main);
            symbols.transform.SetParent(visual.transform, true);
            guides.transform.SetParent(visual.transform, true);
            symbols.transform.position = guides.transform.position = visual.OriginWorldPosition;
            symbols.transform.localScale = guides.transform.localScale = Vector3.one;
            unlock.name = "Sense Unlock Presentation";
            unlock.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            unlock.transform.localScale = Vector3.one;
            Set(opening, "_symbols", symbols);
            Set(opening, "_guides", guides);
            SetBool(opening, "_useReferenceFlight", true);
            SetBool(flow, "_skipOpening", false);
            SetBool(visual, "_fillDiamondBackground", true);
            var vs = new SerializedObject(visual);
            vs.FindProperty("_minimumDiamondPixelWidth").floatValue = 1.2f;
            vs.FindProperty("_minimumDiamondPixelRadius").floatValue = 3f;
            vs.ApplyModifiedPropertiesWithoutUndo();
            Set(unlock, "_viewCamera", camera);
            string materialPath = "Assets/Art/SymbolReveal/UnlockBackdrop.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Perception/Unlock Backdrop"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            Set(unlock, "_backdropMaterial", material);
            foreach (var renderer in unlock.GetComponentsInChildren<SpriteRenderer>(true)) renderer.sortingOrder = 30001;
            var unlockFlow = player.gameObject.AddComponent<SenseUnlockFlow>();
            Set(unlockFlow, "_senses", player.GetComponent<SenseController>());
            Set(unlockFlow, "_motor", player.GetComponent<ActorMotor2D>());
            Set(unlockFlow, "_health", player.GetComponent<Health>());
            Set(unlockFlow, "_presentation", unlock);
            int count = 0;
            foreach (var pickup in Object.FindObjectsOfType<SensePickup>(true))
                if (pickup.gameObject.scene == main) { Set(pickup, "_unlockFlow", unlockFlow); count++; }
            EditorSceneManager.CloseScene(source, true);
            ResolveArrivalWall(flow, player);
            EditorSceneManager.SaveScene(main);
            AssetDatabase.SaveAssets();
            Debug.Log("OPENING_INTEGRATION_READY pickups=" + count + " spawn=" + player.transform.position + " approachSpeed=" + speed +
                " normalZoom=" + camera.orthographicSize + " arrival=" + fs.FindProperty("_arrivalWall").objectReferenceValue.name);
        }

        public static void RepairArrivalWall()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = Object.FindObjectOfType<LevelFlow>(true);
            var player = (PlayerController)new SerializedObject(flow).FindProperty("_player").objectReferenceValue;
            ResolveArrivalWall(flow, player);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ResolveArrivalWall(LevelFlow flow, PlayerController player)
        {
            Physics2D.SyncTransforms();
            var data = new SerializedObject(flow);
            Vector2 direction = data.FindProperty("_approachDirection").vector2Value.normalized;
            WallOutline closest = null;
            float distance = float.PositiveInfinity;
            foreach (var hit in Physics2D.RaycastAll(player.transform.position, direction, 25f))
                if (!hit.collider.isTrigger && hit.collider.TryGetComponent<WallOutline>(out var wall) && hit.distance < distance)
                { closest = wall; distance = hit.distance; }
            if (closest == null) throw new InvalidOperationException("玩家前方没有可用墙体，不擅自搬动场景。");
            data.FindProperty("_arrivalWall").objectReferenceValue = closest;
            data.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("ARRIVAL_WALL_RESOLVED " + closest.name + " distance=" + distance);
        }

        private static T Copy<T>(T source, Scene main) where T : Component
        {
            var copy = Object.Instantiate(source.gameObject);
            copy.name = source.name;
            SceneManager.MoveGameObjectToScene(copy, main);
            copy.SetActive(true);
            return copy.GetComponent<T>();
        }

        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void SetBool(Object target, string name, bool value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).boolValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
