using Perception.Audio;
using Perception.World;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>负责激活前后的图片和循环音频；动画实例只切换音频，可见性仍由 VisionLink 管理。</summary>
    [DisallowMultipleComponent]
    public sealed class DarknessWatcherPresenter : MonoBehaviour
    {
        [SerializeField] private DarknessWatcher _watcher;
        [SerializeField] private SpriteRenderer _image;
        [SerializeField] private SoundEmitter _sound;
        [SerializeField] private Sprite _idleSprite;
        [SerializeField] private Sprite _activeSprite;
        [Tooltip("启用后由 Animator 播放精灵帧，本组件只切换循环音频。默认关闭，保留原有怪物的双图片表现。")]
        [SerializeField] private bool _useAnimatedSprite;
        [Tooltip("暂可留空；仍会产生红色声音方向提示。")]
        [SerializeField] private AudioClip _idleClip;
        [SerializeField] private AudioClip _activeClip;
        [Tooltip("局部 Clip 优先；留空时从集中音效库取激活前后的声音，便于统一换挂。")]
        [SerializeField] private SfxLibrary _library;
        [SerializeField] private string _idleCueId;
        [SerializeField] private string _activeCueId;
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
            if (!_useAnimatedSprite)
            {
                Sprite sprite = activated ? _activeSprite : _idleSprite;
                if (_image != null) _image.sprite = sprite != null ? sprite : _fallbackSprite;
            }
            AudioClip clip = activated ? _activeClip : _idleClip;
            float gain = 1f;
            if (clip == null && _library != null)
            {
                AudioCue cue = _library.Resolve(activated ? _activeCueId : _idleCueId);
                if (cue != null) { clip = cue.Clip; gain = cue.Volume; }
            }
            if (_sound != null) _sound.SetLoopClip(clip, gain);
        }
    }
}
