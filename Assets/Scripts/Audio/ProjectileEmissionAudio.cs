using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>真实发射成功后才响，按距离和整组冷却限流，不对每颗天气弹丸叠一声。</summary>
    public sealed class ProjectileEmissionAudio : MonoBehaviour
    {
        [SerializeField] private AmbientProjectileEmitter[] _emitters = new AmbientProjectileEmitter[0];
        [SerializeField] private Transform _listener;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private string _cue = "BULLET_EMIT";
        [SerializeField, Min(.1f)] private float _range = 4f;
        [SerializeField, Min(.1f)] private float _interval = .8f;
        private float _next;
        private void OnEnable() { foreach (var emitter in _emitters) if (emitter != null) emitter.Emitted += Emitted; }
        private void Emitted(AmbientProjectile projectile)
        {
            if (projectile == null || _sfx == null || _listener == null || _director == null ||
                !_director.CanHear || !_director.CanPlayUi || Time.time < _next ||
                Vector2.Distance(projectile.transform.position, _listener.position) > _range) return;
            _next = Time.time + _interval; _sfx.PlayOneShot(_cue, this, true);
        }
        private void Update() { if (_sfx != null && _director != null && !_director.CanHear) _sfx.StopOwner(this); }
        private void OnDisable() { foreach (var emitter in _emitters) if (emitter != null) emitter.Emitted -= Emitted; if (_sfx != null) _sfx.StopOwner(this); }
    }
}
