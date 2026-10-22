using System.Collections;
using Perception.World;
using Perception.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level03
{
    /// <summary>第三关假岔路的全页坠落漫画；时序由原检查点过渡驱动，不管理传送、暂停或剧情计数。</summary>
    [DisallowMultipleComponent]
    public sealed class Level03FallComicSequence : CheckpointTransferSequence
    {
        [Tooltip("完整坠落原图 Original_02，直接引用 Texture2D；不修改共享图片导入设置。")]
        [SerializeField] private Texture2D _page;
        [Tooltip("只填第三关三条假岔路上的原 LevelEnd，其他检查点、死亡、读档不播放。")]
        [SerializeField] private LevelEnd[] _sources = new LevelEnd[0];
        [SerializeField, Min(0f)] private float _fadeInSeconds = .35f;
        [SerializeField, Min(.5f)] private float _holdSeconds = 4.5f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = .35f;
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
        private RawImage _image;
        private RectTransform _root;
        private RectTransform _safe;
        private LevelEnd _source;
        private int _generation;
        private bool _finishedNormally;

        public bool IsPlaying { get; private set; }
        public override bool FinishedNormally => _finishedNormally;
        public float PageAlpha => _pageFade != null ? _pageFade.alpha : 0f;
        public Texture2D Page => _page;

        /// <summary>只有明确配置的源出口可请求播放，包括当前检查点已是本目标的再次坠落。</summary>
        public override bool CanPlay(LevelEnd source)
        {
            if (!isActiveAndEnabled || _page == null || source == null ||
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

        /// <summary>必须由 PlayerRespawn 在原黑幕完全覆盖后迭代；每次进入都播放，不持久化已播状态。</summary>
        public override IEnumerator PlayBeforeCommit(LevelEnd source)
        {
            if (!CanPlay(source)) yield break;
            // 漫画开始仅重置画面，保留踩门时已响起的冰裂尾音。
            ResetVisual();
            EnsureView();
            _source = source;
            int generation = _generation;
            IsPlaying = true;
            _image.texture = _page;
            _image.uvRect = new Rect(0f, 0f, 1f, 1f);
            _pageFade.alpha = 0f;
            _canvas.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            FitWholePage();
            try
            {
                yield return Fade(1f, Mathf.Max(0f, _fadeInSeconds), generation);
                float elapsed = 0f;
                while (IsCurrent(generation) && elapsed < Mathf.Max(.5f, _holdSeconds))
                {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return Fade(0f, Mathf.Max(0f, _fadeOutSeconds), generation);
                if (IsCurrent(generation)) _finishedNormally = true;
            }
            finally
            {
                if (generation == _generation) Hide();
            }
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
                _pageFade.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
            if (IsCurrent(generation)) _pageFade.alpha = target;
        }

        private bool IsCurrent(int generation)
        {
            return generation == _generation && IsPlaying && isActiveAndEnabled &&
                _canvas != null && _canvas.isActiveAndEnabled && CanPlay(_source);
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
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var black = backdrop.gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            _safe = MakeRect("Safe Area", _root);
            var pageRect = MakeRect("Original_02 Whole Page", _safe);
            _image = pageRect.gameObject.AddComponent<RawImage>();
            _image.color = Color.white;
            _image.raycastTarget = false;
            _image.uvRect = new Rect(0f, 0f, 1f, 1f);
            _pageFade = pageRect.gameObject.AddComponent<CanvasGroup>();
            _pageFade.interactable = _pageFade.blocksRaycasts = false;
            go.SetActive(false);
        }

        private void FitWholePage()
        {
            if (_page == null || _root == null || _safe == null || _image == null) return;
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
            float fit = Mathf.Min(availableWidth / _page.width, availableHeight / _page.height);
            // 一个全页 RawImage，始终保留跨格人物、四边与底部漫画，不分割、不平移或放大裁切。
            _image.rectTransform.sizeDelta = new Vector2(_page.width, _page.height) * fit;
            _image.rectTransform.anchoredPosition = Vector2.zero;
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
