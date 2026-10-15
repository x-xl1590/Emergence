using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在隔离工程验证真实 Timeline 预览入口、恢复及连续复用；不改正式场景。</summary>
    public static class DialogueCameraPreviewChecks
    {
        private static IEnumerator _steps;
        private static double _deadline;
        private static Camera _camera;
        private static DialogueCameraSequence _first, _second;
        private static Vector3 _origin;
        private static float _size;
        private static bool _failed;
        private const string Report = "Logs/DialoguePreviewChecks";

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("仅允许隔离工程运行镜头检查。");
            Directory.CreateDirectory(Report);
            _deadline = EditorApplication.timeSinceStartup + 100d;
            _steps = EditChecks();
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > _deadline) throw new TimeoutException("镜头检查超时。");
                if (_steps != null && !_steps.MoveNext()) _steps = null;
            }
            catch (Exception error) { Finish(error); }
        }

        private static IEnumerator EditChecks()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var parent = new GameObject("Camera parent");
            parent.transform.position = new Vector3(3f, 4f, 0f);
            _camera = new GameObject("Preview camera").AddComponent<Camera>();
            _camera.transform.SetParent(parent.transform);
            _camera.transform.position = new Vector3(7f, -3f, -10f);
            _camera.orthographic = true;
            _camera.orthographicSize = 5f;
            var follow = _camera.gameObject.AddComponent<PlayerCameraFollow>();
            _first = CreateSequence("First region", new Vector3(20f, 12f), 2.6f, follow);
            _second = Object.Instantiate(_first.gameObject).GetComponent<DialogueCameraSequence>();
            _second.name = "Copied region";
            Read<Transform>(_second, "_focus").position = new Vector3(-14f, 30f);
            Set(_second, "_focusSize", 8f);
            _origin = _camera.transform.position;
            _size = _camera.orthographicSize;
            var window = TimelineEditor.GetOrCreateWindow();
            window.SetTimeline(Read<PlayableDirector>(_first, "_director"));
            window.playbackControls.SetCurrentTime(2d);
            for (int i = 0; i < 12; i++) yield return null;
            CheckTarget(_first, "Timeline 时间轴拖到 2 秒");
            window.playbackControls.SetCurrentTime(1d);
            for (int i = 0; i < 8; i++) yield return null;
            Vector3 target = Read<Transform>(_first, "_focus").position; target.z = _origin.z;
            Check(Vector3.Distance(_camera.transform.position, Vector3.Lerp(_origin, target, .5f)) < .01f,
                "时间轴拖回 1 秒没有实时采样曲线");

            // 操作真正的 Timeline Preview 开关，而非直接调用组件恢复方法。
            var state = typeof(TimelineEditor).GetProperty("state", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            state.GetType().GetProperty("previewMode").SetValue(state, false);
            for (int i = 0; i < 4; i++) yield return null;
            CheckRestored("关闭 Preview");
            window.playbackControls.SetCurrentTime(2d);
            for (int i = 0; i < 8; i++) yield return null;
            CheckTarget(_first, "重新预览");
            window.SetTimeline(Read<PlayableDirector>(_second, "_director"));
            window.playbackControls.SetCurrentTime(2d);
            for (int i = 0; i < 12; i++) yield return null;
            CheckTarget(_second, "切换到复制对象");
            window.Close();
            for (int i = 0; i < 4; i++) yield return null;
            CheckRestored("关闭 Timeline 窗口");

            window = TimelineEditor.GetOrCreateWindow();
            window.SetTimeline(Read<PlayableDirector>(_second, "_director"));
            window.playbackControls.SetCurrentTime(2d);
            for (int i = 0; i < 10; i++) yield return null;
            CheckTarget(_second, "保存前预览");
            Check(EditorSceneManager.SaveScene(_camera.gameObject.scene, "Assets/Scenes/DialoguePreviewVerification.unity"), "测试场景保存失败");
            CheckRestored("预览中保存场景");
            window.Close();
            EditorSceneManager.OpenScene("Assets/Scenes/DialoguePreviewVerification.unity");
            _camera = Object.FindObjectOfType<Camera>();
            CheckRestored("重新加载保存文件");
            Debug.Log("DIALOGUE_PREVIEW_EDIT_PASS：拖动、反向拖动、关闭 Preview、切换副本、关闭窗口、保存并重载均通过。");

            // 正式场景只读载入，在运行态依次验证原区域与用户复制的 L02。
            EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            SaveSession.FinishLaunch();
            EditorApplication.EnterPlaymode();
            while (!EditorApplication.isPlaying) yield return null;
            LevelFlow level = null;
            while (level == null || level.CurrentPhase != LevelFlow.Phase.Playing)
            {
                level = Object.FindObjectOfType<LevelFlow>();
                if (level != null) Set(level, "_skipOpening", true);
                yield return null;
            }
            level.StartCoroutine(RuntimeChecks());
        }

        private static IEnumerator RuntimeChecks()
        {
            yield return null;
            Time.timeScale = 0f;
            var sequences = Object.FindObjectsOfType<DialogueCameraSequence>();
            foreach (var sequence in sequences)
            {
                _camera = Read<Camera>(sequence, "_viewCamera");
                var focus = Read<Transform>(sequence, "_focus");
                _origin = new Vector3(focus.position.x - 5f, focus.position.y - 7f, -10f);
                _size = 1f;
                _camera.transform.position = _origin;
                _camera.orthographicSize = _size;
                if (!RuntimeAssert(sequence.Begin(), "区域无法开始：" + sequence.transform.parent.name)) yield break;
                float end = Time.realtimeSinceStartup + 5f;
                while (!sequence.IsHolding && Time.realtimeSinceStartup < end) yield return null;
                try { CheckTarget(sequence, "运行时 " + sequence.transform.parent.name); }
                catch (Exception error) { Finish(error); yield break; }
                sequence.ReturnToPlayer();
                end = Time.realtimeSinceStartup + 5f;
                while (!sequence.IsComplete && Time.realtimeSinceStartup < end) yield return null;
                try { CheckRestored("运行时返程"); Check(sequence.IsComplete, "返程未完成"); }
                catch (Exception error) { Finish(error); yield break; }
                Debug.Log("DIALOGUE_REUSE_PASS：" + sequence.transform.parent.name + " 抵达自身 Focus 并返回。");
            }
            Time.timeScale = 1f;
            Finish(null);
        }

        private static DialogueCameraSequence CreateSequence(string name, Vector3 focusPosition, float size, PlayerCameraFollow follow)
        {
            var host = new GameObject(name);
            var sequence = host.AddComponent<DialogueCameraSequence>();
            var animator = host.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var director = host.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.Manual;
            director.playableAsset = AssetDatabase.LoadAssetAtPath<TimelineAsset>("Assets/Data/Dialogue/L01SixWatchers.playable");
            foreach (var output in director.playableAsset.outputs) director.SetGenericBinding(output.sourceObject, animator);
            var focus = new GameObject("Focus").transform;
            focus.SetParent(host.transform); focus.position = focusPosition;
            Set(sequence, "_viewCamera", _camera); Set(sequence, "_cameraFollow", follow);
            Set(sequence, "_director", director); Set(sequence, "_focus", focus); Set(sequence, "_focusSize", size);
            return sequence;
        }

        private static void CheckTarget(DialogueCameraSequence sequence, string label)
        {
            Vector3 target = Read<Transform>(sequence, "_focus").position + (Vector3)Read<Vector2>(sequence, "_focusOffset");
            target.z = _origin.z;
            Check(Vector3.Distance(_camera.transform.position, target) < .015f &&
                Mathf.Abs(_camera.orthographicSize - Read<float>(sequence, "_focusSize")) < .015f,
                label + "：镜头未抵达目标，blend=" + Read<float>(sequence, "_blend") + " camera=" + _camera.transform.position + " target=" + target);
        }
        private static void CheckRestored(string label) => Check(Vector3.Distance(_camera.transform.position, _origin) < .015f && Mathf.Abs(_camera.orthographicSize - _size) < .015f, label + "：位置/大小未恢复");
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        private static bool RuntimeAssert(bool value, string message) { if (!value) Finish(new Exception(message)); return value; }
        private static T Read<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        private static void Finish(Exception error)
        {
            if (_failed) return;
            _failed = true;
            EditorApplication.update -= Tick;
            string message = error == null ? "DIALOGUE_CAMERA_PREVIEW_PASS" : error.ToString();
            File.WriteAllText(Report + "/result.txt", message);
            if (error != null) Debug.LogError(message); else Debug.Log(message);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
