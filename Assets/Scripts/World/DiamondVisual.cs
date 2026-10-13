using UnityEngine;

namespace Perception.World
{
    /// <summary>可复用的菱形与柔光，不包含开场圆环、镜头或角色控制。</summary>
    public sealed class DiamondVisual : MonoBehaviour
    {
        [SerializeField] private Material _material;
        [SerializeField] private float _radius = 0.2f;
        [SerializeField] private float _width = 0.024f;
        [SerializeField] private Color _color = new Color(0.79f, 0.76f, 0.62f, 0.9f);
        [SerializeField] private float _breathPeriod = 4.8f;
        [SerializeField] private float _breathAmount = 0.07f;
        private LineRenderer _outline;
        private LineRenderer _halo;
        private float _elapsed;
        // 仅改变线条点位；解锁演出不能缩放玩家根对象或碰撞箱。
        public Vector2 PresentationScale { get; set; } = Vector2.one;
        private readonly Vector3[] _points = new Vector3[4];

        public void Configure(Material material, float radius, float width, Color color,
            float period, float amount, float elapsed = 0f)
        {
            _material = material;
            _radius = radius;
            _width = width;
            _color = color;
            _breathPeriod = period;
            _breathAmount = amount;
            _elapsed = elapsed;
        }

        private void OnEnable()
        {
            if (_material == null) return;
            if (_outline == null) _outline = CreateLine("Diamond Outline", 12);
            if (_halo == null) _halo = CreateLine("Diamond Soft Edge", 11);
            _outline.enabled = true;
            _halo.enabled = true;
            Draw();
        }

        private LineRenderer CreateLine(string label, int order)
        {
            var child = new GameObject(label, typeof(LineRenderer));
            child.transform.SetParent(transform, false);
            var line = child.GetComponent<LineRenderer>();
            line.sharedMaterial = _material;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 4;
            line.numCornerVertices = 3;
            line.alignment = LineAlignment.TransformZ;
            line.sortingOrder = order;
            return line;
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            Draw();
        }

        private void OnDisable()
        {
            if (_outline != null) _outline.enabled = false;
            if (_halo != null) _halo.enabled = false;
        }

        private void Draw()
        {
            if (_outline == null || _halo == null) return;
            float breath = Mathf.Sin(_elapsed * Mathf.PI * 2f / Mathf.Max(0.1f, _breathPeriod));
            float radius = _radius * (1f + breath * _breathAmount);
            _points[0] = Vector3.up * radius;
            _points[1] = Vector3.right * radius;
            _points[2] = Vector3.down * radius;
            _points[3] = Vector3.left * radius;
            for (int i = 0; i < _points.Length; i++) _points[i] = Vector2.Scale(_points[i], PresentationScale);
            Apply(_outline, _width, 0.88f + breath * 0.12f);
            Apply(_halo, _width * 3.5f, 0.055f + (breath + 1f) * 0.015f);
        }

        private void Apply(LineRenderer line, float width, float alpha)
        {
            line.SetPositions(_points);
            line.widthMultiplier = width;
            Color tint = _color;
            tint.a *= alpha;
            line.startColor = tint;
            line.endColor = tint;
        }
    }
}
