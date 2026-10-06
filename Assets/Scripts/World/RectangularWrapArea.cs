using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>玩家从矩形内部跨出边界时出现在对边；不接管地图、敌人或重生点。</summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class RectangularWrapArea : MonoBehaviour
    {
        [SerializeField] private PlayerController _player;
        [SerializeField] private PlayerRespawn _relocation;
        private BoxCollider2D _box;
        private Rigidbody2D _body;
        private bool _wasInside;
        private int _positionRevision;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
        private void Awake()
        {
            _box = GetComponent<BoxCollider2D>();
            if (_player != null) _body = _player.GetComponent<Rigidbody2D>();
            if (_player == null || _body == null || _relocation == null || !_box.isTrigger)
            {
                Debug.LogError("RectangularWrapArea 需要 Player、Level Flow 上的 PlayerRespawn，且 BoxCollider2D 必须为 Trigger。", this);
                enabled = false;
            }
        }
        private void OnEnable()
        {
            _wasInside = false;
            _positionRevision = _relocation != null ? _relocation.PositionRevision : 0;
        }
        private void FixedUpdate()
        {
            if (_body == null || _box == null || !_box.enabled || !_player.isActiveAndEnabled || !_body.simulated)
            { _wasInside = false; return; }
            Vector2 point = transform.InverseTransformPoint(_body.position);
            Vector2 size = _box.size;
            if (size.x <= 0.001f || size.y <= 0.001f) { _wasInside = false; return; }
            Vector2 min = _box.offset - size * 0.5f;
            Vector2 max = min + size;
            bool inside = point.x >= min.x && point.x < max.x && point.y >= min.y && point.y < max.y;
            // 普通过关/返回与重生是显式位移，不能被当成走出了旧区域而拉回。
            if (_positionRevision != _relocation.PositionRevision)
            {
                _positionRevision = _relocation.PositionRevision;
                _wasInside = inside;
                return;
            }
            if (!_wasInside || inside) { _wasInside = inside; return; }

            // 同一物理步跨过两条边时一次计算两轴；保留越界余量，连续行走不会损失距离。
            Vector2 wrapped = min + new Vector2(Mathf.Repeat(point.x - min.x, size.x), Mathf.Repeat(point.y - min.y, size.y));
            Vector2 destination = transform.TransformPoint(wrapped);
            if (_relocation.TryRelocate(_player, destination))
            {
                _positionRevision = _relocation.PositionRevision;
                _wasInside = true;
            }
        }
        private void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider2D>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.1f);
            Gizmos.DrawCube(box.offset, box.size);
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 1f);
            Gizmos.DrawWireCube(box.offset, box.size);
        }
    }
}
