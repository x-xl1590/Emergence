using System;
using System.Collections;
using System.Collections.Generic;
using Perception.Audio;
using Perception.UI;
using Perception.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level02
{
    /// <summary>庭院至雪地的原画与风声；复用检查点字幕，暂停、落点提交和恢复操作仍由 PlayerRespawn 管理。</summary>
    [DisallowMultipleComponent]
    public sealed class Level02SnowEntranceSequence : CheckpointTransferSequence, ICheckpointTransferStory
    {
        [Tooltip("只接庭院离开出口；死亡、读档及其它传送不播放。")]
        [SerializeField] private LevelEnd _source;
        [SerializeField] private RespawnTransition _settings;
        [SerializeField] private CheckpointTransitionPresenter _presenter;
        [Tooltip("原检查点黑幕；风声在原黑幕最后淡开时一同退去。")]
        [SerializeField] private CanvasGroup _transitionCover;
        [SerializeField] private SfxManager _sfx;
        [Tooltip("雪中行走原画；从脚下向上取景，不翻转或反色。")]
        [SerializeField] private Sprite _snowArt;
        [Tooltip("原 Messages 中先完整播放的句数；余下文案由原传送流程在 CG 后播放。")]
        [SerializeField, Min(0)] private int _messagesBeforeCg = 1;
        [SerializeField] private string _windCue = "WORLD_WIND_LOOP";
        [SerializeField, Range(0f, 1f)] private float _windGain = .7f;
        [SerializeField, Min(0f)] private float _artFadeSeconds = 1.6f;
        [SerializeField, Min(0f)] private float _panSeconds = 10f;
        [SerializeField, Min(0f)] private float _topHoldSeconds = .8f;
        [SerializeField, Min(0f)] private float _artOutSeconds = 1.2f;
        [SerializeField, Min(0f)] private float _blackHoldSeconds = .6f;

        private Canvas _canvas;
        private RectTransform _viewport;
        private Image _art;
        private CanvasGroup _artGroup;
        private AudioSource _windSource;
        private AudioCue _wind;
        private LevelEnd _startedSource;
        private int _generation, _playedPrefixCount;
        private bool _started, _finishedNormally;
        private float _pan, _windEnvelope;

        public bool IsPlaying { get; private set; }
        public string Stage { get; private set; } = "Idle";
        public float PanProgress => _pan;
        public override bool FinishedNormally => _finishedNormally;

        public override bool CanPlay(LevelEnd source)
        {
            return isActiveAndEnabled && source != null && source == _source && source.isActiveAndEnabled &&
                source.gameObject.scene == gameObject.scene && _settings != null && _settings.isActiveAndEnabled &&
                _settings.PlayTransition && _presenter != null && _presenter.IsReady &&
                _transitionCover != null && _snowArt != null && _sfx != null && _sfx.Library != null;
        }

        public override void OnStarted(LevelEnd source)
        {
            if (!CanPlay(source)) return;
            Clear();
            _started = true;
            _startedSource = source;
            Stage = "Cover";
        }

        /// <summary>原黑幕完全覆盖后先播原结束语，再播放雪地 CG；不会提前提交检查点。</summary>
        public override IEnumerator PlayBeforeCommit(LevelEnd source)
        {
            if (!CanPlay(source)) yield break;
            if (!_started || _startedSource != source) OnStarted(source);
            int generation = _generation;
            IsPlaying = true;
            _finishedNormally = false;
            var messages = _settings.Messages;
            int prefixCount = Mathf.Min(Mathf.Max(0, _messagesBeforeCg), messages?.Length ?? 0);
            try
            {
                Stage = "ClosingText";
                if (prefixCount > 0)
                {
                    var prefix = new string[prefixCount];
                    Array.Copy(messages, prefix, prefixCount);
                    IEnumerator closing = _presenter.ShowMessages(_settings, prefix);
                    try
                    {
                        // 原字幕自身只逐帧等待；额外检查代次使禁用/取消不会继续推进 CG。
                        while (Current(generation) && closing.MoveNext()) yield return closing.Current;
                    }
                    finally { (closing as IDisposable)?.Dispose(); }
                }
                if (!Current(generation)) yield break;
                _playedPrefixCount = prefixCount;
                EnsureView();
                _canvas.enabled = true;
                _art.sprite = _snowArt;
                _artGroup.alpha = 0f;
                _pan = 0f;
                Canvas.ForceUpdateCanvases();
                FrameArt();
                StartWind();
                Stage = "ArtFadeIn";
                yield return Animate(_artFadeSeconds, generation, t =>
                { _artGroup.alpha = t; _windEnvelope = t; });
                if (!Current(generation)) yield break;
                Stage = "PanUp";
                yield return Animate(_panSeconds, generation, t =>
                { _pan = Mathf.SmoothStep(0f, 1f, t); FrameArt(); });
                if (!Current(generation)) yield break;
                Stage = "TopHold";
                yield return Animate(_topHoldSeconds, generation, null);
                if (!Current(generation)) yield break;
                Stage = "ArtFadeOut";
                yield return Animate(_artOutSeconds, generation, t => _artGroup.alpha = 1f - t);
                if (!Current(generation)) yield break;
                Stage = "BlackHold";
                yield return Animate(_blackHoldSeconds, generation, null);
                if (!Current(generation)) yield break;
                _finishedNormally = true;
                Stage = "CompleteBlack";
            }
            finally
            {
                if (generation == _generation)
                {
                    // 只隐藏画布渲染，保留其风声声部直到原冬天文字与最终揭幕完成。
                    HideArt();
                    if (!_finishedNormally) Clear();
                }
            }
        }

        public void OnTransferCommitted(LevelEnd source)
        {
            if (_finishedNormally && source == _startedSource) Stage = "WinterText";
        }

        public IEnumerable<string> GetTransferMessages(LevelEnd source, IEnumerable<string> fallback)
        {
            if (!_finishedNormally || source != _startedSource || source != _source) return fallback;
            var remaining = new List<string>();
            int index = 0;
            if (fallback != null)
                foreach (string message in fallback)
                    if (index++ >= _playedPrefixCount) remaining.Add(message);
            return remaining;
        }

        private void LateUpdate()
        {
            if (!_started) return;
            if (!CanPlay(_startedSource)) { Clear(); return; }
            if (_canvas != null && _canvas.enabled) FrameArt();
            MixWind();
        }

        private void StartWind()
        {
            _wind = _sfx.Library.Resolve(_windCue);
            _windEnvelope = 0f;
            if (_wind?.Clip == null) return;
            _windSource.volume = 0f;
            _windSource.mute = _sfx.Muted || _sfx.PlaybackSuppressed;
            AudioCuePlayback.Begin(_windSource, _wind, true, true);
        }

        private void MixWind()
        {
            if (_windSource == null || _wind?.Clip == null || _sfx == null) return;
            float cover = _transitionCover != null ? Mathf.Clamp01(_transitionCover.alpha) : 0f;
            _windSource.volume = AudioPreferences.EffectsVolume(_sfx.Volume * _wind.Volume) *
                Mathf.Clamp01(_windGain) * _windEnvelope * cover;
            _windSource.mute = _sfx.Muted || _sfx.PlaybackSuppressed;
            AudioCuePlayback.Tick(_windSource, _wind, true);
        }

        private IEnumerator Animate(float seconds, int generation, Action<float> apply)
        {
            float elapsed = 0f;
            while (Current(generation) && elapsed < Mathf.Max(0f, seconds))
            {
                elapsed += Time.unscaledDeltaTime;
                apply?.Invoke(Mathf.Clamp01(elapsed / seconds));
                yield return null;
            }
            if (Current(generation)) apply?.Invoke(1f);
        }

        private bool Current(int generation) => generation == _generation && _started && IsPlaying && CanPlay(_startedSource);

        private void EnsureView()
        {
            if (_canvas != null) return;
            var root = new GameObject("Level02 Snow Entrance (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.layer = 5;
            root.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            _canvas = root.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32701;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            var blackRect = MakeRect("Black Background", root.transform);
            Stretch(blackRect);
            var black = blackRect.gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            _viewport = MakeRect("Snow Viewport", root.transform);
            Stretch(_viewport);
            _viewport.gameObject.AddComponent<RectMask2D>();
            var artRect = MakeRect("Original Snow Walk", _viewport);
            _art = artRect.gameObject.AddComponent<Image>();
            _art.raycastTarget = false;
            _art.color = Color.white;
            _artGroup = artRect.gameObject.AddComponent<CanvasGroup>();
            _artGroup.interactable = _artGroup.blocksRaycasts = false;
            _windSource = root.AddComponent<AudioSource>();
            _windSource.playOnAwake = false;
            _windSource.spatialBlend = 0f;
            _canvas.enabled = false;
        }

        private void FrameArt()
        {
            if (_viewport == null || _art == null || _art.sprite == null) return;
            float aspect = _art.sprite.rect.width / _art.sprite.rect.height;
            float width = Mathf.Max(1f, Mathf.Max(_viewport.rect.width, _viewport.rect.height * aspect));
            float height = width / aspect;
            RectTransform rect = _art.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(width, height);
            // 正 Y 从画面下沿开始取景，负 Y 结束于上沿；只平移原画，不移动游戏摄像机。
            float travel = (height - _viewport.rect.height) * .5f;
            rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(travel, -travel, _pan));
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.layer = 5;
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void HideArt()
        {
            if (_artGroup != null) _artGroup.alpha = 0f;
            if (_canvas != null) _canvas.enabled = false;
        }

        public override void Clear()
        {
            _generation++;
            _started = _finishedNormally = IsPlaying = false;
            _startedSource = null;
            _playedPrefixCount = 0;
            _windEnvelope = _pan = 0f;
            _wind = null;
            Stage = "Idle";
            HideArt();
            if (_windSource != null) { _windSource.Stop(); _windSource.clip = null; }
        }

        private void OnDisable() => Clear();
        private void OnDestroy()
        {
            Clear();
            if (_canvas == null) return;
            if (Application.isPlaying) Destroy(_canvas.gameObject);
            else DestroyImmediate(_canvas.gameObject);
        }
    }
}
