using Perception.World;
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
            if (_sound != null) _sound.SetLoopClip(activated ? _activeClip : _idleClip);
        }
    }
}
