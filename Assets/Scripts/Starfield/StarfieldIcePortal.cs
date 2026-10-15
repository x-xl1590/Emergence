using Perception.Player;
using Perception.World;
using UnityEngine;

namespace Perception.Starfield
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class StarfieldIcePortal : MonoBehaviour
    {
        [SerializeField] private StarfieldIceChallenge _challenge;
        [SerializeField] private Transform _cancelPoint;
        [SerializeField] private Transform _returnPoint;
        [SerializeField] private PlayerRespawn _respawn;
        private float _nextEntry;
        private WorldVisualGroup _world;
        private Renderer[] _images;

        private void Awake()
        {
            _world = GetComponentInParent<WorldVisualGroup>();
            _images = GetComponentsInChildren<Renderer>();
            if (_world != null) foreach (var image in _images) _world.Register(image);
        }
        private void OnDestroy()
        {
            if (_world != null && _images != null) foreach (var image in _images) _world.Unregister(image);
        }

        private void OnTriggerEnter2D(Collider2D other) => Enter(other);
        private void OnTriggerStay2D(Collider2D other) => Enter(other);
        private void Enter(Collider2D other)
        {
            if (Time.unscaledTime < _nextEntry || Time.timeScale <= 0f || other.attachedRigidbody == null) return;
            var player = other.attachedRigidbody.GetComponent<PlayerController>();
            if (player == null || !player.isActiveAndEnabled) return;
            if (_returnPoint != null)
            {
                if (_challenge.Completed && _respawn.TryRelocate(player, _returnPoint.position)) _nextEntry = Time.unscaledTime + 1;
                return;
            }
            if (_challenge.Enter(player, _cancelPoint.position)) _nextEntry = Time.unscaledTime + 1;
        }
    }
}
