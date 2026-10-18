using UnityEngine;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>放弃按钮的独立边缘表现，不接收点击，不改变按钮或结局状态。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class EndingBloodBorder : MonoBehaviour
    {
        [SerializeField, Range(2f, 4f), Tooltip("边缘的基础厚度，单位为 Canvas 本地像素。")]
        private float _edgeWidth = 3f;
        [SerializeField, Range(0f, 6f), Tooltip("局部流血延伸的最大深度；只留在边缘，不填充按钮中心。")]
        private float _dripLength = 6f;

        private Image _image;
        private Material _material;
        private Material _previousMaterial;

        private void Awake() => CacheImage();

        private void OnEnable()
        {
            EnsureMaterial();
            ApplyAtTime(Time.unscaledTime);
        }

        private void Update()
        {
            if (_material != null) _material.SetFloat("_FlowTime", Time.unscaledTime);
        }

        /// <summary>接线入口只操作传入的表现 Image；原 Button 的事件和点击区域保持不变。</summary>
        public void Configure(Image image)
        {
            if (image == null || image.gameObject != gameObject)
            {
                Debug.LogError("EndingBloodBorder 必须挂在传入 Image 的同一对象。", this);
                return;
            }
            ReleaseMaterial();
            _image = image;
            _image.raycastTarget = false;
            if (isActiveAndEnabled) EnsureMaterial();
        }

        /// <summary>供编辑器预览按固定时间渲染；只用于本组件独享的临时材质。</summary>
        public void ApplyAtTime(float seconds)
        {
            EnsureMaterial();
            if (_material != null) _material.SetFloat("_FlowTime", seconds);
        }

        private void CacheImage()
        {
            if (_image == null) _image = GetComponent<Image>();
            if (_image != null) _image.raycastTarget = false;
        }

        private void EnsureMaterial()
        {
            CacheImage();
            if (_image == null || _material != null) return;
            var shader = Resources.Load<Shader>("UI/EndingBloodEdge");
            if (shader == null)
            {
                Debug.LogError("缺少 Resources/UI/EndingBloodEdge.shader，流血边缘暂不显示。", this);
                return;
            }
            _previousMaterial = _image.material;
            _material = new Material(shader) { name = "Ending Blood Edge (Instance)", hideFlags = HideFlags.HideAndDontSave };
            _material.SetFloat("_EdgeWidth", Mathf.Clamp(_edgeWidth, 2f, 4f));
            _material.SetFloat("_DripLength", Mathf.Clamp(_dripLength, 0f, 6f));
            _image.material = _material;
            UpdateRectSize();
        }

        private void OnRectTransformDimensionsChange() => UpdateRectSize();

        private void UpdateRectSize()
        {
            if (_material == null || _image == null) return;
            Rect rect = _image.rectTransform.rect;
            _material.SetVector("_RectSize", new Vector4(Mathf.Max(1f, rect.width), Mathf.Max(1f, rect.height), 0f, 0f));
        }

        private void OnDisable() => ReleaseMaterial();

        private void OnDestroy() => ReleaseMaterial();

        private void ReleaseMaterial()
        {
            if (_material == null) return;
            if (_image != null && _image.material == _material) _image.material = _previousMaterial;
            if (Application.isPlaying) Destroy(_material);
            else DestroyImmediate(_material);
            _material = null;
            _previousMaterial = null;
        }
    }
}
