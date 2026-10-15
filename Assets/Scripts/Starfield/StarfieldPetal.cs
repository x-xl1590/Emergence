using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>无伤花瓣只作漂移，不参加伤害与碰撞。</summary>
    public sealed class StarfieldPetal : MonoBehaviour
    {
        public Vector2 Velocity;
        private void Update() => transform.position += (Vector3)(Velocity * Time.deltaTime);
    }
}
