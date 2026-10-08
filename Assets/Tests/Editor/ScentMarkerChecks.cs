using System;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class ScentMarkerChecks
    {
        private static int _stage, _baseline;
        private static double _started;
        private static float _until;
        private static PlayerController _player;
        private static SenseController _senses;
        private static SmellHintPresenter _hint;
        private static ParticleSystem _smoke;
        private static ScentMarker _point, _path;
        private static Camera _camera;
        private static ScentTrail _trail;
        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            _stage = 0;
            _started = EditorApplication.timeSinceStartup;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("气味标记检查超时：" + _stage);
                if (!EditorApplication.isPlaying) return;
                if (Object.FindObjectOfType<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing || Time.time < _until) return;
                switch (_stage)
                {
                    case 0:
                        _player = Object.FindObjectOfType<PlayerController>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        _player.GetComponent<ScentTrailEmitter>().enabled = false;
                        _senses = _player.GetComponent<SenseController>();
                        _hint = _player.GetComponent<SmellHintPresenter>();
                        _trail = Object.FindObjectOfType<ScentTrail>();
                        _trail.enabled = false;
                        foreach (var marker in Object.FindObjectsOfType<ScentMarker>()) marker.enabled = false;
                        _smoke = _player.transform.Find("Scent Smoke").GetComponent<ParticleSystem>();
                        _camera = Camera.main;
                        Object.FindObjectOfType<PlayerCameraFollow>().enabled = false;
                        _camera.transform.position = new Vector3(1000, 1000, -10);
                        _camera.orthographicSize = 3.5f;
                        Move(new Vector2(1000, 1000));
                        _point = NewMarker("Point Test", new Vector2(1000.7f, 1000), false);
                        _path = NewMarker("Path Test", new Vector2(1000, 1001), true);
                        var wall = new GameObject("Scent Test Wall", typeof(BoxCollider2D));
                        wall.layer = LayerMask.NameToLayer("VisionBlocker");
                        wall.transform.position = new Vector3(1000.35f, 1000);
                        wall.GetComponent<BoxCollider2D>().size = new Vector2(0.1f, 1.2f);
                        _senses.TrySetEnabled(SenseKind.Smell, false);
                        _until = Time.time + 0.4f;
                        break;
                    case 1:
                        Check(_hint.CurrentMarker == null && _smoke.particleCount == 0, "关闭嗅觉时标记和提示隐藏");
                        _senses.Unlock(SenseKind.Smell);
                        _senses.TrySetEnabled(SenseKind.Smell, true);
                        _until = Time.time + 0.7f;
                        break;
                    case 2:
                        Check(_hint.CurrentMarker == _point && _hint.DisplayedText == "Point Test", "隔墙选择最近标记并显示文字");
                        Check(!_senses.IsEnabled(SenseKind.Vision) && _smoke.particleCount > 0, "无视觉仍显示点和路径");
                        Check(_player.enabled && !_player.GetComponent<InteractionController>().IsTalking, "提示不锁玩家或进入对话");
                        var motor = _player.GetComponent<ActorMotor2D>();
                        motor.SetMoveIntent(Vector2.up);
                        motor.SendMessage("FixedUpdate");
                        Check(_player.GetComponent<Rigidbody2D>().velocity.y > 0f, "提示显示期间仍可驱动移动");
                        motor.Stop();
                        CapturePreview();
                        _point.gameObject.SetActive(false);
                        Move(new Vector2(1001.7f, 1000.9f));
                        _until = Time.time + 0.7f;
                        break;
                    case 3:
                        Check(_hint.CurrentMarker == _path && _hint.DisplayedText == "Path Test", "按路径中段距离提示而不是根对象距离");
                        _path.transform.position += Vector3.right * 100f;
                        _until = Time.time + 0.7f;
                        break;
                    case 4:
                        Check(_hint.CurrentMarker == null && _smoke.particleCount == 0, "画面外不显示标记");
                        _path.transform.position -= Vector3.right * 100f;
                        _until = Time.time + 0.4f;
                        break;
                    case 5:
                        Check(_smoke.particleCount > 0, "移回画面恢复永久线索");
                        _senses.TrySetEnabled(SenseKind.Smell, false);
                        _until = Time.time + 0.08f;
                        break;
                    case 6:
                        Check(_smoke.particleCount > 0, "关闭嗅觉有短暂淡出，不硬切");
                        _until = Time.time + 0.5f;
                        break;
                    case 7:
                        Check(_smoke.particleCount == 0 && _hint.CurrentMarker == null && string.IsNullOrEmpty(_hint.DisplayedText), "淡出结束没有残留提示或粒子");
                        _senses.TrySetEnabled(SenseKind.Smell, true);
                        _until = Time.time + 0.4f;
                        break;
                    case 8:
                        _baseline = _smoke.particleCount;
                        Check(_baseline > 0 && _path.PointCount == 2, "标记数据持久且可重新显示");
                        _trail.enabled = true;
                        for (int i = 0; i < _trail.Capacity; i++) _trail.Record(_player.transform.position, Vector2.right);
                        _until = Time.time + 0.1f;
                        break;
                    case 9:
                        Check(_smoke.particleCount <= _baseline + 4 && _trail.Samples.Count == _trail.Capacity, "显示层限制重叠，保留全部真实轨迹");
                        Check(_hint.CurrentMarker == _path, "轨迹容量不影响永久标记");
                        Debug.Log("SCENT_MARKER_PASS：点与路径、相机范围、隔墙、最近文字、不中断移动、渐隐和轨迹重叠抑制通过。");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        return;
                }
                _stage++;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }
        private static ScentMarker NewMarker(string text, Vector2 position, bool path)
        {
            var root = new GameObject(text, typeof(ScentMarker));
            root.transform.position = position;
            var marker = root.GetComponent<ScentMarker>();
            var data = new SerializedObject(marker);
            data.FindProperty("_hint").stringValue = text;
            if (path)
            {
                data.FindProperty("_shape").enumValueIndex = (int)ScentMarker.Shape.Path;
                data.FindProperty("_hintRange").floatValue = 0.6f;
                var points = data.FindProperty("_path");
                points.arraySize = 2;
                points.GetArrayElementAtIndex(0).vector2Value = new Vector2(-2, 0);
                points.GetArrayElementAtIndex(1).vector2Value = new Vector2(2, 0);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            return marker;
        }
        private static void Move(Vector2 position)
        {
            var body = _player.GetComponent<Rigidbody2D>();
            body.position = position;
            body.transform.position = position;
            body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static void CapturePreview()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var target = new RenderTexture(960, 540, 24);
            var previousTarget = _camera.targetTexture;
            var previousActive = RenderTexture.active;
            var image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            try
            {
                _camera.targetTexture = target;
                _camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath, "../ScentMarkerPreview.png"), image.EncodeToPNG());
            }
            finally
            {
                _camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(image);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    }
}
