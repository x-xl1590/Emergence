using UnityEngine;

namespace Perception.UI
{
    /// <summary>
    /// 将现有四枚标题按钮作为一个整体放入屏幕安全区。
    /// 只持有临时位置和比例，不改变原图、输入或菜单状态。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class TitleMenuSafeArea : MonoBehaviour
    {
        [SerializeField] private RectTransform[] _buttons;
        [SerializeField, Min(0f), Tooltip("画布参考分辨率单位下的安全边距。")]
        private float _padding = 16f;

        private struct ButtonState
        {
            public RectTransform Button;
            public Vector3 AnchoredPosition;
            public Vector3 LocalScale;
        }

        private readonly Vector3[] _corners = new Vector3[4];
        private ButtonState[] _original;
        private RectTransform _container;
        private Canvas _canvas;
        private Rect _lastSafeArea, _lastContainerRect;
        private int _lastWidth, _lastHeight;
        private bool _hasLayout;

        private void Awake()
        {
            _container = (RectTransform)transform;
            Canvas canvas = GetComponentInParent<Canvas>();
            _canvas = canvas != null ? canvas.rootCanvas : null;
            int count = _buttons != null ? _buttons.Length : 0;
            _original = new ButtonState[count];
            for (int i = 0; i < count; i++)
            {
                RectTransform button = _buttons[i];
                // 四枚原按钮共享此 Panel；忽略误接的无关对象。
                if (button == null || button.parent != _container) continue;
                _original[i] = new ButtonState
                {
                    Button = button,
                    AnchoredPosition = button.anchoredPosition3D,
                    LocalScale = button.localScale
                };
            }
        }

        private void OnEnable() => RefreshLayout();

        private void LateUpdate()
        {
            if (_container == null) return;
            if (!_hasLayout || Screen.width != _lastWidth || Screen.height != _lastHeight ||
                Screen.safeArea != _lastSafeArea || _container.rect != _lastContainerRect)
                RefreshLayout();
        }

        /// <summary>按照设备当前安全区重新计算原按钮组布局。</summary>
        public void RefreshLayout()
        {
            if (!isActiveAndEnabled || _container == null || _original == null) return;
            ApplyLayout(Screen.safeArea);
            _lastWidth = Screen.width; _lastHeight = Screen.height;
            _lastSafeArea = Screen.safeArea; _lastContainerRect = _container.rect;
            _hasLayout = true;
        }

        private void ApplyLayout(Rect safeArea)
        {
            if (_container == null || _original == null) return;
            // 始终从原锚点位置和比例计算，多次刷新不会累积偏移。
            RestoreOriginal();
            Rect available = SafeRectInContainer(safeArea);
            if (!TryGetGroupBounds(out Rect group)) return;

            // 极小窗口仍保留正的可用空间，避免缩放归零。
            float paddingX = Mathf.Min(Mathf.Max(0f, _padding), available.width * .25f);
            float paddingY = Mathf.Min(Mathf.Max(0f, _padding), available.height * .25f);
            available = Rect.MinMaxRect(available.xMin + paddingX, available.yMin + paddingY,
                available.xMax - paddingX, available.yMax - paddingY);
            float scale = Mathf.Min(1f, Mathf.Min(available.width / Mathf.Max(.001f, group.width),
                available.height / Mathf.Max(.001f, group.height)));
            Vector2 centre = group.center;
            Vector2 min = centre + (group.min - centre) * scale;
            Vector2 max = centre + (group.max - centre) * scale;
            Vector2 offset = Vector2.zero;
            if (min.x < available.xMin) offset.x = available.xMin - min.x;
            else if (max.x > available.xMax) offset.x = available.xMax - max.x;
            if (min.y < available.yMin) offset.y = available.yMin - min.y;
            else if (max.y > available.yMax) offset.y = available.yMax - max.y;
            if (scale == 1f && offset == Vector2.zero) return;

            for (int i = 0; i < _original.Length; i++)
            {
                ButtonState saved = _original[i];
                if (saved.Button == null || saved.Button.parent != _container) continue;
                Vector3 position = saved.Button.localPosition;
                position.x = centre.x + (position.x - centre.x) * scale + offset.x;
                position.y = centre.y + (position.y - centre.y) * scale + offset.y;
                saved.Button.localScale = saved.LocalScale * scale;
                saved.Button.localPosition = position;
            }
        }

        private bool TryGetGroupBounds(out Rect bounds)
        {
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            bool found = false;
            for (int i = 0; i < _original.Length; i++)
            {
                RectTransform button = _original[i].Button;
                if (button == null || button.parent != _container) continue;
                // 将暂时隐藏的按钮也计入，避免打开子面板时重新排列。
                button.GetWorldCorners(_corners);
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 local = _container.InverseTransformPoint(_corners[corner]);
                    min = Vector2.Min(min, local); max = Vector2.Max(max, local);
                }
                found = true;
            }
            bounds = found ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : default;
            return found;
        }

        private Rect SafeRectInContainer(Rect requested)
        {
            Rect screen = new Rect(0f, 0f, Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            Rect safe = screen;
            if (Finite(requested.x) && Finite(requested.y) && Finite(requested.width) && Finite(requested.height) &&
                requested.width > 0f && requested.height > 0f)
            {
                float left = Mathf.Clamp(requested.xMin, 0f, screen.width);
                float right = Mathf.Clamp(requested.xMax, 0f, screen.width);
                float bottom = Mathf.Clamp(requested.yMin, 0f, screen.height);
                float top = Mathf.Clamp(requested.yMax, 0f, screen.height);
                if (right > left && top > bottom) safe = Rect.MinMaxRect(left, bottom, right, top);
            }
            Camera camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera : null;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 point = new Vector2(corner < 2 ? safe.xMin : safe.xMax,
                    corner == 0 || corner == 3 ? safe.yMin : safe.yMax);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_container, point, camera, out Vector2 local) ||
                    !Finite(local.x) || !Finite(local.y)) return _container.rect;
                min = Vector2.Min(min, local); max = Vector2.Max(max, local);
            }
            return max.x > min.x && max.y > min.y
                ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : _container.rect;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void RestoreOriginal()
        {
            if (_original == null) return;
            for (int i = 0; i < _original.Length; i++)
            {
                ButtonState saved = _original[i];
                if (saved.Button == null || saved.Button.parent != _container) continue;
                saved.Button.anchoredPosition3D = saved.AnchoredPosition;
                saved.Button.localScale = saved.LocalScale;
            }
        }

        private void OnDisable()
        {
            RestoreOriginal();
            _hasLayout = false;
        }
    }
}
