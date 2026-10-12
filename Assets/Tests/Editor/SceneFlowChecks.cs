using System;
using Perception.Editor;
using Perception.Flow;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;

namespace Perception.Tests
{
    public static class SceneFlowChecks
    {
        [MenuItem("Perception/场景流程/运行流程检查")]
        public static void RunMenu()
        {
            RunChecks();
            Debug.Log("[SceneFlowChecks] PASS");
        }

        public static void RunBatch()
        {
            try
            {
                RunChecks();
                Debug.Log("[SceneFlowChecks] PASS");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static void RunChecks()
        {
            Check(GameSceneCatalog.Count == 7, "正式内容场景应为七个");
            Check(GameSceneCatalog.TryGetNext(GameSceneId.Opening, out GameSceneId first) &&
                first == GameSceneId.Level01SunlitCourtyard, "开场下一场应为第一关");
            Check(GameSceneCatalog.TryGetNext(GameSceneId.Level05StarNight, out GameSceneId ending) &&
                ending == GameSceneId.Ending, "第五关下一场应为结局");
            Check(!GameSceneCatalog.TryGetNext(GameSceneId.Ending, out _), "结局不应还有下一场");
            Check(GameSceneCatalog.TryGetPrevious(GameSceneId.Ending, out GameSceneId levelFive) &&
                levelFive == GameSceneId.Level05StarNight, "结局上一场应为第五关");
            Check(!GameSceneCatalog.TryGetPrevious(GameSceneId.Opening, out _), "开场不应还有上一场");
            CheckSessionRoundTrip();
            SceneStructureSetup.ValidateOrThrow();
        }

        private static void CheckSessionRoundTrip()
        {
            GameSessionState.Reset();
            var source = new GameObject("Scene Flow Check Source");
            var target = new GameObject("Scene Flow Check Target");
            try
            {
                SenseController sourceSenses = source.AddComponent<SenseController>();
                Health sourceHealth = source.AddComponent<Health>();
                SetMaxHealth(sourceHealth, 3);
                sourceSenses.Unlock(SenseKind.Vision);
                sourceSenses.Unlock(SenseKind.Hearing);
                sourceSenses.TrySetEnabled(SenseKind.Hearing, true);
                Check(sourceHealth.TryApplyDamage(1), "源生命扣血失败");
                GameSessionState.Capture(sourceSenses, sourceHealth);

                SenseController targetSenses = target.AddComponent<SenseController>();
                Health targetHealth = target.AddComponent<Health>();
                SetMaxHealth(targetHealth, 3);
                GameSessionState.Apply(targetSenses, targetHealth);

                Check(targetSenses.IsUnlocked(SenseKind.Vision), "视觉解锁未跨场景保留");
                Check(targetSenses.IsUnlocked(SenseKind.Hearing) && targetSenses.IsEnabled(SenseKind.Hearing),
                    "听觉状态未跨场景保留");
                Check(!targetSenses.IsEnabled(SenseKind.Vision), "关闭的视觉不应在下一场景自动打开");
                Check(targetHealth.CurrentHealth == 2, "当前生命未跨场景保留");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(target);
                GameSessionState.Reset();
            }
        }

        private static void SetMaxHealth(Health health, int value)
        {
            var serialized = new SerializedObject(health);
            serialized.FindProperty("_maxHealth").intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
