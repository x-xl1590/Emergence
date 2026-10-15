using UnityEngine;

namespace Perception.World
{
    /// <summary>星芒主体闪烁、按真实位移留下尾迹；粒子是纯表现，亮核仍对应原弹丸命中位置。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AmbientProjectile))]
    public sealed class StarProjectileVisual : MonoBehaviour
    {
        [SerializeField] private Material _particleMaterial;
        [SerializeField] private Material _trailMaterial;
        [SerializeField, Min(.01f), Tooltip("流星光尾的宽度，外层柔光为此值的四倍；不改变命中半径。")] private float _tailWidth = .022f;
        [SerializeField, Min(.05f), Tooltip("真实路径保留时间；速度越快尾巴越长。")] private float _tailTime = .7f;
        [SerializeField, Min(.01f), Tooltip("沿实际移动路径每隔多少世界单位留下细尾迹。")] private float _trailSpacing = .045f;
        [SerializeField, Min(.05f)] private float _trailLifetime = .42f;
        [SerializeField, Range(0f, 1f), Tooltip("尾迹比危险星核更暗，不参与碰撞。")] private float _trailOpacity = .24f;
        [SerializeField, Range(0f, .3f)] private float _twinkleAmount = .12f;
        [SerializeField, Min(.1f)] private float _twinkleFrequency = 2.2f;
        [SerializeField, Range(0, 12)] private int _impactSparks = 6;
        private AmbientProjectile _projectile;
        private StarParticleField _field;
        private SpriteRenderer _image;
        private Color _tint;
        private Vector3 _baseScale;
        private Vector3 _lastPosition;
        private float _distanceRemainder;
        private float _age;
        private float _phase;
        private int _samples;
        private bool _ready;
        private bool _finished;
        private TrailRenderer _tailCore;
        private TrailRenderer _tailGlow;

        private void Awake() => _projectile = GetComponent<AmbientProjectile>();

        public void Begin(SpriteRenderer image, WorldVisualGroup group, Color tint)
        {
            _image = image;
            _tint = tint;
            _baseScale = image.transform.localScale;
            _lastPosition = transform.position;
            _distanceRemainder = 0f;
            _age = 0f;
            _phase = Random.value * Mathf.PI * 2f;
            _samples = 0;
            _finished = false;
            _ready = true;
            _field = StarParticleField.GetOrCreate(group, _particleMaterial);
            ReleaseTails();
            if (_field != null && _trailMaterial != null)
            {
                _tailGlow = _field.CreateTail(transform, _trailMaterial, _tailWidth * 4f, .32f, _tailTime);
                _tailCore = _field.CreateTail(transform, _trailMaterial, _tailWidth, .85f, _tailTime);
            }
            // 不再沿用花瓣的横摆、翻滚，主体始终贴着实际命中中心。
            image.transform.localPosition = Vector3.zero;
            image.transform.localRotation = Quaternion.identity;
        }

        private void LateUpdate()
        {
            if (!_ready || _finished || _image == null || Time.deltaTime <= 0f) return;
            _age += Time.deltaTime;
            // 短促亮起、较长时间回落，不让危险星核灭掉，也不做花瓣式摇摆。
            float pulse = Mathf.Pow(.5f + .5f * Mathf.Sin(_phase + _age * _twinkleFrequency * Mathf.PI * 2f), 10f);
            Color color = _tint;
            float brightness = 1.1f + pulse * _twinkleAmount * 3f;
            color.r *= brightness; color.g *= brightness; color.b *= brightness;
            _image.color = color;
            _image.transform.localScale = _baseScale * (1f + pulse * .18f);
            Vector3 current = transform.position;
            float distance = Vector3.Distance(_lastPosition, current);
            // 跳变不补一条跨地图长线；每帧最多补 16 个采样，避免卡顿后粒子突增。
            if (_field != null && distance > .00001f && distance < 2f && _projectile.IsFlying)
            {
                Vector2 direction = ((Vector2)(current - _lastPosition)).normalized;
                float spacing = Mathf.Max(.01f, _trailSpacing);
                float next = spacing - _distanceRemainder;
                int emitted = 0;
                while (next <= distance && emitted++ < 16)
                {
                    Vector3 position = Vector3.Lerp(_lastPosition, current, next / distance);
                    EmitTrail(position, direction);
                    next += spacing;
                }
                _distanceRemainder = (_distanceRemainder + distance) % spacing;
            }
            else if (distance >= 2f)
            {
                _distanceRemainder = 0f;
                if (_tailCore != null) _tailCore.Clear();
                if (_tailGlow != null) _tailGlow.Clear();
            }
            _lastPosition = current;
        }

        private void EmitTrail(Vector3 position, Vector2 direction)
        {
            // 连续光尾由 TrailRenderer 绘制；粒子只留下少量独立星屑，避免叠成粗亮雾带。
            if (++_samples % 3 != 0) return;
            Vector2 side = new Vector2(-direction.y, direction.x) * Random.Range(-.045f, .045f);
            _field.Emit(position + (Vector3)side, side - direction * .08f, Vector2.one * Random.Range(.035f, .065f),
                new Color(1f, .84f, .47f, _trailOpacity), _trailLifetime, Random.Range(0f, 180f));
        }

        public void Dissolve(bool impact)
        {
            if (!_ready || _finished) return;
            _finished = true;
            ReleaseTails();
            if (_image != null) _image.enabled = false;
            if (_field == null) return;
            int count = impact ? _impactSparks : 3;
            for (int i = 0; i < count; i++)
            {
                float angle = _phase + i * Mathf.PI * 2f / Mathf.Max(1, count);
                Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(.18f, .45f);
                _field.Emit(transform.position, velocity, Vector2.one * Random.Range(.045f, .085f),
                    new Color(1f, .87f, .55f, impact ? .8f : .4f), Random.Range(.3f, .55f), angle * Mathf.Rad2Deg);
            }
            // 粒子归共享世界系统持有，弹丸销毁后自然衰减，不延长伤害判定或留下独立对象。
        }

        private void ReleaseTails()
        {
            if (_field != null)
            {
                _field.ReleaseTail(_tailCore);
                _field.ReleaseTail(_tailGlow);
            }
            _tailCore = null;
            _tailGlow = null;
        }

        private void OnDisable() => ReleaseTails();
    }
}
