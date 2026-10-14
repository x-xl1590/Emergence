using System;
using System.IO;
using System.Linq;
using Perception.Ending;
using Perception.Player;
using Perception.Senses;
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
    /// <summary>只增量接入独立受击 Canvas；不复用黑幕或修改原 HUD，重跑仅补缺失引用。</summary>
    public static class ProjectileFeedbackSetup
    {
        private const string FontPath = "Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-Regular SDF.asset";
        private const string GameRootName = "Projectile Hit Feedback 受击反馈";
        private const string EndingRootName = "51_HitFeedback 受击反馈";

        [MenuItem("Perception/接入弹幕受击反馈")]
        public static void Install()
        {
            InstallLoaded(SceneManager.GetActiveScene());
            Debug.Log("受击反馈已接线，尚未自动保存；确认后保存当前场景。");
        }

        public static void InstallLoaded(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("请在编辑模式打开目标场景后接线；工具不会切换当前场景。");
            var players = All<PlayerController>(scene);
            if (players.Length != 1) throw new InvalidOperationException("场景必须有唯一 PlayerController，未猜测受击玩家或改动场景。");
            var player = players[0];
            var health = player.GetComponent<Health>();
            var senses = player.GetComponent<SenseController>();
            if (health == null || senses == null) throw new InvalidOperationException("玩家缺少 Health 或 SenseController，未创建受击 UI。");
            var battles = All<EndingBattle>(scene);
            if (battles.Length > 1) throw new InvalidOperationException("存在多个 EndingBattle，未猜测使用哪个镜头。");
            bool ending = battles.Length == 1 || scene.name == "EndingScene";
            var camera = FindCamera(scene, battles.FirstOrDefault());
            var presenters = All<ProjectileHitPresenter>(scene);
            if (presenters.Length > 1) throw new InvalidOperationException("已有多个 ProjectileHitPresenter，未添加或删除任何一套。");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) throw new InvalidOperationException("缺少现有中文主字库：" + FontPath);

            Undo.IncrementCurrentGroup(); Undo.SetCurrentGroupName("接入弹幕受击反馈");
            int group = Undo.GetCurrentGroup();
            bool created = presenters.Length == 0;
            var presenter = created ? CreateRoot(scene, ending) : presenters[0];
            var canvas = Read<Canvas>(presenter, "_canvas");
            if (canvas == null)
            {
                canvas = presenter.GetComponent<Canvas>();
                if (canvas == null) throw new InvalidOperationException("已有受击表现组件没有自己的 Canvas，请先为它配置 Canvas 引用。");
                SetMissing(presenter, "_canvas", canvas);
            }
            SetMissing(presenter, "_health", health);
            SetMissing(presenter, "_senses", senses);
            SetMissing(presenter, "_player", player.transform);
            SetMissing(presenter, "_camera", camera);
            if (created)
            {
                var data = new SerializedObject(presenter);
                Property(data, "_requireVision").boolValue = !ending;
                data.ApplyModifiedProperties();
            }
            if (Read<Image>(presenter, "_flash") == null)
            {
                var rect = FindOrCreateRect("Flash 红色闪屏", canvas.transform, scene, out bool newRect);
                if (newRect) Stretch(rect);
                var flash = rect.GetComponent<Image>();
                if (flash == null)
                {
                    flash = Undo.AddComponent<Image>(rect.gameObject);
                    flash.color = new Color(1f, .16f, .12f, 0f);
                    flash.raycastTarget = false;
                }
                SetMissing(presenter, "_flash", flash);
            }
            if (Read<TMP_Text>(presenter, "_damageLabel") == null)
            {
                var rect = FindOrCreateRect("Damage Number 伤害浮字", canvas.transform, scene, out bool newRect);
                if (newRect)
                {
                    rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new Vector2(140f, 80f);
                }
                var label = rect.GetComponent<TextMeshProUGUI>();
                if (label == null)
                {
                    label = Undo.AddComponent<TextMeshProUGUI>(rect.gameObject);
                    label.font = font; label.fontSize = 28f;
                    label.fontStyle = FontStyles.Normal;
                    label.alignment = TextAlignmentOptions.Center;
                    label.enableWordWrapping = false;
                    label.color = new Color(1f, .69f, .57f, 0f);
                    label.raycastTarget = false; label.text = string.Empty;
                }
                SetMissing(presenter, "_damageLabel", label);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            Debug.Log("PROJECTILE_FEEDBACK_SETUP_PASS：" + scene.name + "，独立 UGUI 受击反馈；已有配置保留，未改动原 HUD 或死亡文案。");
        }

        /// <summary>仅供隔离 Unity 批处理；指定 -feedbackScene Assets/...unity，默认处理两个正式场景。</summary>
        public static void BatchInstall()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("BatchInstall 仅供独立批处理；当前编辑器使用 InstallLoaded。");
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-feedbackScene");
            var paths = index >= 0 && index + 1 < args.Length ? new[] { args[index + 1] } :
                new[] { "Assets/Scenes/GameScenes.unity", "Assets/Scenes/EndingScene.unity" };
            foreach (string requested in paths)
            {
                string path = requested.Replace('\\', '/');
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                    throw new InvalidOperationException("需要已有的 Assets 场景路径：" + path);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                InstallLoaded(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("受击场景保存失败：" + path);
            }
            AssetDatabase.SaveAssets();
        }

        private static Camera FindCamera(Scene scene, EndingBattle battle)
        {
            if (battle != null)
            {
                var camera = Read<Camera>(battle, "_camera");
                if (camera != null && camera.gameObject.scene == scene) return camera;
            }
            var follows = All<PlayerCameraFollow>(scene).Select(follow => follow.GetComponent<Camera>()).Where(camera => camera != null).ToArray();
            if (follows.Length == 1) return follows[0];
            var cameras = All<Camera>(scene);
            var tagged = cameras.Where(camera => camera.CompareTag("MainCamera")).ToArray();
            if (tagged.Length == 1) return tagged[0];
            if (cameras.Length == 1) return cameras[0];
            throw new InvalidOperationException("无法唯一确定玩家镜头，未使用其他已加载场景的 Camera.main。");
        }

        private static ProjectileHitPresenter CreateRoot(Scene scene, bool ending)
        {
            Transform parent = null;
            if (!ending)
            {
                var roots = scene.GetRootGameObjects().Where(root => root.name.StartsWith("50_UI", StringComparison.Ordinal)).ToArray();
                if (roots.Length > 1) throw new InvalidOperationException("多个 50_UI 分类入口，未改变原层级。");
                if (roots.Length == 1) parent = roots[0].transform;
                else
                {
                    var owner = new GameObject("50_UI 界面");
                    SceneManager.MoveGameObjectToScene(owner, scene);
                    Undo.RegisterCreatedObjectUndo(owner, "新增 UI 分类入口"); parent = owner.transform;
                }
            }
            var root = FindOrCreateRect(ending ? EndingRootName : GameRootName, parent, scene, out _);
            var canvas = root.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = Undo.AddComponent<Canvas>(root.gameObject);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
            }
            if (root.GetComponent<CanvasScaler>() == null)
            {
                var scaler = Undo.AddComponent<CanvasScaler>(root.gameObject);
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = .5f;
            }
            // 纯反馈无交互，不需要 GraphicRaycaster，也不创建第二个 EventSystem。
            return Undo.AddComponent<ProjectileHitPresenter>(root.gameObject);
        }

        private static RectTransform FindOrCreateRect(string name, Transform parent, Scene scene, out bool created)
        {
            var child = parent != null ? parent.Find(name) : scene.GetRootGameObjects().FirstOrDefault(root => root.name == name)?.transform;
            created = child == null;
            if (child != null)
            {
                if (child is RectTransform existing) return existing;
                throw new InvalidOperationException("同名对象不是 UI，未替换其 Transform：" + name);
            }
            var owner = new GameObject(name, typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI"); if (uiLayer >= 0) owner.layer = uiLayer;
            SceneManager.MoveGameObjectToScene(owner, scene);
            if (parent != null) owner.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(owner, "新增受击反馈 UI");
            return (RectTransform)owner.transform;
        }
        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        private static SerializedProperty Property(SerializedObject owner, string name) => owner.FindProperty(name) ??
            throw new InvalidOperationException(owner.targetObject.GetType().Name + " 缺少字段 " + name + "，请等待相关脚本编译。");
        private static T Read<T>(Object owner, string name) where T : Object => Property(new SerializedObject(owner), name).objectReferenceValue as T;
        private static void SetMissing(Object owner, string name, Object value)
        {
            var data = new SerializedObject(owner); var field = Property(data, name);
            if (field.objectReferenceValue != null) return;
            field.objectReferenceValue = value; data.ApplyModifiedProperties();
            if (PrefabUtility.IsPartOfPrefabInstance(owner)) PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
        }
    }
}
