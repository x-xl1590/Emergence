using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Ending;
using Perception.Player;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>增量接入检查点过渡；只增加独立 UI、缺失引用与目标点配置，不整理或移动原场景。</summary>
    public static class CheckpointTransitionSetup
    {
        public const string GameScenePath = "Assets/Scenes/GameScenes.unity";
        public const string FontPath = "Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-Regular SDF.asset";
        private const string RootName = "Checkpoint Transition 检查点过渡";
        private const string CoverName = "Cover 黑幕与图片文字";
        private const string ArtworkName = "Artwork 可选背景图片";
        private const string LabelName = "Narration 金色打字机";

        [MenuItem("Perception/接入检查点过渡")]
        public static void Install()
        {
            var scene = SceneManager.GetSceneByPath(GameScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("请先打开 GameScenes，再接入检查点过渡；工具不会切换或覆盖当前场景。");
            InstallInScene(scene);
            Debug.Log("检查点过渡已接线，场景尚未自动保存；确认层级与配置后保存 GameScenes。");
        }

        /// <summary>供编辑器检查使用的同一接线过程；支持隔离工程中的最小 fixture，不自动保存。</summary>
        public static int InstallInScene(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("检查点接线只允许在已加载场景的编辑模式执行。");
            var respawns = All<PlayerRespawn>(scene);
            if (respawns.Length == 0) throw new InvalidOperationException("场景没有 PlayerRespawn，未创建任何过渡对象。");
            // 先验证字段与唯一表现端，避免接线失败时留下半套重复 UI。
            foreach (var respawn in respawns) Property(new SerializedObject(respawn), "_transitionPresenter");
            var presenters = All<CheckpointTransitionPresenter>(scene);
            if (presenters.Length > 1)
                throw new InvalidOperationException("场景已有多个 CheckpointTransitionPresenter，请先保留明确的一套；未自动合并或删除。");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) throw new InvalidOperationException("缺少现有中文主字库：" + FontPath);

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("接入检查点过渡");
            int undoGroup = Undo.GetCurrentGroup();
            var presenter = presenters.Length == 1 ? presenters[0] : CreateRoot(scene);
            WirePresenter(presenter, font);
            foreach (var respawn in respawns) SetMissing(respawn, "_transitionPresenter", presenter);

            var destinations = new HashSet<Transform>();
            foreach (var respawn in respawns) CollectDestination(respawn, "_respawnPoint", scene, destinations);
            foreach (var end in All<LevelEnd>(scene)) CollectDestination(end, "_destination", scene, destinations);
            foreach (var trigger in All<RespawnPointTrigger>(scene)) CollectDestination(trigger, "_destination", scene, destinations);
            // 结局入口已有自己的黑幕与跨场景流程，不给它的特殊检查点增加第二套演出。
            foreach (var entrance in All<EndingEntrance>(scene))
            {
                var point = Read<Transform>(entrance, "_checkpoint");
                if (point != null) destinations.Remove(point);
            }
            int added = 0;
            foreach (var point in destinations)
            {
                if (point.GetComponent<RespawnTransition>() != null) continue;
                Undo.AddComponent<RespawnTransition>(point.gameObject);
                added++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log("CHECKPOINT_TRANSITION_SETUP_PASS：识别 " + destinations.Count + " 个实际检查点，新增 " + added + " 个空白过渡配置；原位置、存档身份及已有配置保留。");
            return added;
        }

        /// <summary>隔离工程批处理入口；可用 -checkpointScene 指定 fixture，默认只加载游戏场景。</summary>
        public static void BatchInstall()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("BatchInstall 仅供独立 Unity 批处理；在当前编辑器使用接入菜单。");
            string[] args = Environment.GetCommandLineArgs();
            int argument = Array.IndexOf(args, "-checkpointScene");
            string path = argument >= 0 && argument + 1 < args.Length ? args[argument + 1] : GameScenePath;
            path = path.Replace('\\', '/');
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                throw new InvalidOperationException("检查点批处理需要已有的 Assets 场景路径：" + path);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            InstallInScene(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("检查点场景保存失败：" + path);
            AssetDatabase.SaveAssets();
        }

        private static CheckpointTransitionPresenter CreateRoot(Scene scene)
        {
            var uiRoots = scene.GetRootGameObjects().Where(root => root.name.StartsWith("50_UI", StringComparison.Ordinal)).ToArray();
            if (uiRoots.Length > 1) throw new InvalidOperationException("有多个 50_UI 根对象，未猜测过渡 UI 的归属。");
            Transform uiRoot;
            if (uiRoots.Length == 1) uiRoot = uiRoots[0].transform;
            else
            {
                var group = new GameObject("50_UI 界面");
                SceneManager.MoveGameObjectToScene(group, scene);
                Undo.RegisterCreatedObjectUndo(group, "创建 UI 分类入口");
                uiRoot = group.transform;
            }
            // 若只删过控制器，复用原来命名的 Canvas，不生成第二份同名画布。
            var root = uiRoot.Find(RootName);
            if (root == null) root = CreateRect(RootName, uiRoot);
            if (!(root is RectTransform))
                throw new InvalidOperationException("已有同名过渡根不是 UI RectTransform，未替换原对象或变换。");
            var canvas = root.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = Undo.AddComponent<Canvas>(root.gameObject);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 700;
            }
            if (root.GetComponent<CanvasScaler>() == null)
            {
                var scaler = Undo.AddComponent<CanvasScaler>(root.gameObject);
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = .5f;
            }
            if (root.GetComponent<GraphicRaycaster>() == null) Undo.AddComponent<GraphicRaycaster>(root.gameObject);
            return Undo.AddComponent<CheckpointTransitionPresenter>(root.gameObject);
        }

        private static void WirePresenter(CheckpointTransitionPresenter presenter, TMP_FontAsset font)
        {
            var cover = Read<CanvasGroup>(presenter, "_cover");
            var existingText = Read<ScreenTextPresenter>(presenter, "_text");
            if (cover != null && Read<Image>(presenter, "_image") != null &&
                existingText != null && Read<TMP_Text>(existingText, "_label") != null) return;
            if (cover == null)
            {
                var rect = FindRect(presenter.transform, CoverName);
                if (rect == null) { rect = CreateRect(CoverName, presenter.transform); Stretch(rect); }
                cover = rect.GetComponent<CanvasGroup>();
                if (cover == null)
                {
                    cover = Undo.AddComponent<CanvasGroup>(rect.gameObject);
                    cover.alpha = 0f; cover.blocksRaycasts = false; cover.interactable = false;
                }
                SetMissing(presenter, "_cover", cover);
            }
            // 已有整套引用时不重设 UI 布局、颜色或透明度；仅补本工具缺失的显示子对象。
            if (cover.GetComponent<Image>() == null && cover.transform.Find("Background 黑色底幕") == null)
            {
                var rect = CreateRect("Background 黑色底幕", cover.transform); Stretch(rect);
                rect.SetAsFirstSibling();
                var background = Undo.AddComponent<Image>(rect.gameObject);
                background.color = Color.black;
                background.raycastTarget = true;
            }
            if (Read<Image>(presenter, "_image") == null)
            {
                var rect = FindRect(cover.transform, ArtworkName);
                if (rect == null) { rect = CreateRect(ArtworkName, cover.transform); Stretch(rect); }
                var image = rect.GetComponent<Image>();
                if (image == null)
                {
                    image = Undo.AddComponent<Image>(rect.gameObject);
                    image.color = Color.white; image.preserveAspect = true;
                    image.raycastTarget = false; image.enabled = false;
                }
                SetMissing(presenter, "_image", image);
            }
            var text = Read<ScreenTextPresenter>(presenter, "_text");
            if (text == null)
            {
                text = presenter.GetComponent<ScreenTextPresenter>();
                if (text == null) text = Undo.AddComponent<ScreenTextPresenter>(presenter.gameObject);
                SetMissing(presenter, "_text", text);
            }
            if (Read<TMP_Text>(text, "_label") != null) return;
            var labelRect = FindRect(cover.transform, LabelName);
            if (labelRect == null)
            {
                labelRect = CreateRect(LabelName, cover.transform);
                labelRect.anchorMin = new Vector2(.12f, .30f);
                labelRect.anchorMax = new Vector2(.88f, .70f);
                labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            }
            var label = labelRect.GetComponent<TextMeshProUGUI>();
            if (label == null)
            {
                label = Undo.AddComponent<TextMeshProUGUI>(labelRect.gameObject);
                label.font = font; label.fontSize = 30f;
                label.fontStyle = FontStyles.Normal;
                label.color = new Color(.86f, .82f, .61f, 1f);
                label.alignment = TextAlignmentOptions.Center;
                label.enableWordWrapping = true;
                label.raycastTarget = false;
                label.text = string.Empty;
            }
            SetMissing(text, "_label", label);
        }

        private static void CollectDestination(Component owner, string field, Scene scene, HashSet<Transform> destinations)
        {
            var destination = Read<Transform>(owner, field);
            if (destination != null && destination.gameObject.scene == scene) destinations.Add(destination);
        }
        private static SerializedProperty Property(SerializedObject owner, string name)
        {
            var property = owner.FindProperty(name);
            if (property == null) throw new InvalidOperationException(owner.targetObject.GetType().Name + " 缺少字段 " + name + "，请先等待本轮脚本编译完成。");
            return property;
        }
        private static T Read<T>(Object target, string name) where T : Object => Property(new SerializedObject(target), name).objectReferenceValue as T;
        private static void SetMissing(Object target, string name, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = Property(serialized, name);
            if (property.objectReferenceValue != null) return;
            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static RectTransform FindRect(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child == null) return null;
            if (child is RectTransform rect) return rect;
            throw new InvalidOperationException("已有同名对象不是 UI RectTransform，未修改它：" + name);
        }
        private static RectTransform CreateRect(string name, Transform parent)
        {
            var owner = new GameObject(name, typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) owner.layer = uiLayer;
            SceneManager.MoveGameObjectToScene(owner, parent.gameObject.scene);
            owner.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(owner, "新增检查点过渡 UI");
            var rect = (RectTransform)owner.transform;
            rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
            return rect;
        }
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
