using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level01
{
    /// <summary>首个视觉光点的原画漫画前奏。只管理画面；暂停、解锁和回滚由原解锁流程管理。</summary>
    [DisallowMultipleComponent]
    public sealed class Level01ComicSequence : MonoBehaviour
    {
        [Tooltip("独立背景：第一页4格、第二页上格背景、下格的8块静态拼片、第三页庭院。人物不包含在分格里。")]
        [SerializeField] private Texture2D[] _panels = new Texture2D[14];
        [SerializeField] private Texture2D[] _characters = new Texture2D[4];
        [SerializeField] private Material _invertMaterial;
        [SerializeField] private Texture2D[] _slabs = new Texture2D[3];
        [SerializeField, Min(7f)] private float _firstPageSeconds = 8.5f;
        [SerializeField, Min(5f)] private float _secondPageSeconds = 6f;
        [SerializeField, Min(7f)] private float _thirdPageSeconds = 10f;

        private Canvas _canvas;
        private RectTransform _root, _safe, _viewport, _pageOne, _pageTwo, _pageThree;
        private RawImage[] _images;
        private RawImage[] _people, _tiles;
        private Image _background;
        private CanvasGroup _fade;
        private float _pageTime, _totalTime;
        private static readonly float[] FirstReveal = { 0f, 1.8f, 3.6f, 5.4f };
        private static readonly float[] SecondReveal = { 0f, 2.5f };
        private static readonly Rect[] FirstRects =
        {
            new Rect(0, 0, 660, 500), new Rect(660, 0, 420, 500),
            new Rect(0, 500, 1080, 671), new Rect(0, 1171, 1080, 454)
        };

        public bool IsPlaying { get; private set; }
        public bool IsComplete { get; private set; }
        public bool FinishedNormally { get; private set; }
        public int CurrentPage { get; private set; }
        public float PageElapsed => _pageTime;
        public float Progress => IsComplete && FinishedNormally ? 1f :
            Mathf.Clamp01(_totalTime / (_firstPageSeconds + _secondPageSeconds + _thirdPageSeconds));

        public bool Begin()
        {
            if (IsPlaying || !isActiveAndEnabled || !AssetsReady()) return false;
            EnsureView();
            IsPlaying = true;
            IsComplete = FinishedNormally = false;
            CurrentPage = 1;
            _pageTime = _totalTime = 0f;
            _fade.alpha = 1f;
            _canvas.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Render();
            return true;
        }

        /// <summary>唯一时钟来自 Level01VisionCgSequence，Time.timeScale 为 0 时照常演出。</summary>
        public void Tick(float deltaTime)
        {
            if (!IsPlaying)
            {
                // 转场仍保留末帧，画框随分辨率或安全区域变化重新适配。
                if (IsComplete && FinishedNormally && _canvas != null && _canvas.gameObject.activeInHierarchy) Render();
                return;
            }
            if (!isActiveAndEnabled || _canvas == null || !_canvas.isActiveAndEnabled) { Cancel(); return; }
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            deltaTime = Mathf.Max(0f, deltaTime);
            _pageTime += deltaTime;
            _totalTime += deltaTime;
            if (_pageTime >= PageDuration()) AdvancePage();
            if (!IsPlaying) return;
            // 漫画全程自动播放，不采样继续/跳过输入。
            if (IsPlaying) Render();
        }

        public void Cancel()
        {
            if (IsComplete && FinishedNormally) { Hide(); return; }
            Finish(false);
        }

        private bool AssetsReady()
        {
            if (_invertMaterial == null || _invertMaterial.shader == null || !_invertMaterial.shader.isSupported) return false;
            if (_panels == null || _panels.Length != 14) return false;
            foreach (var panel in _panels) if (panel == null) return false;
            if (_characters == null || _characters.Length != 4 || _slabs == null || _slabs.Length != 3) return false;
            foreach (var character in _characters) if (character == null) return false;
            foreach (var slab in _slabs) if (slab == null) return false;
            return true;
        }
        private float PageDuration() => CurrentPage == 1 ? Mathf.Max(7f, _firstPageSeconds) :
            CurrentPage == 2 ? Mathf.Max(5f, _secondPageSeconds) : Mathf.Max(7f, _thirdPageSeconds);
        private void AdvancePage()
        {
            if (CurrentPage == 3) { Render(); Finish(true); return; }
            CurrentPage++;
            _pageTime = 0f;
            Render();
        }
        private void Finish(bool normal)
        {
            IsPlaying = false;
            IsComplete = true;
            FinishedNormally = normal;
            // 正常结束保留庭院末帧，交给上层淡出；取消必须立即撤下。
            if (!normal) Hide();
        }
        /// <summary>庭院末帧叠在已准备好的彩色立绘上，连续淡出，无空白帧。</summary>
        public void SetTransitionProgress(float progress)
        {
            if (!IsComplete || !FinishedNormally || _fade == null) return;
            Render();
            _fade.alpha = 1f - Ease(progress);
            if (progress >= 1f) Hide();
        }
        private void Hide() { if (_canvas != null) _canvas.gameObject.SetActive(false); }

        private void EnsureView()
        {
            if (_canvas != null) return;
            // 临时 Canvas 仅展示画格；暂停与输入锁仍由原解锁流程负责，随场景卸载。
            var go = new GameObject("First Light Comic (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            go.layer = 5;
            go.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            _canvas = go.GetComponent<Canvas>();
            _fade = go.GetComponent<CanvasGroup>();
            _fade.interactable = _fade.blocksRaycasts = false;
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32700;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            _root = (RectTransform)go.transform;
            _background = Solid("Backdrop", _root, Color.black);
            _safe = Rect("Safe Area", _root);
            _viewport = Rect("16 by 9 Viewport", _safe);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _pageOne = Page("Page 1 · Light", _viewport);
            _pageTwo = Page("Page 2 · Two Panels", _viewport);
            _pageThree = Page("Page 3 · Courtyard", _viewport);
            _images = new RawImage[14];
            for (int i = 0; i < 4; i++) _images[i] = Panel(i, _pageOne, FirstRects[i]);
            _images[4] = Panel(4, _pageTwo, new Rect(0, 0, 1080, 1068));
            _tiles = new RawImage[3];
            float[] tileX = { 150, 470, 667 }, tileW = { 320, 197, 410 };
            for (int i = 0; i < 3; i++)
            {
                _tiles[i] = TexturePanel(_slabs[i], _pageTwo, new Rect(tileX[i], 32, tileW[i], 990));
            }
            // 原拆片按同一完整画格静态叠放，绝不分别旋转、位移或提前露出。
            for (int i = 5; i < 13; i++) _images[i] = Panel(i, _pageTwo, new Rect(0, 1068, 1080, 557));
            _images[13] = Panel(13, _pageThree, new Rect(0, 0, 1080, 1625));
            _people = new RawImage[4];
            _people[0] = TexturePanel(_characters[0], _pageOne, new Rect(427, 218, 80, 155));
            _people[1] = TexturePanel(_characters[1], _pageOne, new Rect(638, 769, 53, 70));
            _people[2] = TexturePanel(_characters[2], _pageOne, new Rect(610, 160, 470, 977));
            _people[3] = TexturePanel(_characters[3], _pageThree, new Rect(0, 0, 1080, 1625));
            go.SetActive(false);
        }

        private void Render()
        {
            Rect safe = Screen.safeArea;
            _safe.anchorMin = new Vector2(safe.xMin / Mathf.Max(1, Screen.width), safe.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(safe.xMax / Mathf.Max(1, Screen.width), safe.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            float safeWidth = Mathf.Max(100, _root.rect.width * (_safe.anchorMax.x - _safe.anchorMin.x) - 32);
            float safeHeight = Mathf.Max(100, _root.rect.height * (_safe.anchorMax.y - _safe.anchorMin.y) - 32);
            // 固定横版取景框适配手机安全区、16:9 屏幕及 iPad，不拉伸原画。
            float width = Mathf.Min(safeWidth, safeHeight * 16f / 9f);
            float height = width * 9f / 16f;
            _viewport.sizeDelta = new Vector2(width, height);
            float fit = Mathf.Min((width - 24f) / 2160f, height / 1625f);
            float center = (1080f * fit + 24f) * .5f;
            SetPage(_pageOne, CurrentPage <= 2, fit, new Vector2(-center, 0));
            SetPage(_pageTwo, CurrentPage == 2, fit, new Vector2(center, 0));
            // 放大庭院至铺满横向画框；整张背景和人物共用父级，镜头由顶到底缓缓下移。
            float zoom = width / 1080f;
            float travel = Mathf.Max(0f, 1625f * zoom - height);
            float pan = Ease((_pageTime - .8f) / Mathf.Max(.1f, PageDuration() - 1.6f));
            SetPage(_pageThree, CurrentPage == 3, zoom, new Vector2(0, Mathf.Lerp(-travel * .5f, travel * .5f, pan)));
            float t = _pageTime;
            if (CurrentPage == 1)
            {
                for (int i = 0; i < 4; i++) SetOpacity(_images[i], t, FirstReveal[i]);
                SetOpacity(_people[0], t, FirstReveal[0]);
                SetOpacity(_people[1], t, FirstReveal[2]);
                SetOpacity(_people[2], t, FirstReveal[1]);
            }
            else if (CurrentPage == 2)
            {
                for (int i = 0; i < 4; i++) _images[i].color = Color.white;
                for (int i = 0; i < 3; i++) _people[i].color = Color.white;
                SetOpacity(_images[4], t, SecondReveal[0]);
                foreach (var tile in _tiles) SetOpacity(tile, t, SecondReveal[0]);
                for (int i = 5; i < 13; i++) SetOpacity(_images[i], t, SecondReveal[1]);
            }
            else
            {
                SetOpacity(_images[13], t, 0);
                SetOpacity(_people[3], t, 0);
            }
        }
        private static void SetOpacity(RawImage image, float time, float reveal)
            => image.color = new Color(1, 1, 1, Ease((time - reveal) / .3f));
        private static void SetPage(RectTransform page, bool visible, float fit, Vector2 position)
        {
            page.gameObject.SetActive(visible);
            page.anchoredPosition = position;
            page.localScale = Vector3.one * fit;
        }
        private RawImage Panel(int index, RectTransform parent, Rect box)
            => TexturePanel(_panels[index], parent, box);
        private RawImage TexturePanel(Texture2D texture, RectTransform parent, Rect box)
        {
            var rect = Rect(texture.name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.sizeDelta = box.size;
            rect.anchoredPosition = new Vector2(box.center.x, -box.center.y);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.material = _invertMaterial;
            image.raycastTarget = false;
            return image;
        }
        private static RectTransform Page(string name, Transform parent)
        {
            var rect = Rect(name, parent);
            rect.sizeDelta = new Vector2(1080, 1625);
            return rect;
        }
        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            return rect;
        }
        private static Image Solid(string name, Transform parent, Color color)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false;
            return image;
        }
        private static float Ease(float value) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(value));
        private void OnDisable() => Cancel();
        private void OnDestroy() { Cancel(); if (_canvas != null) Destroy(_canvas.gameObject); }
    }
}
