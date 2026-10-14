using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>本局首次进入时只更新重生点，不执行传送。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class RespawnPointTrigger : MonoBehaviour
    {
        [Tooltip("拖入 Level Flow 上已有的 PlayerRespawn。")]
        [SerializeField] private PlayerRespawn _respawn;
        [Tooltip("玩家今后死亡时出现的位置，不能放在玩家对象下。")]
        [SerializeField] private Transform _destination;
        private BoxCollider2D _trigger;
        private bool _activated;
        public bool IsActivated => _activated;
        public void RestoreActivated() => _activated = true;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

        private void Awake()
        {
            _trigger = GetComponent<BoxCollider2D>();
            if (!_trigger.isTrigger)
            {
                Debug.LogError("RespawnPointTrigger 的 BoxCollider2D 必须勾选 Is Trigger。", this);
                enabled = false;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isActiveAndEnabled || _activated || _respawn == null || _destination == null ||
                other.isTrigger || other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent(out PlayerController player)) return;
            // 排除同一物理步中传送前残留的进入消息；只有成功设置后才消耗本次触发。
            if (!_trigger.enabled || !other.Distance(_trigger).isOverlapped) return;
            _respawn.TryActivateCheckpoint(player, _destination, () => _activated = true);
        }
    }
}
