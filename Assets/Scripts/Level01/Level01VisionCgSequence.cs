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
        public enum Stage { Idle, PortraitFadeIn, BurstText, HandsFadeIn, HandsHold, HandsLight, GardenReveal, Completed, Cancelled, ComicIntro, ComicToPortrait, AfterVisionBlackout, AfterVisionText, AfterVisionReveal, EditableTimeline }

        [Header("可视编排（使用 Perception/第一关 CG 编辑器）")]
        [Tooltip("有配置时，实际图片顺序和字幕只读取此资产的启用列表；下方旧字段仅用于未接资产的历史场景。")]
        [SerializeField] private Level01CgTimeline _timeline;
        private Level01CgTimelinePlayback _timelinePlayback;
        public Level01CgTimeline Timeline => _timeline;
        public bool UsesEditableTimeline => _timeline != null;
        public int CurrentTimelineShot => _timelinePlayback != null ? _timelinePlayback.Index : -1;
        public bool PlayPickupPrelude => _timeline == null || _timeline.PlayPickupPrelude;
        public bool PlayVisionSymbol => _timeline == null || _timeline.PlayVisionSymbol;

        [SerializeField] private RawImage _image = null;
        [SerializeField] private CanvasGroup _group = null;
        [Tooltip("此CG专用的字幕实例，不引用普通字幕或拾取前奏字幕。")]
        [SerializeField] private ScreenTextPresenter _text = null;
        [Tooltip("引用三张原图的本关材质。只修改运行时副本。")]
        [SerializeField] private Material _material = null;
        [SerializeField] private Level01ComicSequence _comicIntro;
        [SerializeField] private GameplayAudioDirector _audioDirector;
        [Tooltip("保留旧场景序列化字段；第一大关现按用户要求全程静音。")]
        [SerializeField] private string _musicCue = "";
        [SerializeField, TextArea(2, 5)] private string[] _burstMessages =
        {
            "她触碰了光点，时间在此刻仿佛停止了。"
        };
        [Tooltip("漫画左页出现时播放；页末等待字幕自然结束。")]
        [SerializeField, TextArea(2, 5)] private string _comicLightMessage = "那些暗夜中的某种情愫在翻涌，从那立足的一小片光点开始；";
        [Tooltip("第二张漫画开始时播放，按最新逐页台词对应。")]
        [SerializeField, TextArea(1, 3)] private string _comicCourtyardMessage = "整个世界螺旋摊开成了一副阳光明媚的庭院。";
        [Tooltip("第三张漫画从上至下平移时播放。")]
        [SerializeField, TextArea(1, 3)] private string _comicShutterMessage = "光开始撕扯幕帘，一瞬间光斑涌现";
        [SerializeField, TextArea(1, 3)] private string _handsMessage = "（这是...我的手。我能看见了！）";
        [Tooltip("视觉 CG 揭幕后追加的黑场旁白。为空时维持原 CG 结束行为。")]
        [SerializeField, TextArea(2, 6)] private string[] _afterVisionMessages = new string[0];
        [Tooltip("复用原感官解锁的居中金色字幕，不改变漫画下方字幕的位置。")]
        [SerializeField] private ScreenTextPresenter _afterVisionText;
        [SerializeField, Min(0f)] private float _afterVisionFadeSeconds = .6f;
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
        private int _lastComicPage;

        public Stage CurrentStage { get; private set; } = Stage.Idle;
        public bool IsPlaying { get; private set; }
        public bool IsComplete { get; private set; }
        public bool FinishedNormally { get; private set; }
        /// <summary>手图开始变亮时锁存。外层应只提交一次原RevealWorld；读取不会复位。</summary>
        public bool RevealRequested { get; private set; }
        /// <summary>只有最终揭幕时才移除原黑幕，CG在此前完整遮挡已经解锁的世界。</summary>
        public bool RevealWorldBehind => BackdropOpacity <= 0f;
        /// <summary>原解锁黑幕读取此透明度；仅新增视觉后的淡入淡出，不接管世界暂停。</summary>
        public float BackdropOpacity => _timelinePlayback != null ? _timelinePlayback.BackdropOpacity
            : CurrentStage == Stage.GardenReveal || CurrentStage == Stage.Completed ? 0f
            : CurrentStage == Stage.AfterVisionBlackout ? Ease(Progress(_afterVisionFadeSeconds))
            : CurrentStage == Stage.AfterVisionReveal ? 1f - Ease(Progress(_afterVisionFadeSeconds)) : 1f;
        private bool HasAfterVisionText => _afterVisionMessages != null && _afterVisionMessages.Length > 0;
        public float StageElapsed => _elapsed;
        public float StageProgress => _timelinePlayback != null ? _timelinePlayback.Progress
            : CurrentStage == Stage.ComicIntro && _comicIntro != null ? _comicIntro.Progress : CurrentStage == Stage.Completed ? 1f : Progress(Duration(CurrentStage));

        private void Awake() => HideVisuals();

        public bool Begin()
        {
            if (_timeline != null) return BeginEditableTimeline();
            if (IsPlaying || !ReferencesReady()) return false;
            ReleaseMaterial();
            _text.Clear();
            _textInterrupted = false;
            _lastComicPage = 0;
            _text.MessageEnded += OnMessageEnded;
            if (_afterVisionText != null && _afterVisionText != _text)
            {
                _afterVisionText.Clear();
                _afterVisionText.MessageEnded += OnMessageEnded;
            }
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
            // 第一大关全程静音；本演出不申请配乐。
            SetStage(Stage.PortraitFadeIn);
            SetVisual(0f, 0f, 0f, 0f);
            UpdateAspect();
            return true;
        }

        private bool BeginEditableTimeline()
        {
            if (IsPlaying || !isActiveAndEnabled || _text == null || !_text.isActiveAndEnabled ||
                _text.Label == null || _text.Label.font == null) return false;
            if (!_timeline.Validate(out string error))
            {
                Debug.LogError("第一关 CG 编排无效：" + error, this);
                return false;
            }
            ReleaseMaterial();
            UnsubscribeText();
            _text.Clear();
            if (_afterVisionText != null && _afterVisionText != _text) _afterVisionText.Clear();
            if (_comicIntro != null) _comicIntro.Cancel();
            HideVisuals();
            _timelinePlayback?.Dispose();
            _timelinePlayback = new Level01CgTimelinePlayback(_timeline, transform, _text.Label);
            IsPlaying = true; IsComplete = FinishedNormally = RevealRequested = false;
            SetStage(Stage.EditableTimeline);
            return true;
        }

        /// <summary>由原SenseUnlockPresentation传入非缩放时间；本组件没有第二套Update时钟。</summary>
        public void Tick(float deltaTime)
        {
            if (!IsPlaying) return;
            if (_timelinePlayback != null)
            {
                if (!isActiveAndEnabled) { Cancel(); return; }
                _timelinePlayback.Tick(deltaTime);
                _elapsed = _timelinePlayback.Elapsed;
                RevealRequested |= _timelinePlayback.CommitRequested;
                if (_timelinePlayback.Complete) CompleteSequence();
                return;
            }
            if (!isActiveAndEnabled || _runtimeMaterial == null || _image == null || _group == null ||
                _text == null || !_text.isActiveAndEnabled || _textInterrupted ||
                (HasAfterVisionText && (_afterVisionText == null || !_afterVisionText.isActiveAndEnabled)))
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
                    _comicIntro.Tick(deltaTime, _text.HasPendingMessages);
                    if (_comicIntro.IsComplete && !_comicIntro.FinishedNormally) { Cancel(); return; }
                    if (!ShowComicPageText()) return;
                    if (!_comicIntro.IsComplete || _text.HasPendingMessages) return;
                    if (!_comicIntro.FinishedNormally) { Cancel(); return; }
                    // 长页末帧淡出到暗手，闪光图不再重复出现。
                    SetVisual(1f, 0f, 1f, 0f);
                    SetStage(Stage.ComicToPortrait);
                    break;
                case Stage.ComicToPortrait:
                    _comicIntro.SetTransitionProgress(Progress(Mathf.Max(.1f, _comicToPortraitSeconds)));
                    if (_elapsed < Mathf.Max(.1f, _comicToPortraitSeconds)) return;
                    SetStage(Stage.HandsHold);
                    break;
                case Stage.PortraitFadeIn:
                    _runtimeMaterial.SetFloat(Opacity, Ease(Progress(_portraitFadeIn)));
                    if (_elapsed < Mathf.Max(0f, _portraitFadeIn)) return;
                    ShowPortrait();
                    break;
                case Stage.BurstText:
                    if (_text.HasPendingMessages) return;
                    if (_comicIntro != null && _comicIntro.Begin())
                    {
                        SetStage(Stage.ComicIntro);
                        ShowComicPageText();
                    }
                    else SetStage(Stage.HandsFadeIn);
                    break;
                case Stage.HandsFadeIn:
                    _runtimeMaterial.SetFloat(HandsBlend, Ease(Progress(_handsFadeIn)));
                    if (_elapsed < Mathf.Max(0f, _handsFadeIn)) return;
                    _runtimeMaterial.SetFloat(HandsBlend, 1f);
                    SetStage(Stage.HandsHold);
                    break;
                case Stage.HandsHold:
                    if (_elapsed < Mathf.Max(0f, _handsHold)) return;
                    if (!_text.Show(NarrativeQuotation.Wrap(_handsMessage))) { Cancel(); return; }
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
                    if (!HasAfterVisionText) { CompleteSequence(); break; }
                    // 原庭院揭幕已完整播完，之后才淡入黑场并显示章节旁白。
                    HideVisuals();
                    SetStage(Stage.AfterVisionBlackout);
                    break;
                case Stage.AfterVisionBlackout:
                    if (_elapsed < Mathf.Max(0f, _afterVisionFadeSeconds)) return;
                    foreach (string message in _afterVisionMessages)
                    {
                        if (_afterVisionText.Show(NarrativeQuotation.Wrap(message))) continue;
                        Cancel();
                        return;
                    }
                    SetStage(Stage.AfterVisionText);
                    break;
                case Stage.AfterVisionText:
                    if (_afterVisionText.HasPendingMessages) return;
                    SetStage(Stage.AfterVisionReveal);
                    break;
                case Stage.AfterVisionReveal:
                    if (_elapsed < Mathf.Max(0f, _afterVisionFadeSeconds)) return;
                    CompleteSequence();
                    break;
            }
        }

        private void CompleteSequence()
        {
            IsPlaying = false;
            IsComplete = true;
            FinishedNormally = true;
            CurrentStage = Stage.Completed;
            if (_audioDirector != null) _audioDirector.ReleaseMusic(this);
            UnsubscribeText();
            HideVisuals();
            _timelinePlayback?.Dispose();
            _timelinePlayback = null;
        }

        public void Cancel()
        {
            _timelinePlayback?.Dispose();
            _timelinePlayback = null;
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
            if (_afterVisionText != null && _afterVisionText != _text) _afterVisionText.Clear();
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
            if (HasAfterVisionText)
            {
                if (_afterVisionText == null || !_afterVisionText.isActiveAndEnabled || _afterVisionText == _text) return false;
                foreach (string message in _afterVisionMessages) if (string.IsNullOrWhiteSpace(message)) return false;
            }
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
                if (_text.Show(NarrativeQuotation.Wrap(message))) continue;
                Cancel();
                return;
            }
        }
        private bool ShowComicPageText()
        {
            if (_lastComicPage == _comicIntro.CurrentPage) return true;
            _lastComicPage = _comicIntro.CurrentPage;
            string message = _lastComicPage == 1 ? _comicLightMessage
                : _lastComicPage == 2 ? _comicCourtyardMessage
                : _lastComicPage == 3 ? _comicShutterMessage : null;
            if (string.IsNullOrWhiteSpace(message) || _text.Show(NarrativeQuotation.Wrap(message))) return true;
            Cancel();
            return false;
        }
        private void SetStage(Stage stage) { CurrentStage = stage; _elapsed = 0f; }
        private float Progress(float duration) => duration <= 0f ? 1f : Mathf.Clamp01(_elapsed / duration);
        private static float Ease(float value) => Mathf.SmoothStep(0f, 1f, value);
        private float Duration(Stage stage)
        {
            switch (stage)
            {
                case Stage.AfterVisionBlackout:
                case Stage.AfterVisionReveal: return _afterVisionFadeSeconds;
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
            if (_textSubscribed && _afterVisionText != null && _afterVisionText != _text)
                _afterVisionText.MessageEnded -= OnMessageEnded;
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
