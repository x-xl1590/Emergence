using System.Collections.Generic;
using Perception.Senses;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Perception.World
{
    /// <summary>同一组参数驱动地面/人物的真实受光与上层薄雾，不改变游戏规则。</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CourtyardSunShafts : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private WorldVisualGroup _worldVisuals;
        [SerializeField] private Camera _camera;
        [SerializeField] private Light2D _ambient;
        [SerializeField] private Light2D[] _beams = new Light2D[0];
        [SerializeField] private Renderer _fogRenderer;
        [SerializeField] private Volume _volume;
        [SerializeField] private SpriteRenderer _playerRenderer;
        [SerializeField] private Material _playerLitMaterial;
        [SerializeField] private Material _playerOutsideMaterial;
        [Header("光带和雾气共用的世界坐标")]
        [SerializeField] private Vector2 _origin = Vector2.zero;
        [SerializeField] private Vector2 _direction = new Vector2(0.42f, -0.9075f);
        [SerializeField] private Vector4 _bounds = new Vector4(-15f, -25f, 15f, 24f);
        [SerializeField, Min(1f)] private float _spacing = 5.5f;
        [SerializeField, Min(0.1f)] private float _width = 1.55f;
        [SerializeField, Range(0.05f, 2f)] private float _softEdge = 0.65f;
        [Header("暗部底光与长条阳光")]
        [SerializeField, Range(0.1f, 1.5f)] private float _ambientIntensity = 0.54f;
        [SerializeField, Range(0f, 2f)] private float _sunIntensity = 0.30f;
        [SerializeField] private Color _ambientColor = new Color(0.88f, 0.94f, 1f);
        [SerializeField] private Color _sunColor = new Color(1f, 0.95f, 0.79f);
        [Header("最上层空气感（不盖 HUD）")]
        [SerializeField, Range(0f, 0.3f)] private float _shaftOpacity = 0.05f;
        [SerializeField, Range(0f, 0.1f)] private float _mistOpacity = 0.005f;
        private MaterialPropertyBlock _block;
        private bool _dirty = true;
        private bool _registered;
        private bool _visible;
        private bool[] _validBeams;
        public Light2D Ambient => _ambient;
        public Light2D[] BeamLights => _beams;
        public Renderer FogRenderer => _fogRenderer;
        public bool LightingVisible => _visible;

        private void OnEnable()
        {
            if (Application.isPlaying && _senses != null) _senses.Changed += OnSenseChanged;
            if (Application.isPlaying && _worldVisuals != null && _fogRenderer != null)
            {
                _worldVisuals.Register(_fogRenderer);
                _registered = true;
            }
            _dirty = true;
            // 等场景内 Light2D 自身完成注册，再在 Update 统一刷新表现。
        }
        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_registered && _worldVisuals != null) _worldVisuals.Unregister(_fogRenderer);
            _registered = false;
            SetVisible(false);
            if (Application.isPlaying && _playerRenderer != null && _playerOutsideMaterial != null)
                _playerRenderer.sharedMaterial = _playerOutsideMaterial;
        }
        private void OnValidate() => _dirty = true;
        private void OnSenseChanged(SenseChange change) => RefreshVisibility();
        private void Update()
        {
            if (_dirty) ApplySettings();
            RefreshVolume();
        }
        private void LateUpdate()
        {
            // 旧整合场景仍包含多关；离开庭院恢复原人物材质，避免其他关卡没有本组灯时变黑。
            if (!Application.isPlaying || _playerRenderer == null) return;
            Vector3 point = _playerRenderer.transform.position;
            bool inside = point.x >= _bounds.x && point.x <= _bounds.z && point.y >= _bounds.y && point.y <= _bounds.w;
            Material desired = inside ? _playerLitMaterial : _playerOutsideMaterial;
            if (desired != null && _playerRenderer.sharedMaterial != desired) _playerRenderer.sharedMaterial = desired;
        }

        public void ApplySettings()
        {
            _dirty = false;
            Vector2 direction = _direction.sqrMagnitude > 0.01f ? _direction.normalized : Vector2.down;
            Vector2 across = new Vector2(-direction.y, direction.x);
            _validBeams = new bool[_beams.Length];
            if (_ambient != null)
            {
                _ambient.color = _ambientColor;
                _ambient.intensity = _ambientIntensity;
                _ambient.SetShapePath(new[] { new Vector3(_bounds.x, _bounds.y), new Vector3(_bounds.z, _bounds.y),
                    new Vector3(_bounds.z, _bounds.w), new Vector3(_bounds.x, _bounds.w) });
            }
            for (int i = 0; i < _beams.Length; i++)
            {
                var light = _beams[i];
                if (light == null) continue;
                Vector2 center = _origin + across * ((i - _beams.Length / 2) * Mathf.Max(1f, _spacing));
                Vector2 side = across * _width * 0.5f;
                Vector2 length = direction * 90f;
                var polygon = new List<Vector2> { center - length - side, center + length - side,
                    center + length + side, center - length + side };
                polygon = Clip(polygon, 0, _bounds.x, true);
                polygon = Clip(polygon, 0, _bounds.z, false);
                polygon = Clip(polygon, 1, _bounds.y, true);
                polygon = Clip(polygon, 1, _bounds.w, false);
                _validBeams[i] = polygon.Count >= 3;
                if (!_validBeams[i]) { light.intensity = 0f; continue; }
                var path = new Vector3[polygon.Count];
                for (int p = 0; p < path.Length; p++) path[p] = polygon[p];
                light.SetShapePath(path);
                light.shapeLightFalloffSize = _softEdge;
                light.color = _sunColor;
                light.intensity = _sunIntensity;
            }
            if (_fogRenderer != null)
            {
                if (_block == null) _block = new MaterialPropertyBlock();
                _fogRenderer.GetPropertyBlock(_block);
                _block.SetVector("_BeamDirection", new Vector4(direction.x, direction.y, 0, 0));
                _block.SetVector("_Origin", new Vector4(_origin.x, _origin.y, 0, 0));
                _block.SetVector("_BoundsMinMax", _bounds);
                _block.SetFloat("_Spacing", _spacing);
                _block.SetFloat("_Width", _width);
                _block.SetFloat("_Feather", _softEdge);
                _block.SetFloat("_Intensity", _shaftOpacity);
                _block.SetFloat("_FogAmount", _mistOpacity);
                _fogRenderer.SetPropertyBlock(_block);
            }
            RefreshVisibility();
        }

        private void RefreshVisibility() => SetVisible(!Application.isPlaying || (_senses != null && _senses.IsEnabled(SenseKind.Vision)));
        private void SetVisible(bool visible)
        {
            _visible = visible;
            // 感官显隐只调整强度，不在 ExecuteAlways 生命周期中重入 URP 灯光注册。
            if (_ambient != null) _ambient.intensity = visible ? _ambientIntensity : 0f;
            for (int i = 0; i < _beams.Length; i++)
                if (_beams[i] != null) _beams[i].intensity = visible && _validBeams != null && i < _validBeams.Length && _validBeams[i] ? _sunIntensity : 0f;
            if (_fogRenderer != null) _fogRenderer.enabled = visible;
            RefreshVolume();
        }
        private void RefreshVolume()
        {
            if (_volume == null) return;
            Vector3 point = _camera != null ? _camera.transform.position : Vector3.zero;
            bool inside = point.x >= _bounds.x && point.x <= _bounds.z && point.y >= _bounds.y && point.y <= _bounds.w;
            _volume.weight = _visible && (!Application.isPlaying || inside) ? 1f : 0f;
        }
        private static List<Vector2> Clip(List<Vector2> source, int axis, float boundary, bool greater)
        {
            var result = new List<Vector2>();
            if (source.Count == 0) return result;
            Vector2 previous = source[source.Count - 1];
            bool previousInside = greater ? previous[axis] >= boundary : previous[axis] <= boundary;
            foreach (Vector2 current in source)
            {
                bool inside = greater ? current[axis] >= boundary : current[axis] <= boundary;
                if (inside != previousInside)
                {
                    float t = (boundary - previous[axis]) / (current[axis] - previous[axis]);
                    result.Add(Vector2.LerpUnclamped(previous, current, t));
                }
                if (inside) result.Add(current);
                previous = current;
                previousInside = inside;
            }
            return result;
        }
    }
}
