using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>真实气味粒子由无到有时播一次；读取表现事件，不生成假路径。</summary>
    public sealed class SmellRevealAudio : MonoBehaviour
    {
        [SerializeField] private SmellPresenter _presenter;
        [SerializeField] private SenseController _senses;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private string _firstCue = "SCENT_TRACE_BREATH";
        [SerializeField] private string _pathCue = "GUIDE_PATH_FOOTSTEP_REVEAL";
        private bool _heardFirst;
        private float _next;
        private void OnEnable() { if (_presenter != null) _presenter.BecameVisible += Reveal; }
        private void Reveal()
        {
            if (_sfx == null || _senses == null || !_senses.IsEnabled(SenseKind.Hearing) || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 2.5f;
            // 首次是轻呼气，后续显现才用逐点音，避免同一帧叠两种提示。
            _sfx.PlayOneShot(_heardFirst ? _pathCue : _firstCue, this, true, true);
            _heardFirst = true;
        }
        private void Update() { if (_sfx != null && (_senses == null || !_senses.IsEnabled(SenseKind.Hearing))) _sfx.StopOwner(this); }
        private void OnDisable() { if (_presenter != null) _presenter.BecameVisible -= Reveal; if (_sfx != null) _sfx.StopOwner(this); }
    }
}
