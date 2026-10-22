using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>坏结局原画的昼夜、山体视差与雨丝表现；不控制结局判定、文字、输入、音频或暂停。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class BadEndingCgSequence : MonoBehaviour
    {
        [SerializeField] private Texture2D _farBackground, _nearMountain, _character;
        [SerializeField] private Vector2 _sourceSize = new Vector2(2101f, 2040f);
        [SerializeField] private Rect _characterBounds;
        [SerializeField] private Vector2 _farShift = new Vector2(-90f, 65f);
        [SerializeField] private Vector2 _nearShift = new Vector2(-28f, 20f);
        [SerializeField, Min(.1f)] private float _fadeIn = 1f;
        [SerializeField, Min(0f)] private float _dayHold = 1.5f;
        [SerializeField, Min(.1f)] private float _dayToNight = 7f;
        [SerializeField, Min(0f)] private float _nightHold = 3.5f;
        [SerializeField, Min(.1f)] private float _fadeOut = 1f;
        private CanvasGroup _root;
        private RectTransform _safe, _content, _farRect, _nearRect, _characterRect;
        private RawImage _farImage, _nearImage, _characterImage;
        private Image _paper;
        private BadEndingRainGraphic _rain;
        private int _generation;
        private bool _initialized;
        public bool IsPresenting { get; private set; }
        public float Elapsed { get; private set; }
        public float Nightness { get; private set; }
        public Vector2 FarOffset => _farRect != null ? _farRect.anchoredPosition : Vector2.zero;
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
            _farImage = Picture("Far Factory And Cliffs", _farBackground, _content, _sourceSize); _farRect = _farImage.rectTransform;
            _nearImage = Picture("Near Mountain And Trees", _nearMountain, _content, _sourceSize); _nearRect = _nearImage.rectTransform;
            _farRect.localScale = _nearRect.localScale = Vector3.one * 1.06f;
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
        private bool Current(int generation) => this != null && isActiveAndEnabled && IsPresenting && generation == _generation;
        private void LateUpdate() { if (IsPresenting) Render(Elapsed); }
        private void Render(float elapsed)
        {
            if (_root == null) return;
            Nightness = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - _fadeIn - _dayHold) / Mathf.Max(.1f, _dayToNight)));
            Color day = new Color(.97f, .975f, .96f), dusk = new Color(.62f, .55f, .57f), night = new Color(.09f, .13f, .20f);
            Color paper = Nightness < .45f ? Color.Lerp(day, dusk, Nightness / .45f) : Color.Lerp(dusk, night, (Nightness - .45f) / .55f);
            _paper.color = paper; _farImage.color = _nearImage.color = paper;
            _characterImage.color = Color.Lerp(Color.white, new Color(.72f, .79f, .9f), Nightness);
            float motion = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(.1f, _fadeIn + _dayHold + _dayToNight + _nightHold)));
            _farRect.anchoredPosition = _farShift * motion; _nearRect.anchoredPosition = _nearShift * motion;
            // 主角不参与视差、不旋转、不缩放；只有山体/环境向左上平移。
            Rect area = Screen.safeArea;
            _safe.anchorMin = new Vector2(area.xMin / Mathf.Max(1, Screen.width), area.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(area.xMax / Mathf.Max(1, Screen.width), area.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            var root = (RectTransform)transform;
            float width = root.rect.width * (_safe.anchorMax.x - _safe.anchorMin.x), height = root.rect.height * (_safe.anchorMax.y - _safe.anchorMin.y);
            float fit = Mathf.Min(width / _sourceSize.x, height / _sourceSize.y) * .94f;
            _content.localScale = Vector3.one * Mathf.Max(.001f, fit);
            _rain.SetTime(elapsed, Nightness);
        }
        public void Cancel()
        {
            _generation++; IsPresenting = false; Elapsed = Nightness = 0f;
            if (_root != null) _root.alpha = 0f;
            if (_farRect != null) _farRect.anchoredPosition = Vector2.zero;
            if (_nearRect != null) _nearRect.anchoredPosition = Vector2.zero;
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
        private void OnDisable() => Cancel();
        private void OnDestroy() => Cancel();
    }
}
