using UnityEngine;

namespace Perception.UI
{
    /// <summary>只负责一个符号的笔画显现；时间、触发与感官状态由外部决定。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class SymbolStrokeReveal : MonoBehaviour
    {
        [SerializeField] private Texture2D _timeMap;
        [SerializeField] private Material _strokeMaterial;
        [SerializeField, Range(0f, 1f)] private float _previewProgress = 1f;
        private SpriteRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int MapId = Shader.PropertyToID("_TimeMap");

        public void Configure(Sprite sprite, Texture2D timeMap, Material material)
        {
            _timeMap = timeMap;
            _strokeMaterial = material;
            GetComponent<SpriteRenderer>().sprite = sprite;
            SetProgress(_previewProgress);
        }

        private void Awake() => SetProgress(0f);
        private void OnValidate() => SetProgress(_previewProgress);

        public void SetProgress(float progress, float opacity = 1f)
        {
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            if (_properties == null) _properties = new MaterialPropertyBlock();
            if (_strokeMaterial != null) _renderer.sharedMaterial = _strokeMaterial;
            // 每个实例独立进度，不复制材质，也不修改共享资产。
            _renderer.GetPropertyBlock(_properties);
            _properties.SetTexture(MapId, _timeMap != null ? _timeMap : Texture2D.blackTexture);
            _properties.SetFloat(ProgressId, Mathf.Clamp01(progress));
            _properties.SetFloat(OpacityId, Mathf.Clamp01(opacity));
            _renderer.SetPropertyBlock(_properties);
        }
    }
}
