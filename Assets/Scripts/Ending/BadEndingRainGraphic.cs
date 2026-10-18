using UnityEngine;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>CG内的无碰撞雨丝，仅用原演出时钟绘制，不发声或扣血。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BadEndingRainGraphic : MaskableGraphic
    {
        private float _clock, _night;
        protected override void Awake() { base.Awake(); useLegacyMeshGeneration = false; }
        public void SetTime(float clock, float night)
        { _clock = clock; _night = night; SetVerticesDirty(); }
        public float Clock => _clock;
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear(); Rect r = rectTransform.rect;
            Color tint = Color.Lerp(new Color(.12f, .17f, .22f, .25f), new Color(.65f, .75f, .9f, .32f), _night);
            for (int i = 0; i < 170; i++)
            {
                float a = Mathf.Repeat(Mathf.Sin(i * 12.9898f + .7f) * 43758.5453f, 1f);
                float b = Mathf.Repeat(Mathf.Sin(i * 7.173f + 3.9f) * 19873.317f, 1f);
                float length = Mathf.Lerp(9f, 31f, a), speed = Mathf.Lerp(130f, 290f, b);
                float y = r.yMax + length - Mathf.Repeat(b * (r.height + length) + _clock * speed, r.height + length * 2f);
                float x = r.xMin + Mathf.Repeat(a * r.width - _clock * 9f, Mathf.Max(1f, r.width));
                float width = Mathf.Lerp(.55f, 1.15f, a); int start = vertices.currentVertCount;
                vertices.AddVert(new Vector2(x - width, y), tint, Vector2.zero);
                vertices.AddVert(new Vector2(x + width, y), tint, Vector2.zero);
                vertices.AddVert(new Vector2(x + width - 2f, y - length), tint, Vector2.zero);
                vertices.AddVert(new Vector2(x - width - 2f, y - length), tint, Vector2.zero);
                vertices.AddTriangle(start, start + 1, start + 2); vertices.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
