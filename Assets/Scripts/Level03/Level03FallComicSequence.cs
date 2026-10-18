using System;
using System.Collections;
using System.Collections.Generic;
using Perception.World;
using Perception.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level03
{
    /// <summary>第三关假岔路的逐格坠落漫画；时序由原检查点过渡驱动，不管理传送、暂停或剧情计数。</summary>
    [DisallowMultipleComponent]
    public sealed class Level03FallComicSequence : CheckpointTransferSequence
    {
        [Serializable]
        private struct ComicPanel
        {
            [Tooltip("保留整页画布的透明分格；按数组顺序叠加，跨格人物保持完整。")]
            public Texture2D Texture;
            [Tooltip("从本页开始播放计时，到此秒数整格开始淡入；不早于前一格。")]
            [Min(0f)] public float RevealSeconds;
        }

        [Tooltip("PSD 完整合成图；兼容旧配置，并在分格资源缺失或画布尺寸不一致时完整显示此图。")]
        [SerializeField] private Texture2D _page;
        [Tooltip("依次为踩裂冰面、跨格坠落、惊叫特写、地下落地；所有图片必须保留相同的整页画布。")]
        [SerializeField] private ComicPanel[] _panels = new ComicPanel[0];
        [Tooltip("只填第三关三条假岔路上的原 LevelEnd，其他检查点、死亡、读档不播放。")]
        [SerializeField] private LevelEnd[] _sources = new LevelEnd[0];
        [SerializeField, Min(0f)] private float _fadeInSeconds = .25f;
        [Tooltip("每一格自己的淡入时间，已出现的格子保持可见。")]
        [SerializeField, Min(0f)] private float _panelFadeSeconds = .35f;
        [Tooltip("最后一格完全显现后，完整漫画的停留时间；旧全图配置也使用这个停留时间。")]
        [SerializeField, Min(.5f)] private float _holdSeconds = 2.2f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = .4f;
        [Tooltip("漫画宽高最多占安全区域的比例；整页等比留白，默认 80%。")]
        [SerializeField, Range(.1f, 1f)] private float _contentFraction = .8f;
        [Tooltip("安全区域内的边距，按 1920×1080 参考画布计算；原页始终完整等比可见。")]
        [SerializeField, Min(0f)] private float _pageInset = 24f;

        [Tooltip("原音频入口：踩中假路时播放一次冰裂，需听觉；允许在本次坠落黑场暂停中播完。")]
        [SerializeField] private AudioCueEndpoint _fractureAudio;
        private bool _started;
        private LevelEnd _startedSource;

        private Canvas _canvas;
        private CanvasGroup _pageFade;
        private Image _paper;
        private RawImage _image;
        private readonly List<RawImage> _panelImages = new List<RawImage>();
        private RectTransform _root;
        private RectTransform _safe;
        private RectTransform _pageRect;
        private Texture2D _displayTexture;
        private LevelEnd _source;
        private int _generation;
        private bool _finishedNormally;

        public bool IsPlaying { get; private set; }
        public override bool FinishedNormally => _finishedNormally;
        public float PageAlpha => _pageFade != null ? _pageFade.alpha : 0f;
        public Texture2D Page => _page;
        /// <summary>当前已经开始出现的最后一格，索引从零开始；未播放时为 -1。</summary>
        public int CurrentPanel { get; private set; } = -1;
        public int PanelCount => HasValidPanels() ? _panels.Length : (_page != null ? 1 : 0);

        /// <summary>只有明确配置的源出口可请求播放，包括当前检查点已是本目标的再次坠落。</summary>
        public override bool CanPlay(LevelEnd source)
        {
            if (!isActiveAndEnabled || (!HasValidPanels() && _page == null) || source == null ||
                !source.isActiveAndEnabled || source.gameObject.scene != gameObject.scene || _sources == null) return false;
            foreach (var allowed in _sources)
                if (allowed != null && allowed == source) return true;
            return false;
        }

        public override void OnStarted(LevelEnd source)
        {
            if (_started || !CanPlay(source)) return;
            Clear();
            _started = true;
            _startedSource = source;
            if (_fractureAudio != null) _fractureAudio.Play();
        }

        /// <summary>由原黑幕覆盖后迭代；首次成功坠落前逐格播漫画，之后走原提交与落地对白。</summary>
        public override IEnumerator PlayBeforeCommit(LevelEnd source)
        {
            if (!CanPlay(source)) yield break;
            // 漫画开始仅重置画面，保留踩门时已响起的冰裂尾音。
            ResetVisual();
            // 保留原成功坠落门槛；CanPlay 仍接受重复坠落，才能继续原计数和落地对白。
            if (TryGetStory(out var story) && story is Level03FoxStory foxStory && foxStory.FallCount > 0)
            {
                _finishedNormally = true;
                yield break;
            }
            EnsureView();
            bool usePanels = HasValidPanels();
            ConfigureContent(usePanels);
            _source = source;
            int generation = _generation;
            IsPlaying = true;
            _pageFade.alpha = 0f;
            _canvas.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            FitWholePage();
            try
            {
                if (usePanels)
                {
                    yield return RevealPanels(generation);
                }
                else
                {
                    CurrentPanel = 0;
                    yield return Fade(1f, Mathf.Max(0f, _fadeInSeconds), generation);
                    float elapsed = 0f;
                    while (IsCurrent(generation) && elapsed < Mathf.Max(.5f, _holdSeconds))
                    {
                        elapsed += Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
                yield return Fade(0f, Mathf.Max(0f, _fadeOutSeconds), generation);
                if (IsCurrent(generation)) _finishedNormally = true;
            }
            finally
            {
                if (generation == _generation) Hide();
            }
        }

        private IEnumerator RevealPanels(int generation)
        {
            // 时间取当前演出的无缩放时钟，因为暂停与黑幕由原 PlayerRespawn 持有。
            var starts = new float[_panels.Length];
            float previous = 0f;
            for (int i = 0; i < starts.Length; i++)
            {
                starts[i] = Mathf.Max(previous, Mathf.Max(0f, _panels[i].RevealSeconds));
                previous = starts[i];
            }
            float panelFade = Mathf.Max(0f, _panelFadeSeconds);
            float wholeFade = Mathf.Max(0f, _fadeInSeconds);
            float duration = Mathf.Max(wholeFade, starts[starts.Length - 1] + panelFade) + Mathf.Max(.5f, _holdSeconds);
            float elapsed = 0f;
            while (IsCurrent(generation) && elapsed < duration)
            {
                _pageFade.alpha = FadeProgress(elapsed, wholeFade);
                for (int i = 0; i < starts.Length; i++)
                {
                    float localTime = elapsed - starts[i];
                    float alpha = localTime < 0f ? 0f : FadeProgress(localTime, panelFade);
                    _panelImages[i].color = new Color(1f, 1f, 1f, alpha);
                    if (localTime >= 0f) CurrentPanel = i;
                }
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            if (!IsCurrent(generation)) yield break;
            _pageFade.alpha = 1f;
            foreach (var image in _panelImages) image.color = Color.white;
        }

        private static float FadeProgress(float elapsed, float duration)
        {
            return duration <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
        }

        public override void Clear()
        {
            _started = false;
            _startedSource = null;
            if (_fractureAudio != null) _fractureAudio.Stop();
            ResetVisual();
        }

        private void ResetVisual()
        {
            _generation++;
            _finishedNormally = false;
            Hide();
        }

        private void Hide()
        {
            IsPlaying = false;
            CurrentPanel = -1;
            _source = null;
            if (_pageFade != null) _pageFade.alpha = 0f;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        private IEnumerator Fade(float target, float duration, int generation)
        {
            if (!IsCurrent(generation)) yield break;
            float start = _pageFade.alpha;
            float elapsed = 0f;
            while (IsCurrent(generation) && elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _pageFade.alpha = Mathf.Lerp(start, target, FadeProgress(elapsed, duration));
                yield return null;
            }
            if (IsCurrent(generation)) _pageFade.alpha = target;
        }

        private bool IsCurrent(int generation)
        {
            return generation == _generation && IsPlaying && isActiveAndEnabled &&
                _canvas != null && _canvas.isActiveAndEnabled && CanPlay(_source);
        }

        private bool HasValidPanels()
        {
            if (_panels == null || _panels.Length != 4 || _panels[0].Texture == null) return false;
            int width = _panels[0].Texture.width;
            int height = _panels[0].Texture.height;
            foreach (var panel in _panels)
                if (panel.Texture == null || panel.Texture.width != width || panel.Texture.height != height) return false;
            return true;
        }

        private void LateUpdate()
        {
            // Cover 阶段尚未显示漫画，源门失效也要及时停掉本次音效。
            if (_started && !CanPlay(_startedSource)) { Clear(); return; }
            if (!IsPlaying) return;
            if (!IsCurrent(_generation)) { Clear(); return; }
            FitWholePage();
        }

        private void EnsureView()
        {
            if (_canvas != null) return;
            var go = new GameObject("Level03 Fall Comic (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.layer = 5;
            go.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32701;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            _root = (RectTransform)go.transform;
            var backdrop = MakeRect("Black Letterbox", _root);
            Stretch(backdrop);
            var black = backdrop.gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            _safe = MakeRect("Safe Area", _root);
            _pageRect = MakeRect("Fall Comic Whole Page", _safe);
            _pageFade = _pageRect.gameObject.AddComponent<CanvasGroup>();
            _pageFade.interactable = _pageFade.blocksRaycasts = false;
            // PSD 的纸底始终保持纯白；各格只淡入原画，透明边缘不会透出黑洞。
            var paperRect = MakeRect("White Paper", _pageRect);
            Stretch(paperRect);
            _paper = paperRect.gameObject.AddComponent<Image>();
            _paper.color = Color.white;
            _paper.raycastTarget = false;
            _image = MakeImage("Whole Page Fallback", _pageRect);
            go.SetActive(false);
        }

        private void ConfigureContent(bool usePanels)
        {
            _paper.gameObject.SetActive(usePanels);
            _image.texture = _page;
            _image.gameObject.SetActive(!usePanels);
            _displayTexture = usePanels ? _panels[0].Texture : _page;
            int count = usePanels ? _panels.Length : 0;
            while (_panelImages.Count < count)
                _panelImages.Add(MakeImage("Panel " + (_panelImages.Count + 1), _pageRect));
            for (int i = 0; i < _panelImages.Count; i++)
            {
                bool visible = i < count;
                _panelImages[i].gameObject.SetActive(visible);
                _panelImages[i].texture = visible ? _panels[i].Texture : null;
                _panelImages[i].color = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void FitWholePage()
        {
            if (_displayTexture == null || _root == null || _safe == null || _pageRect == null) return;
            Rect safe = Screen.safeArea;
            _safe.anchorMin = new Vector2(safe.xMin / Mathf.Max(1, Screen.width), safe.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(safe.xMax / Mathf.Max(1, Screen.width), safe.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            float inset = Mathf.Max(0f, _pageInset) * 2f;
            float safeWidth = _root.rect.width * (_safe.anchorMax.x - _safe.anchorMin.x);
            float safeHeight = _root.rect.height * (_safe.anchorMax.y - _safe.anchorMin.y);
            float fraction = Mathf.Clamp(_contentFraction, .1f, 1f);
            float availableWidth = Mathf.Max(1f, Mathf.Min(safeWidth * fraction, safeWidth - inset));
            float availableHeight = Mathf.Max(1f, Mathf.Min(safeHeight * fraction, safeHeight - inset));
            float fit = Mathf.Min(availableWidth / _displayTexture.width, availableHeight / _displayTexture.height);
            // 分格只改变透明度，始终共享完整画布，跨格人物和页边不受镜头或裁切影响。
            _pageRect.sizeDelta = new Vector2(_displayTexture.width, _displayTexture.height) * fit;
            _pageRect.anchoredPosition = Vector2.zero;
        }

        private static RawImage MakeImage(string name, Transform parent)
        {
            var rect = MakeRect(name, parent);
            Stretch(rect);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.color = Color.white;
            image.raycastTarget = false;
            image.uvRect = new Rect(0f, 0f, 1f, 1f);
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            return rect;
        }

        private void OnDisable() => Clear();
        private void OnDestroy()
        {
            Clear();
            if (_canvas != null) Destroy(_canvas.gameObject);
        }
    }
}
