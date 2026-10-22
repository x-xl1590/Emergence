using UnityEngine;

namespace Perception.World
{
    [DisallowMultipleComponent]
    public sealed class OpeningSequenceController : MonoBehaviour
    {
        [SerializeField] private OpeningSuspendedDiamond _visuals;
        [SerializeField] private Camera _viewCamera;
        [Tooltip("达到此高度算一次挣扎，不是真实绳索物理。")]
        [SerializeField, Min(0.1f)] private float _constraintHeight = 1.5f;
        [SerializeField, Min(0.1f)] private float _riseSpeed = 1.6f;
        [Tooltip("仅旧版路径使用。开启 Use Reference Flight 后使用已确认的 180 单位轨迹。")]
        [SerializeField, Min(20f)] private float _travelDistance = 150f;
        [Tooltip("仅旧版路径使用；参考演出为 52 秒，结束后以衔接速度继续靠墙。")]
        [SerializeField, Min(4f)] private float _flightDuration = 28f;
        [Tooltip("仅旧版路径使用。参考演出最远正交视野半高为 26；不是摄像机 Z 位置。")]
        [SerializeField, Min(6f)] private float _peakZoom = 95f;
        [Header("正式参考演出")]
        [SerializeField] private bool _useReferenceFlight;
        [SerializeField] private OpeningSymbolSequence _symbols;
        [SerializeField] private FlightGuideVisual _guides;
        private float _referenceTime;
        private float _departureZoom;
        private float _departureCamera;
        private float _exitSpeed;
        private bool _referenceStarted;
        public bool UsesReferenceFlight => _useReferenceFlight;
        public float ReferenceTime => _referenceTime;
        public bool PreludeBlocked { get; set; }
        public bool UseExternalPrompt { get; set; }
        public float ExitSpeed => _useReferenceFlight ? _exitSpeed : 0f;
        public void SetExitSpeed(float speed) => _exitSpeed = Mathf.Clamp(speed, 0f, 4f);

        public OpeningSequenceState State { get; private set; }
        private Vector3 _cameraStart;
        private float _normalZoom;
        private bool _initialized;
        private GUIStyle _hintStyle;
        private bool _released;
        private bool _hasSpawnTarget;
        private Vector3 _spawnTarget;

        public bool IsReadyForHandoff => _initialized && !_released && (_useReferenceFlight
            ? _referenceStarted && _referenceTime >= ReferenceFlightPose.Duration
            : State.CurrentPhase == OpeningSequenceState.Phase.Settled &&
            Mathf.Abs(State.Zoom - _normalZoom) < 0.025f &&
            Mathf.Abs(State.CameraHeight - State.Height) < 0.025f);

        /// <summary>交接并返回菱形当前世界坐标。开启出生点对齐后它就是玩家出生点，调用方不必据此搬动玩家。</summary>
        public Vector3 ReleaseTo(DiamondVisual visual)
        {
            if (!IsReadyForHandoff) throw new System.InvalidOperationException("开场尚未到达交接点，不能移交控制。");
            _released = true;
            _visuals.HandOffDiamond(visual);
            HideDecorations();
            return _visuals.CurrentWorldPosition;
        }

        /// <summary>由流程层在 Awake 指定正式玩家的出生点；整段演出会对齐到它。未指定时保持编辑期位置。</summary>
        public void SetSpawnTarget(Vector3 spawn)
        {
            _spawnTarget = spawn;
            _hasSpawnTarget = true;
        }

        private void Start()
        {
            Initialize();
        }

        public Vector3 SkipToGameplay(DiamondVisual visual)
        {
            if (!_initialized) Initialize();
            // 直接应用终点构图，保留正常流程的房间位置与镜头偏移，不模拟整段动画。
            _released = true;
            float height = _useReferenceFlight ? 180f : State.TravelDistance;
            _viewCamera.orthographicSize = _normalZoom;
            _viewCamera.transform.position = _cameraStart + Vector3.up * height;
            _visuals.SetSequencePose(Vector2.up * height, 0f, 0f, 1f, 1f);
            _visuals.HandOffDiamond(visual);
            HideDecorations();
            return _visuals.CurrentWorldPosition;
        }

        private void OnEnable()
        {
            if (_initialized) Initialize();
        }

        private void Initialize()
        {
            if (_visuals == null || _viewCamera == null)
            {
                Debug.LogError("开场控制器缺少表现组件或摄像机引用。", this);
                enabled = false;
                return;
            }

            _cameraStart = _viewCamera.transform.position;
            if (_useReferenceFlight)
            {
                _cameraStart.x = _visuals.OriginWorldPosition.x;
                _cameraStart.y = _visuals.OriginWorldPosition.y;
            }
            _normalZoom = _viewCamera.orthographicSize;
            State = new OpeningSequenceState(_normalZoom, _constraintHeight, _riseSpeed, 2.5f,
                _travelDistance, _flightDuration, _peakZoom);
            AlignToSpawnTarget();
            // 前置黑幕期间 Update 被阻挡；此时就对齐镜头，淡出才会露出悬线菱形而非出生点空景。
            _viewCamera.transform.position = _cameraStart;
            _viewCamera.orthographicSize = _normalZoom;
            _initialized = true;
            _released = false;
            _referenceStarted = false;
            _referenceTime = 0f;
            if (_symbols != null) { _symbols.gameObject.SetActive(true); _symbols.Evaluate(-1f); }
            if (_guides != null) { _guides.gameObject.SetActive(true); _guides.Evaluate(-1f); }
            _visuals.ResetSequence();
        }

        /// <summary>把菱形与镜头起点整体平移同一个量，使序列终点正好落在正式玩家的出生点。</summary>
        private void AlignToSpawnTarget()
        {
            if (!_hasSpawnTarget || _visuals == null) return;
            // 以终点为准反推偏移：演出内部的构图、镜头与菱形的相对关系完全不变，只整体移动。
            Vector3 delta = _spawnTarget - _visuals.SequenceWorldPosition(Vector2.up * (_useReferenceFlight ? 180f : State.TravelDistance));
            if (delta == Vector3.zero) return;
            _visuals.ShiftHost(delta);
            _cameraStart += delta;
        }

        private void Update()
        {
            if (!_initialized || _released || PreludeBlocked) return;
            if (_useReferenceFlight && _referenceStarted)
            {
                _referenceTime = Mathf.Min(ReferenceFlightPose.Duration, _referenceTime + Time.deltaTime);
                var pose = new ReferenceFlightPose(_referenceTime, _departureZoom, _normalZoom, _departureCamera, _exitSpeed);
                _viewCamera.orthographicSize = pose.Zoom;
                _viewCamera.transform.position = _cameraStart + Vector3.up * pose.CameraHeight;
                _visuals.SetSequencePose(Vector2.up * pose.Height, 0f, 0f, 1f, 1f);
                if (_symbols != null) _symbols.Evaluate(_referenceTime);
                if (_guides != null) _guides.Evaluate(_referenceTime);
                return;
            }
            bool held = Input.GetKey(KeyCode.W);
            // 手机上按住屏幕复用原 W 的四次挣脱，不跳过开场或改变阶段规则。
            if (Application.isMobilePlatform)
                for (int i = 0; i < Input.touchCount; i++)
                {
                    TouchPhase phase = Input.GetTouch(i).phase;
                    held |= phase != TouchPhase.Ended && phase != TouchPhase.Canceled;
                }
            State.Step(Time.deltaTime, held);
            if (_useReferenceFlight && State.CurrentPhase == OpeningSequenceState.Phase.Ascending)
            {
                _referenceStarted = true;
                _departureZoom = State.Zoom;
                _departureCamera = State.CameraHeight;
            }
            _viewCamera.orthographicSize = State.Zoom;
            _viewCamera.transform.position = _cameraStart + Vector3.up * State.CameraHeight;
            _visuals.SetSequencePose(Vector2.up * State.Height, State.Tension, State.Flash,
                State.BreakProgress, State.RingVisibility);
        }

        private void HideDecorations()
        {
            if (_symbols != null) _symbols.gameObject.SetActive(false);
            if (_guides != null) _guides.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (!_initialized || _released) return;
            if (_viewCamera != null)
            {
                _viewCamera.transform.position = _cameraStart;
                _viewCamera.orthographicSize = _normalZoom;
            }
            if (_visuals != null) _visuals.ResetSequence();
        }

        private void OnGUI()
        {
            if (!_initialized || _released || State == null || PreludeBlocked || UseExternalPrompt) return;
            string action = Application.isMobilePlatform
                ? (State.AwaitingRelease ? "松开屏幕  /  " : "按住屏幕  /  ")
                : (State.AwaitingRelease ? "RELEASE W  /  " : "HOLD W  /  ");
            string prompt = State.CurrentPhase == OpeningSequenceState.Phase.Waiting || State.CurrentPhase == OpeningSequenceState.Phase.Rising
                    ? action + State.Attempts + " : 4" : "";
            if (prompt.Length == 0) return;
            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
                _hintStyle.normal.textColor = new Color(0.65f, 0.73f, 0.71f, 0.8f);
            }
            GUI.Label(new Rect(0f, Screen.height - 65f, Screen.width, 30f), prompt, _hintStyle);
        }
    }
}
