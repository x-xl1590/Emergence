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
    public static class DualPlateChargeChecks
    {
        private static int _stage;
        private static double _started, _until;
        private static DualPlateCharge _charge;
        private static PressurePlate _plateB;
        private static PlayerController _player;
        private static SenseController _senses;
        private static Health _health;
        private static Door _door;
        private static float _before;
        private static readonly Vector2 Home = new Vector2(1000, 1000);

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            var flow = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            flow.FindProperty("_skipOpening").boolValue = true;
            flow.ApplyModifiedPropertiesWithoutUndo();
            _player = Object.FindObjectOfType<PlayerController>();
            Selection.activeGameObject = null;
            PressurePlateSetup.Install();
            var pair = Selection.activeGameObject;
            pair.transform.position = Home;
            var plateA = pair.GetComponentInChildren<PressurePlate>();
            _door = pair.GetComponentInChildren<Door>();
            Set(plateA, "_door", null);
            plateA.transform.position = Home + Vector2.right * 4;
            var plateB = Object.Instantiate(plateA, pair.transform);
            plateB.name = "Charge Test Plate B";
            plateB.transform.position = Home + Vector2.right * 6;
            plateB.enabled = false;
            Weight(plateA.transform.position);
            Weight(plateB.transform.position);
            var area = new GameObject("Charge Test Area", typeof(BoxCollider2D), typeof(DualPlateCharge), typeof(ChargeProgressPresenter));
            area.transform.position = Home;
            area.GetComponent<BoxCollider2D>().isTrigger = true;
            area.GetComponent<BoxCollider2D>().size = Vector2.one * 2;
            var charge = area.GetComponent<DualPlateCharge>();
            Set(charge, "_plateA", plateA); Set(charge, "_plateB", plateB);
            Set(charge, "_player", _player); Set(charge, "_door", _door);
            var data = new SerializedObject(charge);
            data.FindProperty("_chargeSeconds").floatValue = 1f;
            data.FindProperty("_drainSeconds").floatValue = 0.5f;
            data.ApplyModifiedPropertiesWithoutUndo();
            _stage = 0; _until = 0; _started = EditorApplication.timeSinceStartup;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 90) throw new Exception("双压力板检查超时：" + _stage);
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _until ||
                    Object.FindObjectOfType<LevelFlow>().CurrentPhase != LevelFlow.Phase.Playing) return;
                switch (_stage)
                {
                    case 0:
                        _charge = Object.FindObjectOfType<DualPlateCharge>();
                        _plateB = GameObject.Find("Charge Test Plate B").GetComponent<PressurePlate>();
                        _door = (Door)new SerializedObject(_charge).FindProperty("_door").objectReferenceValue;
                        _player = Object.FindObjectOfType<PlayerController>();
                        _player.GetComponent<PlayerInputReader>().enabled = false;
                        Object.FindObjectOfType<PlayerRespawn>().enabled = false;
                        _senses = _player.GetComponent<SenseController>();
                        _health = _player.GetComponent<Health>();
                        Move(Home);
                        break;
                    case 1:
                        Check(!_charge.IsActivated && _charge.Progress == 0 && !_door.IsOpen, "单板不会激活或绕过蓄力开门");
                        _plateB.enabled = true;
                        break;
                    case 2:
                        Check(_charge.IsActivated && _charge.Progress == 0, "双板激活，未解锁触觉不充能");
                        _senses.Unlock(SenseKind.Touch);
                        _senses.TrySetEnabled(SenseKind.Touch, true);
                        break;
                    case 3:
                        Check(!_senses.IsEnabled(SenseKind.Vision) && _charge.Progress > 0, "无视觉正常充能");
                        _before = _charge.Progress;
                        _senses.Unlock(SenseKind.Vision); _senses.TrySetEnabled(SenseKind.Vision, true);
                        break;
                    case 4:
                        Check(_charge.Progress > _before, "开启视觉不改变充能规则");
                        _before = _charge.Progress;
                        _senses.TrySetEnabled(SenseKind.Touch, false);
                        break;
                    case 5:
                        Check(_charge.Progress < _before, "关闭触觉逐渐回退");
                        _senses.TrySetEnabled(SenseKind.Touch, true);
                        break;
                    case 6:
                        _before = _charge.Progress;
                        Move(Home + Vector2.up * 3);
                        break;
                    case 7:
                        Check(_charge.Progress < _before, "离区逐渐回退");
                        Move(Home);
                        break;
                    case 8:
                        Check(_charge.Progress > 0, "回到区域重新充能");
                        _before = _charge.Progress;
                        Time.timeScale = 0;
                        break;
                    case 9:
                        Check(Mathf.Approximately(_charge.Progress, _before), "暂停世界时进度不变化");
                        Time.timeScale = 1;
                        _plateB.enabled = false;
                        Check(!_charge.IsActivated && _charge.Progress == 0, "禁用压力板立即失活清零");
                        _plateB.enabled = true;
                        break;
                    case 10:
                        Check(_charge.Progress > 0 && !_charge.IsCompleted, "重新激活未继承旧进度");
                        _health.Revive(0);
                        _health.TryApplyDamage(_health.CurrentHealth);
                        Check(_charge.Progress == 0, "未完成死亡立即清零");
                        break;
                    case 11:
                        Check(_charge.Progress == 0, "死亡期间不重新蓄力");
                        _health.Revive(0);
                        _stage++;
                        _until = EditorApplication.timeSinceStartup + 1.2f;
                        return;
                    case 12:
                        Check(_charge.IsCompleted && _door.IsPermanentlyUnlocked && _door.IsOpen, "充满永久开门");
                        _plateB.enabled = false;
                        Check(!_charge.IsActivated && _charge.Progress == 0, "完成后失活也隐藏并清零显示");
                        _health.TryApplyDamage(_health.CurrentHealth);
                        break;
                    case 13:
                        Check(_door.IsOpen && _charge.IsCompleted, "完成后失活和死亡不撤销开门");
                        Debug.Log("DUAL_PLATE_CHARGE_PASS：双板授权、触觉/区域增减、视觉独立、失活清零、死亡清零、暂停与永久开门通过。");
                        Finish(0);
                        return;
                }
                _stage++;
                _until = EditorApplication.timeSinceStartup + 0.15f;
            }
            catch (Exception error) { Debug.LogException(error); Finish(1); }
        }

        private static void Weight(Vector2 position)
        {
            var go = new GameObject("Charge Test Weight", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(ActorMotor2D));
            go.transform.position = position;
            go.GetComponent<Rigidbody2D>().gravityScale = 0;
            go.GetComponent<BoxCollider2D>().size = Vector2.one * 0.3f;
        }
        private static void Move(Vector2 position)
        {
            var body = _player.GetComponent<Rigidbody2D>();
            body.position = position; body.transform.position = position; body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Finish(int code)
        {
            Time.timeScale = 1;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    }
}
