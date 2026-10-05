using System;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class WallContactProbe : MonoBehaviour
    {
        public event Action<WallOutline, Vector2> Contact;
        private void OnCollisionEnter2D(Collision2D collision) => Report(collision);
        private void OnCollisionStay2D(Collision2D collision) => Report(collision);

        private void Report(Collision2D collision)
        {
            if (!isActiveAndEnabled) return;
            if (!collision.collider.TryGetComponent(out WallOutline wall) || collision.contactCount == 0) return;
            Vector2 point = collision.GetContact(0).point;
            Contact?.Invoke(wall, point);
        }
    }
}
