using System.Collections.Generic;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>只管理玩家与箱子的碰撞对，不改墙、门、怪物或全局碰撞矩阵。</summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SenseController))]
    public sealed class TouchInteractor : MonoBehaviour
    {
        [Tooltip("在箱内开启触觉时的推开速度（力度），世界单位/秒；0 表示禁用主动挤箱。")]
        [SerializeField, Min(0f)] private float _pushSpeed = 3f;
        [Tooltip("每次开启触觉主动推开的最大距离；受障碍阻挡时会提前停止，不保证完全脱离。")]
        [SerializeField, Min(0f)] private float _pushDistance = 0.65f;
        private SenseController _senses;
        private ActorMotor2D _motor;
        private Collider2D[] _playerColliders;
        private readonly HashSet<Collider2D> _deferred = new HashSet<Collider2D>();

        private void Awake()
        {
            _senses = GetComponent<SenseController>();
            _motor = GetComponent<ActorMotor2D>();
            _playerColliders = GetComponentsInChildren<Collider2D>(true);
        }
        private void OnEnable()
        {
            _senses.Changed += OnChanged;
            PushableBox.RegistryChanged += Refresh;
            Refresh();
        }
        private void OnDisable()
        {
            _senses.Changed -= OnChanged;
            PushableBox.RegistryChanged -= Refresh;
            ApplyAll(false);
            _deferred.Clear();
        }
        private void OnChanged(SenseChange change)
        {
            if (change.Kind != SenseKind.Touch) return;
            Refresh();
            if (change.IsEnabled) PushOverlappingBoxes();
        }

        private void PushOverlappingBoxes()
        {
            if (!isActiveAndEnabled || _pushSpeed <= 0f || _pushDistance <= 0f) return;
            Vector2 direction = _motor != null ? _motor.FacingDirection : Vector2.up;
            foreach (var box in PushableBox.Active)
            {
                if (box == null || box.gameObject.scene != gameObject.scene || box.Colliders == null) continue;
                bool overlapping = false;
                foreach (var collider in box.Colliders)
                {
                    if (!Usable(collider)) continue;
                    foreach (var player in _playerColliders)
                        if (Usable(player) && player.Distance(collider).isOverlapped) overlapping = true;
                }
                if (overlapping) box.TryPushAwayFromObstacles(direction, _pushSpeed, _pushDistance);
            }
        }
        private void FixedUpdate() => Refresh();

        public void Refresh()
        {
            if (!isActiveAndEnabled || _playerColliders == null) return;
            bool tangible = _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Touch);
            for (int i = 0; i < PushableBox.Active.Count; i++)
            {
                var box = PushableBox.Active[i];
                if (box == null || box.Colliders == null) continue;
                foreach (var collider in box.Colliders)
                {
                    if (!Usable(collider)) continue;
                    bool overlapping = false;
                    foreach (var player in _playerColliders)
                        if (Usable(player) && player.Distance(collider).isOverlapped) overlapping = true;
                    if (!tangible) _deferred.Add(collider);
                    // 只对曾被忽略的碰撞延迟恢复，正常推箱接触不会被错误改成穿透。
                    if (tangible && !overlapping) _deferred.Remove(collider);
                    foreach (var player in _playerColliders)
                        SetIgnored(player, collider, !tangible || _deferred.Contains(collider));
                }
            }
            _deferred.RemoveWhere(item => item == null);
        }
        private void ApplyAll(bool ignored)
        {
            foreach (var box in PushableBox.Active)
                if (box != null && box.Colliders != null)
                    foreach (var collider in box.Colliders)
                        foreach (var player in _playerColliders) SetIgnored(player, collider, ignored);
        }
        private static bool Usable(Collider2D item) => item != null && item.enabled && !item.isTrigger && item.gameObject.activeInHierarchy &&
            (item.attachedRigidbody == null || item.attachedRigidbody.simulated);
        private static void SetIgnored(Collider2D a, Collider2D b, bool ignored)
        {
            if (Usable(a) && Usable(b) && Physics2D.GetIgnoreCollision(a, b) != ignored) Physics2D.IgnoreCollision(a, b, ignored);
        }
    }
}
