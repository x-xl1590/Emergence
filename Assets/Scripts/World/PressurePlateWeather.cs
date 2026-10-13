using UnityEngine;

namespace Perception.World
{
    /// <summary>读取原双板机关，切换雨、雪、花瓣发射组；不接管开门与蓄力。</summary>
    [DisallowMultipleComponent]
    public sealed class PressurePlateWeather : MonoBehaviour
    {
        [SerializeField] private DualPlateCharge _source;
        [Tooltip("三个发射组只能放发射器。已发射弹丸在场景中独立运行，换天气不会清除它们。")]
        [SerializeField] private GameObject _rain;
        [SerializeField] private GameObject _snow;
        [SerializeField] private GameObject _petals;
        private int _current = -1;
        public int CurrentWeather => _current;

        private void OnEnable() { _current = -1; Refresh(); }
        private void Update() => Refresh();
        private void Refresh()
        {
            int count = _source != null ? _source.PressedPlateCount : 0;
            if (_current == count) return;
            _current = count;
            if (_rain != null) _rain.SetActive(count == 0);
            if (_snow != null) _snow.SetActive(count == 1);
            if (_petals != null) _petals.SetActive(count == 2);
        }
    }
}
