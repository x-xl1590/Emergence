using Perception.World;
using Perception.Player;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>第五关真实天气切换的提示；只在该关活动且可以听见时播放。</summary>
    public sealed class WeatherAudioFeedback : MonoBehaviour
    {
        [SerializeField] private PressurePlateWeather _weather;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private Transform _checkpoint;
        [Tooltip("同一房间内不属于主检查点子层级的额外检查点；只匹配明确引用及其子节点。")]
        [SerializeField] private Transform[] _additionalCheckpoints = new Transform[0];
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private string _rain = "RAIN_VEIL_LOOP";
        [Tooltip("只压低本天气雨声的最终音量，保留手机校准、音效滑条和原素材。 ")]
        [SerializeField, Range(0f, 1f)] private float _rainGain = 1f;
        [SerializeField] private string _snow = "SNOW_AIR_LOOP";
        [SerializeField] private string _snowShift = "WEATHER_SHIFT_SNOW";
        [SerializeField] private string _starShift = "STAR_DRUM_HIT";
        private int _last = -1;
        private void LateUpdate()
        {
            if (_sfx == null || _weather == null) return;
            bool present = _respawn != null && !_respawn.IsTransitioning && MatchesCheckpoint(_respawn.CurrentRespawnPoint);
            if (!present) { _last = -1; _sfx.StopOwner(this); return; }
            int weather = _weather.CurrentWeather;
            bool hear = _director != null && _director.CanHear && _director.CanPlayUi;
            if (weather != _last)
            {
                _sfx.StopOwner(this);
                if (_last >= 0 && weather != 0) _sfx.PlayOneShot(weather == 1 ? _snowShift : _starShift, this, hear);
                _last = weather;
            }
            if (!hear) { _sfx.StopOwner(this); return; }
            if (weather == 0 && _sfx.PlayLoop(_rain, this, true))
                _sfx.SetLoopGain(_rain, this, _rainGain);
            if (weather == 1) _sfx.PlayLoop(_snow, this, true);
        }
        private bool MatchesCheckpoint(Transform checkpoint)
        {
            if (checkpoint == null) return false;
            if (_checkpoint != null && (checkpoint == _checkpoint || checkpoint.IsChildOf(_checkpoint))) return true;
            if (_additionalCheckpoints == null) return false;
            foreach (Transform anchor in _additionalCheckpoints)
                if (anchor != null && (checkpoint == anchor || checkpoint.IsChildOf(anchor))) return true;
            return false;
        }

        private void OnDisable() { if (_sfx != null) _sfx.StopOwner(this); _last = -1; }
    }
}
