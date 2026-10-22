using System;
using System.Collections.Generic;
using Perception.AI;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>补齐当前场景的空观察者引用，验证真实显隐与追逐；不重建怪物或地图。</summary>
    public static class WatcherBindingChecks
    {
        private static double _started;
        private static int _stage;
        private static float _until;
        private static VisionLink[] _links;
        private static Vector2 _before;

        [MenuItem("Perception/补齐怪物玩家引用")]
        public static void Repair()
        {
            if (Application.isPlaying) return;
            var roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            var sensors = new List<VisionSensor>();
            var links = new List<VisionLink>();
            foreach (var root in roots)
            {
                foreach (var sensor in root.GetComponentsInChildren<VisionSensor>(true))
                    if (sensor.GetComponent<PlayerController>() != null) sensors.Add(sensor);
                links.AddRange(root.GetComponentsInChildren<VisionLink>(true));
            }
            if (sensors.Count != 1) throw new InvalidOperationException("请确保当前场景恰好有一个带 VisionSensor 的 Player；多个玩家时请手动指定 Observer。");
            int count = 0;
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("补齐怪物玩家引用");
            foreach (var link in links)
            {
                var data = new SerializedObject(link);
                var observer = data.FindProperty("_observer");
                if (observer.objectReferenceValue != null) continue;
                observer.objectReferenceValue = sensors[0];
                data.ApplyModifiedProperties();
                count++;
            }
            Undo.CollapseUndoOperations(undo);
            if (count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("WATCHER_BINDING_REPAIRED：补齐 " + count + " / " + links.Count + " 个怪物的 Observer 引用。");
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程批处理使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Repair();
            EditorSceneManager.SaveOpenScenes();
            var data = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            data.FindProperty("_skipOpening").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("怪物引用检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var player = Object.FindObjectOfType<PlayerController>();
                var senses = player.GetComponent<SenseController>();
                var sensor = player.GetComponent<VisionSensor>();
                if (_stage == 0)
                {
                    player.GetComponent<PlayerInputReader>().enabled = false;
                    _links = Object.FindObjectsOfType<VisionLink>();
                    Check(_links.Length > 0, "主场景有注视者");
                    Move(player.GetComponent<Rigidbody2D>(), new Vector2(1000, 1000));
                    Camera.main.transform.position = new Vector3(1000, 1000, Camera.main.transform.position.z);
                    foreach (var link in _links)
                    {
                        Check(new SerializedObject(link).FindProperty("_observer").objectReferenceValue == sensor, "每个实例都绑定正式玩家");
                        Move(link.GetComponent<Rigidbody2D>(), new Vector2(1000 + Mathf.Min(1.5f, Camera.main.orthographicSize * Camera.main.aspect * 0.75f), 1000));
                        if (link.TryGetComponent(out ContactAttack attack)) attack.enabled = false;
                    }
                    senses.TrySetEnabled(SenseKind.Vision, false);
                    foreach (var link in _links) Check(!link.GetComponentInChildren<SpriteRenderer>(true).enabled, "闭眼隐藏怪物");
                    senses.Unlock(SenseKind.Vision);
                    senses.TrySetEnabled(SenseKind.Vision, true);
                    foreach (var link in _links)
                    {
                        var image = link.GetComponentInChildren<SpriteRenderer>(true);
                        Check(image.enabled && !image.forceRenderingOff && image.sprite != null && image.color.a > 0, "睁眼后图片确实处于可渲染状态");
                        Check(link.TryGetTarget(out _), "范围内无遮挡可建立视觉联系");
                    }
                    // 其余怪物移开，避免互相阻挡影响实际移动检查。
                    for (int i = 1; i < _links.Length; i++) Move(_links[i].GetComponent<Rigidbody2D>(), new Vector2(1100 + i, 1000));
                    _before = _links[0].transform.position;
                    _until = Time.time + 0.15f;
                    _stage = 1;
                }
                else if (_stage == 1 && Time.time >= _until)
                {
                    Check(_links[0].GetComponent<EnemyBrain>().CurrentState == EnemyBrain.State.Chase, "视觉开启后进入追逐");
                    Check(_links[0].transform.position.x < _before.x - 0.01f, "真实物理移动靠近玩家");
                    senses.TrySetEnabled(SenseKind.Vision, false);
                    Check(_links[0].GetComponent<EnemyBrain>().CurrentState == EnemyBrain.State.Idle, "关闭视觉立即停止");
                    for (int i = 0; i < 5; i++)
                    {
                        senses.TrySetEnabled(SenseKind.Vision, true);
                        foreach (var link in _links) Check(link.GetComponentInChildren<SpriteRenderer>(true).enabled, "反复开启仍显示所有怪物");
                        senses.TrySetEnabled(SenseKind.Vision, false);
                    }
                    _links[0].gameObject.SetActive(false);
                    _links[0].gameObject.SetActive(true);
                    senses.TrySetEnabled(SenseKind.Vision, true);
                    Check(_links[0].GetComponentInChildren<SpriteRenderer>(true).enabled, "重新激活后事件监听正常");
                    Debug.Log("WATCHER_BINDING_PASS：当前场景所有怪物引用、闭眼隐藏、睁眼显示、真实追逐、关闭即停、反复切换和重新激活通过。");
                    EditorApplication.update -= Tick;
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }
        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.velocity = Vector2.zero;
            body.position = position;
            body.transform.position = position;
            Physics2D.SyncTransforms();
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("怪物引用验证失败：" + message);
        }
    }
}
