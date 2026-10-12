#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>仅采集当前 Editor 内存中的 UI 状态，不切换、保存或修改任何场景。</summary>
    [InitializeOnLoad]
    public static class EmergenceUILayoutLiveInspect
    {
        private static double _nextPoll;
        private const string RequestName = "EmergenceUILayoutInspect.request.json";

        static EmergenceUILayoutLiveInspect() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string requestPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, RequestName);
            if (!File.Exists(requestPath)) return;
            Request request = null;
            try
            {
                request = JsonUtility.FromJson<Request>(File.ReadAllText(requestPath));
                if (request == null || string.IsNullOrWhiteSpace(request.reportPath)) return;
                string reportPath = Path.GetFullPath(request.reportPath);
                // 消费的唯一文件是此诊断请求；场景、生成目录和运行状态保持只读。
                File.Delete(requestPath);
                Save(reportPath);
            }
            catch (Exception exception)
            {
                if (request != null && !string.IsNullOrWhiteSpace(request.reportPath))
                {
                    string reportPath = Path.GetFullPath(request.reportPath);
                    Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                    File.WriteAllText(reportPath, JsonUtility.ToJson(new Report
                    { utc = DateTime.UtcNow.ToString("O"), error = exception.ToString() }, true));
                }
                Debug.LogError("EMERGENCE_UI_LIVE_INSPECT_FAILED " + exception.Message);
            }
        }

        [MenuItem("Tools/Emergence/UI/Inspect Current UI (Read Only)")]
        public static void InspectCurrent()
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "5人聚光灯", "UI原型", "20261012_双端UI切换_显示修复", "Validation");
            Save(Path.Combine(folder, "LiveUIInspect-Manual.json"));
        }

        private static void Save(string reportPath)
        {
            var scenes = new List<SceneInfo>();
            var components = new List<ComponentInfo>();
            var nodes = new List<NodeInfo>();
            var groups = new List<GroupInfo>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                scenes.Add(new SceneInfo { name = scene.name, path = scene.path, handle = scene.handle,
                    loaded = scene.isLoaded, active = SceneManager.GetActiveScene() == scene,
                    dirty = scene.isDirty, rootCount = scene.isLoaded ? scene.rootCount : 0 });
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null) continue;
                    string type = component.GetType().Name;
                    if (type != "EmergenceHudView" && type != "EmergenceUILayout" && type != "EmergencePauseMenu") continue;
                    components.Add(DescribeComponent(component));
                }
                foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    // 只汇报功能 UI；世界对象和故事内容不经过任何重建或保存。
                    foreach (Transform transform in canvas.GetComponentsInChildren<Transform>(true))
                    {
                        if (nodes.Any(item => item.instanceId == transform.gameObject.GetInstanceID())) continue;
                        nodes.Add(DescribeNode(transform.gameObject));
                    }
                    foreach (CanvasGroup group in canvas.GetComponentsInChildren<CanvasGroup>(true))
                    {
                        if (groups.Any(item => item.instanceId == group.GetInstanceID())) continue;
                        groups.Add(DescribeGroup(group));
                    }
                }
            }
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("O"), projectPath = Directory.GetParent(Application.dataPath).FullName,
                isPlaying = EditorApplication.isPlaying, isPaused = EditorApplication.isPaused,
                isCompiling = EditorApplication.isCompiling, frame = Time.frameCount,
                timeScale = Time.timeScale, screenWidth = Screen.width, screenHeight = Screen.height,
                preference = PlayerPrefs.GetInt("Emergence.UI.Layout", -1),
                hudCount = components.Count(item => item.type == "EmergenceHudView"),
                layoutCount = components.Count(item => item.type == "EmergenceUILayout"),
                pauseCount = components.Count(item => item.type == "EmergencePauseMenu"),
                scenes = scenes.ToArray(), components = components.ToArray(), nodes = nodes.ToArray(), canvasGroups = groups.ToArray()
            };
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("EMERGENCE_UI_LIVE_INSPECT_WRITTEN " + reportPath);
        }

        private static ComponentInfo DescribeComponent(MonoBehaviour component)
        {
            var references = new List<ReferenceInfo>();
            var values = new List<FieldInfo>();
            foreach (System.Reflection.FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!field.Name.StartsWith("_", StringComparison.Ordinal)) continue;
                object value = field.GetValue(component);
                var unity = value as Object;
                if (typeof(Object).IsAssignableFrom(field.FieldType)) references.Add(Ref(field.Name, unity));
                else if (value is Array array && typeof(Object).IsAssignableFrom(field.FieldType.GetElementType()))
                    for (int i = 0; i < array.Length; i++) references.Add(Ref(field.Name + "[" + i + "]", array.GetValue(i) as Object));
                else if (field.FieldType.IsPrimitive || field.FieldType.IsEnum || value is string)
                    values.Add(new FieldInfo { field = field.Name, value = value == null ? "null" : value.ToString() });
            }
            return new ComponentInfo { type = component.GetType().Name, instanceId = component.GetInstanceID(),
                gameObjectId = component.gameObject.GetInstanceID(), path = Hierarchy(component.transform),
                scene = component.gameObject.scene.path, enabled = component.enabled,
                activeSelf = component.gameObject.activeSelf, activeInHierarchy = component.gameObject.activeInHierarchy,
                references = references.ToArray(), values = values.ToArray() };
        }

        private static ReferenceInfo Ref(string field, Object target)
        {
            GameObject go = target as GameObject;
            if (target is Component component) go = component.gameObject;
            return new ReferenceInfo { field = field, instanceId = target != null ? target.GetInstanceID() : 0,
                type = target != null ? target.GetType().Name : "null", name = target != null ? target.name : "null",
                path = go != null ? Hierarchy(go.transform) : "", scene = go != null ? go.scene.path : "",
                activeSelf = go != null && go.activeSelf, activeInHierarchy = go != null && go.activeInHierarchy };
        }

        private static NodeInfo DescribeNode(GameObject go)
        {
            RectTransform rect = go.transform as RectTransform;
            Canvas canvas = go.GetComponentInParent<Canvas>(true);
            Graphic graphic = go.GetComponent<Graphic>();
            TMP_Text text = go.GetComponent<TMP_Text>();
            Button button = go.GetComponent<Button>();
            var calls = new List<ListenerInfo>();
            if (button != null)
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                {
                    Object target = button.onClick.GetPersistentTarget(i);
                    calls.Add(new ListenerInfo { targetId = target != null ? target.GetInstanceID() : 0,
                        targetType = target != null ? target.GetType().FullName : "null",
                        method = button.onClick.GetPersistentMethodName(i),
                        callState = button.onClick.GetPersistentListenerState(i).ToString() });
                }
            var corners = new Vector3[4];
            var screenCorners = new Vector2[4];
            if (rect != null)
            {
                rect.GetWorldCorners(corners);
                Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                for (int i = 0; i < 4; i++) screenCorners[i] = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
            }
            return new NodeInfo { instanceId = go.GetInstanceID(), name = go.name, path = Hierarchy(go.transform),
                scene = go.scene.path, parent = go.transform.parent != null ? Hierarchy(go.transform.parent) : "",
                activeSelf = go.activeSelf, activeInHierarchy = go.activeInHierarchy,
                activationPath = ActivationPath(go.transform), siblingIndex = go.transform.GetSiblingIndex(),
                anchoredPosition = rect != null ? rect.anchoredPosition : Vector2.zero,
                sizeDelta = rect != null ? rect.sizeDelta : Vector2.zero, rectSize = rect != null ? rect.rect.size : Vector2.zero,
                anchorMin = rect != null ? rect.anchorMin : Vector2.zero, anchorMax = rect != null ? rect.anchorMax : Vector2.zero,
                scale = go.transform.lossyScale, worldCorners = corners, screenCorners = screenCorners,
                canvasId = canvas != null ? canvas.GetInstanceID() : 0, canvasMode = canvas != null ? canvas.renderMode.ToString() : "",
                sortingOrder = canvas != null ? canvas.sortingOrder : 0, graphicDepth = graphic != null ? graphic.depth : -1,
                graphicEnabled = graphic != null && graphic.enabled, color = graphic != null ? graphic.color : Color.clear,
                rendererAlpha = graphic != null ? graphic.canvasRenderer.GetAlpha() : 0f,
                rendererCull = graphic != null && graphic.canvasRenderer.cull,
                raycastTarget = graphic != null && graphic.raycastTarget,
                text = text != null ? text.text : "", font = text != null && text.font != null ? text.font.name : "",
                fontSize = text != null ? text.fontSize : 0f, textAlpha = text != null ? text.alpha : 0f,
                isButton = button != null, interactable = button != null && button.interactable,
                listeners = calls.ToArray(), parentGroups = go.GetComponentsInParent<CanvasGroup>(true).Select(DescribeGroup).ToArray() };
        }

        private static GroupInfo DescribeGroup(CanvasGroup group) => new GroupInfo
        { instanceId = group.GetInstanceID(), path = Hierarchy(group.transform), scene = group.gameObject.scene.path,
            enabled = group.enabled, activeSelf = group.gameObject.activeSelf, activeInHierarchy = group.gameObject.activeInHierarchy,
            alpha = group.alpha, interactable = group.interactable, blocksRaycasts = group.blocksRaycasts,
            ignoreParentGroups = group.ignoreParentGroups };

        private static string Hierarchy(Transform transform)
        {
            var names = new List<string>();
            for (Transform item = transform; item != null; item = item.parent) names.Add(item.name);
            names.Reverse(); return string.Join("/", names);
        }
        private static string[] ActivationPath(Transform transform)
        {
            var names = new List<string>();
            for (Transform item = transform; item != null; item = item.parent)
                names.Add(item.name + " [self=" + item.gameObject.activeSelf + ", hierarchy=" + item.gameObject.activeInHierarchy + "]");
            names.Reverse(); return names.ToArray();
        }

        [Serializable] private sealed class Request { public string reportPath; }
        [Serializable] private sealed class Report
        {
            public string utc, projectPath, error;
            public bool isPlaying, isPaused, isCompiling;
            public int frame, screenWidth, screenHeight, preference, hudCount, layoutCount, pauseCount;
            public float timeScale;
            public SceneInfo[] scenes; public ComponentInfo[] components; public NodeInfo[] nodes; public GroupInfo[] canvasGroups;
        }
        [Serializable] private sealed class SceneInfo
        { public string name, path; public int handle, rootCount; public bool loaded, active, dirty; }
        [Serializable] private sealed class ComponentInfo
        { public string type, path, scene; public int instanceId, gameObjectId; public bool enabled, activeSelf, activeInHierarchy;
            public ReferenceInfo[] references; public FieldInfo[] values; }
        [Serializable] private sealed class ReferenceInfo
        { public string field, type, name, path, scene; public int instanceId; public bool activeSelf, activeInHierarchy; }
        [Serializable] private sealed class FieldInfo { public string field, value; }
        [Serializable] private sealed class GroupInfo
        { public string path, scene; public int instanceId; public bool enabled, activeSelf, activeInHierarchy,
            interactable, blocksRaycasts, ignoreParentGroups; public float alpha; }
        [Serializable] private sealed class ListenerInfo
        { public int targetId; public string targetType, method, callState; }
        [Serializable] private sealed class NodeInfo
        {
            public int instanceId, siblingIndex, canvasId, sortingOrder, graphicDepth;
            public string name, path, scene, parent, canvasMode, text, font;
            public string[] activationPath;
            public bool activeSelf, activeInHierarchy, graphicEnabled, rendererCull, raycastTarget, isButton, interactable;
            public Vector2 anchoredPosition, sizeDelta, rectSize, anchorMin, anchorMax;
            public Vector3 scale;
            public Vector3[] worldCorners; public Vector2[] screenCorners;
            public Color color; public float rendererAlpha, fontSize, textAlpha;
            public ListenerInfo[] listeners; public GroupInfo[] parentGroups;
        }
    }
}
#endif
