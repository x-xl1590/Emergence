using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>低血量柔边红晕；中心保持透明，只负责UI绘制，不接管相机或伤害。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    public sealed class LowHealthVignetteGraphic : MaskableGraphic
    {
        private float _intensity;
        public float Intensity => _intensity;

        public void SetIntensity(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(_intensity, value)) return;
            _intensity = value;
            SetVerticesDirty();
        }

        protected override void Awake() { base.Awake(); raycastTarget = false; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_intensity <= .001f) return;
            Rect rect = rectTransform.rect;
            const int columns = 40, rows = 24;
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= columns; x++)
            {
                float u = (float)x / columns, v = (float)y / rows;
                float radius = new Vector2((u - .5f) * 2f, (v - .5f) * 2f).magnitude;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1.18f, radius));
                Color tint = color; tint.a *= _intensity * edge;
                vh.AddVert(new Vector3(rect.xMin + u * rect.width, rect.yMin + v * rect.height), tint, new Vector2(u, v));
            }
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int i = y * (columns + 1) + x;
                vh.AddTriangle(i, i + columns + 1, i + 1);
                vh.AddTriangle(i + 1, i + columns + 1, i + columns + 2);
            }
        }
    }
}
