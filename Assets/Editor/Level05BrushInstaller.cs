#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.EditorTools
{
    /// <summary>动态笔触仅接入独立星野地图，雨关与共用 Tile 资产保持原样。</summary>
    public static class Level05BrushInstaller
    {
        public const string Folder = "Assets/Art/Level05Brush20261017";
        public const string ScenePath = "Assets/Scenes/Level05_Starfield_Prototype.unity";

        [MenuItem("Perception/美术/星野动态瓦片/接入当前星野场景")]
        public static void InstallMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) { Debug.Log("请先打开独立星野场景，再接入专用动态材质。"); return; }
            var ground = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/StarfieldGround.mat");
            var walls = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/StarfieldWalls.mat");
            if (ground == null || walls == null) throw new InvalidOperationException("缺少星野专用材质。");
            int count = 0;
            foreach (var map in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).Where(IsTarget))
            {
                var renderer = map.GetComponent<TilemapRenderer>();
                Undo.RecordObject(renderer, "星野动态瓦片材质");
                renderer.sharedMaterial = map.name == "L05_地面" ? ground : walls;
                map.RefreshAllTiles(); count++;
            }
            if (count > 0) EditorSceneManager.MarkSceneDirty(scene);
            SceneView.RepaintAll();
            Debug.Log("已接入星野探索区与终局的 " + count + " 张外观图层；请检查后保存场景。");
        }

        public static bool IsTarget(Tilemap map)
        {
            if (map.gameObject.scene.path != ScenePath || (map.name != "L05_地面" && map.name != "L05_墙体")) return false;
            for (var parent = map.transform.parent; parent != null; parent = parent.parent)
                if (parent.name == "L05_星野_独立地图" || parent.name == "Arena_Excel原图") return true;
            return false;
        }
    }

    /// <summary>星野材质的编辑器预览；Play 模式回到游戏时钟，暂停时停止。</summary>
    [InitializeOnLoad]
    public static class Level05BrushPreviewClock
    {
        static double _next;
        static Level05BrushPreviewClock() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if (Application.isBatchMode || EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 1.0 / 15.0;
            bool edit = !EditorApplication.isPlaying;
            Shader.SetGlobalFloat("_L05BrushEditorActive", edit ? 1 : 0);
            Shader.SetGlobalFloat("_L05BrushEditorTime", (float)EditorApplication.timeSinceStartup);
            if (edit && SceneManager.GetSceneByPath(Level05BrushInstaller.ScenePath).isLoaded && SceneView.sceneViews.Count > 0) SceneView.RepaintAll();
        }
    }
}
#endif
