using Perception.Player;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>星天气首次稳定出现后的中央光框引导，只读天气与机关，复用普通字幕。</summary>
    [DisallowMultipleComponent]
    public sealed class StarWeatherCenterHint : MonoBehaviour
    {
        [SerializeField] private PressurePlateWeather _weather;
        [SerializeField] private DualPlateCharge _charge;
        [SerializeField] private PlayerController _player;
        [SerializeField] private ScreenTextPresenter _presenter;
        [SerializeField, Min(0f)] private float _delaySeconds = .4f;
        [SerializeField, TextArea(2, 4)] private string _text = "星光亮了。\n走进中央光框，开启触觉。";
        private float _starsSeconds;
        private bool _shown;

        private void Update()
        {
            if (_shown) return;
            // 停用天气根仍可能保留旧 CurrentWeather，必须同时核对真实启用状态。
            if (_weather == null || !_weather.isActiveAndEnabled || _weather.CurrentWeather != 2 ||
                _charge == null || !_charge.IsActivated)
            {
                _starsSeconds = 0f;
                return;
            }
            if (_charge.IsCompleted || _charge.IsCharging) { _shown = true; return; }
            if (Time.timeScale <= 0f || _player == null || !_player.CanReceiveMovementInput || _presenter == null) return;
            _starsSeconds += Time.deltaTime;
            // 等现有字幕完全结束再申请，避免提示排队后被死亡字幕清掉而提前消费。
            if (_starsSeconds < Mathf.Max(0f, _delaySeconds) || _presenter.HasPendingMessages) return;
            if (_presenter.Show(_text)) _shown = true;
        }

        private void OnDisable() => _starsSeconds = 0f;
    }
}
