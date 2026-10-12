using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>需求表候选的可挂载播放入口；由真实玩法 UnityEvent 调用，不自行制造事件或计时。</summary>
    [DisallowMultipleComponent]
    public sealed class AudioCueTrigger : MonoBehaviour
    {
        [SerializeField] private string _requirementId;
        [SerializeField] private string _cueId;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private GameplayAudioDirector _director;
        [Tooltip("方位线索必须引用实际物件上的空间声源；不能用非定位音代替方向。")]
        [SerializeField] private SoundEmitter _spatialEmitter;
        [SerializeField] private bool _requiresSpatialSource;
        [SerializeField] private bool _loop;
        [SerializeField] private bool _ignoreListenerPause;
        [Tooltip("保持候选用途可见。填好真实玩法节点后取消标记；本字段不会自动制造触发。")]
        [SerializeField] private bool _awaitingGameplay = true;
        private bool _loopRequested;
        public string RequirementId => _requirementId;
        public string CueId => _cueId;
        public bool AwaitingGameplay => _awaitingGameplay;

        public void Play()
        {
            if (!isActiveAndEnabled) return;
            if (_requiresSpatialSource && _spatialEmitter == null) return;
            if (_spatialEmitter != null)
            {
                // 世界声源不因玩家关闭听觉而停模拟，接收由原 HearingSensor 控制。
                if (_loop) _spatialEmitter.StartLoop(); else _spatialEmitter.EmitOnce();
                return;
            }
            if (_sfx == null || _director == null || !_director.CanPlayUi) return;
            if (_loop)
            {
                _loopRequested = true;
                _sfx.PlayLoop(_cueId, this, _director.CanHear, _ignoreListenerPause);
            }
            else _sfx.PlayOneShot(_cueId, this, _director.CanHear, _ignoreListenerPause);
        }

        public void Stop()
        {
            _loopRequested = false;
            if (_spatialEmitter != null) _spatialEmitter.Stop();
            if (_sfx != null) _sfx.StopOwner(this);
        }

        private void LateUpdate()
        {
            if (!_loopRequested || _sfx == null || _director == null) return;
            if (!_director.CanPlayUi) { Stop(); return; }
            _sfx.PlayLoop(_cueId, this, _director.CanHear, _ignoreListenerPause);
        }
        private void OnDisable() => Stop();
    }
}
