using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>可调矩形发射区。保持总体方向，并限制密度和总数；不读取任何玩家感官。</summary>
    [DisallowMultipleComponent]
    public sealed class AmbientProjectileEmitter : MonoBehaviour
    {
        [SerializeField] private AmbientProjectile _prefab;
        [Tooltip("仅雨滴发射器开启，用于首次触觉受伤剧情；不改变伤害或天气规则。") ]
        [SerializeField] private bool _isRain;
        [SerializeField] private WorldVisualGroup _worldVisuals;
        [Tooltip("发射区的本地宽高；Scene 视图选中时显示。通常用较宽、较薄的区域保留空隙。")]
        [SerializeField] private Vector2 _areaSize = new Vector2(5f, 0.3f);
        [Tooltip("相对于发射器旋转的总体方向，弹丸生成后沿此方向直线移动。")]
        [SerializeField] private Vector2 _direction = Vector2.down;
        [SerializeField, Range(0f, 30f)] private float _directionSpread = 3f;
        [SerializeField] private Vector2 _intervalRange = new Vector2(0.7f, 1.1f);
        [Tooltip("每次同时发射的数量；增加密度时优先调整这里和 Interval Range，而不是只延长寿命。")]
        [SerializeField, Min(1)] private int _particlesPerEmission = 1;
        [SerializeField] private Vector2 _speedRange = new Vector2(0.7f, 1.1f);
        [SerializeField] private Vector2 _sizeRange = new Vector2(0.8f, 1.2f);
        [SerializeField] private Vector2 _spinRange = new Vector2(-25f, 25f);
        [SerializeField, Min(0.1f)] private float _lifetime = 12f;
        [Tooltip("新弹丸与现有飞行弹丸的最小生成距离；找不到空位时跳过本次发射。")]
        [SerializeField, Min(0f)] private float _minSpawnSeparation = 1f;
        [SerializeField, Min(1)] private int _maxAlive = 64;
        [Tooltip("可选多张花瓣、雨滴、雪花或星星图片；为空时沿用预制体的图片。")]
        [SerializeField] private Sprite[] _sprites = new Sprite[0];
        [SerializeField] private Color _tint = new Color(0.88f, 0.79f, 0.88f, 0.5f);
        [Tooltip("可选飞行范围，相对发射器的本地矩形；宽高均大于零时启用，避免天气飘到其他关卡。")]
        [SerializeField] private Vector2 _flightAreaSize;
        [SerializeField] private Vector2 _flightAreaOffset;
        private readonly List<AmbientProjectile> _live = new List<AmbientProjectile>();
        private float _nextEmission;
        public int AliveCount => _live.Count;
        public event System.Action<AmbientProjectile> Emitted;

        private void OnEnable() => _nextEmission = Time.time + Sample(_intervalRange, 0.02f);
        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            _live.RemoveAll(item => item == null);
            if (Time.time < _nextEmission) return;
            _nextEmission = Time.time + Sample(_intervalRange, 0.02f);
            for (int i = 0; i < Mathf.Max(1, _particlesPerEmission); i++) Emit();
        }
        public AmbientProjectile Emit()
        {
            if (!isActiveAndEnabled || _prefab == null || _worldVisuals == null || _live.Count >= Mathf.Max(1, _maxAlive)) return null;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 point = transform.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f) * Mathf.Abs(_areaSize.x),
                    Random.Range(-0.5f, 0.5f) * Mathf.Abs(_areaSize.y)));
                bool clear = true;
                foreach (var other in _live)
                    if (other != null && other.IsFlying && Vector2.Distance(point, other.transform.position) < _minSpawnSeparation) { clear = false; break; }
                if (!clear) continue;
                // 只继承位置与方向，不继承发射器的缩放，以免图片大小和命中半径一起失控。
                var projectile = Instantiate(_prefab, point, Quaternion.identity);
                var direction = _direction.sqrMagnitude > 0.0001f ? _direction.normalized : Vector2.down;
                Vector2 rotated = Quaternion.Euler(0, 0, transform.eulerAngles.z + Random.Range(-_directionSpread, _directionSpread)) * direction;
                Sprite sprite = _sprites != null && _sprites.Length > 0 ? _sprites[Random.Range(0, _sprites.Length)] : null;
                projectile.Launch(rotated * Sample(_speedRange, 0f), _lifetime, _worldVisuals, sprite, _tint,
                    Sample(_sizeRange, 0.01f), Random.Range(Mathf.Min(_spinRange.x, _spinRange.y), Mathf.Max(_spinRange.x, _spinRange.y)), _isRain);
                if (_flightAreaSize.x > 0f && _flightAreaSize.y > 0f)
                {
                    var center = transform.TransformPoint(_flightAreaOffset);
                    var half = _flightAreaSize * 0.5f;
                    var x = transform.TransformVector(new Vector3(half.x, 0f, 0f));
                    var y = transform.TransformVector(new Vector3(0f, half.y, 0f));
                    Vector2 extent = new Vector2(Mathf.Abs(x.x) + Mathf.Abs(y.x), Mathf.Abs(x.y) + Mathf.Abs(y.y));
                    projectile.SetFlightBounds(new Rect((Vector2)center - extent, extent * 2f));
                }
                _live.Add(projectile);
                Emitted?.Invoke(projectile);
                return projectile;
            }
            return null;
        }
        private static float Sample(Vector2 range, float min) => Random.Range(Mathf.Max(min, Mathf.Min(range.x, range.y)), Mathf.Max(min, Mathf.Max(range.x, range.y)));
        private void OnDestroy()
        {
            foreach (var projectile in _live) if (projectile != null) Destroy(projectile.gameObject);
        }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.7f, 0.85f, 1f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(Mathf.Abs(_areaSize.x), Mathf.Abs(_areaSize.y), 0));
            Vector3 direction = _direction.sqrMagnitude > 0 ? (Vector3)_direction.normalized : Vector3.down;
            Gizmos.DrawLine(Vector3.zero, direction);
            if (_flightAreaSize.x > 0f && _flightAreaSize.y > 0f)
            {
                Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.4f);
                Gizmos.DrawWireCube(_flightAreaOffset, _flightAreaSize);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
