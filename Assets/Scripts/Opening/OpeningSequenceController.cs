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
        [Tooltip("断线后的移动距离，同时决定开场原点与出生点的距离；上一版约 13.7，本版默认 150。")]
        [SerializeField, Min(20f)] private float _travelDistance = 150f;
        [SerializeField, Min(4f)] private float _flightDuration = 28f;
        [Tooltip("正交镜头最远视野半高，不是摄像机 Z 位置。")]
        [SerializeField, Min(6f)] private float _peakZoom = 95f;

        public OpeningSequenceState State { get; private set; }
        private Vector3 _cameraStart;
        private float _normalZoom;
        private bool _initialized;
        private GUIStyle _hintStyle;
        private bool _released;
        private bool _hasSpawnTarget;
        private Vector3 _spawnTarget;

        public bool IsReadyForHandoff => _initialized && !_released &&
            State.CurrentPhase == OpeningSequenceState.Phase.Settled &&
            Mathf.Abs(State.Zoom - _normalZoom) < 0.025f &&
            Mathf.Abs(State.CameraHeight - State.Height) < 0.025f;

        /// <summary>交接并返回菱形当前世界坐标。开启出生点对齐后它就是玩家出生点，调用方不必据此搬动玩家。</summary>
        public Vector3 ReleaseTo(DiamondVisual visual)
        {
            if (!IsReadyForHandoff) throw new System.InvalidOperationException("开场镜头尚未停稳，不能移交控制。");
            _released = true;
            _visuals.HandOffDiamond(visual);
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
            float height = State.TravelDistance;
            _viewCamera.orthographicSize = _normalZoom;
            _viewCamera.transform.position = _cameraStart + Vector3.up * height;
            _visuals.SetSequencePose(Vector2.up * height, 0f, 0f, 1f, 1f);
            _visuals.HandOffDiamond(visual);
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
            _normalZoom = _viewCamera.orthographicSize;
            State = new OpeningSequenceState(_normalZoom, _constraintHeight, _riseSpeed, 2.5f,
                _travelDistance, _flightDuration, _peakZoom);
            AlignToSpawnTarget();
            _initialized = true;
            _released = false;
            _visuals.ResetSequence();
        }

        /// <summary>把菱形与镜头起点整体平移同一个量，使序列终点正好落在正式玩家的出生点。</summary>
        private void AlignToSpawnTarget()
        {
            if (!_hasSpawnTarget || _visuals == null) return;
            // 以终点为准反推偏移：演出内部的构图、镜头与菱形的相对关系完全不变，只整体移动。
            Vector3 delta = _spawnTarget - _visuals.SequenceWorldPosition(Vector2.up * State.TravelDistance);
            if (delta == Vector3.zero) return;
            _visuals.ShiftHost(delta);
            _cameraStart += delta;
        }

        private void Update()
        {
            if (!_initialized || _released) return;
            State.Step(Time.deltaTime, Input.GetKey(KeyCode.W));
            _viewCamera.orthographicSize = State.Zoom;
            _viewCamera.transform.position = _cameraStart + Vector3.up * State.CameraHeight;
            _visuals.SetSequencePose(Vector2.up * State.Height, State.Tension, State.Flash,
                State.BreakProgress, State.RingVisibility);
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
            if (!_initialized || _released || State == null) return;
            string prompt = State.CurrentPhase == OpeningSequenceState.Phase.Waiting || State.CurrentPhase == OpeningSequenceState.Phase.Rising
                    ? (State.AwaitingRelease ? "RELEASE W  /  " : "HOLD W  /  ") + State.Attempts + " : 4" : "";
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
