using UnityEngine;

namespace Perception.World
{
    /// <summary>仅用于开场的分段悬线；保留惯性与段长，两端使用明确的世界锚点。</summary>
    public sealed class OpeningThreadDynamics
    {
        public Vector3[] Points { get; }
        private readonly Vector3[] _previous;
        private readonly float[] _lengths;
        private readonly float[] _bendLengths;
        private float _accumulator;
        private bool _detached;

        public OpeningThreadDynamics(Vector3 start, Vector3 controlA, Vector3 controlB, Vector3 anchor, int segments)
        {
            Points = new Vector3[segments + 1];
            _previous = new Vector3[segments + 1];
            _lengths = new float[segments];
            _bendLengths = new float[segments - 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float u = 1f - t;
                Points[i] = u * u * u * start + 3f * u * u * t * controlA
                    + 3f * u * t * t * controlB + t * t * t * anchor;
                _previous[i] = Points[i];
                if (i > 0) _lengths[i - 1] = Vector3.Distance(Points[i], Points[i - 1]);
                if (i > 1) _bendLengths[i - 2] = Vector3.Distance(Points[i], Points[i - 2]);
            }
        }

        public void Step(Vector3 start, Vector3 anchor, float elapsed, float time, float wind, bool detach)
        {
            if (detach && !_detached)
            {
                // 松开菱形一端时保留回缩速度；外端仍钉在内圆上。
                for (int i = 0; i < Points.Length - 1; i++)
                {
                    float weight = 1f - i / (float)(Points.Length - 1);
                    _previous[i] -= (anchor - start).normalized * (0.025f * weight);
                }
                _detached = true;
            }
            const float dt = 1f / 120f;
            _accumulator += Mathf.Clamp(elapsed, 0f, 0.1f);
            while (_accumulator >= dt)
            {
                _accumulator -= dt;
                for (int i = _detached ? 0 : 1; i < Points.Length - 1; i++)
                {
                    Vector3 current = Points[i];
                    Vector3 force = new Vector3(Mathf.Sin(time * 0.8f + i * 0.12f) * wind, -0.12f, 0f);
                    Points[i] += (Points[i] - _previous[i]) * 0.985f + force * (dt * dt);
                    _previous[i] = current;
                }
                // 距离约束沿链传播，不用“受力程度”把整条曲线瞬间拉成直线。
                for (int iteration = 0; iteration < 24; iteration++)
                {
                    if (!_detached) Points[0] = start;
                    Points[Points.Length - 1] = anchor;
                    for (int i = 0; i < _lengths.Length; i++)
                    {
                        Vector3 delta = Points[i + 1] - Points[i];
                        float distance = delta.magnitude;
                        if (distance < 0.00001f) continue;
                        Vector3 correction = delta * ((distance - _lengths[i]) / distance);
                        bool firstPinned = i == 0 && !_detached;
                        bool secondPinned = i + 1 == Points.Length - 1;
                        if (firstPinned) Points[i + 1] -= correction;
                        else if (secondPinned) Points[i] += correction;
                        else
                        {
                            Points[i] += correction * 0.5f;
                            Points[i + 1] -= correction * 0.5f;
                        }
                    }
                    // 跨一段的柔性弯曲约束过滤高频折弯，保留大尺度回摆。
                    for (int i = 0; i < _bendLengths.Length; i++)
                    {
                        Vector3 delta = Points[i + 2] - Points[i];
                        float distance = delta.magnitude;
                        if (distance < 0.00001f) continue;
                        Vector3 correction = delta * ((distance - _bendLengths[i]) / distance) * 0.65f;
                        if (i == 0 && !_detached) Points[i + 2] -= correction;
                        else if (i + 2 == Points.Length - 1) Points[i] += correction;
                        else
                        {
                            Points[i] += correction * 0.5f;
                            Points[i + 2] -= correction * 0.5f;
                        }
                    }
                }
            }
            if (!_detached) Points[0] = start;
            Points[Points.Length - 1] = anchor;
        }
    }
}
