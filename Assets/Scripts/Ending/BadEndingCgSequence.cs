using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>坏结局原画的昼夜、山景单向循环与雨丝表现；不控制结局判定、文字、输入、音频或暂停。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class BadEndingCgSequence : MonoBehaviour
    {
        [SerializeField] private Texture2D _farBackground, _nearMountain, _character;
        [Header("宽屏扩图：两张均配置时按全屏等比显示，人物仍使用原画坐标")]
        [SerializeField] private Texture2D _wideFarBackground, _wideNearMountain;
        [SerializeField] private Vector2 _sourceSize = new Vector2(2101f, 2040f);
        [SerializeField] private Rect _characterBounds;
        // 旧 Prefab 字段仅保留序列化兼容，不再驱动往返位移。
        [SerializeField, HideInInspector] private Vector2 _farShift = new Vector2(-90f, 65f);
        [SerializeField, HideInInspector] private Vector2 _nearShift = new Vector2(-28f, 20f);
        [Header("山景单向循环：只放大环境，人物保持原坐标")]
        [SerializeField, Range(1f, 2f)] private float _landscapeScale = 1.32f;
        [SerializeField, Tooltip("每秒原构图单位，X负/Y为0时持续向左；不随昼夜反向，不纵向翻转山树。")]
        private Vector2 _farVelocity = new Vector2(-148f, 0f);
        [SerializeField] private Vector2 _nearVelocity = new Vector2(-222f, 0f);
        [SerializeField, Min(.1f)] private float _fadeIn = 1f;
        [SerializeField, Min(0f)] private float _dayHold = 1.5f;
        [SerializeField, Min(.1f)] private float _dayToNight = 7f;
        [SerializeField, Min(0f)] private float _nightHold = 3.5f;
        [SerializeField, Min(.1f), Tooltip("配乐循环时由黑夜平滑回到白昼的秒数。")]
        private float _nightToDay = 7f;
        [SerializeField, Min(.1f)] private float _fadeOut = 1f;
        private CanvasGroup _root;
        private RectTransform _safe, _content, _farRect, _nearRect, _characterRect;
        private RawImage _characterImage;
        private BadEndingLandscapeGraphic _farImage, _nearImage, _farOriginal, _nearOriginal;
        private Image _paper;
        private BadEndingRainGraphic _rain;
        private bool _wideEnvironment;
        private Vector2 _farSize, _nearSize;
        private Vector2 _farOffset, _nearOffset;
        private int _generation;
        private bool _initialized;
        private bool _looping;
        public bool IsPresenting { get; private set; }
        public float Elapsed { get; private set; }
        public float Nightness { get; private set; }
        public Vector2 FarOffset => _farOffset;
        public Vector2 NearOffset => _nearOffset;
        public Vector2 FarTileSize => _farImage != null ? _farImage.TileSize : Vector2.zero;
        public Vector2 NearTileSize => _nearImage != null ? _nearImage.TileSize : Vector2.zero;
        public float MountainScale => _landscapeScale;
        public Vector2 CharacterPosition => _characterRect != null ? _characterRect.anchoredPosition : Vector2.zero;
        public float RainClock => _rain != null ? _rain.Clock : 0f;
        public bool IsReady => _farBackground != null && _nearMountain != null && _character != null;

        private void Awake() { EnsureInitialized(); Cancel(); }
        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true; _root = GetComponent<CanvasGroup>(); _root.blocksRaycasts = _root.interactable = false;
            var paper = Rect("Day Night Background", transform); Stretch(paper);
            _paper = paper.gameObject.AddComponent<Image>(); _paper.raycastTarget = false;
            _safe = Rect("Safe Area", transform); Stretch(_safe);
            _content = Rect("Original Composition", _safe); _content.sizeDelta = _sourceSize;
            _content.gameObject.AddComponent<RectMask2D>();
            _wideEnvironment = _wideFarBackground != null && _wideNearMountain != null;
            Texture2D farTexture = _wideEnvironment ? _wideFarBackground : _farBackground;
            Texture2D nearTexture = _wideEnvironment ? _wideNearMountain : _nearMountain;
            _farSize = EnvironmentSize(farTexture); _nearSize = EnvironmentSize(nearTexture);
            if (_wideEnvironment)
            {
                // 每一个循环格内仍由原图负责中心、宽图负责两侧，共用尺寸/位移/镜像奇偶。
                _farImage = Landscape("Far Factory And Cliffs", farTexture, _content, _farSize, false);
                _farOriginal = Landscape("Original Far Factory Centre", _farBackground, _farImage.transform, _sourceSize, true);
                _nearImage = Landscape("Near Mountain And Trees", nearTexture, _content, _nearSize, false);
                _nearOriginal = Landscape("Original Near Mountain Centre", _nearMountain, _nearImage.transform, _sourceSize, true);
            }
            else
            {
                _farImage = Landscape("Far Factory And Cliffs", farTexture, _content, _farSize, false);
                _nearImage = Landscape("Near Mountain And Trees", nearTexture, _content, _nearSize, false);
            }
            _farRect = _farImage.rectTransform; _nearRect = _nearImage.rectTransform;
            _characterImage = Picture("Original Static Character", _character, _content, _characterBounds.size);
            _characterRect = _characterImage.rectTransform;
            _characterRect.anchoredPosition = new Vector2(_characterBounds.center.x - _sourceSize.x * .5f, _sourceSize.y * .5f - _characterBounds.center.y);
            var rain = Rect("Dynamic Rain", transform); Stretch(rain); _rain = rain.gameObject.AddComponent<BadEndingRainGraphic>(); _rain.raycastTarget = false;
            Render(0f);
        }
        public IEnumerator PlaySequence()
        {
            if (!isActiveAndEnabled || !IsReady) yield break;
            EnsureInitialized(); Cancel(); int generation = _generation; IsPresenting = true; Elapsed = 0f;
            float total = _fadeIn + _dayHold + _dayToNight + _nightHold + _fadeOut;
            try
            {
                while (Current(generation) && Elapsed < total)
                {
                    _root.alpha = Mathf.Min(Mathf.SmoothStep(0f, 1f, Elapsed / Mathf.Max(.1f, _fadeIn)),
                        Mathf.SmoothStep(0f, 1f, (total - Elapsed) / Mathf.Max(.1f, _fadeOut)));
                    Render(Elapsed); yield return null;
                    if (!Current(generation)) yield break;
                    Elapsed += Time.unscaledDeltaTime;
                }
            }
            finally { if (this != null && generation == _generation) Cancel(); }
        }
        /// <summary>由配乐实际进度驱动日夜往返；只读播放状态，不控制音频或结局流程。</summary>
        public IEnumerator PlayLoop(Func<bool> musicIsPlaying, Func<float> musicElapsed)
        {
            if (!isActiveAndEnabled || !IsReady) yield break;
            if (musicIsPlaying == null || musicElapsed == null)
            { yield return PlaySequence(); yield break; }
            EnsureInitialized(); Cancel(); int generation = _generation;
            IsPresenting = _looping = true;
            try
            {
                while (Current(generation) && musicIsPlaying())
                {
                    Elapsed = Mathf.Max(Elapsed, musicElapsed());
                    _root.alpha = Mathf.SmoothStep(0f, 1f, Elapsed / Mathf.Max(.1f, _fadeIn));
                    Render(Elapsed);
                    yield return null;
                }
                // 配乐自然播完才收束画面；取消不再进入尾幕，也不会等待第二遍歌曲。
                float fade = 0f, alpha = _root != null ? _root.alpha : 0f;
                while (Current(generation) && fade < Mathf.Max(.1f, _fadeOut))
                {
                    fade += Time.unscaledDeltaTime;
                    _root.alpha = alpha * (1f - Mathf.SmoothStep(0f, 1f, fade / Mathf.Max(.1f, _fadeOut)));
                    yield return null;
                }
            }
            finally { if (this != null && generation == _generation) Cancel(); }
        }
        /// <summary>仅用户返回标题时收束当前画面；自然曲终仍走原 PlayLoop 淡出。</summary>
        public IEnumerator FadeOutForReturn(float maximumSeconds = .8f)
        {
            if (!IsPresenting || !isActiveAndEnabled || _root == null) yield break;
            // 旧 PlayLoop/PlaySequence 不再回写 alpha，其 finally 也不能取消这次淡出。
            int generation = ++_generation;
            float seconds = Mathf.Clamp(_fadeOut, .01f, Mathf.Max(.01f, maximumSeconds));
            float start = _root.alpha, elapsed = 0f;
            while (Current(generation) && elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                Elapsed += Time.unscaledDeltaTime;
                _root.alpha = start * (1f - Mathf.SmoothStep(0f, 1f, elapsed / seconds));
                yield return null;
            }
            if (Current(generation)) _root.alpha = 0f;
            // 继续原山景/雨时钟到尾帧，再由 View 统一取消及返回。
        }

        private float CycleSeconds => Mathf.Max(.1f, _dayHold + _dayToNight + _nightHold + _nightToDay);
        private float LoopNightness(float elapsed)
        {
            float phase = Mathf.Repeat(Mathf.Max(0f, elapsed - _fadeIn), CycleSeconds);
            if (phase < _dayHold) return 0f;
            phase -= _dayHold;
            if (phase < _dayToNight) return Mathf.SmoothStep(0f, 1f, phase / Mathf.Max(.1f, _dayToNight));
            phase -= _dayToNight;
            if (phase < _nightHold) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (phase - _nightHold) / Mathf.Max(.1f, _nightToDay));
        }
        private bool Current(int generation) => this != null && isActiveAndEnabled && IsPresenting && generation == _generation;
        private void LateUpdate() { if (IsPresenting) Render(Elapsed); }
        private void Render(float elapsed)
        {
            if (_root == null) return;
            Nightness = _looping ? LoopNightness(elapsed) :
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - _fadeIn - _dayHold) / Mathf.Max(.1f, _dayToNight)));
            Color day = new Color(.97f, .975f, .96f), dusk = new Color(.62f, .55f, .57f), night = new Color(.09f, .13f, .20f);
            Color paper = Nightness < .45f ? Color.Lerp(day, dusk, Nightness / .45f) : Color.Lerp(dusk, night, (Nightness - .45f) / .55f);
            _paper.color = paper; _farImage.color = _nearImage.color = paper;
            if (_farOriginal != null) _farOriginal.color = paper;
            if (_nearOriginal != null) _nearOriginal.color = paper;
            _characterImage.color = Color.Lerp(Color.white, new Color(.72f, .79f, .9f), Nightness);
            // 不再按昼夜余弦往返。逻辑位移持续前进；Graphic 内按格回收成有界坐标。
            _farOffset = _farVelocity * Mathf.Max(0f, elapsed);
            _nearOffset = _nearVelocity * Mathf.Max(0f, elapsed);
            // 主角不参与视差、不旋转、不缩放；只有山体/环境持续水平向左平移。
            var root = (RectTransform)transform;
            Vector2 viewport = _sourceSize;
            if (_wideEnvironment)
            {
                // 环境铺满整张画布，人物继续使用原坐标。按图片比例绘制，横竖绝不分别拉伸。
                Stretch(_safe);
                float fit = Mathf.Max(.001f, root.rect.height / _sourceSize.y);
                viewport = new Vector2(root.rect.width / fit, _sourceSize.y);
                _content.sizeDelta = viewport; _content.localScale = Vector3.one * fit;
            }
            else
            {
                Rect area = Screen.safeArea;
                _safe.anchorMin = new Vector2(area.xMin / Mathf.Max(1, Screen.width), area.yMin / Mathf.Max(1, Screen.height));
                _safe.anchorMax = new Vector2(area.xMax / Mathf.Max(1, Screen.width), area.yMax / Mathf.Max(1, Screen.height));
                _safe.offsetMin = _safe.offsetMax = Vector2.zero;
                float width = root.rect.width * (_safe.anchorMax.x - _safe.anchorMin.x), height = root.rect.height * (_safe.anchorMax.y - _safe.anchorMin.y);
                float fit = Mathf.Min(width / _sourceSize.x, height / _sourceSize.y) * .94f;
                _content.localScale = Vector3.one * Mathf.Max(.001f, fit);
            }
            LayoutLandscape(_farImage, _farOriginal, viewport, _farSize, _farOffset);
            LayoutLandscape(_nearImage, _nearOriginal, viewport, _nearSize, _nearOffset);
            _rain.SetTime(elapsed, Nightness);
        }
        private Vector2 EnvironmentSize(Texture2D texture) => _wideEnvironment
            ? new Vector2(_sourceSize.y * texture.width / Mathf.Max(1f, texture.height), _sourceSize.y) : _sourceSize;
        private void LayoutLandscape(BadEndingLandscapeGraphic wide, BadEndingLandscapeGraphic original,
            Vector2 viewport, Vector2 imageSize, Vector2 offset)
        {
            // 格子至少覆盖视口，故任意比例/任意时间最多 3×3 可见格；相邻格镜像共边，无采样空洞。
            float scale = Mathf.Max(_landscapeScale, viewport.x / imageSize.x, viewport.y / imageSize.y);
            Vector2 tileSize = imageSize * scale;
            LayoutLandscapeImage(wide, viewport, tileSize, scale, offset, false);
            if (original != null) LayoutLandscapeImage(original, viewport, tileSize, scale, offset, true);
        }
        private void LayoutLandscapeImage(BadEndingLandscapeGraphic image, Vector2 viewport, Vector2 tileSize,
            float scale, Vector2 offset, bool originalCentre)
        {
            RectTransform rect = image.rectTransform;
            rect.anchoredPosition = Vector2.zero; rect.localScale = Vector3.one; rect.sizeDelta = viewport;
            image.Configure(tileSize, _sourceSize.x * scale, 192f * scale, originalCentre, _wideEnvironment);
            image.SetScroll(offset);
        }
        public void Cancel()
        {
            _generation++; IsPresenting = _looping = false; Elapsed = Nightness = 0f;
            if (_root != null) _root.alpha = 0f;
            if (_farRect != null) _farRect.anchoredPosition = Vector2.zero;
            if (_nearRect != null) _nearRect.anchoredPosition = Vector2.zero;
            _farOffset = _nearOffset = Vector2.zero;
            if (_farImage != null) _farImage.SetScroll(Vector2.zero);
            if (_nearImage != null) _nearImage.SetScroll(Vector2.zero);
            if (_farOriginal != null) _farOriginal.SetScroll(Vector2.zero);
            if (_nearOriginal != null) _nearOriginal.SetScroll(Vector2.zero);
            if (_rain != null) _rain.SetTime(0f, 0f);
        }
        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); return rect;
        }
        private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static RawImage Picture(string name, Texture texture, Transform parent, Vector2 size)
        {
            var rect = Rect(name, parent); rect.sizeDelta = size; var image = rect.gameObject.AddComponent<RawImage>(); image.texture = texture; image.raycastTarget = false; return image;
        }
        private BadEndingLandscapeGraphic Landscape(string name, Texture texture, Transform parent, Vector2 size, bool originalCentre)
        {
            var rect = Rect(name, parent); rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<BadEndingLandscapeGraphic>();
            image.texture = texture; image.raycastTarget = false;
            return image;
        }
        private void OnDisable() => Cancel();
        private void OnDestroy() => Cancel();
    }
}
