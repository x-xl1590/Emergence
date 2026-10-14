using UnityEngine;

namespace Perception.World
{
    /// <summary>只读双板蓄力状态，沿真实区域绘制金色提示，不改变碰撞或感官规则。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DualPlateCharge))]
    public sealed class ChargeAreaVisual : MonoBehaviour
    {
        [SerializeField, Tooltip("复用开场线条材质；不在运行时修改共享材质。")] private Material _lineMaterial;
        [SerializeField, Min(0.001f), Tooltip("金色主线宽度，单位为世界单位。")] private float _lineWidth = 0.018f;
        [SerializeField, Tooltip("双板激活、零进度时的淡金色。")] private Color _emptyColor = new Color(0.72f, 0.63f, 0.36f, 0.28f);
        [SerializeField, Tooltip("满进度时的亮金色；回退时按同样的进度变暗。")] private Color _fullColor = new Color(1f, 0.88f, 0.55f, 0.95f);
        [SerializeField, Range(0f, 1f), Tooltip("外侧柔光相对主线的透明度。")] private float _haloOpacity = 0.12f;
        [SerializeField, Tooltip("默认高于地形，低于主角菱形。")] private int _sortingOrder = 10;

        private DualPlateCharge _charge;
        private BoxCollider2D _area;
        private LineRenderer _outline;
        private LineRenderer _halo;
        private Vector2 _lastSize;
        private Vector2 _lastOffset;
        private readonly Vector3[] _points = new Vector3[4];

        private void Awake()
        {
            _charge = GetComponent<DualPlateCharge>();
            _area = GetComponent<BoxCollider2D>();
            if (_lineMaterial == null)
            {
                Debug.LogError("ChargeAreaVisual 需要配置 Line Material。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_lineMaterial == null || _area == null) return;
            if (_outline == null) _outline = CreateLine("Charge Area Outline", _sortingOrder);
            if (_halo == null) _halo = CreateLine("Charge Area Soft Edge", _sortingOrder - 1);
            UpdateGeometry();
            Refresh();
        }

        private LineRenderer CreateLine(string label, int order)
        {
            var child = new GameObject(label, typeof(LineRenderer));
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            var line = child.GetComponent<LineRenderer>();
            line.sharedMaterial = _lineMaterial;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 4;
            line.numCornerVertices = 3;
            line.alignment = LineAlignment.TransformZ;
            line.sortingOrder = order;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (_outline == null || _halo == null) return;
            bool visible = _charge != null && _area != null && _charge.IsActivated;
            _outline.enabled = visible;
            _halo.enabled = visible;
            if (!visible) return;
            if (_lastSize != _area.size || _lastOffset != _area.offset) UpdateGeometry();
            // 完成状态从存档恢复时，首次物理更新前也直接显示满亮度；暂停时进度不变，轮廓也不漂移。
            float progress = _charge.IsCompleted ? 1f : Mathf.Clamp01(_charge.Progress);
            Color color = Color.Lerp(_emptyColor, _fullColor, progress);
            Apply(_outline, color, _lineWidth);
            color.a *= _haloOpacity;
            Apply(_halo, color, _lineWidth * 3.5f);
        }

        private void UpdateGeometry()
        {
            _lastSize = _area.size;
            _lastOffset = _area.offset;
            Vector2 min = _lastOffset - _lastSize * 0.5f;
            Vector2 max = _lastOffset + _lastSize * 0.5f;
            _points[0] = new Vector3(min.x, min.y, 0f);
            _points[1] = new Vector3(min.x, max.y, 0f);
            _points[2] = new Vector3(max.x, max.y, 0f);
            _points[3] = new Vector3(max.x, min.y, 0f);
            // 点位使用碰撞箱本地坐标，父级的平移、旋转和缩放由层级继承，无需移动机关根对象。
            _outline.SetPositions(_points);
            _halo.SetPositions(_points);
        }

        private static void Apply(LineRenderer line, Color color, float width)
        {
            line.startColor = color;
            line.endColor = color;
            line.widthMultiplier = Mathf.Max(0.001f, width);
        }

        private void OnDisable()
        {
            if (_outline != null) _outline.enabled = false;
            if (_halo != null) _halo.enabled = false;
        }

        private void OnDestroy()
        {
            if (_outline != null) Destroy(_outline.gameObject);
            if (_halo != null) Destroy(_halo.gameObject);
        }
    }
}
