using System.Linq;
using Perception.Senses;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>只切换布局和呈现 HUD 已决定的显隐；不保存感官状态、不管理暂停或输入控制权。</summary>
    [DisallowMultipleComponent]
    public sealed class EmergenceUILayout : MonoBehaviour
    {
        public enum LayoutMode { Desktop = 0, Mobile = 1 }
        public const string PreferenceKey = "Emergence.UI.Layout";
        private static readonly SenseKind[] Kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };

        [SerializeField] private EmergenceHudView _hud;
        [SerializeField] private SenseController _senses;
        [SerializeField] private RectTransform _mobileContainer;
        [SerializeField] private CanvasGroup _mobileGroup;
        [SerializeField] private GameObject _mobileHandle;
        [SerializeField] private RectTransform[] _slots = new RectTransform[4];
        [SerializeField] private GameObject _desktopRoot;
        [SerializeField] private RectTransform _leftBody;
        [SerializeField] private RectTransform _rightBody;
        [SerializeField] private CanvasGroup _leftGroup;
        [SerializeField] private CanvasGroup _rightGroup;
        [SerializeField] private RectTransform _leftHandle;
        [SerializeField] private RectTransform _rightHandle;
        [SerializeField] private TMP_Text _leftChevron;
        [SerializeField] private TMP_Text _rightChevron;
        [SerializeField] private GameObject _keyHint;
        [SerializeField] private GameObject[] _keyItems = new GameObject[4];
        [SerializeField] private Image[] _keyIcons = new Image[4];
        [SerializeField] private Sprite[] _keyOnSprites = new Sprite[4];
        [SerializeField] private Sprite[] _keyOffSprites = new Sprite[4];
        [SerializeField] private TMP_Text[] _keyStates = new TMP_Text[0];
        [SerializeField] private GameObject _desktopSelected;
        [SerializeField] private GameObject _mobileSelected;
        [SerializeField] private RectTransform _interact;
        [SerializeField] private Vector2 _desktopTraySize = new Vector2(136f, 264f);
        [SerializeField] private Vector2 _desktopSlotAnchor = new Vector2(0f, 0.5f);
        [SerializeField] private Vector2 _desktopSlotPivot = new Vector2(0.5f, 0.5f);
        [SerializeField] private Vector2[] _desktopSlotPositions = { new Vector2(68f, 70f), new Vector2(68f, -70f) };
        [SerializeField] private Vector2 _desktopSlotSize = new Vector2(96f, 96f);
        [SerializeField] private float _trayAnimationSeconds = 0.22f;
        [SerializeField] private float _traySlidePixels = 140f;
        [SerializeField] private float _bodyEdgeOffset = 24f;
        [SerializeField] private float _handleOpenOffset = 164f;
        [SerializeField] private float _handleClosedOffset = 24f;
        [SerializeField] private Vector2 _desktopInteractPosition = new Vector2(-86f, 174f);
        [SerializeField] private Vector2 _desktopInteractSize = new Vector2(88f, 88f);

        private RectPose[] _mobilePoses;
        private RectPose _mobileInteractPose;
        private LabelVisibility[][] _slotLabels;
        private Button _leftButton;
        private Button _rightButton;
        private Button _mobileButton;
        private readonly TrayMotion _leftMotion = new TrayMotion();
        private readonly TrayMotion _rightMotion = new TrayMotion();
        private LayoutMode _mode;
        private bool _initialized;
        private bool _geometryApplied;
        private bool _expanded = true;
        private bool _leftExpanded = true;
        private bool _rightExpanded = true;
        private bool _talking;
        private bool _visible;
        private bool _anySense;
        private bool _leftDragging;
        private bool _rightDragging;
        private float _leftDragProgress;
        private float _rightDragProgress;

        public LayoutMode Mode { get { Initialize(); return _mode; } }
        public bool IsDesktop => Mode == LayoutMode.Desktop;
        public float TraySlidePixels => _traySlidePixels;

        private void Awake() => Initialize();

        private void OnEnable()
        {
            Initialize();
            ApplyGeometry();
            RenderPresentation();
        }

        private void OnDisable()
        {
            if (!_initialized) return;
            _leftDragging = _rightDragging = false;
            RestoreMobileGeometry();
            SetGroup(_mobileGroup, 1f, true);
            SetActive(_keyHint, false);
            SetActive(_desktopRoot, false);
            _geometryApplied = false;
        }

        private void Update()
        {
            if (!_initialized || _mode != LayoutMode.Desktop) return;
            if (!_leftDragging) _leftMotion.Advance(Time.unscaledDeltaTime, _trayAnimationSeconds);
            if (!_rightDragging) _rightMotion.Advance(Time.unscaledDeltaTime, _trayAnimationSeconds);
            RenderTrays();
        }

        public void UseDesktop() => SetMode(LayoutMode.Desktop);
        public void UseMobile() => SetMode(LayoutMode.Mobile);

        private void SetMode(LayoutMode mode)
        {
            Initialize();
            if (_mode != mode)
            {
                _mode = mode;
                _geometryApplied = false;
                _leftDragging = _rightDragging = false;
                _leftMotion.Reset(0f);
                _rightMotion.Reset(0f);
            }
            PlayerPrefs.SetInt(PreferenceKey, (int)_mode);
            PlayerPrefs.Save();
            ApplyGeometry();
            // 只刷新显示，不调用 HUD Toggle，不发用户展开事件，也不碰时间/音频状态。
            RefreshPresentation(_expanded, _leftExpanded, _rightExpanded, _talking, _visible, _anySense);
        }

        public void RefreshPresentation(bool expanded, bool leftExpanded, bool rightExpanded, bool talking, bool visible, bool anySense)
        {
            Initialize();
            _expanded = expanded;
            _leftExpanded = leftExpanded;
            _rightExpanded = rightExpanded;
            _talking = talking;
            _visible = visible;
            _anySense = anySense;
            ApplyGeometry();
            _leftMotion.SetTarget(leftExpanded && !talking);
            _rightMotion.SetTarget(rightExpanded && !talking);
            if (!CanOperate())
            {
                EndTrayDragPreview(true);
                EndTrayDragPreview(false);
            }
            RenderPresentation();
        }

        public float GetTrayVisualProgress(bool isLeft)
        {
            Initialize();
            return Mathf.Clamp01(isLeft ? (_leftDragging ? _leftDragProgress : _leftMotion.Value) :
                (_rightDragging ? _rightDragProgress : _rightMotion.Value));
        }

        public void PreviewTrayDrag(bool isLeft, float progress)
        {
            Initialize();
            if (_mode != LayoutMode.Desktop || !CanOperate()) return;
            if (isLeft) { _leftDragging = true; _leftDragProgress = Mathf.Clamp01(progress); }
            else { _rightDragging = true; _rightDragProgress = Mathf.Clamp01(progress); }
            RenderTrays();
        }

        public void EndTrayDragPreview(bool isLeft)
        {
            if (!_initialized) return;
            if (isLeft && _leftDragging)
            {
                _leftMotion.Reset(_leftDragProgress);
                _leftDragging = false;
                _leftMotion.SetTarget(_leftExpanded && !_talking);
            }
            else if (!isLeft && _rightDragging)
            {
                _rightMotion.Reset(_rightDragProgress);
                _rightDragging = false;
                _rightMotion.SetTarget(_rightExpanded && !_talking);
            }
            if (_mode == LayoutMode.Desktop) RenderTrays();
        }

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            int fallback = Application.isMobilePlatform ? (int)LayoutMode.Mobile : (int)LayoutMode.Desktop;
            int preference = PlayerPrefs.GetInt(PreferenceKey, fallback);
            _mode = preference == (int)LayoutMode.Mobile ? LayoutMode.Mobile : preference == (int)LayoutMode.Desktop ? LayoutMode.Desktop : (LayoutMode)fallback;
            if (_mobileGroup == null && _mobileContainer != null)
                _mobileGroup = _mobileContainer.GetComponent<CanvasGroup>() ?? _mobileContainer.gameObject.AddComponent<CanvasGroup>();
            _mobilePoses = new RectPose[_slots.Length];
            _slotLabels = new LabelVisibility[_slots.Length][];
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] == null) continue;
                _mobilePoses[i] = new RectPose(_slots[i]);
                var labels = new System.Collections.Generic.List<LabelVisibility>();
                foreach (Transform child in _slots[i].GetComponentsInChildren<Transform>(true))
                    if (child.name == "Key" || child.name == "Key Badge") labels.Add(new LabelVisibility(child.gameObject));
                _slotLabels[i] = labels.ToArray();
            }
            if (_interact != null) _mobileInteractPose = new RectPose(_interact);
            if (_leftHandle != null) _leftButton = _leftHandle.GetComponent<Button>();
            if (_rightHandle != null) _rightButton = _rightHandle.GetComponent<Button>();
            if (_mobileHandle != null) _mobileButton = _mobileHandle.GetComponent<Button>();
            if (_keyHint != null)
                foreach (Graphic graphic in _keyHint.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        private void ApplyGeometry()
        {
            if (_geometryApplied) return;
            _geometryApplied = true;
            if (_mode == LayoutMode.Mobile)
            {
                RestoreMobileGeometry();
                return;
            }
            // 不复制感官按钮或脚本；移动原槽位，因此仍复用原状态、原事件与可用性门控。
            for (int i = 0; i < _slots.Length; i++)
            {
                RectTransform slot = _slots[i];
                RectTransform body = i < 2 ? _leftBody : _rightBody;
                if (slot == null || body == null) continue;
                slot.SetParent(body, false);
                slot.anchorMin = slot.anchorMax = _desktopSlotAnchor;
                slot.pivot = _desktopSlotPivot;
                slot.sizeDelta = _desktopSlotSize;
                slot.anchoredPosition = _desktopSlotPositions.Length > i % 2 ? _desktopSlotPositions[i % 2] : Vector2.zero;
                slot.localScale = Vector3.one;
                slot.localRotation = Quaternion.identity;
                SetActive(slot.gameObject, true);
                SetSlotLabels(i, false);
            }
            if (_leftBody != null) _leftBody.sizeDelta = _desktopTraySize;
            if (_rightBody != null) _rightBody.sizeDelta = _desktopTraySize;
            if (_interact != null)
            {
                _interact.anchoredPosition = _desktopInteractPosition;
                _interact.sizeDelta = _desktopInteractSize;
            }
        }

        private void RestoreMobileGeometry()
        {
            for (int i = 0; i < _mobilePoses.Length; i++)
            {
                _mobilePoses[i]?.RestoreRect();
                SetSlotLabels(i, true);
            }
            // 先重挂全部槽位，再按原序排列；避免 V/H/T/S 数组次序改变原 T/S/H/V 层级。
            foreach (RectPose pose in _mobilePoses.Where(pose => pose != null).OrderBy(pose => pose.SiblingIndex))
                pose.RestoreSibling();
            _mobileInteractPose?.Restore();
        }

        private void SetSlotLabels(int index, bool restore)
        {
            if (_slotLabels[index] == null) return;
            foreach (LabelVisibility label in _slotLabels[index])
                SetActive(label.Object, restore && label.WasActive);
        }

        private void RenderPresentation()
        {
            bool desktop = _mode == LayoutMode.Desktop;
            // 容器持续激活，隐藏通过 CanvasGroup；不停止 SenseToggleButton 的监听和同步。
            if (_mobileContainer != null) SetActive(_mobileContainer.gameObject, true);
            SetGroup(_mobileGroup, !desktop && _expanded && !_talking ? 1f : 0f,
                !desktop && _expanded && !_talking && _visible && CanOperate());
            SetActive(_mobileHandle, !desktop && _anySense);
            if (_mobileButton != null) _mobileButton.interactable = CanOperate();
            SetActive(_desktopRoot, desktop);
            SetActive(_desktopSelected, desktop);
            SetActive(_mobileSelected, !desktop);
            SetActive(_keyHint, desktop && _anySense && !_talking && _visible);
            for (int i = 0; i < Kinds.Length; i++)
            {
                bool unlocked = _senses != null && _senses.IsUnlocked(Kinds[i]);
                bool enabled = unlocked && _senses.IsEnabled(Kinds[i]);
                if (i < _keyItems.Length) SetActive(_keyItems[i], unlocked);
                if (i < _keyIcons.Length && _keyIcons[i] != null)
                {
                    Sprite sprite = enabled ? (i < _keyOnSprites.Length ? _keyOnSprites[i] : null) :
                        (i < _keyOffSprites.Length ? _keyOffSprites[i] : null);
                    if (sprite != null && _keyIcons[i].sprite != sprite) _keyIcons[i].sprite = sprite;
                }
                if (i < _keyStates.Length && _keyStates[i] != null) _keyStates[i].text = enabled ? "开" : "关";
            }
            if (desktop) RenderTrays();
        }

        private void RenderTrays()
        {
            bool leftUnlocked = _senses != null && (_senses.IsUnlocked(SenseKind.Vision) || _senses.IsUnlocked(SenseKind.Hearing));
            bool rightUnlocked = _senses != null && (_senses.IsUnlocked(SenseKind.Touch) || _senses.IsUnlocked(SenseKind.Smell));
            bool operate = CanOperate() && _visible && !_talking;
            RenderTray(_leftBody, _leftGroup, _leftHandle, _leftChevron, _leftButton, true,
                _leftDragging ? _leftDragProgress : _leftMotion.Value, _leftExpanded && !_talking, leftUnlocked, operate);
            RenderTray(_rightBody, _rightGroup, _rightHandle, _rightChevron, _rightButton, false,
                _rightDragging ? _rightDragProgress : _rightMotion.Value, _rightExpanded && !_talking, rightUnlocked, operate);
        }

        private void RenderTray(RectTransform body, CanvasGroup group, RectTransform handle, TMP_Text chevron, Button button,
            bool isLeft, float progress, bool expanded, bool hasSense, bool operate)
        {
            float sign = isLeft ? 1f : -1f;
            if (body != null)
            {
                SetActive(body.gameObject, true);
                Vector2 position = body.anchoredPosition;
                position.x = sign * (_bodyEdgeOffset - _traySlidePixels * (1f - progress));
                body.anchoredPosition = position;
            }
            // 收起指令一到就停止命中，不等 0.22 秒退出动画完成。
            SetGroup(group, hasSense ? Mathf.Clamp01(progress) : 0f, hasSense && expanded && operate && progress > 0.01f && !(isLeft ? _leftDragging : _rightDragging));
            if (handle != null)
            {
                SetActive(handle.gameObject, hasSense);
                Vector2 position = handle.anchoredPosition;
                position.x = sign * Mathf.LerpUnclamped(_handleClosedOffset, _handleOpenOffset, progress);
                handle.anchoredPosition = position;
            }
            if (button != null) button.interactable = hasSense && operate;
            if (chevron != null) chevron.text = isLeft ? (expanded ? "‹" : "›") : (expanded ? "›" : "‹");
        }

        private bool CanOperate() => _hud != null && _hud.CanOperateTray;
        private static void SetGroup(CanvasGroup group, float alpha, bool interactable)
        {
            if (group == null) return;
            group.alpha = alpha;
            group.blocksRaycasts = interactable;
            group.interactable = interactable;
        }

        private static void SetActive(GameObject target, bool value)
        {
            if (target != null && target.activeSelf != value) target.SetActive(value);
        }

        private sealed class TrayMotion
        {
            public float Value { get; private set; }
            private float _from;
            private float _target;
            private float _elapsed;

            public void Reset(float value) { Value = _from = _target = value; _elapsed = 0f; }
            public void SetTarget(bool expanded)
            {
                float target = expanded ? 1f : 0f;
                if (Mathf.Approximately(target, _target)) return;
                _from = Value;
                _target = target;
                _elapsed = 0f;
            }

            public void Advance(float deltaTime, float duration)
            {
                if (Mathf.Approximately(Value, _target)) { Value = _target; return; }
                _elapsed += deltaTime;
                float t = duration <= 0f ? 1f : Mathf.Clamp01(_elapsed / duration);
                float ease;
                if (_target > _from)
                {
                    float shifted = t - 1f;
                    ease = 1f + 1.65f * shifted * shifted * shifted + 0.65f * shifted * shifted;
                }
                else ease = 1f - Mathf.Pow(1f - t, 3f);
                Value = t >= 1f ? _target : Mathf.LerpUnclamped(_from, _target, ease);
            }
        }

        private sealed class LabelVisibility
        {
            public readonly GameObject Object;
            public readonly bool WasActive;
            public LabelVisibility(GameObject target) { Object = target; WasActive = target.activeSelf; }
        }

        private sealed class RectPose
        {
            private readonly RectTransform _target;
            private readonly Transform _parent;
            private readonly int _sibling;
            private readonly Vector2 _anchorMin, _anchorMax, _pivot, _size;
            private readonly Vector3 _position, _scale;
            private readonly Quaternion _rotation;
            public int SiblingIndex => _sibling;
            public RectPose(RectTransform target)
            {
                _target = target;
                _parent = target.parent;
                _sibling = target.GetSiblingIndex();
                _anchorMin = target.anchorMin;
                _anchorMax = target.anchorMax;
                _pivot = target.pivot;
                _size = target.sizeDelta;
                _position = target.anchoredPosition3D;
                _scale = target.localScale;
                _rotation = target.localRotation;
            }
            public void Restore()
            {
                RestoreRect();
                RestoreSibling();
            }
            public void RestoreRect()
            {
                if (_target == null) return;
                _target.SetParent(_parent, false);
                _target.anchorMin = _anchorMin;
                _target.anchorMax = _anchorMax;
                _target.pivot = _pivot;
                _target.sizeDelta = _size;
                _target.anchoredPosition3D = _position;
                _target.localScale = _scale;
                _target.localRotation = _rotation;
            }
            public void RestoreSibling()
            {
                if (_target != null) _target.SetSiblingIndex(_sibling);
            }
        }
    }
}
