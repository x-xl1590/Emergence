using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>
    /// 独立地图预览专用：连接已有输入、移动和镜头组件，不参与主场景玩法。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInputReader), typeof(ActorMotor2D), typeof(Rigidbody2D))]
    public sealed class PoolcorePreviewWalker : MonoBehaviour
    {
        private const float CameraDistance = 10f;
        private const float MinimumCameraSize = 2f;
        private const float MaximumCameraSize = 12f;
        private const float ZoomStep = 0.5f;

        [SerializeField, InspectorName("预览相机")]
        [Tooltip("独立场景的 Art Preview Camera；鼠标滚轮只调整这台正交相机。")]
        private Camera _camera;

        [SerializeField, InspectorName("预览相机跟随")]
        [Tooltip("预览相机上的 PlayerCameraFollow。与预览相机字段指向同一台相机。")]
        private PlayerCameraFollow _cameraFollow;

        private PlayerInputReader _input;
        private ActorMotor2D _motor;
        private Rigidbody2D _body;
        private Vector2 _spawnPoint;

        public Camera PreviewCamera => _camera;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            _motor = GetComponent<ActorMotor2D>();
            _body = GetComponent<Rigidbody2D>();
            _spawnPoint = _body.position;
        }

        private void Start()
        {
            if (_camera == null || _cameraFollow == null)
            {
                Debug.LogError("地图预览玩家需要接线 Art Preview Camera 和该相机的 PlayerCameraFollow。", this);
                enabled = false;
                return;
            }

            _camera.transform.position = transform.position + Vector3.back * CameraDistance;
            _cameraFollow.BeginFollowing(transform);
        }

        private void Update()
        {
            if (!Application.isFocused)
            {
                _motor.Stop();
                return;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetToStart();
                return;
            }

            _motor.SetMoveIntent(_input.ReadFrame().Move);

            if (_camera.orthographic)
            {
                float scroll = Input.mouseScrollDelta.y;
                if (!Mathf.Approximately(scroll, 0f))
                {
                    _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize - scroll * ZoomStep,
                        MinimumCameraSize, MaximumCameraSize);
                }
            }
        }

        public void ResetToStart()
        {
            _motor.Stop();
            _body.position = _spawnPoint;
            // 与主场景传送一致，同步插值显示位置，让本帧镜头立即对齐出生点。
            transform.position = new Vector3(_spawnPoint.x, _spawnPoint.y, transform.position.z);
            Physics2D.SyncTransforms();
            _cameraFollow.SnapToTarget();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _motor != null) _motor.Stop();
        }

        private void OnDisable()
        {
            if (_motor != null) _motor.Stop();
        }
    }
}
