using System;
using System.Collections;
using Perception.Audio;
using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level04
{
    /// <summary>工厂入口的两页逐格漫画；音频仅向原 Director 申请临时 owner，不接管暂停、传送或存档。</summary>
    [DisallowMultipleComponent]
    public sealed class Chapter04EntranceComicSequence : CheckpointTransferSequence
    {
        [Serializable]
        public sealed class Panel
        {
            public Texture2D Texture;
            [Range(1, 2)] public int Page = 1;
            [Tooltip("原PSD坐标，左上为原点；保持每格、人物和画内文字的原构图。")]
            public Rect Bounds;
            [Min(0f)] public float RevealAt;
        }

        [SerializeField] private Panel[] _panels = new Panel[0];
        [Tooltip("只允许第三关真正离开的原出口，假门、死亡、读档不播放。")]
        [SerializeField] private LevelEnd[] _sources = new LevelEnd[0];
        [SerializeField] private Vector2 _pageSize = new Vector2(2101f, 3162f);
        [SerializeField, Min(0f)] private float _pageGap = 70f;
        [SerializeField, Min(1f)] private float _firstPageSeconds = 12f;
        [SerializeField, Min(1f)] private float _secondPageSeconds = 19f;
        [SerializeField, Min(.05f)] private float _panelFadeSeconds = .35f;
        [SerializeField, Min(0f)] private float _fadeInSeconds = .4f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = .45f;
        [SerializeField, Range(.5f, .9f)] private float _contentFraction = .8f;
        [Tooltip("只隐藏纯表现，保持其控制器对象启用；原过渡字幕Canvas不在此列表。")]
        [SerializeField] private Canvas[] _hideCanvases = new Canvas[0];
        [SerializeField] private Behaviour[] _hideOverlays = new Behaviour[0];

        [Header("漫画雨声")]
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private SenseController _senses;
        [Tooltip("复用工厂环境雨声，从第一格开始；原传送恢复声音时交还房间环境音。")]
        [SerializeField] private string _rainCue = "RAIN_VEIL_LOOP";
        [Tooltip("仅本漫画雨声的最终增益，与工厂雨声保持一致，不改共享素材。 ")]
        [SerializeField, Range(0f, 1f)] private float _rainGain = 1f;
        private bool _rainRequested;

        [Header("漫画连续配乐")]
        [Tooltip("可选：只在原入口已接受后申请音乐，揭幕完成或取消时归还；不新增音源。")]
        [SerializeField] private GameplayAudioDirector _musicDirector;
        [SerializeField] private string _entranceMusicCue = "BGM_L03_FOX_DEPARTURE_LOOP";
        private GameplayAudioDirector _requestedMusicDirector;

        private Canvas _canvas;
        private CanvasGroup _fade;
        private RectTransform _root, _safe, _pageOne, _pageTwo;
        private RawImage[] _images;
        private bool[] _canvasStates, _overlayStates;
        private bool _ownsFocus, _started, _finishedNormally;
        private int _generation;
        private LevelEnd _source;
        private float _pageElapsed;
        public bool IsPlaying { get; private set; }
        public int CurrentPage { get; private set; }
        public int CurrentPanel { get; private set; }
        public float PageElapsed => _pageElapsed;
        public override bool FinishedNormally => _finishedNormally;

        public override bool CanPlay(LevelEnd source)
        {
            if (!isActiveAndEnabled || source == null || !source.isActiveAndEnabled ||
                source.gameObject.scene != gameObject.scene || !AssetsReady() || _sources == null) return false;
            foreach (var allowed in _sources) if (allowed != null && allowed == source) return true;
            return false;
        }

        private bool AssetsReady()
        {
            if (_pageSize.x <= 0f || _pageSize.y <= 0f || _panels == null || _panels.Length != 9) return false;
            foreach (var panel in _panels)
                if (panel == null || panel.Texture == null || panel.Page < 1 || panel.Page > 2 ||
                    panel.Bounds.width <= 0f || panel.Bounds.height <= 0f) return false;
            return true;
        }

        public override void OnStarted(LevelEnd source)
        {
            if (!CanPlay(source)) return;
            Clear();
            _started = true;
            _source = source;
            CaptureFocus();
            RequestEntranceMusic();
        }

        public override IEnumerator PlayBeforeCommit(LevelEnd source)
        {
            if (!CanPlay(source)) yield break;
            if (!_started || _source != source) OnStarted(source);
            int generation = _generation;
            _finishedNormally = false;
            try
            {
                // 初始化也处在清理范围内，资源失效不能遗留已接受的音乐请求。
                EnsureView();
                IsPlaying = true;
                CurrentPage = 1; CurrentPanel = 0; _pageElapsed = 0f;
                _fade.alpha = 0f;
                _canvas.gameObject.SetActive(true);
                Canvas.ForceUpdateCanvases();
                Render();
                _rainRequested = true;
                UpdateRain();
                yield return Fade(1f, _fadeInSeconds, generation);
                for (int page = 1; page <= 2 && Current(generation); page++)
                {
                    CurrentPage = page;
                    _pageElapsed = 0f;
                    float duration = Mathf.Max(1f, page == 1 ? _firstPageSeconds : _secondPageSeconds);
                    while (Current(generation) && _pageElapsed < duration)
                    {
                        Render();
                        yield return null;
                        _pageElapsed += Time.unscaledDeltaTime;
                    }
                    if (Current(generation)) { _pageElapsed = duration; Render(); }
                }
                yield return Fade(0f, _fadeOutSeconds, generation);
                if (Current(generation)) _finishedNormally = true;
            }
            finally
            {
                if (generation == _generation)
                {
                    if (!_finishedNormally) ReleaseEntranceMusic();
                    HideVisual();
                    // 正常结束后音频请求和 HUD 保留到原过渡揭幕完毕，由 Clear 统一归还。
                    if (!_finishedNormally) { StopRain(); RestoreFocus(); }
                }
            }
        }

        public override void Clear()
        {
            _generation++;
            ReleaseEntranceMusic();
            StopRain();
            _started = _finishedNormally = false;
            _source = null;
            CurrentPage = CurrentPanel = 0;
            _pageElapsed = 0f;
            HideVisual();
            RestoreFocus();
        }

        private void RequestEntranceMusic()
        {
            if (_requestedMusicDirector != null || _musicDirector == null ||
                !_musicDirector.isActiveAndEnabled || string.IsNullOrEmpty(_entranceMusicCue)) return;
            // 听觉由 Director 门控；已在播放同一首告别曲时只延续原声部，不重头。
            if (_musicDirector.RequestMusic(this, _entranceMusicCue, 40, true, true))
                _requestedMusicDirector = _musicDirector;
        }

        private void ReleaseEntranceMusic()
        {
            // 归还实际接受请求的实例，Inspector 引用变化也不会遗留旧 owner。
            if (_requestedMusicDirector != null) _requestedMusicDirector.ReleaseMusic(this);
            _requestedMusicDirector = null;
        }

        private void UpdateRain()
        {
            if (!_rainRequested || _sfx == null) return;
            bool canHear = _senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Hearing);
            // 只允许本次漫画声部穿过原转场暂停；音乐和世界音效仍由原系统控制。
            if (_sfx.PlayLoop(_rainCue, this, canHear, true))
                _sfx.SetLoopGain(_rainCue, this, _rainGain);
        }

        private void StopRain()
        {
            _rainRequested = false;
            if (_sfx != null) _sfx.StopOwner(this);
        }

        private void CaptureFocus()
        {
            if (_ownsFocus) return;
            _ownsFocus = true;
            _canvasStates = new bool[_hideCanvases.Length];
            for (int i = 0; i < _hideCanvases.Length; i++)
                if (_hideCanvases[i] != null)
                { _canvasStates[i] = _hideCanvases[i].enabled; _hideCanvases[i].enabled = false; }
            _overlayStates = new bool[_hideOverlays.Length];
            for (int i = 0; i < _hideOverlays.Length; i++)
                if (_hideOverlays[i] != null && _hideOverlays[i] != this)
                { _overlayStates[i] = _hideOverlays[i].enabled; _hideOverlays[i].enabled = false; }
        }

        private void RestoreFocus()
        {
            if (!_ownsFocus) return;
            _ownsFocus = false;
            for (int i = 0; i < _hideCanvases.Length && i < _canvasStates.Length; i++)
                if (_hideCanvases[i] != null) _hideCanvases[i].enabled = _canvasStates[i];
            for (int i = 0; i < _hideOverlays.Length && i < _overlayStates.Length; i++)
                if (_hideOverlays[i] != null && _hideOverlays[i] != this) _hideOverlays[i].enabled = _overlayStates[i];
            _canvasStates = _overlayStates = null;
        }

        private bool Current(int generation) => generation == _generation && IsPlaying &&
            _canvas != null && _canvas.isActiveAndEnabled && CanPlay(_source);

        private IEnumerator Fade(float target, float seconds, int generation)
        {
            if (!Current(generation)) yield break;
            float start = _fade.alpha, elapsed = 0f;
            while (Current(generation) && elapsed < Mathf.Max(0f, seconds))
            {
                elapsed += Time.unscaledDeltaTime;
                _fade.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / seconds));
                yield return null;
            }
            if (Current(generation)) _fade.alpha = target;
        }

        private void HideVisual()
        {
            IsPlaying = false;
            if (_fade != null) _fade.alpha = 0f;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_started && !CanPlay(_source)) { Clear(); return; }
            UpdateRain();
            if (IsPlaying) Render();
        }

        private void Render()
        {
            if (_root == null || _images == null) return;
            Rect area = Screen.safeArea;
            _safe.anchorMin = new Vector2(area.xMin / Mathf.Max(1, Screen.width), area.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(area.xMax / Mathf.Max(1, Screen.width), area.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            float fraction = Mathf.Clamp(_contentFraction, .5f, .9f);
            float width = _root.rect.width * (_safe.anchorMax.x - _safe.anchorMin.x) * fraction;
            float height = _root.rect.height * (_safe.anchorMax.y - _safe.anchorMin.y) * fraction;
            float fit = Mathf.Min(Mathf.Max(1f, width) / (_pageSize.x * 2f + _pageGap), Mathf.Max(1f, height) / _pageSize.y);
            float center = (_pageSize.x + _pageGap) * fit * .5f;
            _pageOne.localScale = _pageTwo.localScale = Vector3.one * fit;
            _pageOne.anchoredPosition = new Vector2(-center, 0f);
            _pageTwo.anchoredPosition = new Vector2(center, 0f);
            _pageOne.gameObject.SetActive(CurrentPage >= 1);
            _pageTwo.gameObject.SetActive(CurrentPage >= 2);
            CurrentPanel = 0;
            for (int i = 0; i < _panels.Length; i++)
            {
                Panel panel = _panels[i];
                float alpha = panel.Page < CurrentPage ? 1f : panel.Page > CurrentPage ? 0f :
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_pageElapsed - panel.RevealAt) / Mathf.Max(.05f, _panelFadeSeconds)));
                _images[i].color = new Color(1f, 1f, 1f, alpha);
                if (panel.Page == CurrentPage && alpha > 0f) CurrentPanel++;
            }
        }

        private void EnsureView()
        {
            if (_canvas != null) return;
            var go = new GameObject("Chapter04 Entrance Comic (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            go.layer = 5; go.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 32701;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f;
            _fade = go.GetComponent<CanvasGroup>();
            _fade.interactable = _fade.blocksRaycasts = false;
            _root = (RectTransform)go.transform;
            var backdrop = MakeRect("Black Letterbox", _root);
            backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var black = backdrop.gameObject.AddComponent<Image>(); black.color = Color.black; black.raycastTarget = false;
            _safe = MakeRect("Safe Area", _root);
            _pageOne = MakeRect("Page 1 Rain End", _safe); _pageTwo = MakeRect("Page 2 Factory Entry", _safe);
            _pageOne.sizeDelta = _pageTwo.sizeDelta = _pageSize;
            _images = new RawImage[_panels.Length];
            for (int i = 0; i < _panels.Length; i++)
            {
                Panel panel = _panels[i];
                var rect = MakeRect(panel.Texture.name, panel.Page == 1 ? _pageOne : _pageTwo);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.sizeDelta = panel.Bounds.size;
                rect.anchoredPosition = new Vector2(panel.Bounds.center.x, -panel.Bounds.center.y);
                var image = rect.gameObject.AddComponent<RawImage>();
                image.texture = panel.Texture; image.uvRect = new Rect(0f, 0f, 1f, 1f);
                image.raycastTarget = false; _images[i] = image;
            }
            go.SetActive(false);
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            return rect;
        }
        private void OnDisable() => Clear();
        private void OnDestroy()
        {
            Clear();
            if (_canvas == null) return;
            if (Application.isPlaying) Destroy(_canvas.gameObject); else DestroyImmediate(_canvas.gameObject);
        }
    }
}
