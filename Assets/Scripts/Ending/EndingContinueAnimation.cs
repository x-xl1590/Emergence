using Perception.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>继续按钮的循环流彩与按下反馈；原 Button 在有效松开时提交继续。</summary>
    [DisallowMultipleComponent]
    public sealed class EndingContinueAnimation : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, ISubmitHandler
    {
        private Button _button;
        [SerializeField] private RectTransform _visual;
        [SerializeField] private RawImage _border, _label;
        private EndingView.ButtonMotionSettings _motion = new EndingView.ButtonMotionSettings();
        public void ConfigureMotion(EndingView.ButtonMotionSettings settings) => _motion = settings ?? new EndingView.ButtonMotionSettings();
        private Material _borderMaterial, _textMaterial;
        private AudioSource _audio;
        private bool _ready, _held;
        private float _feedbackTime = 1f;

        public void Initialize()
        {
            if (_ready) return;
            _button = GetComponent<Button>();
            var hit = GetComponent<Image>();
            var border = Resources.Load<Texture2D>("EndingContinue/Border");
            var text = Resources.Load<Texture2D>("EndingContinue/Label");
            var shader = Resources.Load<Shader>("EndingContinue/FlowColor");
            var clip = Resources.Load<AudioClip>("EndingContinue/StarPress");
            if (_button == null || hit == null || border == null || text == null || shader == null || clip == null)
            { Debug.LogError("继续按钮流彩资源或组件缺失，保留原按钮。", this); return; }
            if (_visual == null)
            {
                foreach (Transform child in transform) child.gameObject.SetActive(false);
                hit.color = Color.clear;
                hit.raycastTarget = true;
                ((RectTransform)transform).sizeDelta = new Vector2(520f, 120f);
                var root = new GameObject("Continue Flow 流彩表现", typeof(RectTransform));
                root.transform.SetParent(transform, false);
                _visual = (RectTransform)root.transform;
                _border = Layer("Border 循环流彩", border);
                _label = Layer("Label 流彩文字", text);
            }
            _button.targetGraphic = hit;
            _button.transition = Selectable.Transition.None;
            _borderMaterial = _border.material != null && _border.material.shader == shader ? new Material(_border.material) : new Material(shader);
            _textMaterial = _label.material != null && _label.material.shader == shader ? new Material(_label.material) : new Material(shader);
            _textMaterial.SetFloat("_Mode", 1f);
            _border.material = _borderMaterial;
            _label.material = _textMaterial;
            // 音源留在常驻 Canvas，松开隐藏按钮也不会截断星光尾音。
            var canvas = GetComponentInParent<Canvas>();
            _audio = (canvas != null ? canvas.gameObject : transform.parent.gameObject).AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.loop = false;
            _audio.spatialBlend = 0f;
            _audio.ignoreListenerPause = true;
            _audio.clip = clip;
            _ready = true;
        }

        private RawImage Layer(string layerName, Texture2D texture)
        {
            var layer = new GameObject(layerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            layer.transform.SetParent(_visual, false);
            var image = layer.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(805f, 452.8125f);
            image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -6f);
            return image;
        }

        private void Update()
        {
            if (!_ready) return;
            float time = Time.unscaledTime;
            _borderMaterial.SetFloat("_FlowTime", time);
            _textMaterial.SetFloat("_FlowTime", time);
            _feedbackTime += Time.unscaledDeltaTime;
            float bounce = Mathf.Sin(_feedbackTime * 24f) * Mathf.Exp(-_feedbackTime * 9f) * .07f;
            float idle = Mathf.Sin(time * 2f) * .012f;
            float press = _held ? -.045f : 0f;
            _visual.localScale = new Vector3(1f + idle + bounce + press, 1f - idle - bounce - press, 1f);
            float idleSway = Mathf.Sin(time * Mathf.Max(0f, _motion.SwaySpeed));
            float clickSway = Mathf.Sin(_feedbackTime * 28f) * Mathf.Exp(-_feedbackTime * 8f);
            float sway = idleSway * _motion.SwayDistance + clickSway * _motion.ClickDistance;
            _visual.anchoredPosition = new Vector2(sway, 0f);
            _visual.localRotation = Quaternion.Euler(0f, 0f, idleSway * _motion.SwayAngle + clickSway * _motion.ClickAngle);
        }

        private void Press()
        {
            if (!_ready || !_button.IsInteractable()) return;
            _audio.volume = AudioPreferences.Effects * .7f;
            _audio.Play();
            _held = true;
            _feedbackTime = 0f;
            _visual.localScale = new Vector3(.955f, 1.045f, 1f);
        }

        private void Release() { _held = false; _feedbackTime = 0f; }
        private void OnEnable() { _held = false; _feedbackTime = 1f; }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) Press(); }
        public void OnPointerUp(PointerEventData data) => Release();
        public void OnPointerExit(PointerEventData data) => Release();
        public void OnSubmit(BaseEventData data) { Press(); Release(); }
        private void OnDisable()
        {
            Release();
            if (_visual == null) return;
            _visual.localScale = Vector3.one;
            _visual.anchoredPosition = Vector2.zero;
            _visual.localRotation = Quaternion.identity;
        }
        private void OnDestroy()
        {
            if (_borderMaterial != null) Destroy(_borderMaterial);
            if (_textMaterial != null) Destroy(_textMaterial);
            if (_audio != null) Destroy(_audio);
        }
    }
}
