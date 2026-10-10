using UnityEngine;

namespace Perception.World
{
    /// <summary>独立的纵向引导线与椭圆联系线表现，不推进镜头或符号时间。</summary>
    public sealed class FlightGuideVisual : MonoBehaviour
    {
        [SerializeField] private Material _lineMaterial;
        [SerializeField] private Color _color = new Color(.67f, .64f, .50f, .3f);
        private readonly LineRenderer[] _lines = new LineRenderer[6];
        private readonly Vector3[] _points = new Vector3[97];
        private readonly LineRenderer[] _arrivalRings = new LineRenderer[3];

        public void Evaluate(float time)
        {
            EnsureLines();
            float visible = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 7f, time));
            for (int i = 0; i < _lines.Length; i++)
            {
                Color color = _color;
                color.a *= visible * (i == 0 ? .8f : 1f);
                _lines[i].startColor = _lines[i].endColor = color;
            }
            for (int i = 0; i < _arrivalRings.Length; i++)
            {
                float progress = Mathf.Clamp01((time - 28f - i * 1.1f) / 5f);
                var ring = _arrivalRings[i];
                ring.enabled = progress > 0f;
                int count = Mathf.Max(2, Mathf.CeilToInt(progress * 192f) + 1);
                ring.positionCount = count;
                float radius = 12f - i * 2.4f;
                for (int j = 0; j < count; j++)
                {
                    float angle = Mathf.PI * .5f + (i % 2 == 0 ? 1f : -1f) * Mathf.PI * 2f * progress * j / (count - 1);
                    ring.SetPosition(j, new Vector3(radius * Mathf.Cos(angle), 132f + radius * Mathf.Sin(angle)));
                }
            }
        }

        private void EnsureLines()
        {
            if (_lines[0] != null) return;
            for (int i = 0; i < _lines.Length; i++)
            {
                var go = new GameObject(i == 0 ? "Longitudinal Guide" : "Elliptical Connection " + i);
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _lineMaterial;
                line.useWorldSpace = false;
                line.widthMultiplier = i == 0 ? .10f : .12f;
                line.sortingOrder = -1;
                _lines[i] = line;
            }
            _lines[0].positionCount = 2;
            _lines[0].SetPosition(0, new Vector3(0f, 8.5f));
            _lines[0].SetPosition(1, new Vector3(0f, 120f));
            // 上下两条弧跨接三枚符号，在圆环边界留空，不从图案中穿过。
            Arc(_lines[1], -18.1f, -3.1f, 65f, 2.5f);
            Arc(_lines[2], 3.1f, 18.1f, 65f, 2.5f);
            Arc(_lines[3], -18.1f, -7.6f, 65f, -2.5f);
            Arc(_lines[4], 7.6f, 18.1f, 65f, -2.5f);
            for (int i = 0; i < _points.Length; i++)
            {
                float angle = i / 96f * Mathf.PI * 2f;
                _points[i] = new Vector3(14f * Mathf.Cos(angle), 94f + 1.7f * Mathf.Sin(angle));
            }
            _lines[5].positionCount = _points.Length;
            _lines[5].SetPositions(_points);
            for (int i = 0; i < _arrivalRings.Length; i++)
            {
                var go = new GameObject("Arrival Concentric Ring " + i);
                go.transform.SetParent(transform, false);
                var ring = go.AddComponent<LineRenderer>();
                ring.sharedMaterial = _lineMaterial;
                ring.useWorldSpace = false;
                ring.widthMultiplier = i == 0 ? .085f : .11f;
                ring.numCapVertices = 3;
                ring.sortingOrder = -1;
                Color color = new Color(.78f, .74f, .58f, i == 0 ? .32f : .6f);
                ring.startColor = ring.endColor = color;
                _arrivalRings[i] = ring;
            }
        }

        private void Arc(LineRenderer line, float left, float right, float y, float height)
        {
            for (int i = 0; i < _points.Length; i++)
            {
                float x = Mathf.Lerp(left, right, i / 96f);
                _points[i] = new Vector3(x, y + height * Mathf.Sqrt(1f - x * x / (26f * 26f)));
            }
            line.positionCount = _points.Length;
            line.SetPositions(_points);
        }

        private void OnDestroy()
        {
            foreach (var ring in _arrivalRings)
                if (ring != null)
                {
                    if (Application.isPlaying) Destroy(ring.gameObject);
                    else DestroyImmediate(ring.gameObject);
                }
            foreach (var line in _lines)
                if (line != null)
                {
                    if (Application.isPlaying) Destroy(line.gameObject);
                    else DestroyImmediate(line.gameObject);
                }
        }
    }
}
