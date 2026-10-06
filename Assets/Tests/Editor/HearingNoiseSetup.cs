using System;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>增量接线；不重建关卡，不改 NPC 的歌声与对话。</summary>
    public static class HearingNoiseSetup
    {
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程批处理。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Perception/接入区域听觉陷阱")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var players = Object.FindObjectsOfType<PlayerController>();
            if (players.Length != 1) throw new InvalidOperationException("请在当前主场景保留一个活动玩家。");
            var player = players[0];
            var hearing = player.GetComponent<HearingPresenter>();
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            if (hearing == null || material == null) throw new InvalidOperationException("缺少听觉表现或线条材质。");
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("接入区域听觉陷阱");
            var load = Add<HearingNoiseLoad>(player.gameObject);
            Set(load, "_senses", player.GetComponent<Perception.Senses.SenseController>());
            Set(load, "_health", player.GetComponent<Health>());
            var presenter = Add<HearingNoisePresenter>(player.gameObject);
            Set(presenter, "_load", load);
            Set(presenter, "_lineMaterial", material);
            Set(hearing, "_noiseLoad", load);
            if (Object.FindObjectsOfType<HearingNoiseArea>(true).Length == 0)
            {
                var area = new GameObject("Hearing Noise Area");
                Undo.RegisterCreatedObjectUndo(area, "创建噪声区域");
                var collider = Undo.AddComponent<BoxCollider2D>(area);
                collider.isTrigger = true;
                collider.size = new Vector2(8f, 6f);
                Undo.AddComponent<HearingNoiseArea>(area);
                // 首个原型覆盖已有歌者，让风险区域同时包含值得听的信息；最终位置由关卡作者调整。
                var npc = Object.FindObjectOfType<SingingNpc>();
                area.transform.position = npc != null ? npc.transform.position : player.transform.position + Vector3.right * 12f;
                Selection.activeGameObject = area;
            }
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Debug.Log("HEARING_NOISE_SETUP：玩家负荷与反馈已接线；区域 Clip 留空，位置与 Collider Size 可调整。");
        }

        private static T Add<T>(GameObject target) where T : Component =>
            target.TryGetComponent<T>(out var item) ? item : Undo.AddComponent<T>(target);
        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }
    }
}
