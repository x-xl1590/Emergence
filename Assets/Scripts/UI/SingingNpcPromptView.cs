using System;
using Perception.World;
using TMPro;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>只把当前交互焦点的短提示画在指定歌者上方，不决定距离、听觉或交流许可。</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class SingingNpcPromptView : MonoBehaviour
    {
        [Serializable]
        private struct TargetBinding
        {
            public SingingNpc Npc;
            public SpriteRenderer Body;
        }

        [Tooltip("只为列表内歌者显示上方提示；其它 NPC 与密码仍沿用原提示。")]
        [SerializeField] private TargetBinding[] _targets = new TargetBinding[0];
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private TMP_Text _label;
        [Tooltip("世界主相机；UI 继续使用原 Game HUD Canvas。")]
        [SerializeField] private Camera _worldCamera;
        [SerializeField, Min(0f)] private float _headPaddingPixels = 14f;
        [SerializeField, Min(0f)] private float _risePixels = 8f;
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.18f;
        [SerializeField, Min(0f)] private float _edgePaddingPixels = 8f;

        private Canvas _canvas;
        private RectTransform _parent;
        private int _targetIndex = -1;
        private bool _wantsVisible;

        private void Awake()
        {
            CacheReferences();
            HideImmediately();
        }

        private void OnEnable() => CacheReferences();
        private void OnDisable() => HideImmediately();

        private void CacheReferences()
        {
            if (_panel != null)
            {
                _parent = _panel.parent as RectTransform;
                _canvas = _panel.GetComponentInParent<Canvas>();
            }
            if (_group != null)
            {
                // 提示不拦截鼠标，也不加入键盘导航。
                _group.interactable = false;
                _group.blocksRaycasts = false;
            }
        }

        /// <summary>返回是否由上方提示接管，供原视图消除底部重复；候选来自交互控制器。</summary>
        public bool Present(SingingNpc npc, string text)
        {
            _wantsVisible = false;
            if (!isActiveAndEnabled || _panel == null || _group == null || _label == null ||
                _parent == null || _canvas == null || _worldCamera == null || npc == null ||
                string.IsNullOrEmpty(text)) return false;

            for (int i = 0; i < _targets.Length; i++)
            {
                if (_targets[i].Npc != npc || _targets[i].Body == null) continue;
                if (_targetIndex != i)
                {
                    // 换焦点先隐藏，不能把旧提示从一个 NPC 身上拖到另一个 NPC。
                    HideImmediately();
                    _targetIndex = i;
                }
                if (_label.text != text) _label.text = text;
                _wantsVisible = true;
                return true;
            }
            return false;
        }

        private void LateUpdate()
        {
            if (_panel == null || _group == null || _targetIndex < 0) return;
            if (_targetIndex >= _targets.Length || _parent == null || _canvas == null ||
                !_canvas.isActiveAndEnabled || _worldCamera == null ||
                !_worldCamera.isActiveAndEnabled)
            {
                HideImmediately();
                return;
            }

            TargetBinding target = _targets[_targetIndex];
            if (target.Npc == null || !target.Npc.isActiveAndEnabled || target.Body == null)
            {
                HideImmediately();
                return;
            }
            Bounds bounds = target.Body.bounds;
            Vector3 anchor = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            Vector3 screen = _worldCamera.WorldToScreenPoint(anchor);
            if (screen.z <= 0f || !_worldCamera.pixelRect.Contains(new Vector2(screen.x, screen.y)))
            {
                // 离屏时不把提示钉到屏幕边缘，也不回退到屏幕底部。
                HideImmediately();
                return;
            }

            float step = _fadeSeconds > 0f ? Time.unscaledDeltaTime / _fadeSeconds : 1f;
            _group.alpha = Mathf.MoveTowards(_group.alpha, _wantsVisible ? 1f : 0f, step);
            if (_group.alpha <= 0f && !_wantsVisible)
            {
                HideImmediately();
                return;
            }
            if (!_panel.gameObject.activeSelf) _panel.gameObject.SetActive(true);

            float scale = Mathf.Max(0.001f, _canvas.rootCanvas.scaleFactor);
            screen.y += (_headPaddingPixels + _risePixels * Mathf.SmoothStep(0f, 1f, _group.alpha)) * scale;
            Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_parent,
                new Vector2(screen.x, screen.y), uiCamera, out Vector2 local)) return;

            // 仅修正 UI 范围，绝不移动 NPC、相机或逻辑根。
            Rect area = _parent.rect;
            float halfWidth = _panel.rect.width * 0.5f;
            local.x = Mathf.Clamp(local.x, area.xMin + halfWidth + _edgePaddingPixels,
                area.xMax - halfWidth - _edgePaddingPixels);
            local.y = Mathf.Clamp(local.y, area.yMin + _edgePaddingPixels,
                area.yMax - _panel.rect.height - _edgePaddingPixels);
            // ScreenPointToLocalPoint 返回相对父 pivot 的坐标；localPosition 同基准，
            // 即使旧 Canvas 的 pivot 是 (0,0)，也不会叠加半屏锚点偏移。
            _panel.localPosition = new Vector3(local.x, local.y, 0f);
        }

        public void HideImmediately()
        {
            _wantsVisible = false;
            _targetIndex = -1;
            if (_group != null) _group.alpha = 0f;
            if (_panel != null && _panel.gameObject.activeSelf) _panel.gameObject.SetActive(false);
        }
    }
}
