using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    public sealed class SensePickup : MonoBehaviour
    {
        [SerializeField] private SenseKind _sense = SenseKind.Vision;
        [SerializeField] private bool _enableOnPickup = true;
        private bool _collected;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_collected || other.attachedRigidbody == null) return;
            var actor = other.attachedRigidbody;
            if (!actor.TryGetComponent(out PlayerController player) || !player.isActiveAndEnabled ||
                !actor.TryGetComponent(out SenseController senses)) return;
            senses.Unlock(_sense);
            if (_enableOnPickup) senses.TrySetEnabled(_sense, true);
            _collected = true;
            gameObject.SetActive(false);
        }
    }
}
