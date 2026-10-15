using Perception.Senses;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>供 UnityEvent/动画事件调用的具名音频接口；不自动猜测剧情触发条件。</summary>
    [DisallowMultipleComponent]
    public sealed class AudioCueEndpoint : MonoBehaviour
    {
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private SenseController _senses;
        [SerializeField] private string _cueId;
        [SerializeField] private bool _music;
        [SerializeField] private bool _loop;
        [SerializeField] private bool _requiresHearing = true;
        [Tooltip("只给明确的演出/菜单使用；世界音效不要绕过暂停。")]
        [SerializeField] private bool _ignoreListenerPause;
        [SerializeField, TextArea] private string _usage;
        private bool CanHear => !_requiresHearing || (_senses != null && _senses.IsEnabled(SenseKind.Hearing));
        private bool _requested;
        public void Play()
        {
            if (!isActiveAndEnabled || !CanHear) return;
            if (_music)
                _requested = _director != null && _director.RequestMusic(this, _cueId, 30, _requiresHearing, _ignoreListenerPause);
            else if (_sfx != null)
                _requested = _loop ? _sfx.PlayLoop(_cueId, this, true, _ignoreListenerPause) :
                    _sfx.PlayOneShot(_cueId, this, true, _ignoreListenerPause);
        }
        public void Stop()
        {
            _requested = false;
            if (_sfx != null) _sfx.StopOwner(this);
            if (_director != null) _director.ReleaseMusic(this);
        }
        private void Update() { if (_requested && !CanHear) Stop(); }
        private void OnDisable() => Stop();
    }
}
