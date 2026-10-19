using Perception.Ending;
using Perception.Senses;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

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
        [SerializeField] private string _fracture = "DEATH_FRACTURE_SHORT";
        [SerializeField] private string _trueEnding = "NEW_END_VOCAL";
        [SerializeField] private string _partialEnding = "NEW_END_PARTIAL";
        [SerializeField] private string _noneEnding = "NEW_END_SILENCE";
        [SerializeField, Tooltip("坏结局整个文字演出首句开始播放一次（含保留感官片段），连续进入 CG；不循环，不在最后选择或无害行走提前播放。")]
        private string _badEndingCgMusic = "BAD_END_CG";
        private Object _badEndingMusicOwner;
        private bool _badEndingMusicOwned;
        private EndingBattle.Phase _previous = (EndingBattle.Phase)(-1);
        private string _selected;
        private bool _lastHear, _deathHear;
        private bool _arrivalResumeChecked;
        // 只保存星野入口的一次性值，不跨场景保留播放器、玩家或其它场景对象。
        private sealed class StarNightArrivalResume
        {
            public string Cue, ScenePath;
            public int SamplePosition, SampleRate;
            public double CapturedDspTime;
        }
        private static StarNightArrivalResume _pendingStarNightArrival;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStarNightArrival() => ClearStarNightArrivalMusic();

        /// <summary>工厂黑场结束时交接正在播放的星野曲；只用于既有 EndingScene 入口。</summary>
        public static bool CaptureStarNightArrivalMusic(MusicManager music, string cueId, string scenePath)
        {
            ClearStarNightArrivalMusic();
            if (scenePath != "Assets/Scenes/EndingScene.unity" || cueId != "BGM06" || music == null ||
                !music.TryGetPlaybackSample(cueId, out int sample, out int rate)) return false;
            _pendingStarNightArrival = new StarNightArrivalResume
            {
                Cue = cueId, ScenePath = scenePath, SamplePosition = sample, SampleRate = rate,
                CapturedDspTime = AudioSettings.dspTime
            };
            SceneManager.sceneLoaded += OnStarNightSceneLoaded;
            return true;
        }

        public static void ClearStarNightArrivalMusic()
        {
            _pendingStarNightArrival = null;
            SceneManager.sceneLoaded -= OnStarNightSceneLoaded;
        }

        private static void OnStarNightSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && _pendingStarNightArrival != null &&
                scene.path != _pendingStarNightArrival.ScenePath) ClearStarNightArrivalMusic();
        }

        private void TryResumeStarNightArrivalMusic()
        {
            if (_arrivalResumeChecked) return;
            _arrivalResumeChecked = true;
            StarNightArrivalResume pending = _pendingStarNightArrival;
            ClearStarNightArrivalMusic();
            if (pending == null || gameObject.scene.path != pending.ScenePath || pending.Cue != _battleMusic) return;
            // 载入期间旧声部仍按原生命周期运行；目标接到当前时间，不倒退到黑场末尾。
            double elapsed = System.Math.Max(0d, AudioSettings.dspTime - pending.CapturedDspTime);
            long sample = pending.SamplePosition + (long)System.Math.Round(elapsed * pending.SampleRate);
            if (_music.ResumeAtSample(pending.Cue, sample, pending.SampleRate, .12f, true)) _selected = pending.Cue;
        }
        /// <summary>由坏结局正文与 CG 的同一表现 owner 申请一次，保留原音乐滑条并允许结局暂停中播放。</summary>
        public bool BeginBadEndingCgMusic(Object owner)
        {
            if (owner == null || !isActiveAndEnabled || _music == null || !_music.isActiveAndEnabled ||
                _music.Library == null || _battle == null || _battle.Result != EndingBattle.Outcome.Partial ||
                (_battle.CurrentPhase != EndingBattle.Phase.Cinematic && _battle.CurrentPhase != EndingBattle.Phase.Result)) return false;
            if (_badEndingMusicOwned)
            {
                if (_badEndingMusicOwner == null) ClearBadEndingCgMusic();
                // 同一演出重复申请也不从头重播；别的 owner 不能夺走正在播放的 CG。
                else return _badEndingMusicOwner == owner && IsBadEndingCgMusicPlaying(owner);
            }
            AudioCue cue = _music.Library.Resolve(_badEndingCgMusic);
            if (cue == null || cue.Clip == null || cue.Loop) return false;
            _music.Stop(0f);
            _music.MixGain = 1f;
            if (!_music.Play(_badEndingCgMusic, .35f, true)) return false;
            _badEndingMusicOwner = owner;
            _badEndingMusicOwned = true;
            _selected = null;
            return true;
        }

        /// <summary>只允许申请者释放，取消、提前返回和正常曲终共用同一清理入口。</summary>
        public void StopBadEndingCgMusic(Object owner)
        {
            if (!_badEndingMusicOwned || owner == null || _badEndingMusicOwner != owner) return;
            ClearBadEndingCgMusic();
        }

        public bool IsBadEndingCgMusicPlaying(Object owner) =>
            _badEndingMusicOwned && owner != null && _badEndingMusicOwner == owner &&
            _music != null && _music.isActiveAndEnabled && _music.CurrentCueId == _badEndingCgMusic;

        /// <summary>使用实际音乐播放位置驱动画面；静音或调低滑条不改变时间。</summary>
        public float BadEndingCgElapsed(Object owner)
        {
            if (!_badEndingMusicOwned || owner == null || _badEndingMusicOwner != owner || _music == null || _music.Library == null) return 0f;
            AudioCue cue = _music.Library.Resolve(_badEndingCgMusic);
            if (cue == null || cue.Clip == null) return 0f;
            float duration = Mathf.Max(0f, cue.EndSeconds - cue.StartSeconds);
            return IsBadEndingCgMusicPlaying(owner) ? Mathf.Clamp(duration - _music.CurrentSecondsRemaining, 0f, duration) : duration;
        }

        private void ClearBadEndingCgMusic()
        {
            _badEndingMusicOwner = null;
            _badEndingMusicOwned = false;
            _selected = null;
            // 仅停止本请求的曲目，避免迟到的取消清掉其他入口后来播放的音乐。
            if (_music != null && _music.CurrentCueId == _badEndingCgMusic)
            {
                _music.Stop(0f);
                _music.MixGain = 1f;
            }
        }

        private void LateUpdate()
        {
            if (_battle == null || _music == null || _sfx == null) return;
            var phase = _battle.CurrentPhase;
            if (phase == EndingBattle.Phase.Intro) TryResumeStarNightArrivalMusic();
            bool hearing = _battle.Senses != null && _battle.Senses.IsEnabled(SenseKind.Hearing);
            if (_badEndingMusicOwned)
            {
                if (_badEndingMusicOwner == null || _battle.Result != EndingBattle.Outcome.Partial ||
                    (phase != EndingBattle.Phase.Cinematic && phase != EndingBattle.Phase.Result)) ClearBadEndingCgMusic();
                else
                {
                    // 曲终后保留 owner 到 View 清理；这里不重新请求，不被阶段配乐覆盖。
                    _music.MixGain = 1f;
                    _previous = phase; _lastHear = hearing;
                    return;
                }
            }
            if (phase == EndingBattle.Phase.Death && phase != _previous)
            {
                _deathHear = _lastHear;
                _sfx.StopAll(); _music.Stop(0f); _selected = null;
                _sfx.PlayOneShot(_fracture, this, _deathHear, true);
            }
            if (phase == EndingBattle.Phase.Fighting && phase != _previous) _sfx.StopOwner(this);
            string cue = null; bool ignorePause = false;
            switch (phase)
            {
                case EndingBattle.Phase.Intro: cue = _battleMusic; ignorePause = true; break;
                case EndingBattle.Phase.Fighting: cue = hearing ? _battleMusic : null; break;
                case EndingBattle.Phase.Death:
                case EndingBattle.Phase.Choosing:
                case EndingBattle.Phase.Relinquishing:
                    // 碎裂只在进入 Death 时触发一次；选择界面不播放音乐。
                    break;
                case EndingBattle.Phase.Ascent: cue = _trueEnding; ignorePause = true; break;
                case EndingBattle.Phase.EmptyWalk:
                    // 四感官全失后的短暂行走还没有进入 CG，不能提前响起同一首坏结局曲。
                    break;
                case EndingBattle.Phase.Cinematic:
                case EndingBattle.Phase.Result:
                    cue = _battle.Result == EndingBattle.Outcome.True ? _trueEnding :
                        _battle.Result == EndingBattle.Outcome.Partial ? null : _noneEnding;
                    // Partial 正文起句后由 View owner 单次接管并延续到 CG；没有请求时不自行补播。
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
        private void OnDisable() { _arrivalResumeChecked = false; ClearBadEndingCgMusic(); if (_sfx != null) _sfx.StopOwner(this); if (_music != null) { _music.Stop(0f); _music.MixGain = 1f; } _selected = null; _previous = (EndingBattle.Phase)(-1); }
    }
}
