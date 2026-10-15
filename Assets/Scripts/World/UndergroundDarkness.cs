using Perception.Senses;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.World
{
    /// <summary>只限制指定地下区域的普通视觉；不改变其他感官、碰撞或关卡进度。</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(1000)]
    public sealed class UndergroundDarkness : MonoBehaviour
    {
        [SerializeField] private Transform _player;
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private SenseController _senses;
        [SerializeField] private Tilemap _areaTilemap;
        [SerializeField] private Shader _maskShader;
        [SerializeField, Min(0.1f), Tooltip("完全照明的世界单位半径。")] private float _clearRadius = 1.5f;
        [SerializeField, Min(0.01f), Tooltip("由明到黑的柔边宽度。")] private float _softEdge = 0.9f;
        [SerializeField, Min(0f), Tooltip("岩壁边界外的容差，避免沿墙时闪烁。")] private float _areaPadding = 0.5f;
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private GameObject _overlay;
        public bool IsDark => _renderer != null && _renderer.enabled;

        public bool Contains(Vector3 position)
        {
            if (_areaTilemap == null) return false;
            Vector3 local = _areaTilemap.transform.InverseTransformPoint(position);
            Bounds area = _areaTilemap.localBounds;
            return local.x >= area.min.x - _areaPadding && local.x <= area.max.x + _areaPadding &&
                   local.y >= area.min.y - _areaPadding && local.y <= area.max.y + _areaPadding;
        }

        private void Awake()
        {
            if (_player == null || _viewCamera == null || _senses == null || _areaTilemap == null || _maskShader == null)
            {
                Debug.LogError("UndergroundDarkness 缺少场景引用。", this);
                enabled = false;
                return;
            }
            _mesh = new Mesh { name = "Underground darkness quad" };
            _mesh.vertices = new[] { new Vector3(-.5f,-.5f,0), new Vector3(.5f,-.5f,0), new Vector3(.5f,.5f,0), new Vector3(-.5f,.5f,0) };
            _mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _mesh.RecalculateBounds();
            _material = new Material(_maskShader);
            _overlay = new GameObject("Underground vision mask", typeof(MeshFilter), typeof(MeshRenderer));
            _overlay.transform.SetParent(transform, false);
            _overlay.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _overlay.GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            // 普通地形/角色之上，气味19、听觉20/21及UI之下。
            _renderer.sortingOrder = 18;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (_renderer == null) return;
            // 每帧按位置判定，出口传送、读档、重生不依赖 Trigger Exit。
            _renderer.enabled = _player.gameObject.activeInHierarchy && Contains(_player.position) &&
                                _senses.IsEnabled(SenseKind.Vision) && _viewCamera.orthographic;
            if (!_renderer.enabled) return;
            float height = _viewCamera.orthographicSize * 2f;
            _overlay.transform.SetPositionAndRotation(new Vector3(_viewCamera.transform.position.x, _viewCamera.transform.position.y, 0), Quaternion.identity);
            Vector3 parentScale = transform.lossyScale;
            _overlay.transform.localScale = new Vector3(height * _viewCamera.aspect * 1.02f / parentScale.x, height * 1.02f / parentScale.y, 1);
            _material.SetVector("_PlayerCenter", _player.position);
            _material.SetFloat("_ClearRadius", _clearRadius);
            _material.SetFloat("_SoftEdge", _softEdge);
        }

        private void OnDisable() { if (_renderer != null) _renderer.enabled = false; }
        private void OnDestroy()
        {
            if (_overlay != null) Destroy(_overlay);
            if (_material != null) Destroy(_material);
            if (_mesh != null) Destroy(_mesh);
        }
        private void OnDrawGizmosSelected()
        {
            if (_areaTilemap == null) return;
            Gizmos.color = new Color(.35f,.55f,1f,.65f);
            Gizmos.matrix = _areaTilemap.transform.localToWorldMatrix;
            Bounds b = _areaTilemap.localBounds;
            Gizmos.DrawWireCube(b.center, b.size + new Vector3(_areaPadding * 2, _areaPadding * 2, 0));
        }
    }
}
