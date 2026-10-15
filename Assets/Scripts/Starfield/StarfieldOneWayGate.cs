using Perception.Player;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>从支路进入中庭后永久开门；仅改变本场景的门，不依赖存档。</summary>
    public sealed class StarfieldOneWayGate : MonoBehaviour
    {
        public PlayerController Player;
        public Collider2D Barrier;
        public SpriteRenderer Image;
        public Vector2 AllowedDirection = Vector2.right;
        public bool IsOpen { get; private set; }
        [SerializeField] private StarfieldIceChallenge _requiredChallenge;
        private void FixedUpdate()
        {
            if (IsOpen || !Player.isActiveAndEnabled || (_requiredChallenge != null && !_requiredChallenge.Completed)) return;
            Vector2 delta = (Vector2)Player.transform.position - (Vector2)transform.position;
            float along = Vector2.Dot(delta, AllowedDirection.normalized);
            float across = Mathf.Abs(Vector2.Dot(delta, new Vector2(-AllowedDirection.y, AllowedDirection.x).normalized));
            if (_requiredChallenge != null || (along < 0f && along > -1.3f && across < 1.3f))
            {
                IsOpen = true; Barrier.enabled = false;
                if (Image != null) Image.color = new Color(.55f,.83f,.85f,.15f);
            }
        }
    }
}
