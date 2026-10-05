using UnityEngine;

namespace Perception.World
{
    /// <summary>从矩形或瓦片合并边界中读取局部轮廓，不绘制内部拼接边。</summary>
    public sealed class WallOutline : MonoBehaviour
    {
        private BoxCollider2D _box;
        private CompositeCollider2D _composite;
        private Vector2[][] _localPaths;
        private Vector3[][] _worldPaths;
        private uint _shapeHash;
        private bool _hasCache;
        private int _requiredCapacity = 6;

        public int RequiredPointCapacity
        {
            get { RefreshPaths(); return _requiredCapacity; }
        }

        private void RefreshPaths()
        {
            if (_composite == null) TryGetComponent(out _composite);
            if (_box == null) TryGetComponent(out _box);
            if (_composite != null)
            {
                uint hash = _composite.GetShapeHash();
                if (!_hasCache || _localPaths == null || hash != _shapeHash || _localPaths.Length != _composite.pathCount)
                {
                    _localPaths = new Vector2[_composite.pathCount][];
                    _worldPaths = new Vector3[_composite.pathCount][];
                    _requiredCapacity = 6;
                    for (int i = 0; i < _localPaths.Length; i++)
                    {
                        var points = new Vector2[_composite.GetPathPointCount(i)];
                        _composite.GetPath(i, points);
                        // 某些闭合路径以重复首点结尾，移除零长度收尾边。
                        if (points.Length > 2 && (points[0] - points[points.Length - 1]).sqrMagnitude < 0.00000001f)
                            System.Array.Resize(ref points, points.Length - 1);
                        _localPaths[i] = points;
                        _worldPaths[i] = new Vector3[points.Length];
                        _requiredCapacity = Mathf.Max(_requiredCapacity, points.Length + 2);
                    }
                    _shapeHash = hash;
                    _hasCache = true;
                }
                for (int path = 0; path < _localPaths.Length; path++)
                    for (int i = 0; i < _localPaths[path].Length; i++)
                        _worldPaths[path][i] = transform.TransformPoint(_localPaths[path][i] + _composite.offset);
            }
            else if (_box != null)
            {
                if (!_hasCache)
                {
                    _worldPaths = new[] { new Vector3[4] };
                    _hasCache = true;
                }
                Vector2 half = _box.size * 0.5f;
                Vector2 offset = _box.offset;
                _worldPaths[0][0] = transform.TransformPoint(offset + new Vector2(-half.x, -half.y));
                _worldPaths[0][1] = transform.TransformPoint(offset + new Vector2(half.x, -half.y));
                _worldPaths[0][2] = transform.TransformPoint(offset + new Vector2(half.x, half.y));
                _worldPaths[0][3] = transform.TransformPoint(offset + new Vector2(-half.x, half.y));
            }
        }

        /// <summary>选择离接触点最近的一条闭合边界，沿周长截取，保留所有拐角。</summary>
        public int WriteContactSpan(Vector2 contact, float halfLength, Vector3[] output)
        {
            RefreshPaths();
            if (output == null || output.Length < _requiredCapacity)
                throw new System.ArgumentException("轮廓输出缓冲区不足，请先读取 RequiredPointCapacity。");
            if (_worldPaths == null) return 0;
            float nearest = float.PositiveInfinity;
            float contactDistance = 0f;
            Vector3[] selected = null;
            float perimeter = 0f;
            foreach (Vector3[] path in _worldPaths)
            {
                if (path.Length < 3) continue;
                float distanceAlong = 0f;
                bool selectedThisPath = false;
                for (int i = 0; i < path.Length; i++)
                {
                    Vector2 start = path[i];
                    Vector2 edge = path[(i + 1) % path.Length] - path[i];
                    float length = edge.magnitude;
                    float t = edge.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(contact - start, edge) / edge.sqrMagnitude) : 0f;
                    float distance = (start + edge * t - contact).sqrMagnitude;
                    if (distance < nearest)
                    {
                        nearest = distance;
                        selected = path;
                        selectedThisPath = true;
                        contactDistance = distanceAlong + length * t;
                    }
                    distanceAlong += length;
                }
                if (selectedThisPath) perimeter = distanceAlong;
            }
            if (selected == null || perimeter < 0.001f) return 0;
            float span = Mathf.Clamp(halfLength * 2f, 0f, perimeter * 0.95f);
            float position = Mathf.Repeat(contactDistance - span * 0.5f, perimeter);
            int edgeIndex = 0;
            while (edgeIndex < selected.Length - 1 && position >= EdgeLength(selected, edgeIndex))
                position -= EdgeLength(selected, edgeIndex++);
            int count = 0;
            output[count++] = PointOnEdge(selected, edgeIndex, position);
            float remaining = span;
            for (int step = 0; step <= selected.Length && count < output.Length; step++)
            {
                float available = EdgeLength(selected, edgeIndex) - position;
                if (remaining <= available)
                {
                    output[count++] = PointOnEdge(selected, edgeIndex, position + remaining);
                    break;
                }
                output[count++] = selected[(edgeIndex + 1) % selected.Length];
                remaining -= available;
                edgeIndex = (edgeIndex + 1) % selected.Length;
                position = 0f;
            }
            return count;
        }

        private static float EdgeLength(Vector3[] path, int index) => Vector3.Distance(path[index], path[(index + 1) % path.Length]);

        private static Vector3 PointOnEdge(Vector3[] path, int index, float distance)
        {
            float length = EdgeLength(path, index);
            return Vector3.Lerp(path[index], path[(index + 1) % path.Length], length > 0f ? distance / length : 0f);
        }
    }
}
