using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    /// <summary>编辑期管理每关的独立瓦片材质；不修改共享源材质或瓦片资产。</summary>
    public sealed class LevelTilemapStyleWindow : EditorWindow
    {
        public const string MaterialRoot = "Assets/Art/LevelTilemapStyles";
        private LevelTilemapStyleRegistry _registry;
        private Material _sourceMaterial;
        private Shader _shader;
        private string _newGroupName = "第二关";
        private Vector2 _scroll;
        private readonly HashSet<string> _collapsed = new HashSet<string>();

        [MenuItem("Perception/关卡瓦片/Shader 与材质管理")]
        public static void Open()
        {
            GetWindow<LevelTilemapStyleWindow>("关卡瓦片材质");
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += Repaint;
            _registry = FindRegistry(SceneManager.GetActiveScene());
            minSize = new Vector2(560f, 420f);
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("按关卡管理瓦片 Shader", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("勾选组和图层后批量应用。每层保存独立材质副本；未分组对象由你指定归属。取消勾选只停止管理，不隐藏图层。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                _registry = (LevelTilemapStyleRegistry)EditorGUILayout.ObjectField("场景配置", _registry, typeof(LevelTilemapStyleRegistry), true);
                if (_registry == null)
                {
                    if (GUILayout.Button("在当前场景创建配置")) _registry = GetOrCreateRegistry(SceneManager.GetActiveScene());
                    return;
                }

                _sourceMaterial = (Material)EditorGUILayout.ObjectField("材质模板", _sourceMaterial, typeof(Material), false);
                _shader = (Shader)EditorGUILayout.ObjectField("目标 Shader", _shader, typeof(Shader), false);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("勾选层 → URP 2D Lit")) ApplyPreset("Universal Render Pipeline/2D/Sprite-Lit-Default");
                if (GUILayout.Button("勾选层 → URP 2D Unlit")) ApplyPreset("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                using (new EditorGUI.DisabledScope(_sourceMaterial == null))
                    if (GUILayout.Button("复制模板到勾选层")) ApplyToManaged(_registry, _sourceMaterial, null);
                using (new EditorGUI.DisabledScope(_shader == null))
                    if (GUILayout.Button("勾选层更换 Shader")) ApplyToManaged(_registry, null, _shader);
                if (GUILayout.Button("恢复勾选层原材质")) RestoreManaged(_registry);
                EditorGUILayout.EndHorizontal();

                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                foreach (LevelTilemapStyleRegistry.LevelGroup group in _registry.Groups.ToArray()) DrawGroup(group);
                DrawUnassigned();
                EditorGUILayout.EndScrollView();

                EditorGUILayout.BeginHorizontal();
                _newGroupName = EditorGUILayout.TextField("新关卡组", _newGroupName);
                if (GUILayout.Button("创建空组", GUILayout.Width(95)))
                {
                    Undo.RecordObject(_registry, "创建瓦片关卡组");
                    _registry.RegisterGroup(Guid.NewGuid().ToString("N"), _newGroupName, null);
                    Dirty(_registry);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.HelpBox("选中 Hierarchy 的关卡容器，再点击该组的“加入所选容器”。同一个 Tilemap 无法分给两关；共用 Tilemap 需先在地图层级中拆分。保存场景后配置持久保留。", MessageType.None);
            }
        }

        private void DrawGroup(LevelTilemapStyleRegistry.LevelGroup group)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            bool expanded = !_collapsed.Contains(group.Key);
            Rect foldoutRect = EditorGUILayout.GetControlRect(false, 18, GUILayout.Width(14));
            bool nextExpanded = EditorGUI.Foldout(foldoutRect, expanded, GUIContent.none, true);
            if (nextExpanded) _collapsed.Remove(group.Key); else _collapsed.Add(group.Key);
            bool managed = EditorGUILayout.ToggleLeft("参与批量", group.Managed, GUILayout.Width(76));
            string name = EditorGUILayout.TextField(group.DisplayName);
            if (managed != group.Managed || name != group.DisplayName)
            {
                Undo.RecordObject(_registry, "修改关卡材质组");
                group.Managed = managed;
                group.DisplayName = name;
                Dirty(_registry);
            }
            EditorGUILayout.LabelField(group.Tilemaps.Count + " 层", GUILayout.Width(45));
            if (GUILayout.Button("移除组", GUILayout.Width(65)))
            {
                Undo.RecordObject(_registry, "移除瓦片关卡组");
                _registry.Groups.Remove(group);
                Dirty(_registry);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return;
            }
            EditorGUILayout.EndHorizontal();
            if (nextExpanded)
            {
                foreach (LevelTilemapStyleRegistry.TilemapEntry entry in group.Tilemaps.ToArray())
                {
                    EditorGUILayout.BeginHorizontal();
                    bool entryManaged = EditorGUILayout.Toggle(entry.Managed, GUILayout.Width(18));
                    if (entryManaged != entry.Managed)
                    {
                        Undo.RecordObject(_registry, "选择瓦片材质层");
                        entry.Managed = entryManaged;
                        Dirty(_registry);
                    }
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.ObjectField(entry.Renderer, typeof(TilemapRenderer), true);
                    Material material = entry.Renderer != null ? entry.Renderer.sharedMaterial : null;
                    if (GUILayout.Button(material != null ? material.name : "无材质", GUILayout.Width(160)))
                        if (material != null) Selection.activeObject = material;
                    if (GUILayout.Button("移出", GUILayout.Width(42)))
                    {
                        Undo.RecordObject(_registry, "移出瓦片材质层");
                        group.Tilemaps.Remove(entry);
                        Dirty(_registry);
                    }
                    EditorGUILayout.EndHorizontal();
                }
                if (GUILayout.Button("加入所选容器的未分组 Tilemap"))
                {
                    Undo.RecordObject(_registry, "加入瓦片材质组");
                    IEnumerable<TilemapRenderer> targets = Selection.gameObjects
                        .Where(item => item.scene == _registry.gameObject.scene)
                        .SelectMany(item => item.GetComponentsInChildren<TilemapRenderer>(true)).Distinct();
                    _registry.RegisterGroup(group.Key, group.DisplayName, targets);
                    Dirty(_registry);
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawUnassigned()
        {
            TilemapRenderer[] unassigned = _registry.gameObject.scene.GetRootGameObjects()
                .SelectMany(item => item.GetComponentsInChildren<TilemapRenderer>(true))
                .Where(item => !_registry.Contains(item)).ToArray();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("未分组：" + unassigned.Length + " 层", EditorStyles.boldLabel);
            foreach (TilemapRenderer renderer in unassigned)
                if (GUILayout.Button(GetPath(renderer.transform), EditorStyles.linkLabel))
                {
                    Selection.activeGameObject = renderer.gameObject;
                    EditorGUIUtility.PingObject(renderer);
                }
        }

        private void ApplyPreset(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("项目中找不到 Shader：" + shaderName);
            ApplyToManaged(_registry, null, shader);
        }

        public static LevelTilemapStyleRegistry FindRegistry(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            return scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<LevelTilemapStyleRegistry>(true)).FirstOrDefault();
        }

        public static LevelTilemapStyleRegistry GetOrCreateRegistry(Scene scene)
        {
            LevelTilemapStyleRegistry registry = FindRegistry(scene);
            if (registry != null) return registry;
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开待编辑场景。");
            GameObject go = new GameObject("Level Tilemap Styles");
            SceneManager.MoveGameObjectToScene(go, scene);
            Undo.RegisterCreatedObjectUndo(go, "创建关卡瓦片材质配置");
            registry = Undo.AddComponent<LevelTilemapStyleRegistry>(go);
            Dirty(registry);
            return registry;
        }

        // 供关卡接入脚本使用；传明确的组引用，避免批量初始化误伤其他关卡。
        public static int ApplyToGroup(LevelTilemapStyleRegistry registry, LevelTilemapStyleRegistry.LevelGroup group, Material template, Shader shader)
        {
            return ApplyEntries(registry, group.Tilemaps.Where(item => item.Managed), template, shader);
        }

        public static int ApplyToManaged(LevelTilemapStyleRegistry registry, Material template, Shader shader)
        {
            return ApplyEntries(registry, registry.Groups.Where(item => item.Managed).SelectMany(item => item.Tilemaps).Where(item => item.Managed), template, shader);
        }

        private static int ApplyEntries(LevelTilemapStyleRegistry registry, IEnumerable<LevelTilemapStyleRegistry.TilemapEntry> entries, Material template, Shader shader)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请退出运行模式后修改关卡材质。");
            if (template == null && shader == null) throw new ArgumentException("需要材质模板或目标 Shader。");
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("批量设置关卡瓦片材质");
            Undo.RecordObject(registry, "保存关卡瓦片材质");
            EnsureFolder(MaterialRoot);
            int count = 0;
            foreach (LevelTilemapStyleRegistry.TilemapEntry entry in entries)
            {
                if (entry.Renderer == null) continue;
                Material source = template != null ? template : entry.Renderer.sharedMaterial;
                Material owned = entry.OverrideMaterial;
                // 覆盖材质也必须是工具自己生成的资产，绝不原地改外部共享模板。
                string ownedPath = owned != null ? AssetDatabase.GetAssetPath(owned) : string.Empty;
                bool sharedOverride = owned != null && Object.FindObjectsOfType<LevelTilemapStyleRegistry>(true)
                    .SelectMany(item => item.Groups).SelectMany(item => item.Tilemaps)
                    .Count(item => item.OverrideMaterial == owned) > 1;
                if (owned == null || sharedOverride || !ownedPath.StartsWith(MaterialRoot + "/", StringComparison.Ordinal))
                {
                    owned = source != null ? new Material(source) : new Material(shader);
                    owned.name = SafeName(registry.gameObject.scene.name + "_" + entry.Renderer.name);
                    string path = AssetDatabase.GenerateUniqueAssetPath(MaterialRoot + "/" + owned.name + ".mat");
                    AssetDatabase.CreateAsset(owned, path);
                    Undo.RegisterCreatedObjectUndo(owned, "创建图层独立材质");
                }
                else
                {
                    Undo.RecordObject(owned, "修改图层独立材质");
                    if (source != null && source != owned)
                    {
                        string oldName = owned.name;
                        EditorUtility.CopySerialized(source, owned);
                        owned.name = oldName;
                    }
                }
                if (shader != null) owned.shader = shader;
                entry.OverrideMaterial = owned;
                Undo.RecordObject(entry.Renderer, "设置瓦片材质");
                entry.Renderer.sharedMaterial = owned;
                EditorUtility.SetDirty(owned);
                EditorUtility.SetDirty(entry.Renderer);
                count++;
            }
            Dirty(registry);
            Undo.CollapseUndoOperations(undoGroup);
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            return count;
        }

        private static void RestoreManaged(LevelTilemapStyleRegistry registry)
        {
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.RecordObject(registry, "恢复关卡原材质");
            foreach (LevelTilemapStyleRegistry.TilemapEntry entry in registry.Groups.Where(item => item.Managed).SelectMany(item => item.Tilemaps).Where(item => item.Managed))
            {
                if (entry.Renderer == null) continue;
                Undo.RecordObject(entry.Renderer, "恢复瓦片原材质");
                entry.Renderer.sharedMaterial = entry.OriginalMaterial;
                entry.OverrideMaterial = null;
            }
            Dirty(registry);
            Undo.CollapseUndoOperations(undoGroup);
            SceneView.RepaintAll();
        }

        public static int ReapplyScene(Scene scene)
        {
            LevelTilemapStyleRegistry registry = FindRegistry(scene);
            return registry != null ? registry.ApplyConfiguredMaterials() : 0;
        }

        private static void Dirty(LevelTilemapStyleRegistry registry)
        {
            EditorUtility.SetDirty(registry);
            EditorSceneManager.MarkSceneDirty(registry.gameObject.scene);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static string SafeName(string value)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            return value;
        }

        private static string GetPath(Transform item)
        {
            return item.parent == null ? item.name : GetPath(item.parent) + "/" + item.name;
        }
    }
}
