#if UNITY_EDITOR
using System;
using System.Linq;
using Perception.Player;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.EditorTools
{
    /// <summary>只修复当前已加载场景的生命接线；不会从磁盘重载或切换场景。</summary>
    public static class PlayerHealthWiringRepair
    {
        private const string Label = "修复玩家五血与低血红边";
        private const string PrefabPath = "Assets/Prefabs/UI/PlayerHealthHUD.prefab";
        private const string MainScene = "Assets/Scenes/GameScenes.unity";
        private const string EndingScene = "Assets/Scenes/EndingScene.unity";
        [Serializable]
        private sealed class SceneResult
        {
            public string scenePath;
            public string status;
            public string message;
            public int previousMaxHealth;
            public int maxHealth;
            public bool usedExistingHud;
            public bool sceneWasDirty;
        }

        private sealed class HudReferences
        {
            public Canvas Canvas;
            public LowHealthVignetteGraphic Vignette;
            public Image[] Pips;
            public bool Complete => Canvas != null && Vignette != null && Pips != null &&
                Pips.Length == 5 && Pips.All(p => p != null);
        }

        [MenuItem("Perception/玩家生命/修复当前场景")]
        public static void RepairCurrentScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(Label, "请先退出播放模式，再修复并保存当前场景。", "知道了");
                return;
            }
            try
            {
                SceneResult result = RepairLoadedScene(SceneManager.GetActiveScene());
                Debug.Log("[PlayerHealthWiringRepair] " + result.message + " 场景已标记修改，请保存。");
            }
            catch (Exception exception)
            {
                Debug.LogError("[PlayerHealthWiringRepair] " + exception.Message);
                EditorUtility.DisplayDialog(Label, exception.Message, "知道了");
            }
        }

        private static bool IsTarget(string scenePath) => scenePath == MainScene || scenePath == EndingScene;

        private static SceneResult RepairLoadedScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || !IsTarget(scene.path))
                throw new InvalidOperationException("只支持已加载的 GameScenes 或 EndingScene；不会自动打开其他场景。");

            PlayerController[] players = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerController>(true))
                .Where(player => player.GetComponent<Health>() != null).ToArray();
            if (players.Length != 1)
                throw new InvalidOperationException("目标场景必须恰好有一个带 Health 的原 PlayerController，当前找到 " + players.Length + " 个。");

            PlayerController player = players[0];
            Health health = player.GetComponent<Health>();
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            if (body == null) throw new InvalidOperationException("原玩家缺少 Rigidbody2D，已停止修复以免绑定错误对象。");

            PlayerHealthPresenter presenter = player.GetComponent<PlayerHealthPresenter>();
            HudReferences hud = FindExistingHud(scene, presenter);
            bool useExisting = hud != null && hud.Complete;
            Transform uiRoot = null;
            GameObject prefab = null;
            if (!useExisting)
            {
                uiRoot = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .FirstOrDefault(candidate => candidate.name.StartsWith("50_UI", StringComparison.Ordinal));
                if (uiRoot == null) throw new InvalidOperationException("目标场景缺少原 50_UI 根，已停止修复。");
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null || !ReadHud(prefab).Complete)
                    throw new InvalidOperationException("缺少完整的 " + PrefabPath + "；先导入生命 HUD 预制体再修复。");
                if (hud != null && hud.Canvas != null)
                    throw new InvalidOperationException("发现未完整的旧 Player Health HUD，请检查其 Low Health Red Edge 与 Health 1～5；工具不会删除或覆盖其中对象。");
            }

            var result = new SceneResult
            {
                scenePath = scene.path,
                previousMaxHealth = health.MaxHealth,
                sceneWasDirty = scene.isDirty,
                usedExistingHud = useExisting
            };

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Label);
            try
            {
                if (!useExisting)
                {
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, uiRoot);
                    Undo.RegisterCreatedObjectUndo(instance, Label);
                    instance.name = "Player Health HUD";
                    hud = ReadHud(instance);
                }

                if (presenter == null) presenter = Undo.AddComponent<PlayerHealthPresenter>(player.gameObject);
                PlayerHealthRecovery recovery = player.GetComponent<PlayerHealthRecovery>();
                if (recovery == null) recovery = Undo.AddComponent<PlayerHealthRecovery>(player.gameObject);

                Edit(health, data => data.FindProperty("_maxHealth").intValue = 5);
                Edit(recovery, data =>
                {
                    data.FindProperty("_health").objectReferenceValue = health;
                    data.FindProperty("_player").objectReferenceValue = player;
                    data.FindProperty("_body").objectReferenceValue = body;
                    data.FindProperty("_recoveryDelay").floatValue = 5f;
                    data.FindProperty("_secondsPerHealth").floatValue = 1f;
                });
                Edit(presenter, data =>
                {
                    data.FindProperty("_hudCanvas").objectReferenceValue = hud.Canvas;
                    data.FindProperty("_vignette").objectReferenceValue = hud.Vignette;
                    SerializedProperty pips = data.FindProperty("_healthPips");
                    pips.arraySize = 5;
                    for (int i = 0; i < 5; i++) pips.GetArrayElementAtIndex(i).objectReferenceValue = hud.Pips[i];
                    data.FindProperty("_twoHealthIntensity").floatValue = .24f;
                    data.FindProperty("_oneHealthIntensity").floatValue = .64f;
                    // 原填充/空血颜色、淡入速度和其它界面配置保持。
                });
                Undo.RecordObjects(new UnityEngine.Object[] { presenter, recovery, hud.Canvas, hud.Canvas.gameObject }, Label);
                presenter.enabled = true;
                recovery.enabled = true;
                hud.Canvas.gameObject.SetActive(true);
                hud.Canvas.enabled = true;
                hud.Canvas.overrideSorting = true;
                hud.Canvas.sortingOrder = 39;
                RecordPrefabChange(hud.Canvas);
                RecordPrefabChange(hud.Canvas.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undoGroup);
                result.maxHealth = health.MaxHealth;
                result.status = "success";
                result.message = "已接入原玩家：5 血、无伤 5 秒后每秒回复 1 血、2 血红边 0.24 / 1 血红边 0.64。";
                return result;
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                throw;
            }
        }

        private static void Edit(UnityEngine.Object target, Action<SerializedObject> change)
        {
            Undo.RecordObject(target, Label);
            var data = new SerializedObject(target);
            data.Update();
            change(data);
            data.ApplyModifiedProperties();
            RecordPrefabChange(target);
        }

        private static void RecordPrefabChange(UnityEngine.Object target)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        private static HudReferences FindExistingHud(Scene scene, PlayerHealthPresenter presenter)
        {
            if (presenter != null)
            {
                var data = new SerializedObject(presenter);
                var canvas = data.FindProperty("_hudCanvas").objectReferenceValue as Canvas;
                if (canvas != null && canvas.gameObject.scene == scene)
                {
                    HudReferences bound = ReadHud(canvas.gameObject);
                    if (bound.Complete) return bound;
                }
            }
            Canvas existing = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                .FirstOrDefault(canvas => canvas.name == "Player Health HUD");
            return existing == null ? null : ReadHud(existing.gameObject);
        }

        private static HudReferences ReadHud(GameObject root)
        {
            Image[] images = root.GetComponentsInChildren<Image>(true);
            var refs = new HudReferences
            {
                Canvas = root.GetComponent<Canvas>(),
                Vignette = root.GetComponentInChildren<LowHealthVignetteGraphic>(true),
                Pips = new Image[5]
            };
            for (int i = 0; i < 5; i++) refs.Pips[i] = images.FirstOrDefault(image => image.name == "Health " + (i + 1));
            return refs;
        }

    }
}
#endif
