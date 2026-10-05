using System.Collections.Generic;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>
    /// 复制选中的瓦片房间：清空副本的瓦片，并按“原件 → 副本”的层级映射，把副本补进所有已经引用原件的数组字段。
    /// 只做编辑器操作，不参与运行时流程，也不创建新场景。
    /// </summary>
    public static class RoomDuplicator
    {
        [MenuItem("Perception/复制房间（清空瓦片并接线）")]
        public static void DuplicateRoom()
        {
            if (Application.isPlaying) return;
            GameObject[] selections = Selection.gameObjects;
            if (selections == null || selections.Length == 0)
            {
                Debug.LogError("复制房间：请先在 Hierarchy 中选中房间根对象（例如 World / Room Grid）。");
                return;
            }

            // 先把所有选中项校验完再动手，避免中途报错留下半个副本。
            var roots = new List<Transform>();
            foreach (GameObject selected in selections)
            {
                Transform root = ResolveRoomRoot(selected.transform);
                if (root == null)
                {
                    Debug.LogError("复制房间：" + selected.name +
                        " 不是可识别的房间根对象。请选中包含 Grid 与 Walls/Floor 的对象（例如 Room Grid）；不要选 World、Player 或 Level Flow。");
                    return;
                }
                roots.Add(root);
            }

            var scene = EditorSceneManager.GetActiveScene();
            // 组件映射是全局的一张表：多选复制多个房间时，镜像阶段一次处理。
            var map = new Dictionary<Object, Object>();
            var copies = new List<GameObject>();
            int clearedMaps = 0;
            foreach (Transform root in roots)
            {
                // 与原房间同父级、同局部坐标，等价于 Ctrl+D，副本仍留在 World 下并被流程与世界渲染组覆盖。
                GameObject copy = Object.Instantiate(root.gameObject, root.parent, false);
                copy.name = UniqueName(root.parent, root.name);
                Undo.RegisterCreatedObjectUndo(copy, "复制房间");
                MapComponents(root.gameObject, copy, map);
                foreach (Tilemap tilemap in copy.GetComponentsInChildren<Tilemap>(true))
                {
                    tilemap.ClearAllTiles();
                    EditorUtility.SetDirty(tilemap);
                    clearedMaps++;
                }
                copies.Add(copy);
            }

            List<string> relinked = MirrorReferencingArrays(map);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.objects = copies.ToArray();
            Debug.Log("复制房间完成：副本 " + copies.Count + " 个，清空瓦片地图 " + clearedMaps + " 个。" +
                (relinked.Count == 0
                    ? "没有找到引用原房间组件的数组字段，新房间需要手动接线。"
                    : "已镜像引用：" + string.Join("、", relinked) + "。") +
                "副本已在 Hierarchy 中选中，先拖到新位置再开始绘制。" +
                "若玩家出生点搬到新房间，请手动把 Level Flow 的 Arrival Wall 指向新房间的 Walls。");
        }

        [MenuItem("Perception/清空选中瓦片")]
        public static void ClearSelectedTiles()
        {
            if (Application.isPlaying) return;
            int cleared = 0;
            foreach (GameObject selected in Selection.gameObjects)
            {
                foreach (Tilemap tilemap in selected.GetComponentsInChildren<Tilemap>(true))
                {
                    // 先记录整个对象再改，Ctrl+Z 能恢复瓦片。
                    Undo.RegisterCompleteObjectUndo(tilemap, "清空瓦片");
                    tilemap.ClearAllTiles();
                    EditorUtility.SetDirty(tilemap);
                    cleared++;
                }
            }
            if (cleared == 0)
            {
                Debug.LogError("清空选中瓦片：选中的对象里没有 Tilemap。");
                return;
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("清空选中瓦片完成：共 " + cleared + " 个瓦片地图，可用 Ctrl+Z 撤销。");
        }

        /// <summary>接受房间根（自身或子物体带 Grid），也接受 Walls/Floor，此时改用它们所属的 Grid 作根。</summary>
        private static Transform ResolveRoomRoot(Transform selected)
        {
            if (selected == null) return null;
            if (selected.GetComponent<Tilemap>() != null)
            {
                // 只复制 Walls 会让新瓦片地图挂在原 Grid 下、与原房间共用格子坐标，因此上移到所属 Grid。
                Grid owner = selected.GetComponentInParent<Grid>();
                if (owner != null) return owner.transform;
            }
            if (selected.GetComponentInChildren<Grid>(true) == null) return null;
            // 这些对象属于全局流程，复制它们会连带复制玩家、怪物与关卡流程。
            if (selected.GetComponentInChildren<LevelFlow>(true) != null) return null;
            if (selected.GetComponentInChildren<PlayerController>(true) != null) return null;
            if (selected.GetComponentInChildren<WorldVisualGroup>(true) != null) return null;
            return selected;
        }

        private static string UniqueName(Transform parent, string baseName)
        {
            var existing = new HashSet<string>();
            if (parent != null)
            {
                for (int i = 0; i < parent.childCount; i++) existing.Add(parent.GetChild(i).name);
            }
            else
            {
                foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                    existing.Add(root.name);
            }
            for (int suffix = 2; ; suffix++)
            {
                string candidate = baseName + " (" + suffix + ")";
                if (!existing.Contains(candidate)) return candidate;
            }
        }

        /// <summary>
        /// 按“组件类型 + 同类型第几个”把原件与副本配对，不依赖组件的排列顺序。
        /// 副本由 Instantiate 生成完整层级，因此两侧的子物体顺序一一对应。
        /// </summary>
        private static void MapComponents(GameObject original, GameObject copy, Dictionary<Object, Object> map)
        {
            var slots = new Dictionary<string, Object>();
            var counter = new Dictionary<string, int>();
            foreach (Component component in original.GetComponents<Component>())
            {
                if (component == null) continue;
                slots[SlotKey(component, counter)] = component;
            }
            counter.Clear();
            foreach (Component component in copy.GetComponents<Component>())
            {
                if (component == null) continue;
                if (slots.TryGetValue(SlotKey(component, counter), out Object source)) map[source] = component;
            }
            int children = Mathf.Min(original.transform.childCount, copy.transform.childCount);
            for (int i = 0; i < children; i++)
                MapComponents(original.transform.GetChild(i).gameObject, copy.transform.GetChild(i).gameObject, map);
        }

        private static string SlotKey(Component component, Dictionary<string, int> counter)
        {
            string type = component.GetType().Name;
            counter.TryGetValue(type, out int count);
            counter[type] = count + 1;
            return type + "#" + count;
        }

        /// <summary>
        /// 只追加、不替换：凡是已经引用了原房间组件的数组字段，都把对应副本追加到末尾。
        /// 这样 WorldVisualGroup._renderers、VisionPresenter._wallFeedback、PlayerRespawn._wallFeedback 同时补齐，
        /// 而单对象引用（LevelFlow._arrivalWall、WallContactPresenter._probe 等）保持用户当前的设置不变。
        /// Contact Gold 原本就不在渲染组里，因此不会被追加，无视觉时的接触线反馈不会被误隐藏。
        /// </summary>
        private static List<string> MirrorReferencingArrays(Dictionary<Object, Object> map)
        {
            var descriptions = new List<string>();
            if (map.Count == 0) return descriptions;

            // 第一遍只记录目标，避免在遍历 SerializedProperty 时改变数组大小。
            var targets = new List<KeyValuePair<MonoBehaviour, string>>();
            foreach (MonoBehaviour behaviour in SceneBehaviours())
            {
                var data = new SerializedObject(behaviour);
                SerializedProperty iterator = data.GetIterator();
                while (iterator.NextVisible(true))
                {
                    if (!iterator.isArray || iterator.propertyType != SerializedPropertyType.Generic) continue;
                    string path = iterator.propertyPath;
                    SerializedProperty array = data.FindProperty(path);
                    if (array == null || array.arraySize == 0) continue;
                    for (int i = 0; i < array.arraySize; i++)
                    {
                        SerializedProperty element = array.GetArrayElementAtIndex(i);
                        if (element.propertyType != SerializedPropertyType.ObjectReference) continue;
                        Object value = element.objectReferenceValue;
                        if (value == null || !map.ContainsKey(value)) continue;
                        targets.Add(new KeyValuePair<MonoBehaviour, string>(behaviour, path));
                        break;
                    }
                }
            }

            foreach (KeyValuePair<MonoBehaviour, string> target in targets)
            {
                var data = new SerializedObject(target.Key);
                SerializedProperty array = data.FindProperty(target.Value);
                var additions = new List<Object>();
                for (int i = 0; i < array.arraySize; i++)
                {
                    SerializedProperty element = array.GetArrayElementAtIndex(i);
                    if (element.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object value = element.objectReferenceValue;
                    if (value == null || !map.TryGetValue(value, out Object replacement)) continue;
                    if (additions.Contains(replacement) || Contains(array, replacement)) continue;
                    additions.Add(replacement);
                }
                if (additions.Count == 0) continue;
                int start = array.arraySize;
                array.arraySize = start + additions.Count;
                for (int i = 0; i < additions.Count; i++)
                    array.GetArrayElementAtIndex(start + i).objectReferenceValue = additions[i];
                data.ApplyModifiedProperties();
                EditorUtility.SetDirty(target.Key);
                descriptions.Add(target.Key.GetType().Name + "." + target.Value + " 追加 " + additions.Count + " 项");
            }
            return descriptions;
        }

        /// <summary>遍历当前场景所有根对象下的组件，不碰工程里的预制体资产。</summary>
        private static IEnumerable<MonoBehaviour> SceneBehaviours()
        {
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                    yield return behaviour;
            }
        }

        private static bool Contains(SerializedProperty array, Object value)
        {
            for (int i = 0; i < array.arraySize; i++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(i);
                if (element.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (element.objectReferenceValue == value) return true;
            }
            return false;
        }
    }
}
