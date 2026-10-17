using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>可重复使用的关卡出口；目标起点同时是传送落点和新的重生点。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class LevelEnd : MonoBehaviour
    {
        [Tooltip("引用 Level Flow 上现有的 PlayerRespawn，不创建第二套玩家或重生流程。")]
        [SerializeField] private PlayerRespawn _respawn;
        [Tooltip("目标关卡的开始点。可直接拖入 Player Respawn Point 或其副本；过关后它也成为重生点。")]
        [SerializeField] private Transform _destination;
        private BoxCollider2D _trigger;
        public Collider2D Trigger => _trigger != null ? _trigger : (_trigger = GetComponent<BoxCollider2D>());

        private void Reset()
        {
            _trigger = GetComponent<BoxCollider2D>();
            _trigger.isTrigger = true;
        }
        private void Awake()
        {
            _trigger = GetComponent<BoxCollider2D>();
            if (!_trigger.isTrigger)
            {
                Debug.LogError("Level End 的 BoxCollider2D 必须勾选 Is Trigger。", this);
                enabled = false;
            }
        }
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isActiveAndEnabled || _respawn == null || _destination == null || other.isTrigger ||
                other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out PlayerController player)) return;
            // 已经传送后到达的旧回调不再有效；只接受此刻真实重叠的玩家。
            if (!Trigger.enabled || !other.Distance(Trigger).isOverlapped) return;
            _respawn.TryTransfer(player, _destination, this);
        }
        private void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider2D>();
            if (box == null) return;
            Gizmos.color = new Color(0.45f, 0.9f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.offset, box.size);
            Gizmos.matrix = Matrix4x4.identity;
            if (_destination == null) return;
            Gizmos.DrawLine(transform.TransformPoint(box.offset), _destination.position);
            Gizmos.DrawWireSphere(_destination.position, 0.25f);
        }
    }
}
