using Perception.Senses;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Perception.World
{
    /// <summary>第一关阳光的轻微摆动与可见性；不改变碰撞、感官状态或世界时间。</summary>
    [DisallowMultipleComponent]
    public sealed class CourtyardSunlight : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private Camera _camera;
        [SerializeField] private Light2D[] _lights = new Light2D[0];
        [SerializeField] private Light2D[] _dappleLights = new Light2D[0];
        [SerializeField] private Volume _volume;
        [SerializeField] private Bounds _worldBounds = new Bounds(new Vector3(0, -1, 0), new Vector3(29, 47, 100));
        [SerializeField, Range(0f, 0.15f)] private float _driftDistance = 0.055f;
        [SerializeField, Range(0f, 1f)] private float _driftSpeed = 0.22f;
        [SerializeField, Range(0f, 0.2f)] private float _intensityVariation = 0.055f;
        private Vector3[] _positions;
        private float[] _intensities;
        private bool _visible;
        public int DappleCount => _dappleLights.Length;
        public bool LightingVisible => _visible;

        private void Awake()
        {
            _positions = new Vector3[_dappleLights.Length];
            _intensities = new float[_dappleLights.Length];
            for (int i = 0; i < _dappleLights.Length; i++)
            {
                if (_dappleLights[i] == null) continue;
                _positions[i] = _dappleLights[i].transform.localPosition;
                _intensities[i] = _dappleLights[i].intensity;
            }
        }

        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnSenseChanged;
            RefreshVisibility();
        }
        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            SetVisible(false);
            if (_positions == null) return;
            for (int i = 0; i < _dappleLights.Length; i++)
            {
                if (_dappleLights[i] == null) continue;
                _dappleLights[i].transform.localPosition = _positions[i];
                _dappleLights[i].intensity = _intensities[i];
            }
        }
        private void OnSenseChanged(SenseChange change) => RefreshVisibility();
        private void RefreshVisibility() => SetVisible(_senses != null && _senses.IsEnabled(SenseKind.Vision));
        private void SetVisible(bool value)
        {
            _visible = value;
            foreach (var light in _lights) if (light != null) light.enabled = value;
            RefreshVolume();
        }
        private void RefreshVolume()
        {
            if (_volume == null) return;
            Vector3 point = _camera != null ? _camera.transform.position : Vector3.zero;
            point.z = 0f;
            // 同一场景包含多个关卡，离开第一关后不把阳光后处理带到其他主题。
            _volume.weight = _visible && _worldBounds.Contains(point) ? 1f : 0f;
        }
        private void LateUpdate()
        {
            RefreshVolume();
            if (!_visible || _positions == null) return;
            float clock = Time.time * _driftSpeed;
            for (int i = 0; i < _dappleLights.Length; i++)
            {
                var light = _dappleLights[i];
                if (light == null) continue;
                float phase = i * 2.399963f;
                light.transform.localPosition = _positions[i] + new Vector3(Mathf.Sin(clock + phase), Mathf.Cos(clock * 0.77f + phase), 0f) * _driftDistance;
                light.intensity = _intensities[i] * (1f + Mathf.Sin(clock * 0.61f + phase) * _intensityVariation);
            }
        }
    }
}
