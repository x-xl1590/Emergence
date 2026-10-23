using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>仅绘制淡文字，不捕获输入、不暂停或禁用任何玩家组件。</summary>
    [DisallowMultipleComponent]
    public sealed class SmellHintPresenter : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private Camera _viewCamera;
        [SerializeField, Min(0.05f)] private float _fadeSeconds = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _opacity = 0.65f;
        [SerializeField, Min(0f)] private float _bottomMargin = 105f;
        [Tooltip("气味提示字号，默认接近交互按键提示的 24 号字。")]
        [SerializeField, Min(1)] private int _fontSize = 24;
        private GUIStyle _style;
        private readonly GUIContent _content = new GUIContent();
        private string _text = "";
        private float _alpha;
        public ScentMarker CurrentMarker { get; private set; }
        public string DisplayedText => _text;

        private void Awake()
        {
            if (_senses == null) _senses = GetComponent<SenseController>();
            if (_viewCamera == null) _viewCamera = Camera.main;
        }
        private void OnDisable() { CurrentMarker = null; _alpha = 0f; _text = ""; }
        private void Update()
        {
            ScentMarker nearest = null;
            float distance = float.PositiveInfinity;
            if (_senses != null && _senses.isActiveAndEnabled && _senses.IsEnabled(SenseKind.Smell))
                foreach (var marker in ScentMarker.Active)
                {
                    if (marker == null || marker.gameObject.scene != gameObject.scene || string.IsNullOrWhiteSpace(marker.Hint)) continue;
                    Vector2 point = marker.ClosestPoint(transform.position);
                    float squared = (point - (Vector2)transform.position).sqrMagnitude;
                    if (squared > marker.HintRange * marker.HintRange || squared >= distance ||
                        !ScentMarker.InView(_viewCamera, point, 0f)) continue;
                    nearest = marker;
                    distance = squared;
                }
            CurrentMarker = nearest;
            string targetText = nearest != null ? nearest.Hint : "";
            // 更换线索先淡出上一句，避免站在两个范围交界时文字突然闪换。
            float targetAlpha = targetText == _text && targetText.Length > 0 ? 1f : 0f;
            _alpha = Mathf.MoveTowards(_alpha, targetAlpha, Time.deltaTime / Mathf.Max(0.05f, _fadeSeconds));
            if (_alpha <= 0f) _text = targetText;
        }
        private void OnGUI()
        {
            if (_alpha <= 0f || string.IsNullOrEmpty(_text)) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = false };
            _style.fontSize = Mathf.Max(1, _fontSize);
            Color previous = GUI.color;
            GUI.color = new Color(0.86f, 0.86f, 0.8f, _alpha * _opacity);
            float width = Mathf.Min(650f, Screen.width - 32f);
            // 放大后按实际换行高度向上展开，保留原底部间距，避免多行被固定高度裁切。
            _content.text = _text;
            float height = Mathf.Max(48f, _style.CalcHeight(_content, width));
            GUI.Label(new Rect((Screen.width - width) * 0.5f, Screen.height - _bottomMargin - height, width, height), _content, _style);
            GUI.color = previous;
        }
    }
}
