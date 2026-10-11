using UnityEngine;

namespace Perception.Player
{
    /// <summary>阳光庭院的独立预览玩家，仅负责移动、观察镜头和回到本次出生点。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class SunlitCourtyardPreviewPlayer : MonoBehaviour
    {
        [SerializeField, InspectorName("预览相机")]
        [Tooltip("显式连接本场景启用的正交相机，不使用 Camera.main 或其他玩法组件。")]
        private Camera _camera;
        [SerializeField, InspectorName("移动速度"), Min(0f)]
        private float _moveSpeed = 4f;

        private Rigidbody2D _body;
        private Vector3 _spawnPoint;
        private Vector2 _moveIntent;
        public Camera PreviewCamera => _camera;
        public bool TestInputOverride { get; set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Dynamic;
            _body.gravityScale = 0f;
            _body.freezeRotation = true;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _spawnPoint = transform.position;
        }

        private void Start()
        {
            if (_camera == null || !_camera.enabled || !_camera.orthographic)
            {
                Debug.LogError("阳光庭院预览玩家需要启用的正交相机。", this);
                enabled = false;
                return;
            }
            FollowCamera();
        }

        private void Update()
        {
            // 自动验收可显式提供移动意图；普通试玩只接受当前窗口的键盘输入。
            if (TestInputOverride) return;
            if (!Application.isFocused)
            {
                Stop();
                return;
            }
            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetToStart();
                return;
            }
            _moveIntent = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
            if (_camera != null && _camera.enabled && _camera.orthographic)
                _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize - Input.mouseScrollDelta.y * 0.5f, 2f, 12f);
        }

        private void FixedUpdate()
        {
            if (_body != null && _body.simulated) _body.velocity = _moveIntent * Mathf.Max(0f, _moveSpeed);
        }

        private void LateUpdate() => FollowCamera();

        private void FollowCamera()
        {
            if (_camera != null && _camera.enabled && _camera.orthographic)
                _camera.transform.position = transform.position + Vector3.back * 10f;
        }

        public void ResetToStart()
        {
            if (_body == null) return;
            Stop();
            _body.position = _spawnPoint;
            // 同步插值显示位置，避免本帧镜头仍看到传送前的 Transform。
            transform.position = _spawnPoint;
            Physics2D.SyncTransforms();
            FollowCamera();
        }

        public void SetTestMoveIntent(Vector2 direction)
        {
            TestInputOverride = true;
            _moveIntent = isActiveAndEnabled ? Vector2.ClampMagnitude(direction, 1f) : Vector2.zero;
        }

        private void Stop()
        {
            _moveIntent = Vector2.zero;
            if (_body != null) _body.velocity = Vector2.zero;
        }

        private void OnApplicationFocus(bool focused) { if (!focused) Stop(); }
        private void OnApplicationPause(bool paused) { if (paused) Stop(); }
        private void OnDisable()
        {
            TestInputOverride = false;
            Stop();
        }
    }
}
