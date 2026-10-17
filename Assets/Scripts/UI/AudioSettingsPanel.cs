using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>复用场景 UGUI Slider；打开设置不自行争夺暂停，由标题或暂停菜单管理。</summary>
    public sealed class AudioSettingsPanel : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private Slider _music;
        [SerializeField] private Slider _effects;
        public bool IsOpen => _root != null && _root.activeSelf;
        public GameObject NavigationRoot => IsOpen ? _root : null;
        private void Awake() => Close();
        private void OnEnable()
        {
            _music.onValueChanged.AddListener(AudioPreferences.SetMusic);
            _effects.onValueChanged.AddListener(AudioPreferences.SetEffects);
        }
        private void OnDisable()
        {
            _music.onValueChanged.RemoveListener(AudioPreferences.SetMusic);
            _effects.onValueChanged.RemoveListener(AudioPreferences.SetEffects);
            Close();
        }
        public void Open()
        {
            _music.SetValueWithoutNotify(AudioPreferences.Music);
            _effects.SetValueWithoutNotify(AudioPreferences.Effects);
            _root.SetActive(true);
        }
        public void Close()
        {
            if (_root != null) _root.SetActive(false);
            AudioPreferences.Flush();
        }
    }
}
