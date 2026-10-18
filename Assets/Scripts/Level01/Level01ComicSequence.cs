using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level01
{
    /// <summary>按 hecai 拆层逐格呈现左页、右页和完整庭院；唯一时钟仍由原视觉觉醒流程提供。</summary>
    [DisallowMultipleComponent]
    public sealed class Level01ComicSequence : MonoBehaviour
    {
        [Tooltip("左页4格、右页上格背景及下格8片、庭院背景；必须按原拆层顺序配置。")]
        [SerializeField] private Texture2D[] _panels = new Texture2D[14];
        [Tooltip("原完整人物：左页站立、光圈内人物、跨格前景人物、庭院人物。")]
        [SerializeField] private Texture2D[] _characters = new Texture2D[4];
        [Tooltip("右页上格的三块完整地板，与背景静态叠放。")]
        [SerializeField] private Texture2D[] _slabs = new Texture2D[3];
        [SerializeField, Min(7f)] private float _firstPageSeconds = 8.5f;
        [SerializeField, Min(5f)] private float _secondPageSeconds = 6f;
        [SerializeField, Min(2f)] private float _thirdPageSeconds = 10f;
        [Tooltip("漫画整体在安全区内的最大宽高比例；保留四周黑色留边，不扩大单格铺满屏幕。")]
        [SerializeField, Range(.5f, .9f)] private float _contentFraction = .8f;
        [SerializeField, Min(.1f)] private float _panelFadeSeconds = .3f;

        private const float PageWidth = 1080f, PageHeight = 1625f, PageGap = 36f;
        private static readonly float[] FirstReveal = { 0f, 1.8f, 3.6f, 5.4f };
        private static readonly Rect[] FirstRects =
        {
            new Rect(0, 0, 660, 500), new Rect(660, 0, 420, 500),
            new Rect(0, 500, 1080, 671), new Rect(0, 1171, 1080, 454)
        };
        private Canvas _canvas;
        private CanvasGroup _fade;
        private RectTransform _root, _safe, _viewport, _pageOne, _pageTwo, _pageThree;
        private readonly RawImage[] _images = new RawImage[14];
        private readonly RawImage[] _people = new RawImage[4];
        private readonly RawImage[] _tiles = new RawImage[3];
        private float _pageTime, _totalTime;

        public bool IsPlaying { get; private set; }
        public bool IsComplete { get; private set; }
        public bool FinishedNormally { get; private set; }
        public int CurrentPage { get; private set; }
        public int CurrentPanel { get; private set; }
        public float PageElapsed => _pageTime;
        public float Progress => FinishedNormally ? 1f : Mathf.Clamp01(_totalTime / TotalDuration);
        private float FirstDuration => Mathf.Max(7f, _firstPageSeconds);
        private float SecondDuration => Mathf.Max(5f, _secondPageSeconds);
        private float ThirdDuration => Mathf.Max(2f, _thirdPageSeconds);
        private float TotalDuration => FirstDuration + SecondDuration + ThirdDuration;
        private float PageDuration => CurrentPage == 1 ? FirstDuration : CurrentPage == 2 ? SecondDuration : ThirdDuration;

        public bool Begin()
        {
            if (IsPlaying || !isActiveAndEnabled || !AssetsReady()) return false;
            EnsureView();
            IsPlaying = true;
            IsComplete = FinishedNormally = false;
            CurrentPage = 1; CurrentPanel = 0; _pageTime = _totalTime = 0f;
            _fade.alpha = 1f; _canvas.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Render();
            return true;
        }

        /// <summary>仅由 Level01VisionCgSequence 传入非缩放时间，不新增输入、音频或暂停管理。</summary>
        public void Tick(float deltaTime)
        {
            if (!IsPlaying)
            {
                if (FinishedNormally && _canvas != null && _canvas.isActiveAndEnabled) Render();
                return;
            }
            if (!isActiveAndEnabled || _canvas == null || !_canvas.isActiveAndEnabled) { Cancel(); return; }
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            float step = Mathf.Max(0f, deltaTime);
            _pageTime += step; _totalTime += step;
            while (IsPlaying && _pageTime >= PageDuration)
            {
                if (CurrentPage == 3)
                {
                    _pageTime = PageDuration;
                    Render();
                    IsPlaying = false; IsComplete = FinishedNormally = true;
                    return;
                }
                _pageTime -= PageDuration;
                CurrentPage++;
            }
            Render();
        }

        public void SetTransitionProgress(float progress)
        {
            if (!FinishedNormally || _fade == null) return;
            Render();
            _fade.alpha = 1f - Ease(progress);
            if (progress >= 1f) Hide();
        }

        public void Cancel()
        {
            IsPlaying = false;
            IsComplete = true;
            // 正常结束后的重复清理保留成功标记；中途取消不提交任何外部状态。
            Hide();
        }

        private bool AssetsReady()
        {
            return HasTextures(_panels, 14) && HasTextures(_characters, 4) && HasTextures(_slabs, 3);
        }

        private static bool HasTextures(Texture2D[] textures, int count)
        {
            if (textures == null || textures.Length != count) return false;
            foreach (var texture in textures) if (texture == null) return false;
            return true;
        }

        private void EnsureView()
        {
            if (_canvas != null) return;
            var go = new GameObject("First Light Comic (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            go.layer = 5; go.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            _canvas = go.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 32700;
            _fade = go.GetComponent<CanvasGroup>(); _fade.interactable = _fade.blocksRaycasts = false;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            _root = (RectTransform)go.transform;
            var backdrop = Rect("Backdrop", _root); backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var background = backdrop.gameObject.AddComponent<Image>(); background.color = Color.black; background.raycastTarget = false;
            _safe = Rect("Safe Area", _root);
            _viewport = Rect("Comic Area With Margins", _safe); _viewport.gameObject.AddComponent<RectMask2D>();
            _pageOne = Page("Page 1 Left", _viewport); _pageTwo = Page("Page 2 Right", _viewport); _pageThree = Page("Page 3 Courtyard", _viewport);
            for (int i = 0; i < 4; i++) _images[i] = TexturePanel(_panels[i], _pageOne, FirstRects[i]);
            _images[4] = TexturePanel(_panels[4], _pageTwo, new Rect(0, 0, 1080, 1068));
            float[] tileX = { 150, 470, 667 }, tileW = { 320, 197, 410 };
            for (int i = 0; i < 3; i++) _tiles[i] = TexturePanel(_slabs[i], _pageTwo, new Rect(tileX[i], 32, tileW[i], 990));
            // 八片有互补透明区，共享同一画布，必须静态叠为完整下格。
            for (int i = 5; i < 13; i++) _images[i] = TexturePanel(_panels[i], _pageTwo, new Rect(0, 1068, 1080, 557));
            _images[13] = TexturePanel(_panels[13], _pageThree, new Rect(0, 0, PageWidth, PageHeight));
            _people[0] = TexturePanel(_characters[0], _pageOne, new Rect(427, 218, 80, 155));
            _people[1] = TexturePanel(_characters[1], _pageOne, new Rect(638, 769, 53, 70));
            // 前景人物跨越右上格和光圈格，只使用一个完整层，避免矩形切分截断头和手。
            _people[2] = TexturePanel(_characters[2], _pageOne, new Rect(610, 160, 470, 977));
            _people[3] = TexturePanel(_characters[3], _pageThree, new Rect(0, 0, PageWidth, PageHeight));
            go.SetActive(false);
        }

        private void Render()
        {
            Rect safe = Screen.safeArea;
            _safe.anchorMin = new Vector2(safe.xMin / Mathf.Max(1, Screen.width), safe.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(safe.xMax / Mathf.Max(1, Screen.width), safe.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            float fraction = Mathf.Clamp(_contentFraction, .5f, .9f);
            float width = Mathf.Max(1f, _root.rect.width * (_safe.anchorMax.x - _safe.anchorMin.x) * fraction);
            float height = Mathf.Max(1f, _root.rect.height * (_safe.anchorMax.y - _safe.anchorMin.y) * fraction);
            _viewport.sizeDelta = new Vector2(width, height);
            float spreadFit = Mathf.Min(width / (PageWidth * 2f + PageGap), height / PageHeight);
            float center = (PageWidth + PageGap) * spreadFit * .5f;
            SetPage(_pageOne, CurrentPage <= 2, spreadFit, new Vector2(-center, 0));
            SetPage(_pageTwo, CurrentPage == 2, spreadFit, new Vector2(center, 0));
            // 庭院完整等比展示，人物与背景一起缩放；不裁切或纵向放大至铺满屏幕。
            SetPage(_pageThree, CurrentPage == 3, Mathf.Min(width / PageWidth, height / PageHeight), Vector2.zero);
            if (CurrentPage == 1)
            {
                CurrentPanel = 0;
                for (int i = 0; i < 4; i++)
                {
                    SetOpacity(_images[i], FirstReveal[i]);
                    if (_pageTime >= FirstReveal[i]) CurrentPanel = i;
                }
                SetOpacity(_people[0], FirstReveal[0]);
                SetOpacity(_people[1], FirstReveal[2]);
                SetOpacity(_people[2], FirstReveal[1]);
            }
            else if (CurrentPage == 2)
            {
                CurrentPanel = _pageTime < 2.5f ? 0 : 1;
                for (int i = 0; i < 4; i++) _images[i].color = Color.white;
                for (int i = 0; i < 3; i++) _people[i].color = Color.white;
                SetOpacity(_images[4], 0f);
                foreach (var tile in _tiles) SetOpacity(tile, 0f);
                for (int i = 5; i < 13; i++) SetOpacity(_images[i], 2.5f);
            }
            else
            {
                CurrentPanel = 0;
                SetOpacity(_images[13], 0f); SetOpacity(_people[3], 0f);
            }
        }

        private void SetOpacity(RawImage image, float reveal)
            => image.color = new Color(1, 1, 1, Ease((_pageTime - reveal) / Mathf.Max(.1f, _panelFadeSeconds)));

        private static void SetPage(RectTransform page, bool visible, float fit, Vector2 position)
        {
            page.gameObject.SetActive(visible); page.anchoredPosition = position; page.localScale = Vector3.one * fit;
        }

        private static RawImage TexturePanel(Texture2D texture, RectTransform parent, Rect box)
        {
            var rect = Rect(texture.name, parent); rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            float fit = Mathf.Min(box.width / texture.width, box.height / texture.height);
            rect.sizeDelta = new Vector2(texture.width * fit, texture.height * fit);
            rect.anchoredPosition = new Vector2(box.center.x, -box.center.y);
            var image = rect.gameObject.AddComponent<RawImage>(); image.texture = texture; image.raycastTarget = false;
            // 沿用当前原色 UI 材质；这里只借用 hecai 的拆层与版式，不恢复旧反色。
            return image;
        }

        private static RectTransform Page(string name, Transform parent)
        {
            var rect = Rect(name, parent); rect.sizeDelta = new Vector2(PageWidth, PageHeight); return rect;
        }
        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); return rect;
        }
        private static float Ease(float value) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));
        private void Hide() { if (_canvas != null) _canvas.gameObject.SetActive(false); }
        private void OnDisable() => Cancel();
        private void OnDestroy()
        {
            Cancel();
            if (_canvas == null) return;
            if (Application.isPlaying) Destroy(_canvas.gameObject); else DestroyImmediate(_canvas.gameObject);
        }
    }
}
