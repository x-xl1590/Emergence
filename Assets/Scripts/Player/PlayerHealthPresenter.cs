using Perception.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Player
{
    /// <summary>玩家生命条和濒危边缘。只读 Health；剧情、暂停及死亡时不盖住主要界面。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(PlayerController))]
    public sealed class PlayerHealthPresenter : MonoBehaviour
    {
        [SerializeField] private bool _showHealthBar = true;
        [SerializeField] private bool _showCriticalEdges = true;
        [SerializeField, Range(0f, .4f)] private float _criticalEdgeOpacity = .16f;
        private Health _health;
        private PlayerController _player;
        private Canvas _canvas;
        private RectTransform _safe;
        private Image[] _segments;
        private LowHealthVignetteGraphic _edge;
        private float _edgeAlpha;
        public bool IsCritical => _health != null && !_health.IsDead && _health.CurrentHealth == 1;

        private void Awake() { _health = GetComponent<Health>(); _player = GetComponent<PlayerController>(); }
        private void LateUpdate()
        {
            bool visible = _player != null && _player.isActiveAndEnabled && _health != null &&
                _health.isActiveAndEnabled && !_health.IsDead && Time.timeScale > 0f;
            if (!visible) { Hide(); return; }
            if (_canvas == null) CreateView();
            _canvas.gameObject.SetActive(true);
            Rect s = Screen.safeArea;
            _safe.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
            _safe.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            _safe.gameObject.SetActive(_showHealthBar);
            int current = _health.CurrentHealth;
            for (int i = 0; i < _segments.Length; i++)
                _segments[i].color = i < current ? (IsCritical ? new Color(.94f, .54f, .51f, 1) : new Color(.92f, .95f, .94f, 1)) : new Color(.24f, .25f, .26f, 1);
            float target = _showCriticalEdges && IsCritical ? _criticalEdgeOpacity * (.94f + .06f * Mathf.Sin(Time.time * 2.2f)) : 0f;
            _edgeAlpha = Mathf.MoveTowards(_edgeAlpha, target, Time.deltaTime * .45f);
            _edge.color = new Color(.7f, .025f, .035f, _edgeAlpha);
            _edge.enabled = _edgeAlpha > .001f;
        }

        private void CreateView()
        {
            var go = new GameObject("Player Health HUD (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.layer = 5;
            go.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            _canvas = go.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 120;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            var edgeRect = NewRect("Critical health edges", go.transform);
            Stretch(edgeRect); _edge = edgeRect.gameObject.AddComponent<LowHealthVignetteGraphic>(); _edge.raycastTarget = false;
            _safe = NewRect("Health Safe Area", go.transform); Stretch(_safe);
            var bar = NewRect("Health Bar", _safe); bar.anchorMin = bar.anchorMax = new Vector2(0, 1);
            bar.pivot = new Vector2(0, 1); bar.anchoredPosition = new Vector2(30, -30);
            int max = _health.MaxHealth;
            bar.sizeDelta = new Vector2(8 + max * 35, 22);
            var backdrop = bar.gameObject.AddComponent<Image>(); backdrop.color = new Color(.04f, .045f, .05f, .88f); backdrop.raycastTarget = false;
            _segments = new Image[max];
            for (int i = 0; i < max; i++)
            {
                var rect = NewRect("Health point " + (i + 1), bar); rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
                rect.pivot = new Vector2(0, .5f); rect.anchoredPosition = new Vector2(6 + i * 35, 0); rect.sizeDelta = new Vector2(30, 10);
                _segments[i] = rect.gameObject.AddComponent<Image>(); _segments[i].raycastTarget = false;
            }
        }
        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false); return rect;
        }
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private void Hide() { if (_canvas != null) _canvas.gameObject.SetActive(false); _edgeAlpha = 0; }
        private void OnDisable() => Hide();
        private void OnDestroy() { if (_canvas != null) Destroy(_canvas.gameObject); }
    }
}
