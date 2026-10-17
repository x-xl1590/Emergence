using Perception.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>标题制作名单的显示与返回；不改变新游戏、存档和关卡流程。</summary>
    [DisallowMultipleComponent]
    public sealed class CreditsPanel : MonoBehaviour
    {
        [SerializeField] private Button _entry;
        [SerializeField] private Button _close;
        [SerializeField] private GameObject _root;
        [SerializeField] private TMP_Text _content;
        [SerializeField] private SaveMenuController _titleMenu;
        [SerializeField] private Texture2D _entryIcon;
        [SerializeField, TextArea(12, 28)] private string _credits =
            "程序\n天下无双并且燃烧青春的热血且充满斗志的程序天尊——【尊下一式】桑\n\n美术\n来自卢浮宫的超强意识流艺术家虽然中期离开了但是我们还记得你——【芥岛】\n\n即使是在黑夜里也仍然闪耀的太阳画师又是激昂迸发感情充沛的文案【热风】\n\n对我来说知性优雅的总之很Q的师父我已急哭但是仔细看了看聚光灯的学生团队报名是支持应届生不幸中的万幸对我很好然后温婉尔雅有事真上的行动派主美【阿妍】\n\nUI\n阿妍\n\n策划\n巴拉巴拉瞒着其他人在这里莫名其妙记录一堆感情什么的神人策划下次要努力——喝彩";
        private ScrollRect _scroll;
        private RectTransform _panel, _viewport, _entryRect;
        private RawImage _icon;
        private Image _heading;
        private Vector2 _lastSize;



        public bool IsOpen => _root != null && _root.activeInHierarchy;
        public GameObject NavigationRoot => IsOpen ? _root : null;
        public Button Entry => _entry;

        private void Awake()
        {
            EnsureView();
            if (_root != null) _root.SetActive(false);
        }

        private void OnEnable()
        {
            if (_entry != null) _entry.onClick.AddListener(Open);
            if (_close != null) _close.onClick.AddListener(Close);
        }

        private void OnDisable()
        {
            if (_entry != null) _entry.onClick.RemoveListener(Open);
            if (_close != null) _close.onClick.RemoveListener(Close);
            if (_root != null) _root.SetActive(false);
        }

        private void Update()
        {
            UpdateLayout();
            if (!IsOpen || !Application.isFocused) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            float direction = Perception.Player.GamepadInput.Navigation.y;
            if (Input.GetKey(KeyCode.UpArrow)) direction = 1;
            if (Input.GetKey(KeyCode.DownArrow)) direction = -1;
            if (_scroll != null && Mathf.Abs(direction) > .1f)
            {
                float range = Mathf.Max(1, _content.rectTransform.rect.height - _viewport.rect.height);
                _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition + direction * 450f * Time.unscaledDeltaTime / range);
            }
        }

        public void Open()
        {
            if (!isActiveAndEnabled || _root == null) return;
            if (_titleMenu != null) _titleMenu.ClosePanels();
            if (_content != null) _content.text = _credits;
            EnsureView();
            _root.SetActive(true);
            Canvas.ForceUpdateCanvases();
            UpdateLayout(true);
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1f;
            _root.transform.SetAsLastSibling();
            if (EventSystem.current != null && _close != null)
                EventSystem.current.SetSelectedGameObject(_close.gameObject);
        }

        private void EnsureView()
        {
            if (_scroll != null || _entry == null || _root == null || _content == null) return;
            _entryRect = (RectTransform)_entry.transform;
            if (_entryIcon != null)
            {
                foreach (Transform child in _entry.transform) child.gameObject.SetActive(false);
                var iconRect = NewRect("Credits Icon 制作名单", _entry.transform);
                iconRect.anchorMin = Vector2.zero; iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = iconRect.offsetMax = Vector2.zero;
                _icon = iconRect.gameObject.AddComponent<RawImage>();
                _icon.texture = _entryIcon; _icon.raycastTarget = false;
                _entry.targetGraphic = _icon;
                _entry.transition = Selectable.Transition.ColorTint;
                var colors = ColorBlock.defaultColorBlock;
                colors.highlightedColor = colors.selectedColor = new Color(.8f, 1f, 1f);
                colors.pressedColor = new Color(.55f, .8f, .8f); _entry.colors = colors;
            }
            // 原入口与返回事件保持；模态使用不透明底色，不透出可读的标题按钮。
            var dim = _root.GetComponent<Image>(); if (dim != null) dim.color = new Color(.025f, .07f, .08f, 1f);
            _panel = (RectTransform)_content.transform.parent;
            foreach (var image in _panel.GetComponentsInChildren<Image>(true))
                if (image.name.StartsWith("Heading")) { _heading = image; break; }
            _viewport = NewRect("Credits Reading Viewport", _panel);
            _viewport.anchorMin = Vector2.zero; _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(54, 118); _viewport.offsetMax = new Vector2(-54, -142);
            var hit = _viewport.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;
            _viewport.gameObject.AddComponent<RectMask2D>();
            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _viewport; _scroll.content = _content.rectTransform;
            _scroll.horizontal = false; _scroll.vertical = true; _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 45; _scroll.decelerationRate = .1f;
            _content.transform.SetParent(_viewport, false);
            var textRect = _content.rectTransform;
            textRect.anchorMin = new Vector2(0, 1); textRect.anchorMax = new Vector2(1, 1);
            textRect.pivot = new Vector2(.5f, 1); textRect.anchoredPosition = Vector2.zero;
            _content.text = _credits;
            _content.enableAutoSizing = false; _content.fontSize = 30;
            _content.enableWordWrapping = true; _content.alignment = TextAlignmentOptions.TopLeft;
            _content.overflowMode = TextOverflowModes.Overflow; _content.raycastTarget = false;
            _content.margin = new Vector4(4, 8, 8, 16); _content.lineSpacing = 10; _content.paragraphSpacing = 8;
            UpdateLayout(true);
        }

        private void UpdateLayout(bool force = false)
        {
            if (_panel == null || _entryRect == null) return;
            var canvas = _entry.GetComponentInParent<Canvas>(); if (canvas == null) return;
            var canvasRect = (RectTransform)canvas.transform;
            var size = canvasRect.rect.size;
            Rect safe = Screen.safeArea;
            var inset = new Vector2(size.x * safe.xMin / Mathf.Max(1, Screen.width), size.y * safe.yMin / Mathf.Max(1, Screen.height));
            _entryRect.anchorMin = _entryRect.anchorMax = _entryRect.pivot = Vector2.zero;
            _entryRect.sizeDelta = new Vector2(100, 100); _entryRect.anchoredPosition = inset + new Vector2(36, 36);
            var safeSize = new Vector2(size.x * safe.width / Mathf.Max(1, Screen.width), size.y * safe.height / Mathf.Max(1, Screen.height));
            var desired = new Vector2(Mathf.Max(320, Mathf.Min(1040, safeSize.x - 80)), Mathf.Max(400, Mathf.Min(900, safeSize.y - 48)));
            _panel.anchoredPosition = inset + safeSize * .5f - size * .5f;
            if (!force && _lastSize == desired) return;
            _lastSize = desired; _panel.sizeDelta = desired;
            if (_heading != null) _heading.rectTransform.anchoredPosition = new Vector2(0, desired.y * .5f - 76);
            if (_close != null) ((RectTransform)_close.transform).anchoredPosition = new Vector2(0, -desired.y * .5f + 62);
            float width = desired.x - 108;
            float height = _content.GetPreferredValues(_credits, width, Mathf.Infinity).y + 28;
            _content.rectTransform.sizeDelta = new Vector2(0, height);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform)); child.layer = parent.gameObject.layer;
            var rect = (RectTransform)child.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); return rect;
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
            if (EventSystem.current != null && _entry != null && _entry.isActiveAndEnabled)
                EventSystem.current.SetSelectedGameObject(_entry.gameObject);
        }
    }
}
