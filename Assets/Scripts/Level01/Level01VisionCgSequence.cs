using Perception.UI;
using Perception.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Level01
{
    /// <summary>第一关视觉CG的图片与字幕编排；真实解锁、暂停和玩家控制仍由原流程负责。</summary>
    [DisallowMultipleComponent]
    public sealed class Level01VisionCgSequence : MonoBehaviour
    {
        public enum Stage { Idle, PortraitFadeIn, BurstText, HandsFadeIn, HandsHold, HandsLight, GardenReveal, Completed, Cancelled, ComicIntro, ComicToPortrait }

        [SerializeField] private RawImage _image = null;
        [SerializeField] private CanvasGroup _group = null;
        [Tooltip("此CG专用的字幕实例，不引用普通字幕或拾取前奏字幕。")]
        [SerializeField] private ScreenTextPresenter _text = null;
        [Tooltip("引用三张原图的本关材质。只修改运行时副本。")]
        [SerializeField] private Material _material = null;
        [SerializeField] private Level01ComicSequence _comicIntro;
        [SerializeField] private GameplayAudioDirector _audioDirector;
        [Tooltip("音乐库的第一关视觉觉醒循环曲；仅CG配乐忽略听觉门控和演出暂停。")]
        [SerializeField] private string _musicCue = "L01_VISION_ON_loop_file";
        [SerializeField, TextArea(2, 5)] private string[] _burstMessages =
        {
            "那些暗夜中的某种情愫在翻涌，从那立足的一小片光点开始，光开始撕扯幕帘，一瞬间光斑涌现——",
            "整个世界螺旋摊开成了一副阳光明媚的庭院。"
        };
        [SerializeField, TextArea(1, 3)] private string _handsMessage = "这是...我的手。我能看见了！";
        [SerializeField, Min(.1f)] private float _comicToPortraitSeconds = 1.1f;
        [SerializeField, Min(0f)] private float _portraitFadeIn = .65f;
        [SerializeField, Min(0f)] private float _handsFadeIn = .6f;
        [SerializeField, Min(0f)] private float _handsHold = .7f;
        [SerializeField, Min(0f)] private float _handsLightDuration = 1.8f;
        [SerializeField, Min(0f)] private float _gardenRevealDuration = 2f;

        private static readonly int PortraitTex = Shader.PropertyToID("_PortraitTex");
        private static readonly int HandsDarkTex = Shader.PropertyToID("_HandsDarkTex");
        private static readonly int HandsLightTex = Shader.PropertyToID("_HandsLightTex");
        private static readonly int HandsBlend = Shader.PropertyToID("_HandsBlend");
        private static readonly int LightBlend = Shader.PropertyToID("_LightBlend");
        private static readonly int Opacity = Shader.PropertyToID("_Opacity");
        private static readonly int Reveal = Shader.PropertyToID("_Reveal");
        private static readonly int Aspect = Shader.PropertyToID("_Aspect");
        private Material _runtimeMaterial;
        private Material _previousImageMaterial;
        private float _elapsed;
        private bool _textInterrupted;
        private bool _textSubscribed;

        public Stage CurrentStage { get; private set; } = Stage.Idle;
        public bool IsPlaying { get; private set; }
        public bool IsComplete { get; private set; }
        public bool FinishedNormally { get; private set; }
        /// <summary>手图开始变亮时锁存。外层应只提交一次原RevealWorld；读取不会复位。</summary>
        public bool RevealRequested { get; private set; }
        /// <summary>只有最终揭幕时才移除原黑幕，CG在此前完整遮挡已经解锁的世界。</summary>
        public bool RevealWorldBehind => CurrentStage == Stage.GardenReveal || CurrentStage == Stage.Completed;
        public float StageElapsed => _elapsed;
        public float StageProgress => CurrentStage == Stage.ComicIntro && _comicIntro != null ? _comicIntro.Progress : CurrentStage == Stage.Completed ? 1f : Progress(Duration(CurrentStage));

        private void Awake() => HideVisuals();

        public bool Begin()
        {
            if (IsPlaying || !ReferencesReady()) return false;
            ReleaseMaterial();
            _text.Clear();
            _textInterrupted = false;
            _text.MessageEnded += OnMessageEnded;
            _textSubscribed = true;
            _previousImageMaterial = _image.material;
            _runtimeMaterial = new Material(_material)
            {
                name = _material.name + " (Level01 CG Runtime)",
                hideFlags = HideFlags.DontSave
            };
            _image.material = _runtimeMaterial;
            _image.raycastTarget = false;
            _image.enabled = true;
            _group.alpha = 1f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            IsPlaying = true;
            IsComplete = false;
            FinishedNormally = false;
            RevealRequested = false;
            if (_audioDirector != null) _audioDirector.RequestMusic(this, _musicCue, 100, false, true);
            SetStage(_comicIntro != null && _comicIntro.Begin() ? Stage.ComicIntro : Stage.PortraitFadeIn);
            SetVisual(0f, 0f, 0f, 0f);
            UpdateAspect();
            return true;
        }

        /// <summary>由原SenseUnlockPresentation传入非缩放时间；本组件没有第二套Update时钟。</summary>
        public void Tick(float deltaTime)
        {
            if (!IsPlaying) return;
            if (!isActiveAndEnabled || _runtimeMaterial == null || _image == null || _group == null ||
                _text == null || !_text.isActiveAndEnabled || _textInterrupted)
            {
                Cancel();
                return;
            }
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            _elapsed += Mathf.Max(0f, deltaTime);
            UpdateAspect();
            switch (CurrentStage)
            {
                case Stage.ComicIntro:
                    _comicIntro.Tick(deltaTime);
                    if (!_comicIntro.IsComplete) return;
                    if (!_comicIntro.FinishedNormally) { Cancel(); return; }
                    // 立绘先在漫画下面就绪，再淡出庭院；字幕等转场结束才开始。
                    SetVisual(0f, 0f, 1f, 0f);
                    SetStage(Stage.ComicToPortrait);
                    break;
                case Stage.ComicToPortrait:
                    _comicIntro.SetTransitionProgress(Progress(Mathf.Max(.1f, _comicToPortraitSeconds)));
                    if (_elapsed < Mathf.Max(.1f, _comicToPortraitSeconds)) return;
                    ShowPortrait();
                    break;
                case Stage.PortraitFadeIn:
                    _runtimeMaterial.SetFloat(Opacity, Ease(Progress(_portraitFadeIn)));
                    if (_elapsed < Mathf.Max(0f, _portraitFadeIn)) return;
                    ShowPortrait();
                    break;
                case Stage.BurstText:
                    if (_text.HasPendingMessages) return;
                    SetStage(Stage.HandsFadeIn);
                    break;
                case Stage.HandsFadeIn:
                    _runtimeMaterial.SetFloat(HandsBlend, Ease(Progress(_handsFadeIn)));
                    if (_elapsed < Mathf.Max(0f, _handsFadeIn)) return;
                    _runtimeMaterial.SetFloat(HandsBlend, 1f);
                    SetStage(Stage.HandsHold);
                    break;
                case Stage.HandsHold:
                    if (_elapsed < Mathf.Max(0f, _handsHold)) return;
                    if (!_text.Show(_handsMessage)) { Cancel(); return; }
                    SetStage(Stage.HandsLight);
                    RevealRequested = true;
                    break;
                case Stage.HandsLight:
                    _runtimeMaterial.SetFloat(LightBlend, Ease(Progress(_handsLightDuration)));
                    if (_elapsed < Mathf.Max(0f, _handsLightDuration) || _text.HasPendingMessages) return;
                    _runtimeMaterial.SetFloat(LightBlend, 1f);
                    SetStage(Stage.GardenReveal);
                    break;
                case Stage.GardenReveal:
                    _runtimeMaterial.SetFloat(Reveal, Progress(_gardenRevealDuration));
                    if (_elapsed < Mathf.Max(0f, _gardenRevealDuration)) return;
                    IsPlaying = false;
                    IsComplete = true;
                    FinishedNormally = true;
                    CurrentStage = Stage.Completed;
                    if (_audioDirector != null) _audioDirector.ReleaseMusic(this);
                    UnsubscribeText();
                    HideVisuals();
                    break;
            }
        }

        public void Cancel()
        {
            if (_audioDirector != null) _audioDirector.ReleaseMusic(this);
            if (_comicIntro != null) _comicIntro.Cancel();
            bool alreadyCompleted = FinishedNormally && CurrentStage == Stage.Completed;
            IsPlaying = false;
            IsComplete = true;
            // 正常结束后的重复清理不把成功状态改写成取消；中途取消仍供原流程回滚。
            if (!alreadyCompleted)
            {
                FinishedNormally = false;
                RevealRequested = false;
                CurrentStage = Stage.Cancelled;
                _elapsed = 0f;
            }
            UnsubscribeText();
            if (_text != null) _text.Clear();
            HideVisuals();
            ReleaseMaterial();
        }

        private bool ReferencesReady()
        {
            if (!isActiveAndEnabled || _image == null || !_image.gameObject.activeInHierarchy ||
                _image.canvas == null || !_image.canvas.isActiveAndEnabled || _group == null || !_group.isActiveAndEnabled ||
                _text == null || !_text.isActiveAndEnabled || _material == null || _material.shader == null || !_material.shader.isSupported)
                return false;
            if (!_material.HasProperty(PortraitTex) || !_material.HasProperty(HandsDarkTex) || !_material.HasProperty(HandsLightTex) ||
                !_material.HasProperty(HandsBlend) || !_material.HasProperty(LightBlend) || !_material.HasProperty(Opacity) ||
                !_material.HasProperty(Reveal) || !_material.HasProperty(Aspect) || _material.GetTexture(PortraitTex) == null ||
                _material.GetTexture(HandsDarkTex) == null || _material.GetTexture(HandsLightTex) == null)
                return false;
            if (_burstMessages == null || _burstMessages.Length == 0 || string.IsNullOrWhiteSpace(_handsMessage)) return false;
            foreach (string message in _burstMessages) if (string.IsNullOrWhiteSpace(message)) return false;
            return true;
        }
        private void ShowPortrait()
        {
            SetVisual(0f, 0f, 1f, 0f);
            SetStage(Stage.BurstText);
            foreach (string message in _burstMessages)
            {
                if (_text.Show(message)) continue;
                Cancel();
                return;
            }
        }
        private void SetStage(Stage stage) { CurrentStage = stage; _elapsed = 0f; }
        private float Progress(float duration) => duration <= 0f ? 1f : Mathf.Clamp01(_elapsed / duration);
        private static float Ease(float value) => Mathf.SmoothStep(0f, 1f, value);
        private float Duration(Stage stage)
        {
            switch (stage)
            {
                case Stage.ComicToPortrait: return Mathf.Max(.1f, _comicToPortraitSeconds);
                case Stage.PortraitFadeIn: return _portraitFadeIn;
                case Stage.HandsFadeIn: return _handsFadeIn;
                case Stage.HandsHold: return _handsHold;
                case Stage.HandsLight: return _handsLightDuration;
                case Stage.GardenReveal: return _gardenRevealDuration;
                default: return float.PositiveInfinity;
            }
        }
        private void SetVisual(float hands, float light, float opacity, float reveal)
        {
            _runtimeMaterial.SetFloat(HandsBlend, hands);
            _runtimeMaterial.SetFloat(LightBlend, light);
            _runtimeMaterial.SetFloat(Opacity, opacity);
            _runtimeMaterial.SetFloat(Reveal, reveal);
        }
        private void UpdateAspect()
        {
            Rect rect = _image.rectTransform.rect;
            float aspect = rect.width > .01f && rect.height > .01f ? rect.width / rect.height : (float)Screen.width / Mathf.Max(1, Screen.height);
            _runtimeMaterial.SetFloat(Aspect, Mathf.Max(.01f, aspect));
        }
        private void OnMessageEnded(int messageId, bool completed)
        {
            if (IsPlaying && !completed) _textInterrupted = true;
        }
        private void UnsubscribeText()
        {
            if (_textSubscribed && _text != null) _text.MessageEnded -= OnMessageEnded;
            _textSubscribed = false;
        }
        private void HideVisuals()
        {
            if (_image != null) { _image.enabled = false; _image.raycastTarget = false; }
            if (_group != null) { _group.alpha = 0f; _group.interactable = false; _group.blocksRaycasts = false; }
        }
        private void ReleaseMaterial()
        {
            if (_runtimeMaterial == null) return;
            if (_image != null && _image.material == _runtimeMaterial) _image.material = _previousImageMaterial;
            if (Application.isPlaying) Destroy(_runtimeMaterial); else DestroyImmediate(_runtimeMaterial);
            _runtimeMaterial = null;
            _previousImageMaterial = null;
        }
        private void OnDisable() => Cancel();
        private void OnDestroy() => Cancel();
    }
}
