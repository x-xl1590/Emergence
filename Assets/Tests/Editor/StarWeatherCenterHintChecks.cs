#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>空场景中的真实物理与字幕时序检查；只接受显式隔离 batch，不读取或保存正式关卡。</summary>
    public static class StarWeatherCenterHintChecks
    {
        private const string DefaultText = "星光亮了。\n走进中央光框，开启触觉。";
        private const string HintMarker = "ENTER_CENTER_HINT";
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly List<string> Results = new List<string>();
        private static readonly List<Fixture> Fixtures = new List<Fixture>();
        private static string _output;
        private static double _started, _until;
        private static int _stage;
        private static Fixture _main, _completed, _charging;
        private static FieldInfo _focusProbe;
        private static object _previousFocusProbe;
        private static float _previousTimeScale;
        private static SimulationMode2D _previousSimulation;
        [Serializable] private sealed class Report
        {
            public bool passed, nativeBatchFocus, editorOnlyFocusFixtureUsed, formalSceneLoaded, saveApiUsed;
            public string error, scenePath, defaultText;
            public string[] checks;
            public int mainHintBegan, completedHintBegan, chargingHintBegan;
        }
        private static readonly Report Evidence = new Report();

        private sealed class Fixture
        {
            public GameObject Root, Rain, Snow, Stars;
            public Vector2 Center;
            public Rigidbody2D WeightA, WeightB, PlayerBody;
            public PressurePlate PlateA, PlateB;
            public PlayerController Player;
            public PlayerInputReader Input;
            public SenseController Senses;
            public ActorMotor2D Motor;
            public DualPlateCharge Charge;
            public PressurePlateWeather Weather;
            public ScreenTextPresenter Presenter;
            public StarWeatherCenterHint Hint;
            public int HintBegan;
        }

        // -executeMethod Perception.EditorTests.StarWeatherCenterHintChecks.RunBatch
        // -starWeatherHintChecksIsolated -starWeatherHintChecksOutput <报告目录>
        public static void RunBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!Application.isBatchMode || !args.Contains("-starWeatherHintChecksIsolated"))
                throw new InvalidOperationException("星天气引导检查仅允许显式隔离 batch 工程执行。");
            int index = Array.IndexOf(args, "-starWeatherHintChecksOutput");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("缺少隔离报告目录。");
            _output = Path.GetFullPath(args[index + 1]); Directory.CreateDirectory(_output);
            Results.Clear(); Fixtures.Clear(); _stage = 0; _until = 0;
            _started = EditorApplication.timeSinceStartup;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick; EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 70)
                    throw new TimeoutException("星天气引导检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < _until) return;
                switch (_stage)
                {
                    case 0:
                        Evidence.scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
                        Check(string.IsNullOrEmpty(Evidence.scenePath), "仅在未保存的空 Play 场景运行，未载入正式关卡");
                        _previousTimeScale = Time.timeScale; _previousSimulation = Physics2D.simulationMode;
                        Time.timeScale = 1; Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
                        _focusProbe = typeof(PlayerInputReader).GetField("_editorFocusProbe", BindingFlags.Static | BindingFlags.NonPublic);
                        Evidence.nativeBatchFocus = Application.isFocused;
                        Check(_focusProbe != null, "存在仅编辑器输入测试焦点夹具");
                        _previousFocusProbe = _focusProbe.GetValue(null);
                        _focusProbe.SetValue(null, new Func<bool>(() => true)); Evidence.editorOnlyFocusFixtureUsed = true;
                        _main = CreateFixture("Once and delayed", new Vector2(1000, 1000));
                        break;
                    case 1:
                        Check(_main.Weather.CurrentWeather == 0 && _main.Rain.activeSelf && !_main.Stars.activeSelf && _main.HintBegan == 0,
                            "真实两板均未压住时是雨，不提前提示");
                        MoveWeight(_main, _main.WeightA, true, 0);
                        break;
                    case 2:
                        Check(_main.PlateA.IsPressed && !_main.PlateB.IsPressed && _main.Weather.CurrentWeather == 1 && _main.Snow.activeSelf,
                            "真实物理只压一板切到雪，未激活中央机关");
                        Check(_main.HintBegan == 0, "雪天气不显示中央引导");
                        Check(_main.Presenter.Show("EXISTING_SUBTITLE"), "先播放原有普通字幕作为忙字幕夹具");
                        MoveWeight(_main, _main.WeightB, true, 1);
                        break;
                    case 3:
                        Check(_main.PlateA.IsPressed && _main.PlateB.IsPressed && _main.Charge.IsActivated &&
                            _main.Weather.CurrentWeather == 2 && _main.Stars.activeSelf && !_main.Snow.activeSelf,
                            "两实体真实压板后天气成为星星，机关同时激活");
                        Check(_main.HintBegan == 0 && _main.Presenter.HasPendingMessages,
                            "已有字幕忙碌时不抢句、不提前消费星星提示");
                        Time.timeScale = 0; _main.Presenter.Clear();
                        break;
                    case 4:
                        Check(_main.HintBegan == 0, "暂停且原字幕已空时，仍延后中央引导");
                        Time.timeScale = 1; _main.Input.enabled = false;
                        break;
                    case 5:
                        Check(!_main.Player.CanReceiveMovementInput && _main.HintBegan == 0,
                            "暂时不能接收玩家移动时不打断演出，保留之后可提示");
                        _main.Input.enabled = true;
                        break;
                    case 6:
                        Check(_main.HintBegan == 1 && _main.Presenter.IsShowing,
                            "恢复控制且字幕空闲后，真实 MessageBegan 事件只开始一次引导");
                        Check(Time.timeScale == 1 && _main.Player.enabled && _main.Player.CanReceiveMovementInput,
                            "提示沿用普通字幕，不暂停世界或锁定玩家输入");
                        _main.Input.SetVirtualMove(Vector2.right);
                        Invoke(_main.Player, "Update");
                        Check(_main.Motor.MoveIntent.x > .9f, "字幕显示期间原输入仍能驱动移动");
                        _main.Input.ClearVirtualInput(); _main.Motor.Stop(); _main.Presenter.Clear();
                        MoveWeight(_main, _main.WeightB, false, 1);
                        break;
                    case 7:
                        Check(_main.Weather.CurrentWeather == 1 && !_main.Charge.IsActivated,
                            "松开一块板真实回到雪，并使机关失活");
                        MoveWeight(_main, _main.WeightB, true, 1);
                        break;
                    case 8:
                        Check(_main.Weather.CurrentWeather == 2 && _main.HintBegan == 1,
                            "同局重新切到星星不重复字幕");
                        _main.Hint.enabled = false; _main.Hint.enabled = true;
                        _completed = CreateFixture("Completed", new Vector2(1100, 1000));
                        _completed.Charge.RestoreCompleted();
                        MoveWeight(_completed, _completed.WeightA, true, 0); MoveWeight(_completed, _completed.WeightB, true, 1);
                        break;
                    case 9:
                        Check(_main.HintBegan == 1, "提示组件禁用再启用也不重复同局已播提示");
                        Check(_completed.Charge.IsCompleted && _completed.Weather.CurrentWeather == 2 && _completed.HintBegan == 0,
                            "已完成机关/恢复完成存档后不显示过期引导");
                        _charging = CreateFixture("Already charging", new Vector2(1200, 1000));
                        Move(_charging.PlayerBody, _charging.Center);
                        _charging.Senses.Unlock(SenseKind.Touch); _charging.Senses.TrySetEnabled(SenseKind.Touch, true);
                        MoveWeight(_charging, _charging.WeightA, true, 0); MoveWeight(_charging, _charging.WeightB, true, 1);
                        break;
                    case 10:
                        Check(_charging.Charge.IsActivated && _charging.Charge.IsCharging && !_charging.Charge.IsCompleted && _charging.HintBegan == 0,
                            "玩家已在中央开启触觉实际蓄力时不再补播教学");
                        _charging.Senses.TrySetEnabled(SenseKind.Touch, false); Move(_charging.PlayerBody, _charging.Center + Vector2.down * 6);
                        break;
                    case 11:
                        Check(!_charging.Charge.IsCharging && _charging.HintBegan == 0,
                            "已经实践中央蓄力后退出，也不补播一次性教学");
                        Evidence.mainHintBegan = _main.HintBegan; Evidence.completedHintBegan = _completed.HintBegan;
                        Evidence.chargingHintBegan = _charging.HintBegan;
                        Finish(null); return;
                }
                _stage++; _until = EditorApplication.timeSinceStartup + .3;
            }
            catch (Exception error) { Finish(error); }
        }

        private static Fixture CreateFixture(string name, Vector2 center)
        {
            var f = new Fixture { Center = center, Root = new GameObject("Isolated Star Hint " + name) };
            Fixtures.Add(f); f.Root.SetActive(false);
            GameObject playerObject = Child(f.Root, "Player");
            f.PlayerBody = playerObject.AddComponent<Rigidbody2D>(); f.PlayerBody.gravityScale = 0; f.PlayerBody.freezeRotation = true;
            playerObject.AddComponent<CircleCollider2D>().radius = .2f;
            f.Input = playerObject.AddComponent<PlayerInputReader>(); f.Motor = playerObject.AddComponent<ActorMotor2D>();
            f.Senses = playerObject.AddComponent<SenseController>(); playerObject.AddComponent<Health>();
            f.Player = playerObject.AddComponent<PlayerController>();
            Set(f.Player, "_input", f.Input); Set(f.Player, "_motor", f.Motor); Set(f.Player, "_senses", f.Senses);
            Move(f.PlayerBody, center + Vector2.down * 6);
            f.PlateA = Plate(f.Root, "Plate A", center + Vector2.left * 4);
            f.PlateB = Plate(f.Root, "Plate B", center + Vector2.right * 4);
            f.WeightA = Weight(f.Root, "Weight A", center + Vector2.up * 8);
            f.WeightB = Weight(f.Root, "Weight B", center + Vector2.up * 10);
            var doorObject = Child(f.Root, "Door"); doorObject.transform.position = center + Vector2.up * 5;
            var blocker = doorObject.AddComponent<BoxCollider2D>();
            var clearanceObject = Child(doorObject, "Clearance"); clearanceObject.AddComponent<BoxCollider2D>().isTrigger = true;
            var clearance = clearanceObject.AddComponent<ActorOverlapArea>();
            var door = doorObject.AddComponent<Door>(); Set(door, "_blocker", blocker); Set(door, "_clearance", clearance);
            var chargeObject = Child(f.Root, "Charge Area"); chargeObject.transform.position = center;
            var area = chargeObject.AddComponent<BoxCollider2D>(); area.isTrigger = true; area.size = Vector2.one * 2;
            f.Charge = chargeObject.AddComponent<DualPlateCharge>();
            Set(f.Charge, "_plateA", f.PlateA); Set(f.Charge, "_plateB", f.PlateB); Set(f.Charge, "_player", f.Player); Set(f.Charge, "_door", door);
            Set(f.Charge, "_chargeSeconds", 500f);
            var weatherObject = Child(f.Root, "Weather"); f.Weather = weatherObject.AddComponent<PressurePlateWeather>();
            f.Rain = Child(weatherObject, "Rain"); f.Snow = Child(weatherObject, "Snow"); f.Stars = Child(weatherObject, "Stars");
            Set(f.Weather, "_source", f.Charge); Set(f.Weather, "_rain", f.Rain); Set(f.Weather, "_snow", f.Snow); Set(f.Weather, "_petals", f.Stars);
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)); canvasObject.transform.SetParent(f.Root.transform, false);
            var labelObject = new GameObject("Label", typeof(RectTransform)); labelObject.transform.SetParent(canvasObject.transform, false);
            var label = labelObject.AddComponent<TextMeshProUGUI>(); label.font = TMP_Settings.defaultFontAsset;
            f.Presenter = canvasObject.AddComponent<ScreenTextPresenter>(); Set(f.Presenter, "_label", label);
            f.Presenter.ConfigureTiming(100f, 1000f, 0f, 0f);
            f.Hint = weatherObject.AddComponent<StarWeatherCenterHint>();
            Set(f.Hint, "_weather", f.Weather); Set(f.Hint, "_charge", f.Charge); Set(f.Hint, "_player", f.Player); Set(f.Hint, "_presenter", f.Presenter);
            string defaultText = (string)typeof(StarWeatherCenterHint).GetField("_text", Private).GetValue(f.Hint);
            Check(defaultText == DefaultText, "默认中文文案明确中央光框和开启触觉"); Evidence.defaultText = defaultText;
            // 隔离工程只有 TMP 拉丁字库；事件路径用 ASCII 标记，不把缺字告警混入玩法验证。
            Set(f.Hint, "_text", HintMarker); Set(f.Hint, "_delaySeconds", .12f);
            f.Presenter.MessageBegan += (text, priority) => { if (text == HintMarker) { f.HintBegan++; Check(priority == 0, "中央引导使用普通字幕优先级"); } };
            f.Root.SetActive(true); Physics2D.SyncTransforms(); return f;
        }

        private static PressurePlate Plate(GameObject parent, string name, Vector2 position)
        {
            var go = Child(parent, name); go.transform.position = position;
            var collider = go.AddComponent<BoxCollider2D>(); collider.isTrigger = true; collider.size = Vector2.one;
            go.AddComponent<ActorOverlapArea>(); return go.AddComponent<PressurePlate>();
        }
        private static Rigidbody2D Weight(GameObject parent, string name, Vector2 position)
        {
            var go = Child(parent, name); var body = go.AddComponent<Rigidbody2D>(); body.gravityScale = 0; body.freezeRotation = true;
            go.AddComponent<BoxCollider2D>().size = Vector2.one * .3f; go.AddComponent<ActorMotor2D>(); Move(body, position); return body;
        }
        private static void MoveWeight(Fixture f, Rigidbody2D body, bool pressed, int plate)
        { Move(body, pressed ? (Vector2)(plate == 0 ? f.PlateA.transform.position : f.PlateB.transform.position) : f.Center + Vector2.up * (8 + plate * 2)); }
        private static void Move(Rigidbody2D body, Vector2 position)
        { body.velocity = Vector2.zero; body.position = position; body.transform.position = position; Physics2D.SyncTransforms(); }
        private static GameObject Child(GameObject parent, string name)
        { var go = new GameObject(name); go.transform.SetParent(parent.transform, false); return go; }
        private static void Set(object target, string field, object value)
        { var info = target.GetType().GetField(field, Private); if (info == null) throw new MissingFieldException(target.GetType().Name, field); info.SetValue(target, value); }
        private static void Invoke(object target, string method)
        { target.GetType().GetMethod(method, Private).Invoke(target, null); }
        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); Results.Add(message); }
        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            foreach (Fixture fixture in Fixtures) if (fixture.Root != null) Object.DestroyImmediate(fixture.Root);
            if (_focusProbe != null) _focusProbe.SetValue(null, _previousFocusProbe);
            if (_stage > 0) { Time.timeScale = _previousTimeScale; Physics2D.simulationMode = _previousSimulation; }
            if (error != null) Debug.LogException(error);
            Evidence.passed = error == null; Evidence.error = error?.ToString(); Evidence.checks = Results.ToArray();
            Evidence.formalSceneLoaded = false; Evidence.saveApiUsed = false;
            File.WriteAllText(Path.Combine(_output, "play-checks.json"), JsonUtility.ToJson(Evidence, true));
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
#endif
