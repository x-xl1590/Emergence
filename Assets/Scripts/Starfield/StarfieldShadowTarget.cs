using Perception.AI;
using Perception.Player;
using Perception.Senses;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>视觉开启时发现玩家；闭眼后短暂追到最后位置。移动与接触伤害复用怪物原组件。</summary>
    public sealed class StarfieldShadowTarget : MonoBehaviour, IChaseTarget
    {
        public PlayerController Player;
        public VisionSensor Observer;
        public float Range = 4.5f;
        public float MemorySeconds = 2f;
        private Vector2 _last;
        private float _until;
        private bool _remembered, _arrived;
        public bool TryGetTarget(out Vector2 position)
        {
            if (Player != null && Player.isActiveAndEnabled && Observer.CanSee(transform) &&
                Vector2.Distance(Player.transform.position, transform.position) <= Range)
            { _last = Player.transform.position; _remembered=true; _arrived=false; }
            position = _last;
            if(_remembered&&!_arrived&&Vector2.Distance(transform.position,_last)<.25f){_arrived=true;_until=Time.time+MemorySeconds;}
            return _remembered&&(!_arrived||Time.time<_until)&&Player!=null&&!Player.GetComponent<Perception.World.Health>().IsDead;
        }
                private Perception.World.Health _health;
        private void ResetMemory() { _until=0f;_remembered=false;_arrived=false; }
        private void OnEnable()
        {
            _health=Player != null ? Player.GetComponent<Perception.World.Health>() : null;
            if(_health != null) _health.Died+=ResetMemory;
        }
        private void OnDisable()
        {
            if(_health != null) _health.Died-=ResetMemory;
            ResetMemory();
        }
    }
}
