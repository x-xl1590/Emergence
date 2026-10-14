using UnityEngine;

namespace Perception.World
{
    /// <summary>只移动图片子对象；摆动、旋转和轻碎散都不影响弹丸命中路径。</summary>
    [DisallowMultipleComponent]
    public sealed class AmbientProjectileVisual : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _image;
        [Tooltip("图片的基准世界尺寸，不改变弹丸 Hit Radius。")]
        [SerializeField] private Vector2 _dimensions = new Vector2(0.09f, 0.18f);
        [Tooltip("图片初始角度范围；雨滴可设为相同角度，花瓣和雪花可随机。")]
        [SerializeField] private Vector2 _initialAngleRange = new Vector2(0f, 360f);
        [SerializeField, Min(0f)] private float _swayAmplitude = 0.035f;
        [SerializeField, Min(0f)] private float _swayFrequency = 0.7f;
        [SerializeField, Min(0.01f)] private float _scatterLifetime = 0.24f;
        [SerializeField, Min(0f)] private float _scatterDistance = 0.12f;
        private readonly SpriteRenderer[] _fragments = new SpriteRenderer[3];
        private WorldVisualGroup _group;
        private Color _tint;
        private Vector3 _scale;
        private float _age, _phase, _spin, _angle, _brokenAt;
        private bool _broken;
        private StarProjectileVisual _star;

        private void Awake() => TryGetComponent(out _star);

        public void Begin(WorldVisualGroup group, Sprite sprite, Color tint, float scale, float spin)
        {
            _group = group;
            if (_image == null) return;
            if (sprite != null) _image.sprite = sprite;
            _tint = tint;
            _image.color = tint;
            Vector2 spriteSize = _image.sprite != null ? (Vector2)_image.sprite.bounds.size : Vector2.one;
            _scale = new Vector3(_dimensions.x / Mathf.Max(0.001f, spriteSize.x),
                _dimensions.y / Mathf.Max(0.001f, spriteSize.y), 1f) * scale;
            _image.transform.localScale = _scale;
            _age = 0f;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            _angle = Random.Range(Mathf.Min(_initialAngleRange.x, _initialAngleRange.y), Mathf.Max(_initialAngleRange.x, _initialAngleRange.y));
            _spin = spin;
            _image.enabled = true;
            Register(_image);
            if (_star != null && _star.isActiveAndEnabled) _star.Begin(_image, group, tint);
        }

        private void CreateFragments()
        {
            // 密集天气的大多数弹丸自然消失；只有撞箱时才创建碎片，避免每颗预建三个 Renderer。
            if (_image == null || _fragments[0] != null) return;
            for (int i = 0; i < _fragments.Length; i++)
            {
                var item = new GameObject("Soft Fragment " + i, typeof(SpriteRenderer));
                item.transform.SetParent(transform, false);
                var renderer = item.GetComponent<SpriteRenderer>();
                renderer.sprite = _image.sprite;
                renderer.sharedMaterial = _image.sharedMaterial;
                renderer.sortingOrder = _image.sortingOrder;
                renderer.color = _tint;
                renderer.enabled = false;
                _fragments[i] = renderer;
                Register(renderer);
            }
        }

        private void Register(Renderer renderer)
        {
            if (_group != null) _group.Register(renderer);
            else renderer.forceRenderingOff = true;
        }

        private void Update()
        {
            if (_image == null) return;
            if (_star != null && _star.isActiveAndEnabled) return;
            _age += Time.deltaTime;
            if (!_broken)
            {
                _image.transform.localPosition = Vector3.right * (_swayAmplitude * Mathf.Sin(_phase + _age * _swayFrequency * Mathf.PI * 2f));
                _image.transform.localRotation = Quaternion.Euler(0, 0, _angle + _spin * _age);
                return;
            }
            float t = Mathf.Clamp01((_age - _brokenAt) / Mathf.Max(0.01f, _scatterLifetime));
            for (int i = 0; i < _fragments.Length; i++)
            {
                var fragment = _fragments[i];
                if (fragment == null) continue;
                float angle = _phase + i * Mathf.PI * 2f / _fragments.Length;
                fragment.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (_scatterDistance * t);
                fragment.transform.localScale = _scale * (0.45f * (1f - t * 0.4f));
                fragment.transform.localRotation = Quaternion.Euler(0, 0, _angle + i * 70f + _spin * t);
                var color = _tint;
                color.a *= (1f - t) * 0.5f;
                fragment.color = color;
            }
        }
        public float BreakApart()
        {
            if (_star != null && _star.isActiveAndEnabled)
            {
                _star.Dissolve(true);
                return 0f;
            }
            CreateFragments();
            _broken = true;
            _brokenAt = _age;
            if (_image != null) _image.enabled = false;
            foreach (var fragment in _fragments) if (fragment != null) fragment.enabled = true;
            // 立即给碎片设置小尺寸，避免等待下一 Update 时出现一帧原尺寸图像。
            foreach (var fragment in _fragments) if (fragment != null) fragment.transform.localScale = _scale * 0.45f;
            return Mathf.Max(0.01f, _scatterLifetime);
        }
        public void Finish(bool impact)
        {
            // 原雨雪花瓣保持直接回收；只有星芒补充不带碰撞的结束粒子。
            if (_star != null && _star.isActiveAndEnabled) _star.Dissolve(impact);
        }
        private void OnDestroy()
        {
            if (_group == null) return;
            _group.Unregister(_image);
            foreach (var fragment in _fragments) _group.Unregister(fragment);
        }
    }
}
