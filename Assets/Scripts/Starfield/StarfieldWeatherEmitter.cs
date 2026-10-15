using Perception.Player;
using Perception.World;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>天气节拍与一轮教学预览；碰撞沿用环境弹丸，绝不改变全局触觉规则。</summary>
    public sealed class StarfieldWeatherEmitter : MonoBehaviour
    {
        public AmbientProjectile Prefab;
        public WorldVisualGroup World;
        public PlayerController Player;
        public Sprite Sprite;
        public float Interval = 2f;
        public float Speed = 1.6f;
        public bool Harmless;
        public Vector2 Direction = Vector2.down;
        public float Width = 2.5f;
        public Color Tint = Color.white;
        [SerializeField, Min(1)] private int _count = 5;
        [SerializeField, Min(.2f)] private float _lifetime = 6f;
        private float _next;
        public float Beat => Mathf.Clamp01(1f - (_next - Time.time) / Mathf.Max(.1f, Interval));
        public int EmittedCount { get; private set; }
        private void Update()
        {
            if (Time.deltaTime <= 0f || Time.time < _next || Vector2.Distance(Player.transform.position, transform.position) > 12f) return;
            Emit();
        }
        public void Emit()
        {
            _next = Time.time + Interval;
            for (int i=0; i<_count; i++)
            {
                Vector2 side = new Vector2(-Direction.y, Direction.x);
                Vector3 position = transform.position + (Vector3)(side * ((_count==1 ? .5f : i/(float)(_count-1))-.5f)*Width);
                var shot = Instantiate(Prefab, position, Quaternion.identity);
                EmittedCount++;
                if (Harmless)
                {
                    shot.enabled = false;
                    shot.GetComponent<AmbientProjectileVisual>().Begin(World, Sprite, Tint, 1.5f, 25f);
                    var drift = shot.gameObject.AddComponent<StarfieldPetal>();
                    drift.Velocity = Direction.normalized * Speed;
                    Destroy(shot.gameObject, _lifetime);
                }
                else shot.Launch(Direction.normalized*Speed, _lifetime, World, Sprite, Tint, 1.5f, 0f);
            }
        }
    }
}
