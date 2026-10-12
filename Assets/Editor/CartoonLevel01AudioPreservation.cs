using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>迁移时完整保存独立第一关骨架的音频根，重接来源中对它的引用；不改音频脚本或共享资源。</summary>
    internal sealed class CartoonLevel01AudioPreservation : IDisposable
    {
        private Scene _preview;
        private GameObject _root;
        private string _signature;
        public bool HasAudio => _root != null;

        public static CartoonLevel01AudioPreservation Capture(Scene source)
        {
            var preserved = new CartoonLevel01AudioPreservation();
            Scene skeleton = default;
            try
            {
                skeleton = EditorSceneManager.OpenScene(CartoonLevel01Migration.TargetPath, OpenSceneMode.Additive);
                var roots = skeleton.GetRootGameObjects();
                string[] allowed = { "Main Camera", "Scene Flow", "Level Content", "Audio Manager" };
                Require(roots.All(go => allowed.Contains(go.name)) && roots.Count(go => go.name == "Level Content") == 1 &&
                    roots.Single(go => go.name == "Level Content").transform.childCount == 0 && !roots.Any(go => go.GetComponentsInChildren<Tilemap>(true).Length > 0),
                    "目标不是已经核对过的无地图骨架，拒绝迁移。");
                var audio = roots.Where(go => go.name == "Audio Manager").ToArray();
                Require(audio.Length <= 1, "目标存在多个 Audio Manager。");
                if (audio.Length == 0) return preserved;
                // 本次已读目标所有非空对象引用均属于本树或项目资源；新的跨根引用必须先人工核对。
                foreach (var component in audio[0].GetComponentsInChildren<Component>(true))
                {
                    var property = new SerializedObject(component).GetIterator();
                    while (property.Next(true))
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var reference = property.objectReferenceValue;
                        var transform = reference is GameObject go ? go.transform : (reference as Component)?.transform;
                        Require(transform == null || transform == audio[0].transform || transform.IsChildOf(audio[0].transform),
                            "目标音频有未审计的跨根引用：" + component.GetType().Name + "." + property.propertyPath);
                    }
                }
                preserved._signature = Snapshot(audio[0]);
                preserved._preview = EditorSceneManager.NewPreviewScene();
                preserved._root = Object.Instantiate(audio[0]); preserved._root.name = audio[0].name;
                SceneManager.MoveGameObjectToScene(preserved._root, preserved._preview);
                Require(Snapshot(preserved._root) == preserved._signature, "临时保留音频树时内部引用或配置改变。");
                return preserved;
            }
            catch { preserved.Dispose(); throw; }
            finally
            {
                if (skeleton.IsValid() && skeleton.isLoaded) EditorSceneManager.CloseScene(skeleton, true);
                if (source.IsValid() && source.isLoaded) SceneManager.SetActiveScene(source);
            }
        }

        public void Merge(Scene scene, string output)
        {
            if (_root == null) return;
            var oldRoots = scene.GetRootGameObjects().Where(go => go.name == "Audio Manager").ToArray();
            Require(oldRoots.Length <= 1, "来源有多个 Audio Manager，拒绝猜测替换范围。");
            var oldRoot = oldRoots.SingleOrDefault();
            SceneManager.MoveGameObjectToScene(_root, scene); // 先移到同场景，再重接外部引用，避免跨场景引用限制。
            File.WriteAllText(Path.Combine(output, "目标音频_保留前签名.txt"), _signature);
            if (oldRoot != null)
            {
                string oldSignature = Snapshot(oldRoot);
                File.WriteAllText(Path.Combine(output, "来源音频_签名.txt"), oldSignature);
                var replacements = new Dictionary<Object, Object>();
                foreach (var transform in oldRoot.GetComponentsInChildren<Transform>(true))
                {
                    string path = RelativePath(oldRoot.transform, transform);
                    var target = path.Length == 0 ? _root.transform : _root.transform.Find(path);
                    Require(target != null, "目标音频缺少来源音频层级：" + path);
                    replacements[transform.gameObject] = target.gameObject;
                    foreach (var component in transform.GetComponents<Component>())
                    {
                        Require(component != null, "来源音频有丢失脚本。");
                        var peers = transform.GetComponents(component.GetType()); int index = Array.IndexOf(peers, component);
                        var matches = target.GetComponents(component.GetType());
                        Require(index < matches.Length, "目标音频缺少同类组件：" + path + "/" + component.GetType().Name);
                        replacements[component] = matches[index];
                    }
                }
                foreach (var component in CartoonLevel01Migration.All<Component>(scene))
                {
                    if (component == null || component.transform == oldRoot.transform || component.transform.IsChildOf(oldRoot.transform) || component.transform == _root.transform || component.transform.IsChildOf(_root.transform)) continue;
                    var serialized = new SerializedObject(component); var property = serialized.GetIterator(); bool changed = false;
                    while (property.Next(true))
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null || !replacements.TryGetValue(property.objectReferenceValue, out var replacement)) continue;
                        property.objectReferenceValue = replacement; changed = true;
                    }
                    if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                Object.DestroyImmediate(oldRoot);
                File.WriteAllText(Path.Combine(output, "音频迁移说明.txt"), oldSignature == _signature ?
                    "来源与目标音频序列化配置等价；仍完整保留目标树，所有外部引用已对应重接。\n" :
                    "来源为旧五关音乐表，目标为第一关专用配置，二者不等价。完整保留目标 Audio Manager/Music/Primary/Secondary/SFX 的内部接线、资源、音量及曲目；来源对旧管理器的引用按同层级同组件重接。\n");
            }
            Require(Snapshot(_root) == _signature, "音频树转入独立场景时配置意外改变。");
            File.WriteAllText(Path.Combine(output, "目标音频_保留后签名.txt"), Snapshot(_root));
            BindAvailablePlayer(scene, _root);
            _root = null;
            if (_preview.IsValid()) EditorSceneManager.ClosePreviewScene(_preview);
            _preview = default;
        }

        private static void BindAvailablePlayer(Scene scene, GameObject root)
        {
            var director = root.GetComponents<MonoBehaviour>().Single(component => component.GetType().Name == "GameplayAudioDirector");
            var data = new SerializedObject(director);
            var player = CartoonLevel01Migration.All<PlayerController>(scene).Single();
            var respawn = CartoonLevel01Migration.All<PlayerRespawn>(scene).Single();
            BindIfEmpty(data, "_senses", player.GetComponent<SenseController>());
            BindIfEmpty(data, "_health", player.GetComponent<Health>());
            BindIfEmpty(data, "_respawn", respawn);
            BindIfEmpty(data, "_interaction", player.GetComponents<Component>().SingleOrDefault(c => c.GetType().Name == "InteractionController"));
            BindIfEmpty(data, "_projectileReceiver", player.GetComponents<Component>().SingleOrDefault(c => c.GetType().Name == "TouchDamageReceiver"));
            var text = data.FindProperty("_textPresenters");
            if (text != null && text.arraySize == 0)
            {
                var presenters = CartoonLevel01Migration.All<MonoBehaviour>(scene).Where(c => c != null && c.GetType().Name == "ScreenTextPresenter").ToArray();
                text.arraySize = presenters.Length;
                for (int i = 0; i < presenters.Length; i++) text.GetArrayElementAtIndex(i).objectReferenceValue = presenters[i];
            }
            var rooms = data.FindProperty("_rooms");
            Require(rooms != null && rooms.arraySize == 1, "保留的目标音频必须是第一关单个房间配置。");
            var checkpoint = rooms.GetArrayElementAtIndex(0).FindPropertyRelative("_checkpoint");
            if (checkpoint.objectReferenceValue == null) checkpoint.objectReferenceValue = new SerializedObject(respawn).FindProperty("_respawnPoint").objectReferenceValue;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void BindIfEmpty(SerializedObject data, string path, Object value)
        {
            var property = data.FindProperty(path);
            if (property != null && property.objectReferenceValue == null) property.objectReferenceValue = value;
        }

        private static string Snapshot(GameObject root)
        {
            var values = new List<string>();
            foreach (var transform in root.GetComponentsInChildren<Transform>(true).OrderBy(t => RelativePath(root.transform, t)))
            {
                var items = new List<Object> { transform.gameObject }; items.AddRange(transform.GetComponents<Component>());
                foreach (var item in items)
                {
                    Require(item != null, "音频树存在丢失脚本。");
                    var property = new SerializedObject(item).GetIterator();
                    bool enterChildren = true;
                    while (property.Next(enterChildren))
                    {
                        enterChildren = property.propertyType != SerializedPropertyType.ObjectReference && property.propertyType != SerializedPropertyType.ExposedReference;
                        if (property.propertyType == SerializedPropertyType.Generic || property.propertyPath == "m_RootOrder") continue;
                        string value;
                        switch (property.propertyType)
                        {
                            case SerializedPropertyType.ObjectReference: value = Identity(root, property.objectReferenceValue); break;
                            case SerializedPropertyType.Integer: value = property.longValue.ToString(); break;
                            case SerializedPropertyType.Enum: case SerializedPropertyType.LayerMask: case SerializedPropertyType.ArraySize: value = property.intValue.ToString(); break;
                            case SerializedPropertyType.Float: value = property.doubleValue.ToString("R", CultureInfo.InvariantCulture); break;
                            case SerializedPropertyType.Boolean: value = property.boolValue.ToString(); break;
                            case SerializedPropertyType.String: value = property.stringValue; break;
                            case SerializedPropertyType.Vector2: value = property.vector2Value.ToString("R"); break;
                            case SerializedPropertyType.Vector3: value = property.vector3Value.ToString("R"); break;
                            case SerializedPropertyType.Quaternion: value = property.quaternionValue.ToString("R"); break;
                            case SerializedPropertyType.Color: value = property.colorValue.ToString("R"); break;
                            case SerializedPropertyType.AnimationCurve: value = JsonUtility.ToJson(new Curve { value = property.animationCurveValue }); break;
                            default: value = property.propertyType + "|" + property.ToString(); break;
                        }
                        values.Add(Identity(root, item) + "|" + property.propertyPath + "|" + value);
                    }
                }
            }
            return string.Join("\n", values);
        }
        [Serializable] private sealed class Curve { public AnimationCurve value; }
        private static string Identity(GameObject root, Object item)
        {
            if (item == null) return "null";
            var transform = item is GameObject go ? go.transform : (item as Component)?.transform;
            if (transform != null)
            {
                string owner = transform == root.transform || transform.IsChildOf(root.transform) ? RelativePath(root.transform, transform) : "external:" + CartoonLevel01Migration.PathOf(transform);
                return owner + "|" + item.GetType().FullName + (item is Component component ? "[" + Array.IndexOf(component.GetComponents(component.GetType()), component) + "]" : "");
            }
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string guid, out long id)) return guid + ":" + id;
            return item.GetType().FullName + ":" + item.name;
        }
        private static string RelativePath(Transform root, Transform item) => root == item ? "" : item.parent == root ? item.name : RelativePath(root, item.parent) + "/" + item.name;
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        public void Dispose()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            _root = null;
            if (_preview.IsValid()) EditorSceneManager.ClosePreviewScene(_preview);
            _preview = default;
        }
    }
}
