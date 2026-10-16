using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>按实际位移发脚步；不修改移动，也不引入新的怪物听觉规则。</summary>
    [DefaultExecutionOrder(60)]
    public sealed class PlayerFootstepAudio : MonoBehaviour
    {
        [Serializable] public sealed class SurfaceBinding
        {
            public Transform Checkpoint;
            public string[] Cues;
        }
        [SerializeField] private Rigidbody2D _body;
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private Health _health;
        [SerializeField] private SenseController _senses;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private string[] _ordinary = { "PLAYER_FOOTSTEP_SOFT", "PLAYER_FOOTSTEP_SOFT_B", "PLAYER_FOOTSTEP_SOFT_C", "PLAYER_FOOTSTEP_SOFT_D" };
        [SerializeField] private string[] _stairs = { "FOOTSTEP_STAIRS_DOWN", "FOOTSTEP_STAIRS_DOWN_B", "FOOTSTEP_STAIRS_DOWN_C", "FOOTSTEP_STAIRS_DOWN_D" };
        [SerializeField] private SurfaceBinding[] _surfaces = new SurfaceBinding[0];
        [SerializeField, Min(.01f)] private float _stepDistance = .22f;
        [SerializeField, Min(.05f)] private float _minimumSeconds = .18f;
        private Vector2 _previous;
        private int _revision, _index;
        private float _distance, _next;
        private bool _sample, _useStairs;
        // 台阶位置由关卡对象在进入/离开时明确调用，不能把所有第三关地面都猜作台阶。
        public void BeginStairs() { _useStairs = true; _distance = 0f; }
        public void EndStairs() { _useStairs = false; _distance = 0f; }
        private void FixedUpdate()
        {
            if (_body == null || _sfx == null) return;
            int revision = _respawn != null ? _respawn.PositionRevision : 0;
            float moved = Vector2.Distance(_body.position, _previous);
            bool valid = _sample && revision == _revision && moved < Mathf.Max(1f, (_motor != null ? _motor.MoveSpeed : 3f) * Time.fixedDeltaTime * 4f);
            _previous = _body.position; _revision = revision; _sample = true;
            if (!valid) { _distance = 0f; _useStairs = false; return; }
            if (!_body.simulated || (_health != null && _health.IsDead) || (_motor != null && !_motor.isActiveAndEnabled) ||
                (_director != null && _director.IsOpening) || (_respawn != null && (_respawn.IsRespawning || _respawn.IsTransitioning)))
            { _distance = 0f; return; }
            if (moved < .0004f) { _distance = 0f; return; }
            _distance += moved;
            if (_distance < _stepDistance || Time.time < _next) return;
            _distance = 0f; _next = Time.time + _minimumSeconds;
            string[] cues = _useStairs ? _stairs : _ordinary;
            if (!_useStairs && _respawn != null)
                foreach (var surface in _surfaces)
                    if (surface.Checkpoint != null && surface.Checkpoint == _respawn.CurrentRespawnPoint) { cues = surface.Cues; break; }
            if (cues != null && cues.Length > 0)
                _sfx.PlayOneShot(cues[_index++ % cues.Length], this, _senses != null && _senses.IsEnabled(SenseKind.Hearing));
        }
        private void Update() { if (_sfx != null && (_senses == null || !_senses.IsEnabled(SenseKind.Hearing))) _sfx.StopOwner(this); }
        private void OnDisable() { _sample = false; _distance = 0f; _useStairs = false; if (_sfx != null) _sfx.StopOwner(this); }
    }
}
