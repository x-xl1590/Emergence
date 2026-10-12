using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Editor
{
    /// <summary>仅临时 Play 验收独立第一关的原开场，不保存场景、不退出编辑器。</summary>
    [InitializeOnLoad]
    public static class FirstLevelOpeningChecks
    {
        private const string FirstPath = "Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity";
        private const string Key = "Perception.FirstLevelOpeningChecks.";
        private static readonly BindingFlags PrivateFields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static float[] _sampleTimes;

        private enum Stage
        {
            InitialLoad,
            Initial,
            FlightStarted,
            NaturalFlight,
            SampleFlight,
            Arrival,
            Contact,
            Respawn,
            PreservedReload,
            FreshReload
        }

        [Serializable]
        private sealed class FlightSample
        {
            public float requestedSeconds;
            public float actualSeconds;
            public float cameraY;
            public float cameraSize;
            public float symbolProgressSum;
            public float guideAlphaSum;
            public int arrivalRingVertices;
        }

        [Serializable]
        private sealed class Report
        {
            public string startedUtc;
            public string finishedUtc;
            public string scene = FirstPath;
            public bool success;
            public string lastStage;
            public string sceneHashBefore;
            public string sceneHashAfter;
            public bool sceneHashUnchanged;
            public bool editorSceneSetupRestored;
            public string[] editorDirtyScenesBefore;
            public string[] editorDirtyScenesAfter;
            public bool editorDirtySceneFlagsRestored;
            public bool originalRunInBackground;
            public bool runInBackgroundRestored;
            public int openingCueCount;
            public int preservedReloadOpeningMessages;
            public bool realWallContact;
            public bool contactPauseObserved;
            public bool deathRequestedThroughHealth;
            public float expectedArrivalSpeed;
            public float observedArrivalSpeed;
            public List<FlightSample> flightSamples = new List<FlightSample>();
            public List<string> checks = new List<string>();
            public List<string> errors = new List<string>();
            public string[] limits =
            {
                "四次 W 由 OpeningSequenceState.Step 模拟输入，未操作真实键盘。",
                "飞行先真实推进少量游戏时间，再按本场符号起始时间/描线时长采样，并快进到 4/29/33/51 秒；没有实时等待完整 52 秒。",
                "符号验证读取实际 SpriteRenderer 的描线参数，Guide 验证实际 LineRenderer 的透明度和顶点；没有截图或像素观感验收。",
                "末段交接、真实 Physics2D 碰墙、Health 致死及 PlayerRespawn 复活在真实 Play 中运行。",
                "暂时禁用玩家输入以避免键盘污染，致死前恢复 PlayerController 使重生沿用正式状态。",
                "从当前编辑场景进入 Play 后在运行时 Single 加载正式第一关；不保存/关闭编辑场景，退出 Play 由 Unity 恢复原编辑内容。",
                "错误捕获限定于隔离加载第一关开始之后，不把原编辑场景进入 Play 时的既有错误当成第一关验收结果。",
                "没有验证独立构建、整关通关或开场/结局骨架内容。"
            };
        }

        [Serializable]
        private sealed class SetupSnapshot
        {
            public SetupEntry[] scenes;
        }

        [Serializable]
        private sealed class SetupEntry
        {
            public string path;
            public bool loaded;
            public bool active;
        }

        private static Report _report;
        private static Stage _stage;
        private static double _stageStarted;
        private static int _lastFrame = -1;
        private static int _seekFrame;
        private static int _sampleIndex;
        private static int _oldSceneHandle;
        private static int _loadedFrame;
        private static double _loadedAt;
        private static float _naturalReferenceTime;
        private static float _naturalCameraY;
        private static bool _sawApproach;
        private static bool _sawContactPause;
        private static bool _contact;
        private static bool _preservedPlayerWasEnabled;
        private static bool _finishing;
        private static bool _captureLogs;
        private static int _respawnRevision;
        private static Vector3 _respawnPosition;
        private static Vector3 _spawn;
        private static Vector2 _arrivalIntent;
        private static LevelFlow _level;
        private static OpeningSequenceController _opening;
        private static OpeningSuspendedDiamond _visual;
        private static OpeningSymbolSequence _symbols;
        private static FlightGuideVisual _guides;
        private static OpeningTextCues _textCues;
        private static OpeningTextCues.Entry[] _entries;
        private static PlayerController _player;
        private static ActorMotor2D _motor;
        private static WallContactProbe _probe;
        private static WallOutline _arrivalWall;
        private static SenseController _senses;
        private static Health _health;
        private static PlayerRespawn _respawn;
        private static SceneFlowController _flow;
        private static Camera _camera;
        private static Transform _world;
        private static readonly List<ScreenTextPresenter> Presenters = new List<ScreenTextPresenter>();
        private static readonly HashSet<string> OpeningTexts = new HashSet<string>();

        static FirstLevelOpeningChecks()
        {
            EditorApplication.playModeStateChanged += OnMode;
            if (SessionState.GetBool(Key + "Active", false)) AttachEditorCallbacks();
        }

        /// <summary>output 是 JSON 报告完整路径；允许原编辑场景有未保存修改，进入 Play 后才隔离加载第一关。</summary>
        public static void Begin(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || SessionState.GetBool(Key + "Active", false))
                throw new InvalidOperationException("请等编辑器空闲且退出 Play 后再运行第一关开场验收。");

            Scene active = EditorSceneManager.GetActiveScene();
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            // 不以 SceneManager.sceneCount 判断编辑场景；Prefab/Preview Scene 不是正式编辑入口。
            if (!active.IsValid() || EditorSceneManager.IsPreviewScene(active))
                throw new InvalidOperationException("不能从 Prefab/Preview Scene 发起验收，请激活普通编辑场景；工具不会关闭或保存场景。");
            if (string.IsNullOrWhiteSpace(output)) throw new ArgumentException("需要 JSON 报告路径。", nameof(output));

            string reportPath = Path.GetFullPath(output);
            _report = new Report
            {
                startedUtc = DateTime.UtcNow.ToString("o"),
                originalRunInBackground = Application.runInBackground,
                editorDirtyScenesBefore = DirtyEditorScenes(),
                sceneHashBefore = HashScene()
            };
            SessionState.SetString(Key + "Output", reportPath);
            SessionState.SetString(Key + "Setup", SetupJson(setup));
            SessionState.SetBool(Key + "Background", Application.runInBackground);
            SessionState.SetBool(Key + "Active", true);
            SessionState.SetBool(Key + "Finishing", false);
            PersistReport();
            GameSessionState.Reset();
            _captureLogs = false;
            Application.runInBackground = true;
            AttachEditorCallbacks();
            EditorApplication.EnterPlaymode();
        }

        private static void AttachEditorCallbacks()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        private static void OnMode(PlayModeStateChange mode)
        {
            if (!SessionState.GetBool(Key + "Active", false)) return;
            if (mode == PlayModeStateChange.EnteredPlayMode)
            {
                _report = ReadReport();
                _finishing = false;
                _lastFrame = -1;
                _sampleIndex = 0;
                _sawApproach = _sawContactPause = _contact = false;
                _preservedPlayerWasEnabled = false;
                _loadedFrame = -1;
                Application.runInBackground = true;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneLoaded += OnSceneLoaded;
                // 仅运行态替换场景；原编辑中的 00/多场景和未保存修改由 Unity 在退出 Play 时恢复。
                GameSessionState.Reset();
                Next(Stage.InitialLoad);
                _captureLogs = true;
                SceneManager.LoadScene(FirstPath, LoadSceneMode.Single);
            }
            else if (mode == PlayModeStateChange.ExitingPlayMode)
            {
                if (!SessionState.GetBool(Key + "Finishing", false))
                {
                    _report = _report ?? ReadReport();
                    _report.errors.Add("验收完成前 Play 被外部停止。");
                    _report.success = false;
                    PersistReport();
                }
                UnhookRuntime();
            }
            else if (mode == PlayModeStateChange.EnteredEditMode)
            {
                FinalizeReport();
            }
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Key + "Active", false) ||
                SessionState.GetBool(Key + "Finishing", false) || _finishing) return;
            try
            {
                _report = _report ?? ReadReport();
                if ((DateTime.UtcNow - DateTime.Parse(_report.startedUtc, null,
                    System.Globalization.DateTimeStyles.RoundtripKind)).TotalSeconds > 120d)
                    throw new InvalidOperationException("第一关开场验收超过 120 秒总时限。");
                if (_report.errors.Count > 0) { Finish(false); return; }
                if (!Application.isPlaying || EditorApplication.isPaused || _lastFrame == Time.frameCount) return;
                _lastFrame = Time.frameCount;

                double age = Time.timeAsDouble - _stageStarted;
                switch (_stage)
                {
                    case Stage.InitialLoad:
                        if (_loadedFrame < 0 || SceneManager.GetActiveScene().path != FirstPath)
                        { Require(age < 15d, "进入 Play 后未隔离加载正式第一关。"); return; }
                        if (Time.frameCount < _loadedFrame + 2) return;
                        Next(Stage.Initial);
                        break;

                    case Stage.Initial:
                        if (age < .15d) return;
                        Bind(SceneManager.GetActiveScene());
                        Require(!GameSessionState.HasSnapshot, "fresh Play 必须没有会话快照。");
                        Require(_level.CurrentPhase == LevelFlow.Phase.Opening, "fresh 第一关没有进入原 Opening 阶段。");
                        Require(!_player.gameObject.activeInHierarchy && !_player.enabled && !_world.gameObject.activeInHierarchy,
                            "原开场时 Player/World 必须隐藏且玩家输入禁用。");
                        Require(_senses.Unlocked == SenseKind.None && _senses.Enabled == SenseKind.None, "fresh 第一关应尚无感官。");
                        _spawn = _player.transform.position;
                        Require(Vector3.Distance(_visual.SequenceWorldPosition(Vector2.up * 180f), _spawn) < .002f,
                            "参考飞行终点没有对齐原玩家出生点。");
                        Require(_opening.UsesReferenceFlight && _opening.State != null, "没有接回参考演出状态。");
                        float symbolStart = Get<float>(_symbols, "_startDelay");
                        float symbolDraw = Get<float>(_symbols, "_drawDuration");
                        _sampleTimes = new[] { 4f, symbolStart + symbolDraw * .2f,
                            symbolStart + symbolDraw * .8f, 29f, 33f };
                        Require(_sampleTimes[1] > 7f && _sampleTimes[2] > _sampleTimes[1] && _sampleTimes[2] < 28f,
                            "当前符号时间配置不适用于这组开场验收采样，需要按实际配置调整工具。");
                        Check("fresh 第一关真实隐藏 Player/World；感官 None；180 单位演出终点对齐原出生点。");
                        for (int i = 0; i < 40000 && _opening.State.CurrentPhase != OpeningSequenceState.Phase.Ascending; i++)
                            _opening.State.Step(1f / 120f, !_opening.State.AwaitingRelease);
                        Require(_opening.State.CurrentPhase == OpeningSequenceState.Phase.Ascending && _opening.State.Attempts == 4,
                            "模拟四次 W 未进入参考飞行。");
                        Check("通过真实 OpeningSequenceState.Step 模拟四次松开/按住，挣脱次数恰为四次。");
                        Next(Stage.FlightStarted);
                        break;

                    case Stage.FlightStarted:
                        if (_opening.ReferenceTime < .1f) { Require(age < 4d, "真实 Update 未开始参考飞行。"); return; }
                        _naturalReferenceTime = _opening.ReferenceTime;
                        _naturalCameraY = _camera.transform.position.y;
                        Next(Stage.NaturalFlight);
                        break;

                    case Stage.NaturalFlight:
                        if (_opening.ReferenceTime - _naturalReferenceTime < .25f)
                        { Require(age < 4d, "真实飞行时间没有推进。"); return; }
                        Require(_camera.transform.position.y > _naturalCameraY + .0001f, "真实 Update 中镜头未随飞行上升。");
                        Check("快进前真实游戏时间推进至少 0.25 秒，实际相机随飞行上升。");
                        Seek(_sampleTimes[0]);
                        Next(Stage.SampleFlight);
                        break;

                    case Stage.SampleFlight:
                        if (Time.frameCount < _seekFrame + 2) return;
                        CaptureFlight(_sampleTimes[_sampleIndex]);
                        _sampleIndex++;
                        if (_sampleIndex < _sampleTimes.Length) Seek(_sampleTimes[_sampleIndex]);
                        else
                        {
                            ValidateFlightSamples();
                            _arrivalIntent = Vector2.ClampMagnitude(Get<Vector2>(_level, "_approachDirection") *
                                Get<float>(_level, "_approachInput"), 1f);
                            _report.expectedArrivalSpeed = _motor.MoveSpeed * _arrivalIntent.magnitude;
                            Require(_report.expectedArrivalSpeed > 0f &&
                                Mathf.Abs(_opening.ExitSpeed - _report.expectedArrivalSpeed) < .001f, "飞行出口速度未连接靠墙速度。");
                            Seek(51f);
                            Next(Stage.Arrival);
                        }
                        break;

                    case Stage.Arrival:
                        if (_level.CurrentPhase != LevelFlow.Phase.ApproachWall)
                        { Require(age < 4d, "参考飞行末段未进入 ApproachWall。"); return; }
                        _sawApproach = true;
                        Vector2 velocity = _player.GetComponent<Rigidbody2D>().velocity;
                        _report.observedArrivalSpeed = velocity.magnitude;
                        Require(Vector2.Distance(velocity, _arrivalIntent * _motor.MoveSpeed) < .03f,
                            "交接瞬间实际刚体速度没有连续继承靠墙意图。");
                        Require(_player.gameObject.activeInHierarchy && !_player.enabled && _world.gameObject.activeInHierarchy,
                            "靠墙阶段应启用世界/玩家实体，但仍不开放玩家输入。");
                        _health.Revive(999f); // 只屏蔽到达阶段无关怪物伤害，死亡测试前显式解除。
                        Check("真实末段交接进入 ApproachWall，刚体继承非零速度，输入仍禁用。");
                        Next(Stage.Contact);
                        break;

                    case Stage.Contact:
                        if (_level.CurrentPhase == LevelFlow.Phase.ContactPause) _sawContactPause = true;
                        if (_level.CurrentPhase != LevelFlow.Phase.Playing)
                        { Require(age < 6d, "实际靠墙未在原兜底时限前结束。"); return; }
                        Require(_sawApproach && _contact && _sawContactPause, "未捕获真实目标墙 Contact/ContactPause，可能走了 6 秒兜底。");
                        Require(_player.GetComponent<Rigidbody2D>().velocity.sqrMagnitude < .001f, "碰墙后未停止实际刚体。");
                        Require(_player.isActiveAndEnabled && _senses.Unlocked == SenseKind.None, "碰墙交移动或无感初始状态错误。");
                        _report.realWallContact = _contact;
                        _report.contactPauseObserved = _sawContactPause;
                        Check("真实 WallContactProbe.Contact 命中指定墙；ApproachWall→ContactPause→Playing，没有以超时代替碰墙。");
                        _motor.Stop();
                        _player.enabled = false;
                        _respawnRevision = _respawn.PositionRevision;
                        _respawnPosition = _respawn.CurrentRespawnPoint.position;
                        _health.Revive(0f);
                        // 死亡前恢复正式 enabled 值，保证 PlayerRespawn 记录并恢复 true。
                        _player.enabled = true;
                        Require(_health.TryApplyDamage(_health.MaxHealth), "Health 拒绝了本次正式致死请求。");
                        Require(_respawn.IsRespawning && _health.IsDead, "正式 Health.Died 未触发原 PlayerRespawn。");
                        _report.deathRequestedThroughHealth = true;
                        Next(Stage.Respawn);
                        break;

                    case Stage.Respawn:
                        if (_respawn.IsRespawning)
                        { Require(age < Get<float>(_respawn, "_deathDelay") + 4d, "等待游戏时间后仍未复活。"); return; }
                        Require(_respawn.PositionRevision > _respawnRevision && !_health.IsDead && _player.isActiveAndEnabled,
                            "真实复活未更新位置版本/生命/玩家控制。");
                        Require(Vector3.Distance(_player.transform.position, _respawnPosition) < .06f, "复活未回本关既有检查点。");
                        Require(_level.CurrentPhase == LevelFlow.Phase.Playing && Get<bool>(_opening, "_released"),
                            "正常死亡复活重播了原开场。");
                        Check("正式 Health 致死→PlayerRespawn 复活回本关检查点；LevelFlow 保持 Playing，不重播开场。");
                        _player.enabled = false;
                        _motor.Stop();
                        BeginReload(true);
                        break;

                    case Stage.PreservedReload:
                        if (!ReloadReady(age)) return;
                        Require(GameSessionState.HasSnapshot, "保留会话重载丢失了快照。");
                        if (_level.CurrentPhase != LevelFlow.Phase.Playing)
                        { Require(age < 5d, "保留会话重载没有跳过开场。"); return; }
                        if (!_preservedPlayerWasEnabled)
                        {
                            Require(_player.isActiveAndEnabled && _world.gameObject.activeInHierarchy,
                                "跳过开场后玩家/世界没有正常激活。");
                            _preservedPlayerWasEnabled = true;
                            _player.enabled = false;
                            _motor.Stop();
                        }
                        if (Time.timeAsDouble - _loadedAt < .5d) return;
                        Require(Get<bool>(_opening, "_released") && _entries.All(e => !Get<bool>(e, "Fired")),
                            "保留会话跳过时仍触发了原开场字幕。");
                        Require(_report.preservedReloadOpeningMessages == 0, "保留会话重载出现过开场字幕闪现。");
                        Check("真实保留会话重载第一关直接 Playing，玩家正常激活；观察至少 0.5 游戏秒没有开场字幕消息/触发记录。");
                        BeginReload(false);
                        break;

                    case Stage.FreshReload:
                        if (!ReloadReady(age) || Time.frameCount < _loadedFrame + 2) return;
                        Require(!GameSessionState.HasSnapshot, "清空会话重载仍有快照。");
                        Require(_level.CurrentPhase == LevelFlow.Phase.Opening && !_player.gameObject.activeInHierarchy &&
                            !_player.enabled && !_world.gameObject.activeInHierarchy, "清空会话重载没有恢复完整原开场入口。");
                        Require(_opening.State != null && _opening.State.Attempts == 0 && _senses.Unlocked == SenseKind.None,
                            "新一轮开场继承了旧挣扎次数或感官。");
                        Check("真实清空会话重载第一关回到 Opening，Player/World 隐藏，挣扎次数与感官均清零。");
                        Finish(true);
                        break;
                }
            }
            catch (Exception exception)
            {
                _report = _report ?? ReadReport();
                _report.errors.Add(exception.ToString());
                Finish(false);
            }
        }

        private static void Bind(Scene scene)
        {
            Require(scene.IsValid() && scene.isLoaded && scene.path == FirstPath, "运行场景不是正式独立第一关。");
            _level = Single<LevelFlow>(scene);
            _opening = Get<OpeningSequenceController>(_level, "_opening");
            _world = Get<Transform>(_level, "_worldRoot");
            _player = Get<PlayerController>(_level, "_player");
            _motor = Get<ActorMotor2D>(_level, "_motor");
            _probe = Get<WallContactProbe>(_level, "_probe");
            _arrivalWall = Get<WallOutline>(_level, "_arrivalWall");
            _visual = Get<OpeningSuspendedDiamond>(_opening, "_visuals");
            _symbols = Get<OpeningSymbolSequence>(_opening, "_symbols");
            _guides = Get<FlightGuideVisual>(_opening, "_guides");
            _camera = Get<Camera>(_opening, "_viewCamera");
            _senses = _player.GetComponent<SenseController>();
            _health = _player.GetComponent<Health>();
            _respawn = Single<PlayerRespawn>(scene);
            _flow = Single<SceneFlowController>(scene);
            _textCues = Single<OpeningTextCues>(scene);
            _entries = Get<OpeningTextCues.Entry[]>(_textCues, "_entries");
            Require(_level.enabled && _opening != null && _opening.isActiveAndEnabled && _symbols != null &&
                _guides != null && _visual != null && _camera != null && _world != null && _probe != null && _arrivalWall != null,
                "第一关的原演出/符号/Guide/墙体接线缺失或禁用。");
            Require(Get<LevelFlow>(_textCues, "_flow") == _level &&
                Get<OpeningSequenceController>(_textCues, "_opening") == _opening, "OpeningTextCues 没有引用本关原流程。");
            Require(_entries != null && _entries.Length >= 6 && _entries.All(e => e != null && e.Cue != null),
                "原六条开场字幕的 Cue 引用不完整。");
            foreach (OpeningTextCues.Entry entry in _entries)
            {
                ScreenTextPresenter presenter = Get<ScreenTextPresenter>(entry.Cue, "_presenter");
                Require(presenter != null && presenter.gameObject.scene == scene, "开场字幕引用了缺失或跨场景 Presenter。");
            }
            Require(_flow.SceneId == GameSceneId.Level01SunlitCourtyard && !_flow.ResetsSessionOnAwake,
                "第一关 SceneFlow 标识/会话重置配置错误。");
            Require(Components<CourtyardLevelBootstrap>(scene).All(b => !b.enabled), "CourtyardLevelBootstrap 仍启用，会抢先交还移动。");
            _report.openingCueCount = _entries.Length;
            _probe.Contact -= OnWallContact;
            _probe.Contact += OnWallContact;
        }

        private static void CaptureFlight(float requested)
        {
            Require(_level.CurrentPhase == LevelFlow.Phase.Opening, "采样时已提前离开开场。");
            float actual = _opening.ReferenceTime;
            Require(actual > requested && actual < requested + 2f, "没有由真实 Update 消费时间点，或帧延迟过大。");
            var pose = new ReferenceFlightPose(actual, Get<float>(_opening, "_departureZoom"),
                Get<float>(_opening, "_normalZoom"), Get<float>(_opening, "_departureCamera"), _opening.ExitSpeed);
            Vector3 expectedCamera = Get<Vector3>(_opening, "_cameraStart") + Vector3.up * pose.CameraHeight;
            Require(Vector3.Distance(_camera.transform.position, expectedCamera) < .025f &&
                Mathf.Abs(_camera.orthographicSize - pose.Zoom) < .025f, "实际相机位置/视野不符合参考飞行当前时间。");
            SymbolStrokeReveal[] reveals = Get<SymbolStrokeReveal[]>(_symbols, "_symbols");
            Require(reveals != null && reveals.Length == 4 && reveals.All(r => r != null), "四枚符号未完整接回。");
            float progress = 0f;
            foreach (SymbolStrokeReveal reveal in reveals)
            {
                SpriteRenderer renderer = reveal.GetComponent<SpriteRenderer>();
                Require(renderer != null && renderer.sprite != null && renderer.sharedMaterial != null, "符号缺少实际 Sprite/材质。");
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                progress += properties.GetFloat(Shader.PropertyToID("_Progress"));
            }
            LineRenderer[] lines = Get<LineRenderer[]>(_guides, "_lines");
            LineRenderer[] rings = Get<LineRenderer[]>(_guides, "_arrivalRings");
            Require(lines.All(l => l != null && l.positionCount >= 2) && rings.All(r => r != null), "Guide 实际线条未生成。");
            _report.flightSamples.Add(new FlightSample
            {
                requestedSeconds = requested,
                actualSeconds = actual,
                cameraY = _camera.transform.position.y,
                cameraSize = _camera.orthographicSize,
                symbolProgressSum = progress,
                guideAlphaSum = lines.Sum(l => l.startColor.a),
                arrivalRingVertices = rings.Where(r => r.enabled).Sum(r => r.positionCount)
            });
        }

        private static void ValidateFlightSamples()
        {
            FlightSample a = _report.flightSamples[0], b = _report.flightSamples[1], c = _report.flightSamples[2];
            FlightSample d = _report.flightSamples[3], e = _report.flightSamples[4];
            Require(b.guideAlphaSum > a.guideAlphaSum + .01f, "Guide 透明度没有随真实飞行时间变化。");
            Require(b.symbolProgressSum > .01f && c.symbolProgressSum > b.symbolProgressSum + .1f,
                "符号实际 SpriteRenderer 描线进度没有随真实飞行时间变化。");
            Require(d.arrivalRingVertices > 0 && e.arrivalRingVertices > d.arrivalRingVertices,
                "后段 Guide 同心圆实际 LineRenderer 顶点没有推进。");
            Require(e.cameraY > a.cameraY && Mathf.Abs(c.cameraSize - a.cameraSize) > .1f, "飞行采样没有实际镜头位移/变焦。");
            Check("快进采样后由真实 Update 更新相机、四符号描线参数、Guide 透明度和同心圆顶点；未直接调用 Evaluate 冒充播放。");
        }

        private static void Seek(float seconds)
        {
            Set(_opening, "_referenceTime", seconds);
            _seekFrame = Time.frameCount;
        }

        private static void BeginReload(bool preserve)
        {
            UnhookPresenters();
            if (_probe != null) _probe.Contact -= OnWallContact;
            _oldSceneHandle = SceneManager.GetActiveScene().handle;
            _loadedFrame = -1;
            _preservedPlayerWasEnabled = false;
            Next(preserve ? Stage.PreservedReload : Stage.FreshReload);
            _flow.LoadSceneForTesting(GameSceneId.Level01SunlitCourtyard, preserve);
            Require(_flow.IsLoading, "SceneFlow 没有开始实际第一关重载。");
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_finishing || !SessionState.GetBool(Key + "Active", false) ||
                (_stage != Stage.InitialLoad && _stage != Stage.PreservedReload && _stage != Stage.FreshReload)) return;
            try
            {
                Require(mode == LoadSceneMode.Single && scene.path == FirstPath, "测试重载了非第一关或使用了非 Single 模式。");
                Bind(scene);
                _loadedFrame = Time.frameCount;
                _loadedAt = Time.timeAsDouble;
                if (_stage == Stage.PreservedReload)
                {
                    OpeningTexts.Clear();
                    foreach (OpeningTextCues.Entry entry in _entries)
                    {
                        OpeningTexts.Add(Get<string>(entry.Cue, "_text"));
                        ScreenTextPresenter presenter = Get<ScreenTextPresenter>(entry.Cue, "_presenter");
                        if (Presenters.Contains(presenter)) continue;
                        Presenters.Add(presenter);
                        presenter.MessageBegan += OnMessage;
                    }
                }
            }
            catch (Exception exception)
            {
                _report.errors.Add(exception.ToString());
                Finish(false);
            }
        }

        private static bool ReloadReady(double age)
        {
            if (_loadedFrame < 0 || SceneManager.GetActiveScene().handle == _oldSceneHandle)
            { Require(age < 15d, "实际第一关重载未完成。"); return false; }
            return Time.frameCount >= _loadedFrame + 1;
        }

        private static void OnWallContact(WallOutline wall, Vector2 point)
        {
            if (_stage != Stage.Arrival && _stage != Stage.Contact) return;
            if (wall != _arrivalWall) return;
            _contact = true;
            if (_level.CurrentPhase == LevelFlow.Phase.ContactPause) _sawContactPause = true;
        }

        private static void OnMessage(string text, int priority)
        {
            if (_stage == Stage.PreservedReload && OpeningTexts.Contains(text))
                _report.preservedReloadOpeningMessages++;
        }

        private static void OnLog(string text, string trace, LogType type)
        {
            if (!SessionState.GetBool(Key + "Active", false) || !_captureLogs || _finishing ||
                (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
            _report = _report ?? ReadReport();
            if (_report.errors.Count < 20) _report.errors.Add(type + ": " + text + "\n" + trace);
            PersistReport();
        }

        private static void Next(Stage stage)
        {
            _stage = stage;
            _stageStarted = Time.timeAsDouble;
            if (_report != null) _report.lastStage = stage.ToString();
        }

        private static void Check(string message)
        {
            _report.checks.Add(message);
            PersistReport();
        }

        private static void Finish(bool success)
        {
            if (_finishing) return;
            _finishing = true;
            _report.success = success && _report.errors.Count == 0;
            SessionState.SetBool(Key + "Finishing", true);
            PersistReport();
            UnhookRuntime();
            Application.runInBackground = SessionState.GetBool(Key + "Background", false);
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
            else FinalizeReport();
        }

        private static void FinalizeReport()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            UnhookRuntime();
            Application.runInBackground = SessionState.GetBool(Key + "Background", false);
            Report report = ReadReport();
            report.finishedUtc = DateTime.UtcNow.ToString("o");
            report.runInBackgroundRestored = Application.runInBackground == report.originalRunInBackground;
            report.sceneHashAfter = HashScene();
            report.sceneHashUnchanged = report.sceneHashBefore == report.sceneHashAfter;
            string setupNow = SetupJson(EditorSceneManager.GetSceneManagerSetup());
            report.editorSceneSetupRestored = setupNow == SessionState.GetString(Key + "Setup", "");
            report.editorDirtyScenesAfter = DirtyEditorScenes();
            report.editorDirtySceneFlagsRestored = report.editorDirtyScenesBefore.SequenceEqual(report.editorDirtyScenesAfter);
            if (!report.sceneHashUnchanged) report.errors.Add("退出验收后第一关磁盘场景 Hash 改变；工具没有执行保存。");
            if (!report.editorSceneSetupRestored) report.errors.Add("退出验收后编辑场景清单与开始时不一致；工具没有自动关闭/恢复场景。");
            if (!report.editorDirtySceneFlagsRestored) report.errors.Add("退出验收后原编辑场景的未保存标记不一致；工具没有执行保存。");
            if (!report.runInBackgroundRestored) report.errors.Add("Application.runInBackground 未恢复原值。");
            report.success &= report.errors.Count == 0;
            string output = SessionState.GetString(Key + "Output", "");
            SessionState.SetBool(Key + "Active", false);
            SessionState.SetBool(Key + "Finishing", false);
            _finishing = false;
            string directory = Path.GetDirectoryName(output);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            if (report.success) Debug.Log("FIRST_LEVEL_OPENING_CHECKS_PASS " + output);
            else Debug.LogError("FIRST_LEVEL_OPENING_CHECKS_FAILED " + output);
        }

        private static void UnhookRuntime()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_probe != null) _probe.Contact -= OnWallContact;
            UnhookPresenters();
        }

        private static void UnhookPresenters()
        {
            foreach (ScreenTextPresenter presenter in Presenters)
                if (presenter != null) presenter.MessageBegan -= OnMessage;
            Presenters.Clear();
            OpeningTexts.Clear();
        }

        private static IEnumerable<T> Components<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        private static T Single<T>(Scene scene) where T : Component
        {
            T[] components = Components<T>(scene).ToArray();
            Require(components.Length == 1, typeof(T).Name + " 应在第一关恰好存在一个，实际 " + components.Length);
            return components[0];
        }

        private static T Get<T>(object target, string field)
        {
            Require(target != null, "读取 " + field + " 时对象为空。");
            FieldInfo info = target.GetType().GetField(field, PrivateFields);
            Require(info != null, target.GetType().Name + " 缺少字段 " + field);
            return (T)info.GetValue(target);
        }

        private static void Set(object target, string field, object value)
        {
            FieldInfo info = target.GetType().GetField(field, PrivateFields);
            Require(info != null, target.GetType().Name + " 缺少测试字段 " + field);
            info.SetValue(target, value);
        }

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }

        private static string HashScene()
        {
            using (SHA256 algorithm = SHA256.Create())
            using (FileStream stream = File.OpenRead(Path.GetFullPath(FirstPath)))
                return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static string[] DirtyEditorScenes()
        {
            var dirty = new List<string>();
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                Scene scene = EditorSceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene) && scene.isDirty)
                    dirty.Add(string.IsNullOrEmpty(scene.path) ? "<unsaved>:" + scene.name : scene.path);
            }
            return dirty.OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }

        private static string SetupJson(SceneSetup[] setup)
        {
            return JsonUtility.ToJson(new SetupSnapshot
            {
                scenes = setup.Select(scene => new SetupEntry
                {
                    path = scene.path,
                    loaded = scene.isLoaded,
                    active = scene.isActive
                }).ToArray()
            });
        }

        private static Report ReadReport()
        {
            string json = SessionState.GetString(Key + "Report", "");
            if (string.IsNullOrEmpty(json)) throw new InvalidOperationException("第一关验收 SessionState 报告缺失。");
            return JsonUtility.FromJson<Report>(json);
        }

        private static void PersistReport()
        {
            SessionState.SetString(Key + "Report", JsonUtility.ToJson(_report));
        }
    }
}
