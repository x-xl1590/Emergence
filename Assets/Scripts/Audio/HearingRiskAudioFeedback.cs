using Perception.Player;
using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>听觉危险的表现观察者；关闭听觉不清除风险提示的本次暴露记录。</summary>
    [DisallowMultipleComponent]
    public sealed class HearingRiskAudioFeedback : MonoBehaviour
    {
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private HearingNoiseLoad _load;
        [SerializeField] private Health _health;
        [SerializeField] private string _warningCue = "HEARING_DANGER_WARNING";
        [Tooltip("真实负荷自然恢复到零时的弱提示；留空即可关闭。重生清零不会播放。")]
        [SerializeField] private string _recoveryCue = "HEARING_RECOVERY";
        private bool _criticalWarned;
        private bool _hadLoad;

        private void OnEnable()
        {
            ResetEpisode();
            if (_health != null) _health.Revived += ResetEpisode;
        }

        private void LateUpdate()
        {
            if (_sfx == null || _director == null || _load == null || Time.timeScale <= 0f ||
                (_health != null && _health.IsDead) || !_director.CanPlayUi) return;
            if (!_director.CanHear) _sfx.StopOwner(this);
            bool exposed = _load.IsExposed;
            if (_load.Load > 0f) _hadLoad = true;
            if (exposed && _load.IsCritical && !_criticalWarned)
            {
                _criticalWarned = true;
                // 区域本身已有危险声纹；这里仅追加真实临界预警，快速开关不重新发出。
                Play(_warningCue);
            }
            if (exposed || _load.Load > 0f) return;
            if (_hadLoad) Play(_recoveryCue);
            ResetEpisode();
        }

        private void Play(string cue)
        {
            if (!string.IsNullOrEmpty(cue)) _sfx.PlayOneShot(cue, this, _director.CanHear);
        }

        private void ResetEpisode()
        {
            _criticalWarned = false;
            _hadLoad = false;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Revived -= ResetEpisode;
            if (_sfx != null) _sfx.StopOwner(this);
        }
    }
}
