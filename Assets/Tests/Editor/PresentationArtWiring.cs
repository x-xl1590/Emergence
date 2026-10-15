using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static partial class PresentationIntegrationSetup
    {
        [MenuItem("Perception/表现接入/应用已确认的 hecai-2 表现")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("先退出 Play。");
            var scene = SceneManager.GetSceneByPath(SaveSystemSetup.GameScene);
            if (!scene.IsValid() || !scene.isLoaded) throw new Exception("请先打开 GameScenes。");
            var before = GameplaySnapshot(scene);
            Directory.CreateDirectory(ReportDir);
            string backup = ReportDir + "/before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity";
            if (!EditorSceneManager.SaveScene(scene, backup, true)) throw new Exception("无法备份当前场景内存。");
            ImportArt(scene);
            ImportPropArt(scene);
            SkinEnemies(scene);
            GameSet(All<PlayerWalkAnimator>(scene).Single(), "_respawn", All<PlayerRespawn>(scene).Single());
            SkinUi(scene);
            WireAudio(scene);
            foreach (var pair in before)
                if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new Exception("原玩法对象发生非预期变化，未保存场景：" + pair.Key);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("保存 GameScenes 失败。");
            var title = SceneManager.GetSceneByPath(SaveSystemSetup.TitleScene);
            bool wasLoaded = title.IsValid() && title.isLoaded;
            if (!wasLoaded) title = EditorSceneManager.OpenScene(SaveSystemSetup.TitleScene, OpenSceneMode.Additive);
            EditorSceneManager.SaveScene(title, ReportDir + "/title-before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            SkinUi(title); WireAudio(title);
            EditorSceneManager.MarkSceneDirty(title); EditorSceneManager.SaveScene(title);
            if (!wasLoaded) EditorSceneManager.CloseScene(title, true);
            SceneManager.SetActiveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(ReportDir + "/installed.txt", "PASS 原有玩法组件与碰撞序列化不变，核对组件数=" + before.Count + "\n备份=" + backup);
            Debug.Log("PRESENTATION_INSTALL_PASS：表现接入完成，原玩法组件与碰撞保持。");
        }

        private static Dictionary<Object, string> GameplaySnapshot(Scene scene)
        {
            var result = new Dictionary<Object, string>();
            foreach (var component in All<Component>(scene))
            {
                if (component == null) continue;
                bool protect = component is Collider2D || component is Rigidbody2D || component is Tilemap ||
                    component is MonoBehaviour && component.GetType().Namespace != null &&
                    component.GetType().Namespace.StartsWith("Perception") &&
                    component.GetType().Namespace != "Perception.Audio" && !(component is FourDirectionAnimator) &&
                    !(component is WorldVisualGroup) && !(component is SoundEmitter) && !(component is PlayerWalkAnimator) && !(component is Perception.UI.SenseToggleButton);
                if (protect) result[component] = EditorJsonUtility.ToJson(component);
            }
            return result;
        }

        private static void ImportArt(Scene scene)
        {
            var localWorld = All<WorldVisualGroup>(scene).Single();
            var existing = All<Transform>(scene).FirstOrDefault(t => t.name == "Integrated Presentation");
            if (existing != null) { existing.SetParent(localWorld.transform, true); return; }
            var container = new GameObject("Integrated Presentation");
            SceneManager.MoveGameObjectToScene(container, scene);
            container.transform.SetParent(localWorld.transform, true);
            var originals = All<Transform>(scene).GroupBy(PathOf).ToDictionary(g => g.Key, g => g.First());
            var imported = new List<Renderer>();
            var rootNames = new[] { "Sunlit Courtyard Level 01", "Level02_Artwork", "Level03_Artwork", "Level04 Cream Ground", "Level04 Sage Beds", "Level05 Baked Terrain" };
            foreach (string file in Directory.GetFiles("Assets/_IntegrationSources", "*.unity").OrderBy(p => p))
            {
                var source = EditorSceneManager.OpenScene(file.Replace('\\', '/'), OpenSceneMode.Additive);
                try
                {
                    var room = new GameObject(Path.GetFileNameWithoutExtension(file));
                    SceneManager.MoveGameObjectToScene(room, scene); room.transform.SetParent(container.transform, false);
                    // 保留源 Grid 的单元尺度与变换；新层只渲染，没有任何碰撞体。
                    var sourceGrid = All<Grid>(source).First(g => g.name == "Room Grid");
                    var gridGo = new GameObject("Artwork Grid"); gridGo.transform.SetParent(room.transform, false);
                    gridGo.transform.SetPositionAndRotation(sourceGrid.transform.position, sourceGrid.transform.rotation);
                    gridGo.transform.localScale = sourceGrid.transform.lossyScale;
                    EditorUtility.CopySerialized(sourceGrid, gridGo.AddComponent<Grid>());
                    foreach (var t in All<Transform>(source).Where(t => rootNames.Contains(t.name)))
                    {
                        var copy = Object.Instantiate(t.gameObject, gridGo.transform, true);
                        copy.name = t.name;
                        Sanitize(copy, source, scene, originals);
                        imported.AddRange(copy.GetComponentsInChildren<Renderer>(true));
                    }
                    foreach (var map in All<Tilemap>(source).Where(t => t.name == "Floor" || t.name == "Walls" || t.name == "Walls (1)"))
                    {
                        // 不实例化墙体的机关/怪物子对象，只复制 Tilemap 与 Renderer。
                        var go = new GameObject(map.name + " Artwork"); go.transform.SetParent(gridGo.transform, false);
                        go.transform.localPosition = map.transform.localPosition;
                        go.transform.localRotation = map.transform.localRotation;
                        go.transform.localScale = map.transform.localScale;
                        EditorUtility.CopySerialized(map, go.AddComponent<Tilemap>());
                        var renderer = go.AddComponent<TilemapRenderer>();
                        EditorUtility.CopySerialized(map.GetComponent<TilemapRenderer>(), renderer);
                        imported.Add(renderer);
                    }
                }
                finally { EditorSceneManager.CloseScene(source, true); }
            }
            foreach (var map in All<Tilemap>(scene).Where(m => !m.transform.IsChildOf(container.transform)))
                if (map.name == "Walls" || map.name == "Floor") map.GetComponent<TilemapRenderer>().enabled = false;
            var data = new SerializedObject(localWorld);
            var field = data.FindProperty("_renderers");
            var old = Enumerable.Range(0, field.arraySize).Select(i => field.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
            // 拾取物有独立的无视觉可见例外；普通世界统一注册，原撞墙金线不加入。
            var markers = container.GetComponentsInChildren<CartoonCourtyardMechanismVisual>(true).Select(c => c.PickupMarker).ToArray();
            old.AddRange(imported.Where(r => !markers.Contains(r)));
            field.arraySize = old.Count;
            for (int i = 0; i < old.Count; i++) field.GetArrayElementAtIndex(i).objectReferenceValue = old[i];
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Sanitize(GameObject root, Scene source, Scene target, Dictionary<string, Transform> originals)
        {
            var transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (var t in transforms)
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                foreach (var component in t.GetComponents<Component>())
                {
                    bool allowed = component is Transform || component is Renderer || component is MeshFilter || component is Tilemap ||
                        component is Grid || component is Light2D || component is Volume || component is CourtyardSunlight ||
                        component is CourtyardSunShafts || component is CartoonCourtyardMechanismVisual;
                    if (!allowed) Object.DestroyImmediate(component);
                }
            }
            foreach (var component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform) continue;
                var data = new SerializedObject(component); var p = data.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.name == "m_GameObject") continue;
                    var reference = p.objectReferenceValue;
                    var tr = reference is Component c ? c.transform : reference is GameObject go ? go.transform : null;
                    if (tr == null || tr.gameObject.scene != source) continue;
                    Transform match;
                    originals.TryGetValue(PathOf(tr).Replace("Walls (1)/", "Walls/"), out match);
                    Object replacement = null;
                    if (match != null) replacement = reference is GameObject ? match.gameObject : match.GetComponent(reference.GetType());
                    if (reference is SenseController) replacement = All<SenseController>(target).Single();
                    if (reference is WorldVisualGroup) replacement = All<WorldVisualGroup>(target).Single();
                    if (reference is Camera) replacement = All<Camera>(target).First();
                    if (p.name == "_playerRenderer") replacement = All<PlayerAppearance>(target).Single().GetComponentInChildren<SpriteRenderer>(true);
                    p.objectReferenceValue = replacement;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ImportPropArt(Scene scene)
        {
            var originals = All<Transform>(scene).GroupBy(PathOf).ToDictionary(g => g.Key, g => g.First());
            var world = All<WorldVisualGroup>(scene).Single();
            foreach (string file in Directory.GetFiles("Assets/_IntegrationSources", "*.unity"))
            {
                var source = EditorSceneManager.OpenScene(file.Replace('\\', '/'), OpenSceneMode.Additive);
                try
                {
                    foreach (var image in All<SpriteRenderer>(source))
                    {
                        var parent = image.transform.parent;
                        if (!image.name.StartsWith("Level0") || parent == null || parent.GetComponent<SpriteRenderer>() == null) continue;
                        if (!originals.TryGetValue(PathOf(parent).Replace("Walls (1)/", "Walls/"), out var local)) continue;
                        if (image.sprite == null) throw new Exception("机关素材未导入：" + image.name);
                        var owner = Child(local.gameObject, image.name);
                        owner.transform.localPosition = image.transform.localPosition;
                        owner.transform.localRotation = image.transform.localRotation;
                        owner.transform.localScale = image.transform.localScale;
                        var target = GetOrAdd<SpriteRenderer>(owner); EditorUtility.CopySerialized(image, target);
                        var appearance = GetOrAdd<PropAppearance>(owner);
                        GameSet(appearance, "_original", local.GetComponent<SpriteRenderer>());
                        GameSet(appearance, "_image", target); GameSet(appearance, "_world", world);
                        GameSet(appearance, "_plate", local.GetComponentInParent<PressurePlate>());
                        GameSet(appearance, "_released", image.sprite);
                        string onName = image.sprite.name.Replace("plate_off", "plate_on");
                        var pressed = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(image.sprite)).OfType<Sprite>().FirstOrDefault(s => s.name == onName);
                        if (onName != image.sprite.name && (pressed == null || pressed == image.sprite))
                            pressed = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(image.sprite).Replace("plate_off.png", "plate_on.png"));
                        GameSet(appearance, "_pressed", pressed);
                    }
                }
                finally { EditorSceneManager.CloseScene(source, true); }
            }
        }
    }
}
