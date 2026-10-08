using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>只挂在独立测试场景。复用现有飞行状态，模拟解锁输入，不接入正式拾取。</summary>
    public sealed class SymbolPresentationSandbox : MonoBehaviour
    {
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private OpeningSuspendedDiamond _openingVisual;
        [SerializeField] private OpeningSymbolSequence _flightSymbols;
        [SerializeField] private SenseUnlockPresentation _unlock;
        private OpeningSequenceState _flight;
        private float _flightTime;
        private Vector3 _cameraOrigin = new Vector3(0f, 0f, -10f);
        private Vector2 _freePosition;
        private bool _showFlight = true;
        private GUIStyle _label;

        private void Start()
        {
            _cameraOrigin = new Vector3(0f, 0f, -10f);
            RestartFlight();
        }

        public void RestartFlight()
        {
            _unlock.Cancel();
            _showFlight = true;
            _flightTime = 0f;
            _flight = new OpeningSequenceState(5f, 1.5f, 1.6f, 0f, 150f, 28f, 95f);
            // 测试从断线后的飞行直接开始，省去每轮调试的四次挣扎。
            for (int i = 0; i < 20000 && _flight.CurrentPhase != OpeningSequenceState.Phase.Ascending; i++)
                _flight.Step(1f / 120f, !_flight.AwaitingRelease);
            _openingVisual.ResetSequence();
            _flightSymbols.gameObject.SetActive(true);
            ApplyFlight();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space)) RestartFlight();
            for (int i = 0; i < 4; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) && !_unlock.IsPlaying)
                {
                    EnterUnlockView();
                    _unlock.Play(i);
                }
            if (Input.GetKeyDown(KeyCode.Escape)) _unlock.Cancel();
            if (_unlock.IsPlaying) return;
            if (_showFlight)
            {
                _flightTime += Time.deltaTime;
                _flight.Step(Time.deltaTime, false);
                ApplyFlight();
            }
            else
            {
                // 只移动测试菱形；此场景没有物理交互，不修改正式玩家控制器。
                _freePosition += new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).normalized * (2f * Time.deltaTime);
                _openingVisual.SetSequencePose(_freePosition, 0f, 0f, 1f, 0f);
            }
        }

        public void SampleFlight(float seconds)
        {
            RestartFlight();
            for (float time = 0f; time < seconds; time += 1f / 60f)
                _flight.Step(Mathf.Min(1f / 60f, seconds - time), false);
            _flightTime = seconds;
            ApplyFlight();
        }

        public void EnterUnlockView()
        {
            _showFlight = false;
            _flightSymbols.gameObject.SetActive(false);
            _viewCamera.orthographicSize = 5f;
            _viewCamera.transform.position = new Vector3(0f, 150f, -10f);
            _freePosition = new Vector2(-3f, 148f);
            _openingVisual.SetSequencePose(_freePosition, 0f, 0f, 1f, 0f);
        }

        private void ApplyFlight()
        {
            _viewCamera.orthographicSize = _flight.Zoom;
            _viewCamera.transform.position = _cameraOrigin + Vector3.up * _flight.CameraHeight;
            _openingVisual.SetSequencePose(Vector2.up * _flight.Height, 0f, 0f, 1f, 1f);
            _flightSymbols.Evaluate(_flightTime);
        }

        private void OnGUI()
        {
            if (_label == null) _label = new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = new Color(.88f, .84f, .67f) } };
            GUI.Label(new Rect(24, 18, 1000, 60), "SYMBOL STUDY   |   SPACE: replay flight   |   1 Vision   2 Hearing   3 Smell   4 Touch\n" +
                (_unlock.IsPlaying ? "UNLOCK PRESENTATION / movement locked / ESC: cancel" : _showFlight ? "FLIGHT / staggered drawing / rings first" : "UNLOCK PREVIEW / WASD: move the test diamond"), _label);
        }
    }
}
