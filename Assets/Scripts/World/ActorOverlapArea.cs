using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>压力板与门共用的实体占用查询；不依赖容易因传送或禁用而丢失的离开回调。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ActorOverlapArea : MonoBehaviour
    {
        [Tooltip("检测范围。必须是 Trigger；接受玩家、怪物或 PushableBox 的非 Trigger 碰撞体。")]
        [SerializeField] private BoxCollider2D _area;
        private readonly List<Collider2D> _overlaps = new List<Collider2D>(8);
        private readonly Dictionary<Rigidbody2D, Component> _actors = new Dictionary<Rigidbody2D, Component>();

        private void Reset()
        {
            _area = GetComponent<BoxCollider2D>();
            _area.isTrigger = true;
        }

        public bool HasActor()
        {
            if (_area == null) _area = GetComponent<BoxCollider2D>();
            if (!isActiveAndEnabled || !_area.enabled || !_area.isTrigger) return false;
            var filter = new ContactFilter2D { useTriggers = false };
            _area.OverlapCollider(filter, _overlaps);
            if (_overlaps.Count == 0) _actors.Clear();
            foreach (var collider in _overlaps)
            {
                var body = collider.attachedRigidbody;
                if (body == null || !body.simulated) continue;
                if (!_actors.TryGetValue(body, out var actor))
                {
                    actor = body.GetComponent<ActorMotor2D>();
                    if (actor == null) actor = body.GetComponent<PushableBox>();
                    _actors.Add(body, actor);
                }
                // 停止移动或关闭 AI 不会使实体失去重量；只有物理体退出查询才释放。
                if (actor != null) return true;
            }
            return false;
        }

        private void OnDisable()
        {
            _overlaps.Clear();
            _actors.Clear();
        }
    }
}
