using System.Collections.Generic;
using Perception.Player;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>玩家进入区域播放提示；多个玩家碰撞体只算一次进入。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ScreenTextTrigger : MonoBehaviour
    {
        [SerializeField] private ScreenTextCue _cue;
        [SerializeField] private bool _once = true;
        private readonly HashSet<Collider2D> _occupants = new HashSet<Collider2D>();
        private BoxCollider2D _area;
        private bool _played;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
        private void Awake()
        {
            _area = GetComponent<BoxCollider2D>();
            if (_area.isTrigger) return;
            Debug.LogError("ScreenTextTrigger 的 BoxCollider2D 必须勾选 Is Trigger。", this);
            enabled = false;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isActiveAndEnabled || (_once && _played) || _cue == null || other.isTrigger ||
                other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out PlayerController player) ||
                !player.isActiveAndEnabled || !_area.enabled || !other.Distance(_area).isOverlapped) return;
            // 清理重生/传送/禁用碰撞体时可能缺失的 Exit 消息。
            _occupants.RemoveWhere(c => c == null || !c.isActiveAndEnabled || !c.Distance(_area).isOverlapped);
            bool first = _occupants.Count == 0;
            _occupants.Add(other);
            if (first && _cue.TryPlay()) _played = true;
        }

        private void OnTriggerExit2D(Collider2D other) => _occupants.Remove(other);
        private void OnDisable() => _occupants.Clear();
    }
}
