using UnityEngine;

namespace Perception.World
{
    /// <summary>参考演出的确定性轨迹：离环、拉远、巡航留白、收近。只计算，不修改场景。</summary>
    public readonly struct ReferenceFlightPose
    {
        public readonly float Height;
        public readonly float CameraHeight;
        public readonly float Zoom;
        public const float Duration = 52f;
        public const float DepartureTime = 4f;

        public ReferenceFlightPose(float seconds, float departureZoom, float normalZoom, float initialCameraHeight, float exitSpeed = 0f)
        {
            float t = Mathf.Clamp(seconds, 0f, Duration);
            // Hermite 的相邻段共用速度，避免离环、巡航、减速交界突然停顿。
            Height = t < 4f ? Segment(t, 0f, 4f, 1.5f, 11.5f, 0f, 4f)
                : t < 12f ? Segment(t, 4f, 12f, 11.5f, 48f, 4f, 4f)
                : t < 38f ? 48f + (t - 12f) * 4f
                : Segment(t, 38f, 52f, 152f, 180f, 4f, Mathf.Clamp(exitSpeed, 0f, 4f));
            float lag = t < 4f ? Mathf.Lerp(1.5f - initialCameraHeight, 2f, Ease(t / 4f))
                : 2f * (1f - Ease((t - 40f) / 12f));
            CameraHeight = Height - lag;
            float peak = Mathf.Max(departureZoom, 26f);
            // 离环前完全不拉远；中段保持景别，直到空旷飞行末段才收近。
            Zoom = t <= DepartureTime ? departureZoom
                : t < 13f ? Mathf.Lerp(departureZoom, peak, Ease((t - 4f) / 9f))
                : t < 39f ? peak
                : Mathf.Lerp(peak, normalZoom, Ease((t - 39f) / 13f));
        }

        private static float Ease(float value)
        {
            float t = Mathf.Clamp01(value);
            return t * t * t * (t * (6f * t - 15f) + 10f);
        }

        private static float Segment(float time, float start, float end, float a, float b, float va, float vb)
        {
            float t = Mathf.Clamp01((time - start) / (end - start));
            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * (end - start) * va
                + (-2f * t3 + 3f * t2) * b + (t3 - t2) * (end - start) * vb;
        }
    }
}
