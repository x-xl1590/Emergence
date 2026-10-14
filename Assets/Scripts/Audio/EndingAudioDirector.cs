using Perception.Ending;
using Perception.Senses;
using UnityEngine;
using UnityEngine.Video;

namespace Perception.Audio
{
    /// <summary>只读结局实际阶段/结果；结局界面暂停时仅演出声音允许继续。</summary>
    public sealed class EndingAudioDirector : MonoBehaviour
    {
        [SerializeField] private EndingBattle _battle;
        [SerializeField] private MusicManager _music;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private VideoPlayer _video;
        [SerializeField] private AudioSource _videoAudio;
        [SerializeField] private string _battleMusic = "BGM06";
        [SerializeField] private string _deathMusic = "NEW_DEATH_BGM";
        [SerializeField] private string _fracture = "DEATH_FRACTURE_SHORT";
        [SerializeField] private string _trueEnding = "NEW_END_VOCAL";
        [SerializeField] private string _partialEnding = "NEW_END_PARTIAL";
        [SerializeField] private string _noneEnding = "NEW_END_SILENCE";
        private EndingBattle.Phase _previous = (EndingBattle.Phase)(-1);
        private string _selected;
        private bool _lastHear, _deathHear;
        private float _deathBegan;
        private void LateUpdate()
        {
            if (_battle == null || _music == null || _sfx == null) return;
            var phase = _battle.CurrentPhase;
            bool hearing = _battle.Senses != null && _battle.Senses.IsEnabled(SenseKind.Hearing);
            if (phase == EndingBattle.Phase.Death && phase != _previous)
            {
                _deathHear = _lastHear; _deathBegan = Time.unscaledTime;
                _sfx.StopAll(); _music.Stop(0f); _selected = null;
                _sfx.PlayOneShot(_fracture, this, _deathHear, true);
            }
            if (phase == EndingBattle.Phase.Fighting && phase != _previous) _sfx.StopOwner(this);
            string cue = null; bool ignorePause = false;
            switch (phase)
            {
                case EndingBattle.Phase.Fighting: cue = hearing ? _battleMusic : null; break;
                case EndingBattle.Phase.Death:
                case EndingBattle.Phase.Choosing:
                case EndingBattle.Phase.Relinquishing:
                    if (_deathHear && Time.unscaledTime - _deathBegan >= 1.05f) cue = _deathMusic;
                    ignorePause = true; break;
                case EndingBattle.Phase.Ascent: cue = _trueEnding; ignorePause = true; break;
                case EndingBattle.Phase.EmptyWalk: cue = _noneEnding; ignorePause = true; break;
                case EndingBattle.Phase.Cinematic:
                case EndingBattle.Phase.Result:
                    cue = _battle.Result == EndingBattle.Outcome.True ? _trueEnding :
                        _battle.Result == EndingBattle.Outcome.Partial ? _partialEnding : _noneEnding;
                    ignorePause = true; break;
            }
            // 有声音的 CG 正在播放时让出音乐；无声 CG 不误压配乐。
            _music.MixGain = _video != null && _video.isPlaying && _videoAudio != null && !_videoAudio.mute && _video.audioTrackCount > 0 ? 0f : 1f;
            if (_selected != cue)
            {
                _selected = cue;
                if (string.IsNullOrEmpty(cue)) _music.Stop(.15f); else _music.Play(cue, .35f, ignorePause);
            }
            _previous = phase; _lastHear = hearing;
        }
        private void OnDisable() { if (_sfx != null) _sfx.StopOwner(this); if (_music != null) { _music.Stop(0f); _music.MixGain = 1f; } _selected = null; _previous = (EndingBattle.Phase)(-1); }
    }
}
