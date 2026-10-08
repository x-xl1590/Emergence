using System;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>生成独立预制体；不修改主场景或原注视者。</summary>
    public static class DarknessWatcherSetup
    {
        public const string PrefabPath = "Assets/Prefabs/Enemies/DarknessWatcher.prefab";

        public static void BuildBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            Build();
        }

        [MenuItem("Perception/创建暗视觉怪物预制体")]
        public static void Build()
        {
            if (Application.isPlaying || AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
            var root = new GameObject("Darkness Watcher Area");
            try
            {
                var area = root.AddComponent<BoxCollider2D>();
                area.isTrigger = true;
                area.size = new Vector2(10f, 6f);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Watcher.prefab");
                if (source == null) throw new InvalidOperationException("缺少 Watcher 预制体。");
                var monster = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                PrefabUtility.UnpackPrefabInstance(monster, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                monster.name = "Darkness Watcher";
                monster.transform.localPosition = Vector3.zero;
                // 新怪物的接触伤害受激活和视觉状态限制，不能保留无条件接触攻击。
                Object.DestroyImmediate(monster.GetComponent<ContactAttack>());
                var watcher = monster.AddComponent<DarknessWatcher>();
                var sound = monster.AddComponent<SoundEmitter>();
                var presenter = monster.AddComponent<DarknessWatcherPresenter>();
                Set(watcher, "_activityArea", area);
                Set(monster.GetComponent<EnemyBrain>(), "_targetSource", watcher);
                Set(presenter, "_watcher", watcher);
                Set(presenter, "_image", monster.GetComponentInChildren<SpriteRenderer>());
                Set(presenter, "_sound", sound);
                var soundData = new SerializedObject(sound);
                soundData.FindProperty("_overrideIndicatorColor").boolValue = true;
                soundData.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("DARKNESS_PREFAB_READY：已生成固定矩形与独立移动怪物，未修改场景。");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [MenuItem("Perception/补齐选中暗视觉怪物的玩家与声场引用")]
        public static void BindSelected()
        {
            if (Application.isPlaying || Selection.activeGameObject == null) return;
            var watcher = Selection.activeGameObject.GetComponentInChildren<DarknessWatcher>(true);
            if (watcher == null) throw new InvalidOperationException("请选择场景中的 Darkness Watcher Area。");
            var player = Object.FindObjectOfType<PlayerController>();
            var field = Object.FindObjectOfType<SoundField>();
            if (player == null || field == null || player.gameObject.scene != watcher.gameObject.scene ||
                field.gameObject.scene != watcher.gameObject.scene)
                throw new InvalidOperationException("请在同一场景中配置 Player 与 SoundField。");
            var observer = player.GetComponent<VisionSensor>();
            Set(watcher, "_observer", observer);
            Set(watcher.GetComponent<VisionLink>(), "_observer", observer);
            Set(watcher.GetComponent<SoundEmitter>(), "_field", field);
            Debug.Log("暗视觉怪物接线完成；保存场景即可。死亡复位由该怪物监听 Health 完成，无需加入旧怪物列表。");
        }

        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }
    }
}
