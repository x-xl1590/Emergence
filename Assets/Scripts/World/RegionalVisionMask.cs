using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    /// <summary>限制指定矩形区域内的普通视觉，只负责表现，不改变感官、碰撞或关卡流程。</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(1000)]
    public sealed class RegionalVisionMask : MonoBehaviour
    {
        [SerializeField] private Transform _player;
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private SenseController _senses;
        [Tooltip("相对本对象的区域，按实际铺设的第四关地面设置，不使用包含空白的 Tilemap 包围盒。")]
        [SerializeField] private Rect _localArea;
        [SerializeField] private Shader _maskShader;
        [SerializeField, Min(0.1f), Tooltip("完全看清的世界单位半径。")]
        private float _clearRadius = 1.5f;
        [SerializeField, Min(0.01f), Tooltip("从清晰到全黑的柔边宽度。")]
        private float _softEdge = 0.9f;

        private static readonly int PlayerCenter = Shader.PropertyToID("_PlayerCenter");
        private static readonly int ClearRadius = Shader.PropertyToID("_ClearRadius");
        private static readonly int SoftEdge = Shader.PropertyToID("_SoftEdge");
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private GameObject _overlay;
        public bool IsDark => _renderer != null && _renderer.enabled;

        public bool Contains(Vector3 position)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            return _localArea.Contains(new Vector2(local.x, local.y));
        }

        private void Awake()
        {
            if (_player == null || _viewCamera == null || _senses == null || _maskShader == null ||
                _localArea.width <= 0f || _localArea.height <= 0f)
            {
                Debug.LogError("RegionalVisionMask 缺少场景引用或有效区域。", this);
                enabled = false;
                return;
            }
            _mesh = new Mesh { name = "Regional vision mask quad" };
            _mesh.vertices = new[]
            {
                new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0),
                new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0)
            };
            _mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _mesh.RecalculateBounds();
            _material = new Material(_maskShader);
            _overlay = new GameObject("L04 Regional Vision Mask", typeof(MeshFilter), typeof(MeshRenderer));
            _overlay.transform.SetParent(transform, false);
            _overlay.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _overlay.GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            // 普通地形/角色之上，气味19、听觉20/21与屏幕UI之下；不吞掉其它感官线索。
            _renderer.sortingOrder = 18;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (_renderer == null) return;
            // 镜头跟随后直接判定位置；死亡、读档和出口传送不依赖 Trigger Exit。
            _renderer.enabled = _player.gameObject.activeInHierarchy && Contains(_player.position) &&
                _senses.IsEnabled(SenseKind.Vision) && _viewCamera.orthographic;
            if (!_renderer.enabled) return;
            float height = _viewCamera.orthographicSize * 2f;
            _overlay.transform.SetPositionAndRotation(
                new Vector3(_viewCamera.transform.position.x, _viewCamera.transform.position.y, 0), Quaternion.identity);
            Vector3 parentScale = transform.lossyScale;
            _overlay.transform.localScale = new Vector3(height * _viewCamera.aspect * 1.02f / parentScale.x,
                height * 1.02f / parentScale.y, 1f);
            _material.SetVector(PlayerCenter, _player.position);
            _material.SetFloat(ClearRadius, _clearRadius);
            _material.SetFloat(SoftEdge, _softEdge);
        }

        private void OnDisable()
        {
            if (_renderer != null) _renderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (_overlay != null) Destroy(_overlay);
            if (_material != null) Destroy(_material);
            if (_mesh != null) Destroy(_mesh);
        }

        private void OnDrawGizmosSelected()
        {
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(.35f, .55f, 1f, .65f);
            Gizmos.DrawWireCube(_localArea.center, new Vector3(_localArea.width, _localArea.height, 0));
            Gizmos.matrix = previous;
        }
    }
}
