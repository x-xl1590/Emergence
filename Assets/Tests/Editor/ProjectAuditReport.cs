using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只读导出展开后的场景层级、变换与引用；不保存或修改被审查场景。</summary>
    public static class ProjectAuditReport
    {
        private const string DirectoryPath = "Logs/ProjectAudit";
        [Serializable] private class Report { public string captured; public List<SceneInfo> scenes = new List<SceneInfo>(); }
        [Serializable] private class SceneInfo { public string path; public bool dirty; public string[] dependencies; public List<Node> nodes = new List<Node>(); }
        [Serializable] private class Node
        {
            public string path, prefab; public bool activeSelf, activeHierarchy; public int id;
            public Vector3 position, localPosition, scale, localScale, rotation;
            public List<ComponentInfo> components = new List<ComponentInfo>();
        }
        [Serializable] private class ComponentInfo { public string type; public bool enabled; public string details; public List<Reference> references = new List<Reference>(); }
        [Serializable] private class Reference { public string field, target; public int id; public bool missing; }
        [MenuItem("Perception/审查/导出场景层级与引用（只读）")]
        public static void Export()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("请退出 Play Mode 后导出场景审查。");
                return;
            }
            Directory.CreateDirectory(DirectoryPath);
            var report = new Report { captured = DateTime.Now.ToString("o") };
            foreach (string path in new[] { "Assets/Scenes/GameScenes.unity", "Assets/Scenes/Start Scene.unity" })
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool preview = !scene.IsValid() || !scene.isLoaded;
                if (preview) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var entry = new SceneInfo { path = path, dirty = scene.isDirty, dependencies = AssetDatabase.GetDependencies(path, true) };
                    foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
                    {
                        var node = new Node { path = PathOf(t), id = t.gameObject.GetInstanceID(), prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject),
                            activeSelf = t.gameObject.activeSelf, activeHierarchy = t.gameObject.activeInHierarchy,
                            position = t.position, localPosition = t.localPosition, scale = t.lossyScale, localScale = t.localScale, rotation = t.localEulerAngles };
                        foreach (var component in t.GetComponents<Component>())
                        {
                            if (component == null) { node.components.Add(new ComponentInfo { type = "MISSING SCRIPT" }); continue; }
                            var info = new ComponentInfo { type = component.GetType().FullName, enabled = !(component is Behaviour b) || b.enabled };
                            if (component is Renderer renderer) info.details = "enabled=" + renderer.enabled + " forceOff=" + renderer.forceRenderingOff + " bounds=" + renderer.bounds;
                            if (component is Collider2D collider) info.details = "enabled=" + collider.enabled + " trigger=" + collider.isTrigger + " bounds=" + collider.bounds;
                            if (component is Rigidbody2D body) info.details = "type=" + body.bodyType + " simulated=" + body.simulated;
                            if (component is Tilemap map) info.details = "cellBounds=" + map.cellBounds + " usedTiles=" + map.GetUsedTilesCount();
                            if (component is MonoBehaviour || component is Renderer || component is Animator || component is AudioSource || component is Canvas)
                            {
                                var data = new SerializedObject(component); var property = data.GetIterator();
                                while (property.NextVisible(true))
                                {
                                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                                    Object value = property.objectReferenceValue;
                                    string target = value == null ? "NULL" : AssetDatabase.GetAssetPath(value);
                                    if (value is Component c && c.gameObject.scene.IsValid()) target = c.gameObject.scene.path + "::" + PathOf(c.transform) + "#" + c.GetType().Name;
                                    if (value is GameObject g && g.scene.IsValid()) target = g.scene.path + "::" + PathOf(g.transform);
                                    info.references.Add(new Reference { field = property.propertyPath, target = target, id = value != null ? value.GetInstanceID() : 0, missing = value == null && property.objectReferenceInstanceIDValue != 0 });
                                }
                                if (component is MonoBehaviour && component.GetType().Namespace?.StartsWith("Perception") == true)
                                    info.details = EditorJsonUtility.ToJson(component);
                            }
                            node.components.Add(info);
                        }
                        entry.nodes.Add(node);
                    }
                    report.scenes.Add(entry);
                }
                finally { if (preview) EditorSceneManager.CloseScene(scene, true); }
            }
            File.WriteAllText(DirectoryPath + "/scenes.json", JsonUtility.ToJson(report, true));
            Debug.Log("PROJECT_AUDIT_EXPORT_PASS：场景只读审查已导出。");
        }
        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
