using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>关卡作者放置的永久气味线索；不占用玩家轨迹容量，不控制玩家。</summary>
    [DisallowMultipleComponent]
    public sealed class ScentMarker : MonoBehaviour
    {
        public enum Shape { Point, Path }
        private static readonly List<ScentMarker> Markers = new List<ScentMarker>();
        public static IReadOnlyList<ScentMarker> Active => Markers;
        [SerializeField] private Shape _shape;
        [Tooltip("相对本对象的局部坐标，可在 Scene 中拖动。按数组顺序表达气味路径方向。")]
        [SerializeField] private Vector2[] _path = { Vector2.zero, Vector2.right * 1.5f, new Vector2(3f, 0.5f) };
        [SerializeField] private Color _color = new Color(242f / 255f, 163f / 255f, 163f / 255f, 0.3f);
        [SerializeField, Min(0.1f)] private float _radius = 0.55f;
        [SerializeField, Min(0.05f)] private float _width = 0.35f;
        [SerializeField, Range(0f, 2f)] private float _density = 1f;
        [SerializeField, Min(0f)] private float _flowSpeed = 0.04f;
        [TextArea(1, 3)]
        [SerializeField] private string _hint = "空气中有一丝铁锈般的腥味。";
        [Tooltip("到气味点或路径最近位置的距离；只有摄像机画面内的线索参与文字提示。")]
        [SerializeField, Min(0.1f)] private float _hintRange = 1.5f;
        public Shape MarkerShape => _shape;
        public Color Color => _color;
        public float Radius => Mathf.Max(0.1f, _radius);
        public float Width => Mathf.Max(0.05f, _width);
        public float Density => Mathf.Clamp(_density, 0f, 2f);
        public float FlowSpeed => Mathf.Max(0f, _flowSpeed);
        public string Hint => _hint;
        public float HintRange => Mathf.Max(0.1f, _hintRange);
        public int PointCount => _shape == Shape.Path && _path != null && _path.Length > 0 ? _path.Length : 1;
        public Vector2 GetPoint(int index) => _shape == Shape.Path && _path != null && _path.Length > 0 ?
            (Vector2)transform.TransformPoint(_path[index]) : (Vector2)transform.position;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => Markers.Clear();
        private void OnEnable() { if (!Markers.Contains(this)) Markers.Add(this); }
        private void OnDisable() => Markers.Remove(this);

        public Vector2 ClosestPoint(Vector2 origin)
        {
            Vector2 nearest = GetPoint(0);
            float best = (nearest - origin).sqrMagnitude;
            for (int i = 1; i < PointCount; i++)
            {
                Vector2 a = GetPoint(i - 1), delta = GetPoint(i) - a;
                float t = delta.sqrMagnitude > 0.000001f ? Mathf.Clamp01(Vector2.Dot(origin - a, delta) / delta.sqrMagnitude) : 0f;
                Vector2 point = a + t * delta;
                float distance = (point - origin).sqrMagnitude;
                if (distance < best) { best = distance; nearest = point; }
            }
            return nearest;
        }

        public static bool InView(Camera camera, Vector2 point, float radius)
        {
            if (camera == null || !camera.isActiveAndEnabled) return false;
            Vector3 viewport = camera.WorldToViewportPoint(point);
            Vector3 edge = camera.WorldToViewportPoint((Vector3)point + camera.transform.right * radius);
            float marginX = Mathf.Abs(edge.x - viewport.x);
            float marginY = marginX * camera.aspect;
            return viewport.z >= camera.nearClipPlane && viewport.z <= camera.farClipPlane &&
                viewport.x >= -marginX && viewport.x <= 1f + marginX && viewport.y >= -marginY && viewport.y <= 1f + marginY;
        }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(_color.r, _color.g, _color.b, 0.85f);
            for (int i = 0; i < PointCount; i++)
            {
                Vector2 point = GetPoint(i);
                Gizmos.DrawWireSphere(point, PointCount == 1 ? Radius : Width * 0.5f);
                if (i > 0) Gizmos.DrawLine(GetPoint(i - 1), point);
            }
        }
    }
}
