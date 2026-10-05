using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>被物理解算推动的实体箱子；不保存玩家的感官状态，也不主动驱动速度。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class PushableBox : MonoBehaviour
    {
        private static readonly List<PushableBox> Boxes = new List<PushableBox>();
        public static IReadOnlyList<PushableBox> Active => Boxes;
        public static event Action RegistryChanged;
        public Collider2D[] Colliders { get; private set; }
        [SerializeField] private WorldVisualGroup _worldVisuals;
        private Renderer[] _renderers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { Boxes.Clear(); RegistryChanged = null; }

        private void Reset()
        {
            var body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.mass = 2f;
            body.drag = 8f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void Awake()
        {
            var body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            Colliders = GetComponentsInChildren<Collider2D>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (_worldVisuals == null) _worldVisuals = GetComponentInParent<WorldVisualGroup>();
        }
        private void OnEnable()
        {
            Boxes.Add(this);
            foreach (var item in _renderers)
                if (_worldVisuals != null) _worldVisuals.Register(item);
                else item.forceRenderingOff = true;
            RegistryChanged?.Invoke();
        }
        private void OnDisable()
        {
            Boxes.Remove(this);
            if (_worldVisuals != null) foreach (var item in _renderers) _worldVisuals.Unregister(item);
            RegistryChanged?.Invoke();
        }
    }
}
