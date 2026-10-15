using Perception.Player;
using Perception.Ending;
using Perception.Senses;
using UnityEngine;
namespace Perception.Starfield
{
    public sealed class StarfieldMechanismVisual : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _image;
        [SerializeField] private Sprite _off,_on;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private Transform _destination;
        [SerializeField] private StarfieldWeatherEmitter _emitter;
        [SerializeField] private EndingBattle _ending;
        [SerializeField] private Renderer[] _world;
        private Color _tint;
        private void Awake(){if(_image!=null)_tint=_image.color;}
        private void LateUpdate()
        {
            if(_respawn!=null&&_image!=null)_image.sprite=_respawn.CurrentRespawnPoint==_destination?_on:_off;
            if(_emitter!=null&&_image!=null)_image.color=Color.Lerp(_tint,Color.white,_emitter.Beat*.5f);
            if(_ending!=null){bool visible=_ending.Senses!=null&&_ending.Senses.IsEnabled(SenseKind.Vision);foreach(var r in _world)if(r!=null)r.forceRenderingOff=!visible;if(_image!=null){bool complete=_ending.CurrentPhase==EndingBattle.Phase.Result;_image.color=complete?Color.white:new Color(.35f,.4f,.5f);if(_on!=null&&_off!=null)_image.sprite=complete?_on:_off;}}
        }
    }
}