using Perception.UI;
using Perception.World;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Level03
{
    /// <summary>只在第三关狐狸对话中调整右侧半身立绘，离开时归还共用 NPC 布局。</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class Level03FoxPortraitFraming : MonoBehaviour
    {
        [SerializeField] private DialogueFlow _flow;
        [SerializeField] private SingingNpc _fox;
        [Tooltip("只接右侧 NPC Image，不接主角立绘。")]
        [SerializeField] private Image _portrait;
        [Tooltip("可选。填写后还会确认对话面板可见，避免在转场阶段应用布局。")]
        [SerializeField] private NpcDialogueView _view;
        [SerializeField, Range(0.05f, 0.5f)] private float _widthFraction = 0.25f;
        [SerializeField] private Vector2 _bottomRightOffset = new Vector2(-24f, 0f);

        private RectTransform _target;
        private RectTransform _framedParent;
        private bool _hasSavedLayout;
        private Vector2 _savedAnchorMin, _savedAnchorMax, _savedPivot, _savedSize;
        private Vector3 _savedPosition, _savedScale;
        private Vector2 _appliedSize, _appliedOffset;

        private void Reset() => _portrait = GetComponent<Image>();

        private void LateUpdate()
        {
            if (!ShouldFrame())
            {
                RestoreLayout();
                return;
            }

            RectTransform rect = _portrait.rectTransform;
            var parent = rect.parent as RectTransform;
            if (parent == null)
            {
                RestoreLayout();
                return;
            }

            // Inspector 换绑时先归还旧对象，不能把另一个立绘的原布局覆盖掉。
            if (_hasSavedLayout && _target != rect) RestoreLayout();
            bool firstFrame = !_hasSavedLayout;
            if (firstFrame) SaveLayout(rect);

            Rect spriteRect = _portrait.sprite.rect;
            float width = Mathf.Max(1f, parent.rect.width * Mathf.Clamp(_widthFraction, 0.05f, 0.5f));
            var size = new Vector2(width, width * spriteRect.height / Mathf.Max(1f, spriteRect.width));

            // 常态只读状态；仅首次进入、窗口尺寸或 Sprite 比例变化时写布局。
            if (!firstFrame && _framedParent == parent &&
                Mathf.Approximately(_appliedSize.x, size.x) &&
                Mathf.Approximately(_appliedSize.y, size.y) &&
                _appliedOffset == _bottomRightOffset) return;

            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition3D = new Vector3(_bottomRightOffset.x, _bottomRightOffset.y, _savedPosition.z);
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            _framedParent = parent;
            _appliedSize = size;
            _appliedOffset = _bottomRightOffset;
        }

        private bool ShouldFrame()
        {
            return _flow != null && _fox != null && _portrait != null &&
                _flow.IsPlaying && _flow.ConversationNpc == _fox &&
                _portrait.isActiveAndEnabled && _portrait.sprite != null &&
                (_view == null || _view.IsVisible);
        }

        private void SaveLayout(RectTransform rect)
        {
            _target = rect;
            _savedAnchorMin = rect.anchorMin;
            _savedAnchorMax = rect.anchorMax;
            _savedPivot = rect.pivot;
            _savedPosition = rect.anchoredPosition3D;
            _savedSize = rect.sizeDelta;
            _savedScale = rect.localScale;
            _hasSavedLayout = true;
        }

        private void RestoreLayout()
        {
            if (!_hasSavedLayout) return;
            _hasSavedLayout = false;
            if (_target != null)
            {
                _target.anchorMin = _savedAnchorMin;
                _target.anchorMax = _savedAnchorMax;
                _target.pivot = _savedPivot;
                _target.anchoredPosition3D = _savedPosition;
                _target.sizeDelta = _savedSize;
                _target.localScale = _savedScale;
            }
            _target = null;
            _framedParent = null;
        }

        private void OnDisable() => RestoreLayout();
        private void OnDestroy() => RestoreLayout();
    }
}
