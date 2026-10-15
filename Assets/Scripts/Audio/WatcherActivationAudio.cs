using Perception.AI;
using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>观察石天使激活；一次苏醒声与持续追逐曲各走各的通道。</summary>
    public sealed class WatcherActivationAudio : MonoBehaviour
    {
        [SerializeField] private DarknessWatcher _watcher;
        [SerializeField] private SoundEmitter _activationEmitter;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private string _musicCue = "BGM_L04_ANGEL_ACTIVE";
        private void OnEnable() { if (_watcher != null) _watcher.ActivationChanged += Changed; }
        private void Changed(bool active)
        {
            if (active)
            {
                if (_activationEmitter != null) _activationEmitter.EmitOnce();
                if (_director != null) _director.RequestMusic(this, _musicCue, 10, true, false);
            }
            else
            {
                if (_activationEmitter != null) _activationEmitter.Stop();
                if (_director != null) _director.ReleaseMusic(this);
            }
        }
        private void OnDisable() { if (_watcher != null) _watcher.ActivationChanged -= Changed; Changed(false); }
    }
}
