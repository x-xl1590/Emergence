using System.Collections;
using Perception.Audio;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Perception.Ending
{
    /// <summary>放弃与确认共用的点击表现；提交选择仍由 EndingView 负责。</summary>
    [DisallowMultipleComponent]
    public sealed class EndingAbandonAnimation : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField, Min(1f)] private float _framesPerSecond = 9f;
        private readonly Texture2D[] _frames = new Texture2D[4];
        [SerializeField] private RawImage _blood, _label, _confirm;
        [SerializeField] private RectTransform _visual;
        private EndingView.ButtonMotionSettings _motion = new EndingView.ButtonMotionSettings();
        public void ConfigureMotion(EndingView.ButtonMotionSettings settings) => _motion = settings ?? new EndingView.ButtonMotionSettings();
        private SfxManager _sfx;
        private bool _initialized, _confirmation, _playing, _held;
        private float _feedbackTime = 1f;
        public bool Ready => _initialized;
        public int VisibilityVersion { get; private set; }

        // 显式初始化兼容初始隐藏的按钮，不依赖两个对象的 Awake 顺序。
        public void Initialize(bool confirmation)
        {
            if (_initialized) return;
            _confirmation = confirmation;
            for (int i = 0; i < 4; i++)
                _frames[i] = Resources.Load<Texture2D>("EndingAbandon/Frame" + i);
            var label = Resources.Load<Texture2D>("EndingAbandon/Label");
            var confirm = Resources.Load<Texture2D>("EndingAbandon/Confirm");
            var button = GetComponent<Button>();
            var hitArea = transform as RectTransform;
            var hitImage = GetComponent<Image>();
            if (label == null || (confirmation && confirm == null) ||
                System.Array.Exists(_frames, frame => frame == null) ||
                button == null || hitArea == null || hitImage == null)
            {
                Debug.LogError("放弃按钮素材或组件缺失，保留原界面。", this);
                return;
            }
            if (_visual == null)
            {
                foreach (Transform child in transform) child.gameObject.SetActive(false);
                hitImage.color = Color.clear;
                hitImage.raycastTarget = true;
                hitArea.sizeDelta = new Vector2(hitArea.sizeDelta.x, 200f);
                hitArea.anchoredPosition += new Vector2(0f, -65f);
                var root = new GameObject("Click Visual 点击表现", typeof(RectTransform));
                root.transform.SetParent(transform, false);
                _visual = (RectTransform)root.transform;
                _blood = CreateLayer("Blood 点击四帧");
                _label = CreateLayer("Label 放弃文字");
                _label.texture = label;
                if (confirmation)
                {
                    _confirm = CreateLayer("Confirm 确认文字");
                    _confirm.texture = confirm;
                    _confirm.rectTransform.anchoredPosition = new Vector2(0f, 65f);
                }
            }
            // 不让 Selectable 的渐变与演出闪烁竞争同一颜色。
            button.targetGraphic = hitImage;
            button.transition = Selectable.Transition.None;
            _sfx = FindObjectOfType<SfxManager>();
            _initialized = true;
            ResetVisual();
        }

        private RawImage CreateLayer(string layerName)
        {
            var layer = new GameObject(layerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            layer.transform.SetParent(_visual, false);
            var image = layer.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.rectTransform.sizeDelta = new Vector2(529f, 297.5625f);
            return image;
        }

        public IEnumerator PlayClick()
        {
            if (!_initialized) yield break;
            // 菜单反馈不依赖感官开关，暂停时也可听到；音量仍由原音效设置控制。
            if (_sfx != null) _sfx.PlayOneShot(_confirmation ? "UI_CONFIRM" : "UI_TAP_01", this, true, true);
            float duration = 4f / Mathf.Max(1f, _framesPerSecond);
            float elapsed = 0f;
            int version = VisibilityVersion;
            _playing = true;
            _blood.enabled = true;
            while (elapsed < duration && isActiveAndEnabled && version == VisibilityVersion)
            {
                int frame = Mathf.Min(3, Mathf.FloorToInt(elapsed * Mathf.Max(1f, _framesPerSecond)));
                _blood.texture = _frames[frame];
                // Frame0 已带文字，其余帧使用透明文字层。
                _label.enabled = frame != 0;
                float progress = elapsed / duration;
                float blink = Mathf.FloorToInt(progress * 6f) % 2 == 0 ? 1f : .4f;
                _label.color = new Color(1f, 1f, 1f, blink);
                // 合成帧通过自身透明度闪烁；另外三帧只闪文字。
                _blood.color = new Color(1f, 1f, 1f, frame == 0 ? blink : 1f);
                if (_confirm != null) _confirm.color = new Color(1f, 1f, 1f, blink);
                float squash = -.14f * Mathf.Cos(progress * Mathf.PI * 4f) * Mathf.Exp(-progress * 4f);
                _visual.localScale = new Vector3(1f + squash, 1f - squash, 1f);
                float sway = Mathf.Sin(progress * Mathf.PI * 6f) * Mathf.Exp(-progress * 3f);
                _visual.anchoredPosition = new Vector2(sway * _motion.ClickDistance, 0f);
                _visual.localRotation = Quaternion.Euler(0f, 0f, sway * _motion.ClickAngle);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            _playing = false;
            ResetVisual(3);
        }

        private void ResetVisual(int bloodFrame = 1)
        {
            if (!_initialized) return;
            // 默认带静态血迹，点击四帧结束保留末帧，不闪回空白。
            _blood.enabled = true;
            _blood.texture = _frames[bloodFrame];
            _blood.color = Color.white;
            _label.enabled = true;
            _label.color = Color.white;
            if (_confirm != null) _confirm.color = Color.white;
            _visual.localScale = Vector3.one;
            _visual.anchoredPosition = Vector2.zero;
            _visual.localRotation = Quaternion.identity;
        }

        private void Update()
        {
            if (!_initialized || _playing) return;
            _feedbackTime += Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            float bounce = Mathf.Sin(_feedbackTime * 24f) * Mathf.Exp(-_feedbackTime * 9f) * .07f;
            float idle = Mathf.Sin(t * 2f) * .012f;
            float press = _held ? -.045f : 0f;
            _visual.localScale = new Vector3(1f + idle + bounce + press, 1f - idle - bounce - press, 1f);
            _visual.anchoredPosition = new Vector2(Mathf.Sin(t * Mathf.Max(0f, _motion.SwaySpeed)) * _motion.SwayDistance, 0f);
            _visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.Max(0f, _motion.SwaySpeed)) * _motion.SwayAngle);
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !GetComponent<Button>().IsInteractable()) return;
            _held = true; _feedbackTime = 0f;
        }
        public void OnPointerUp(PointerEventData data) { _held = false; _feedbackTime = 0f; }
        public void OnPointerExit(PointerEventData data) { _held = false; }
        private void OnEnable() { _held = false; _feedbackTime = 1f; ResetVisual(); }
        private void OnDisable() { VisibilityVersion++; _held = false; _playing = false; ResetVisual(); }
    }
}
