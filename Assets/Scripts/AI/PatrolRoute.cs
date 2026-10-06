using UnityEngine;

namespace Perception.AI
{
    /// <summary>只管理往返巡逻点及进度，不读取玩家、不直接驱动物理移动。</summary>
    [DisallowMultipleComponent]
    public sealed class PatrolRoute : MonoBehaviour
    {
        [Tooltip("按顺序往返：A→B→C→B→A。点位必须放在怪物移动对象之外。")]
        [SerializeField] private Transform[] _points = new Transform[0];
        [SerializeField, Min(0.01f)] private float _arrivalDistance = 0.1f;
        private int _index;
        private int _step = 1;
        public int TargetIndex => _index;
        public Transform CurrentTarget => _points != null && _index >= 0 && _index < _points.Length ? _points[_index] : null;

        public void ResetProgress() { _index = 0; _step = 1; }

        public bool TryGetOffset(Vector2 position, out Vector2 offset)
        {
            offset = Vector2.zero;
            if (!isActiveAndEnabled || _points == null || _points.Length == 0) return false;
            _index = Mathf.Clamp(_index, 0, _points.Length - 1);
            // 有限遍历跳过空引用和重复点，防止所有点重合时死循环。
            bool valid = false;
            for (int i = 0; i < _points.Length * 2; i++)
            {
                var point = CurrentTarget;
                if (point != null && !point.IsChildOf(transform))
                {
                    valid = true;
                    offset = (Vector2)point.position - position;
                    if (offset.sqrMagnitude > _arrivalDistance * _arrivalDistance) return true;
                }
                Advance();
            }
            offset = Vector2.zero;
            return valid;
        }

        private void Advance()
        {
            if (_points.Length <= 1) return;
            if (_index >= _points.Length - 1) _step = -1;
            else if (_index <= 0) _step = 1;
            _index += _step;
        }

        private void OnDrawGizmosSelected()
        {
            if (_points == null) return;
            Gizmos.color = new Color(1f, 0.72f, 0.2f);
            Transform previous = null;
            foreach (var point in _points)
            {
                if (point == null) continue;
                Gizmos.DrawWireSphere(point.position, _arrivalDistance);
                if (previous != null) Gizmos.DrawLine(previous.position, point.position);
                previous = point;
            }
        }
    }
}
