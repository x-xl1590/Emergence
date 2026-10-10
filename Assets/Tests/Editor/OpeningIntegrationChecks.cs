using System;
using System.Linq;
using System.Reflection;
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
    /// <summary>仅隔离副本批处理使用；真实 Play Mode 验证交接、撞墙和四种延迟解锁。</summary>
    [InitializeOnLoad]
    public static class OpeningIntegrationChecks
    {
        private static int _stage, _index;
        private static double _since;
        private static OpeningSequenceController _opening;
        private static OpeningSuspendedDiamond _visual;
        private static LevelFlow _level;
        private static PlayerController _player;
        private static SenseController _senses;
        private static SenseUnlockFlow _unlockFlow;
        private static SenseUnlockPresentation _presentation;
        private static Health _health;
        private static Collider2D _collider;
        private static SensePickup[] _pickups;
        private static readonly SenseKind[] Kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Smell, SenseKind.Touch };
        private static bool _contact;
        private static float _expectedSpeed;
        private static int _errorCount;
        private static bool _diagnosed;
        static OpeningIntegrationChecks() { EditorApplication.playModeStateChanged += OnMode; }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("此检查应在隔离工程批处理运行，不中断用户编辑器。");
            SessionState.SetBool("OpeningIntegrationChecks", true);
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            EditorApplication.EnterPlaymode();
        }

        private static void OnMode(PlayModeStateChange mode)
        {
            if (!SessionState.GetBool("OpeningIntegrationChecks", false)) return;
            if (mode == PlayModeStateChange.EnteredPlayMode)
            {
                _since = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update += Tick;
            }
            if (mode == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool("OpeningIntegrationChecks", false);
                EditorApplication.Exit(SessionState.GetInt("OpeningIntegrationResult", 1));
            }
        }

        private static void OnLog(string text, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errorCount++;
        }

        private static void Tick()
        {
            try
            {
                double age = EditorApplication.timeSinceStartup - _since;
                if (_stage == 0)
                {
                    if (age < 1f) return;
                    _opening = Object.FindObjectOfType<OpeningSequenceController>(true);
                    _visual = Object.FindObjectOfType<OpeningSuspendedDiamond>(true);
                    _level = Object.FindObjectOfType<LevelFlow>(true);
                    _player = Object.FindObjectOfType<PlayerController>(true);
                    _senses = _player.GetComponent<SenseController>();
                    _unlockFlow = _player.GetComponent<SenseUnlockFlow>();
                    _presentation = Object.FindObjectOfType<SenseUnlockPresentation>(true);
                    _health = _player.GetComponent<Health>();
                    _collider = _player.GetComponent<Collider2D>();
                    _pickups = Object.FindObjectsOfType<SensePickup>(true);
                    Require(Vector3.Distance(_visual.SequenceWorldPosition(Vector2.up * 180f), _player.transform.position) < .001f, "开场终点未对齐原出生点");
                    Require(_senses.Unlocked == SenseKind.None, "主场景初始感官不是未获得");
                    for (int i = 0; i < 20000 && _opening.State.CurrentPhase != OpeningSequenceState.Phase.Ascending; i++)
                        _opening.State.Step(1f / 120f, !_opening.State.AwaitingRelease);
                    Next(1);
                }
                else if (_stage == 1)
                {
                    if (_opening.ReferenceTime < .05f) return;
                    _expectedSpeed = _opening.ExitSpeed;
                    var a = new ReferenceFlightPose(51.999f, 8f, 2f, .18f, _expectedSpeed);
                    var b = new ReferenceFlightPose(52f, 8f, 2f, .18f, _expectedSpeed);
                    Require(Mathf.Abs((b.Height-a.Height)/.001f-_expectedSpeed) < .04f, "飞行末速未匹配靠墙速度");
                    Set(_opening, "_referenceTime", 51f);
                    Next(2);
                }
                else if (_stage == 2)
                {
                    if (_level.CurrentPhase != LevelFlow.Phase.ApproachWall)
                    { Require(age < 4f, "开场未交接"); return; }
                    Require(Mathf.Abs(_player.GetComponent<Rigidbody2D>().velocity.y - _expectedSpeed) < .01f, "交接瞬间速度归零或不匹配");
                    _health.Revive(999f);
                    Next(3);
                }
                else if (_stage == 3)
                {
                    if (!_diagnosed && age > 1f)
                    {
                        _diagnosed = true;
                        var target = (WallOutline)Get(_level,"_arrivalWall");
                        Debug.Log("ARRIVAL_DIAG player=" + _player.transform.position + " velocity=" + _player.GetComponent<Rigidbody2D>().velocity + " target=" + target.GetInstanceID() + " targetPos=" + target.transform.position);
                        foreach (var hit in Physics2D.RaycastAll(_player.transform.position, Vector2.up, 25f))
                            Debug.Log("ARRIVAL_RAY " + hit.collider.name + " distance=" + hit.distance + " outline=" + (hit.collider.GetComponent<WallOutline>() != null ? hit.collider.GetComponent<WallOutline>().GetInstanceID() : 0));
                        var contacts = new Collider2D[16];
                        int count = _player.GetComponent<Rigidbody2D>().GetContacts(contacts);
                        for(int i=0;i<count;i++) Debug.Log("ARRIVAL_CONTACT " + contacts[i].name + " outline=" + (contacts[i].GetComponent<WallOutline>() != null ? contacts[i].GetComponent<WallOutline>().GetInstanceID() : 0));
                    }
                    if (_level.CurrentPhase == LevelFlow.Phase.ContactPause) _contact = true;
                    if (_level.CurrentPhase != LevelFlow.Phase.Playing) { Require(age < 8f, "未完成自动撞墙"); return; }
                    Require(_contact, "靠墙是超时释放而非真实碰墙");
                    Require(_player.GetComponent<Rigidbody2D>().velocity.sqrMagnitude < .001f, "碰墙后未停下");
                    Debug.Log("INTEGRATION_ARRIVAL_PASS speed=" + _expectedSpeed + " actualContact=true");
                    Collect(0);
                    Next(4);
                }
                else if (_stage == 4)
                {
                    if (age < 2f) return;
                    CaptureUnlock();
                    Require(!_senses.IsUnlocked(Kinds[_index]), "演出前提前解锁");
                    Require(Time.timeScale == 0f && AudioListener.pause, "世界或音频未暂停");
                    Require(!_health.TryApplyDamage(1), "暂停物理回调仍造成伤害");
                    if (_index == 0)
                    {
                        Pickup(1).SendMessage("OnTriggerEnter2D", _collider);
                        Require(Pickup(1).gameObject.activeSelf && !_senses.IsUnlocked(SenseKind.Hearing), "暂停时第二枚拾取被吞掉");
                        // 首枚额外覆盖失败回滚和进入前暂停值恢复。
                        _presentation.Cancel();
                        Require(Time.timeScale > 0f && !_unlockFlow.IsPresenting && Pickup(0).gameObject.activeSelf, "取消未恢复拾取和控制");
                        Time.timeScale = .75f;
                        AudioListener.pause = true;
                        Collect(0);
                    }
                    Set(_presentation, "_elapsed", 5.35f);
                    Next(5);
                }
                else if (_stage == 5)
                {
                    if (_unlockFlow.IsPresenting) { Require(age < 3f, "解锁演出卡住"); return; }
                    Require(_senses.IsUnlocked(Kinds[_index]) && _senses.IsEnabled(Kinds[_index]), "完成后感官未解锁开启或顺序映射错误");
                    Require(!Pickup(_index).gameObject.activeSelf, "完成后拾取物仍显示");
                    if (_index == 0) Require(Mathf.Abs(Time.timeScale-.75f)<.001f && AudioListener.pause, "没有恢复原时间/音频状态");
                    Time.timeScale = 1f;
                    AudioListener.pause = false;
                    Debug.Log("INTEGRATION_UNLOCK_PASS " + Kinds[_index]);
                    _index++;
                    if (_index < 4) { Collect(_index); Next(4); }
                    else
                    {
                        _senses.TrySetEnabled(SenseKind.Vision, false);
                        Pickup(0).RestoreAfterCanceledUnlock();
                        Pickup(0).SendMessage("OnTriggerStay2D", _collider);
                        Require(!_unlockFlow.IsPresenting && !_senses.IsEnabled(SenseKind.Vision) && !Pickup(0).gameObject.activeSelf,
                            "重复拾取重播演出或擅自开启已关闭感官");
                        Require(_errorCount == 0, "运行期间出现 Console 错误数量=" + _errorCount);
                        Debug.Log("OPENING_INTEGRATION_CHECKS_PASS: spawn alignment, nonzero velocity handoff, physical wall stop, four unlock mappings, delayed commit, pause restoration, cancellation rollback.");
                        Finish(0);
                    }
                }
            }
            catch (Exception e) { Debug.LogException(e); Finish(1); }
        }

        private static SensePickup Pickup(int index) => _pickups.First(p => (SenseKind)Get(p,"_sense") == Kinds[index]);
        private static void CaptureUnlock()
        {
            var camera = Camera.main;
            // 离屏目标与编辑器窗口比例不同，先按输出比例重新布局全屏背景。
            float previousAspect = camera.aspect;
            camera.aspect = 960f / 540f;
            _presentation.Evaluate(_index, (float)Get(_presentation, "_elapsed"));
            var target = new RenderTexture(960,540,24);
            target.Create();
            var previous = RenderTexture.active;
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            var image = new Texture2D(960,540,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,960,540),0,0);
            image.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath("../integrated-unlock-" + _index + ".png"),image.EncodeToPNG());
            RenderTexture.active = previous;
            Object.Destroy(image);
            target.Release();
            Object.Destroy(target);
            camera.aspect = previousAspect;
            _presentation.Evaluate(_index, (float)Get(_presentation, "_elapsed"));
        }
        private static void Collect(int index)
        {
            var pickup = Pickup(index);
            pickup.SendMessage(index == 1 ? "OnTriggerStay2D" : "OnTriggerEnter2D", _collider);
            Require(_unlockFlow.IsPresenting && !pickup.gameObject.activeSelf, "拾取未触发演出");
        }
        private static object Get(object obj, string name) => obj.GetType().GetField(name, BindingFlags.Instance|BindingFlags.NonPublic).GetValue(obj);
        private static void Set(object obj, string name, object value) => obj.GetType().GetField(name, BindingFlags.Instance|BindingFlags.NonPublic).SetValue(obj,value);
        private static void Require(bool condition, string text) { if (!condition) throw new InvalidOperationException(text); }
        private static void Next(int stage) { _stage = stage; _since = EditorApplication.timeSinceStartup; }
        private static void Finish(int result)
        {
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Tick;
            SessionState.SetInt("OpeningIntegrationResult",result);
            EditorApplication.ExitPlaymode();
        }
    }
}
