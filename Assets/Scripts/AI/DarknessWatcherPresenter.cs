using Perception.World;
using Perception.Audio;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>只负责激活前后的图片和循环音频；可见性仍由 VisionLink 管理。</summary>
    [DisallowMultipleComponent]
    public sealed class DarknessWatcherPresenter : MonoBehaviour
    {
        [SerializeField] private DarknessWatcher _watcher;
        [SerializeField] private SpriteRenderer _image;
        [SerializeField] private SoundEmitter _sound;
        [SerializeField] private Sprite _idleSprite;
        [SerializeField] private Sprite _activeSprite;
        [Tooltip("暂可留空；仍会产生红色声音方向提示。")]
        [SerializeField] private AudioClip _idleClip;
        [SerializeField] private AudioClip _activeClip;
        [Tooltip("集中管理时填写库与编号；编号为空才使用上面的直接 Clip。")]
        [SerializeField] private SfxLibrary _library;
        [SerializeField] private string _idleCue;
        [SerializeField] private string _activeCue;
        private Sprite _fallbackSprite;

        private void Awake()
        {
            if (_watcher == null) _watcher = GetComponent<DarknessWatcher>();
            if (_image != null) _fallbackSprite = _image.sprite;
        }

        private void OnEnable()
        {
            if (_watcher != null) _watcher.ActivationChanged += Refresh;
            Refresh(_watcher != null && _watcher.IsActivated);
        }

        private void OnDisable()
        {
            if (_watcher != null) _watcher.ActivationChanged -= Refresh;
            if (_sound != null) _sound.Stop();
        }

        private void LateUpdate()
        {
            // 同一对象的组件启用顺序不作假设；声源晚启用时补上首次循环，不重启已有声音。
            if (_sound != null && _sound.isActiveAndEnabled && !_sound.IsLooping)
                Refresh(_watcher != null && _watcher.IsActivated);
        }

        private void Refresh(bool activated)
        {
            Sprite sprite = activated ? _activeSprite : _idleSprite;
            if (_image != null) _image.sprite = sprite != null ? sprite : _fallbackSprite;
            if (_sound != null)
            {
                var cue = _library != null ? _library.Resolve(activated ? _activeCue : _idleCue) : null;
                _sound.SetLoopClip(cue?.Clip != null ? cue.Clip : (activated ? _activeClip : _idleClip), cue?.Volume ?? 1f);
            }
        }
    }
}
