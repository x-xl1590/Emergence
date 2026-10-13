using Perception.Senses;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Audio
{
    /// <summary>按钮动作的单条声音路径；感官按钮由真实状态事件反馈，不挂本组件。</summary>
    [RequireComponent(typeof(Button))]
    [DisallowMultipleComponent]
    public sealed class UiAudioFeedback : MonoBehaviour
    {
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private string _cueId = "UI_TAP_01";
        [Tooltip("只供独立标题菜单；玩法界面仍遵循听觉开关。")]
        [SerializeField] private bool _independentOfHearing;
        [SerializeField] private bool _ignoreListenerPause = true;
        private Button _button;
        private void OnEnable()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(Play);
        }
        private void OnDisable()
        {
            if (_button != null) _button.onClick.RemoveListener(Play);
            if (_sfx != null) _sfx.StopOwner(this);
        }
        public void Play()
        {
            if (_button == null || !_button.interactable || _sfx == null || _director == null || !_director.CanPlayUi) return;
            _sfx.PlayOneShot(_cueId, this, _independentOfHearing || _director.CanHear, _ignoreListenerPause);
        }
    }
}
