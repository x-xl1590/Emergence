using Perception.Ending;
using Perception.Senses;
using Perception.World;
using UnityEngine;
namespace Perception.Starfield
{
    [RequireComponent(typeof(Rigidbody2D),typeof(CircleCollider2D))]
    public sealed class StarfieldFinalEnemy : MonoBehaviour
    {
        private EndingBattle _battle;private Rigidbody2D _body;private ActorMotor2D _playerMotor;private bool _angel;
        private int _walls;private float _grace;private Renderer _image;
        public bool Watching {get;private set;}
        public void Configure(EndingBattle battle,bool angel)
        {
            _battle=battle;_angel=angel;_body=GetComponent<Rigidbody2D>();_body.gravityScale=0;_body.freezeRotation=true;
            _body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;_playerMotor=battle.PlayerBody.GetComponent<ActorMotor2D>();
            _image=GetComponentInChildren<Renderer>(true);_walls=LayerMask.GetMask("VisionBlocker");_grace=Time.time+1.2f;
        }
        private void LateUpdate(){if(_image!=null&&_battle!=null)_image.forceRenderingOff=!_battle.Senses.IsEnabled(SenseKind.Vision);}
        private void FixedUpdate()
        {
            if(_battle==null)return;
            if((_battle.Retained&SenseKind.Vision)==0){Destroy(gameObject);return;}
            _body.velocity=Vector2.zero;
            if(!_battle.CanTakeHits||Time.time<_grace)return;
            Vector2 delta=_battle.PlayerBody.position-_body.position;
            Watching=_angel&&_battle.Senses.IsEnabled(SenseKind.Vision)&&Vector2.Dot(_playerMotor.FacingDirection, -delta.normalized)>.5f&&Physics2D.Linecast(_body.position,_battle.PlayerBody.position,_walls).collider==null;
            if(Watching)return;
            Vector2 direction=delta.normalized;
            var hit=Physics2D.CircleCast(_body.position,.22f,direction,.6f,_walls);
            if(hit.collider!=null){var tangent=new Vector2(-direction.y,direction.x);if(Physics2D.CircleCast(_body.position,.22f,tangent,.6f,_walls).collider!=null)tangent=-tangent;direction=tangent;}
            _body.velocity=direction*(_angel?.75f:1.05f);
        }
        private void OnCollisionStay2D(Collision2D collision)
        {
            if(_battle==null||!_battle.CanTakeHits||Time.time<_grace||collision.rigidbody!=_battle.PlayerBody||_battle.Health.IsInvulnerable)return;
            _battle.Health.TryEndLife(_angel ? Health.DamageSource.StoneAngel : Health.DamageSource.Shadow);
        }
    }
}