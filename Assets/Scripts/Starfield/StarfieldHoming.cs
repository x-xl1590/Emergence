using Perception.Ending;
using UnityEngine;
namespace Perception.Starfield
{
    [DefaultExecutionOrder(-20)]
    public sealed class StarfieldHoming : MonoBehaviour
    {
        private EndingBattle _battle; private EndingProjectile _shot; private float _speed,_tracking;
        public bool Triggered {get;private set;}
        public float TrackingSeconds => _tracking;
        public void Configure(EndingBattle battle,EndingProjectile shot,float speed) { _battle=battle;_shot=shot;_speed=speed; }
        private void FixedUpdate()
        {
            if(_battle==null||!_battle.CanTakeHits||Time.timeScale<=0f||_shot.IsHarmless)return;
            Vector2 delta=_battle.PlayerBody.position-(Vector2)transform.position;
            if(!Triggered&&delta.sqrMagnitude<=9f)Triggered=true;
            if(!Triggered||_tracking>=2f)return;
            _tracking+=Time.fixedDeltaTime;_shot.Steer(delta.normalized*_speed);
        }
    }
}