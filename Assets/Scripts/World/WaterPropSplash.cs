using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.World
{
    /// <summary>可推动水上道具的水花；只读实际位移和碰撞，不干预刚体或正式玩家。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class WaterPropSplash : MonoBehaviour
    {
        [SerializeField] private Tilemap _waterTiles;
        [SerializeField] private Rigidbody2D _body;
        [SerializeField] private WorldVisualGroup _worldVisuals;
        [SerializeField] private Material _foamMaterial;
        [SerializeField] private Sprite[] _waterSprites = new Sprite[0];
        [SerializeField, Min(0.025f)] private float _stepDistance = 0.1f;
        [SerializeField, Range(0.15f, 1.5f)] private float _lifetime = 0.6f;
        [SerializeField, Range(0.03f, 0.3f)] private float _radius = 0.12f;
        [SerializeField] private int _sortingOrder = 5;

        private const int Capacity = 64;
        private readonly ParticleSystem.Particle[] _buffer = new ParticleSystem.Particle[Capacity];
        private GameObject _visual;
        private ParticleSystem _particles;
        private ParticleSystemRenderer _renderer;
        private Material _runtimeMaterial;
        private CircleCollider2D _circle;
        private Vector2 _previous;
        private float _distance;
        private bool _hasSample;
        public int EmittedSplashCount { get; private set; }
        public Renderer SplashRenderer => _renderer;
        public int ActiveSplashCount => _particles == null ? 0 : _particles.particleCount;

        private void Awake()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            _circle = GetComponent<CircleCollider2D>();
        }
        private void OnEnable()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            _hasSample = false; _distance = 0f;
            if (_body == null || _waterTiles == null || _foamMaterial == null || _waterSprites == null || _waterSprites.Length == 0)
            {
                Debug.LogError("水上道具水花缺少刚体、水Tilemap、泡沫材质或水纹裁片。", this);
                enabled = false; return;
            }
            Texture2D texture = _waterSprites[0] == null ? null : _waterSprites[0].texture;
            foreach (var sprite in _waterSprites)
                if (sprite == null || texture == null || sprite.texture != texture)
                {
                    Debug.LogError("道具水花裁片必须来自同一张WaterTileSplash图集。", this);
                    enabled = false; return;
                }
            if (_particles == null) CreateParticles(texture);
            _renderer.enabled = true; _renderer.forceRenderingOff = false;
            if (_worldVisuals != null) _worldVisuals.Register(_renderer);
            _particles.Play();
        }

        private void CreateParticles(Texture2D texture)
        {
            _visual = new GameObject(name + " Water Foam (Runtime)", typeof(ParticleSystem));
            _visual.transform.SetParent(_waterTiles.transform, false);
            _particles = _visual.GetComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _particles.main;
            main.playOnAwake = false; main.loop = true; main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Capacity; main.gravityModifier = 0f; main.startSpeed = 0f;
            main.startLifetime = _lifetime; main.startSize = Mathf.Clamp(_radius, 0.12f, 0.20f);
            var emission = _particles.emission; emission.enabled = false;
            var shape = _particles.shape; shape.enabled = false;
            var sheet = _particles.textureSheetAnimation;
            sheet.enabled = true; sheet.mode = ParticleSystemAnimationMode.Sprites;
            foreach (var sprite in _waterSprites) sheet.AddSprite(sprite);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            sheet.cycleCount = 1;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.72f, 0f), new GradientAlphaKey(0.55f, 0.25f), new GradientAlphaKey(0f, 1f) });
            var fade = _particles.colorOverLifetime; fade.enabled = true; fade.color = new ParticleSystem.MinMaxGradient(gradient);
            var size = _particles.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.35f));
            _runtimeMaterial = new Material(_foamMaterial) { name = "Water Prop Foam (Runtime)" };
            if (_runtimeMaterial.HasProperty("_MainTex")) _runtimeMaterial.SetTexture("_MainTex", texture);
            if (_runtimeMaterial.HasProperty("_Color")) _runtimeMaterial.SetColor("_Color", Color.white);
            if (_runtimeMaterial.HasProperty("_RendererColor")) _runtimeMaterial.SetColor("_RendererColor", Color.white);
            _renderer = _visual.GetComponent<ParticleSystemRenderer>();
            _renderer.sharedMaterial = _runtimeMaterial;
            _renderer.renderMode = ParticleSystemRenderMode.Billboard;
            _renderer.alignment = ParticleSystemRenderSpace.View;
            var waterRenderer = _waterTiles.GetComponent<TilemapRenderer>();
            if (waterRenderer != null) _renderer.sortingLayerID = waterRenderer.sortingLayerID;
            _renderer.sortingOrder = _sortingOrder;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        private void LateUpdate()
        {
            if (_particles == null || _body == null || _waterTiles == null || Time.deltaTime <= 0f) return;
            SampleMovement();
            int count = _particles.GetParticles(_buffer), keep = 0;
            for (int i = 0; i < count; i++)
            {
                var particle = _buffer[i];
                Vector2 center = particle.position;
                float half = particle.GetCurrentSize(_particles) * 0.5f;
                float angle = particle.rotation * Mathf.Deg2Rad;
                Vector2 right = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * half;
                Vector2 up = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * half;
                if (!IsWater(center) || !IsWater(center - right - up) || !IsWater(center - right + up) ||
                    !IsWater(center + right - up) || !IsWater(center + right + up)) continue;
                _buffer[keep++] = particle;
            }
            _particles.SetParticles(_buffer, keep);
        }

        private void SampleMovement()
        {
            Vector2 current = _body.position;
            Vector2 movement = current - _previous;
            float distance = movement.magnitude;
            // 出生、停用物理或传送大跳变只重置采样，不连接一条横穿地图的水花。
            float jumpLimit = Mathf.Max(0.5f, _body.velocity.magnitude * Time.deltaTime * 3f);
            if (!_hasSample || !_body.simulated || distance > jumpLimit)
            {
                _previous = current; _distance = 0f; _hasSample = true; return;
            }
            if (distance > 0.0005f)
            {
                int samples = Mathf.Clamp(Mathf.CeilToInt(distance / 0.035f), 1, 24);
                for (int i = 1; i <= samples; i++)
                {
                    Vector2 point = Vector2.Lerp(_previous, current, i / (float)samples);
                    if (!IsWater(SurfaceCenter(point))) { _distance = 0f; continue; }
                    _distance += distance / samples;
                    if (_distance < Mathf.Max(0.025f, _stepDistance)) continue;
                    EmitSplash(point, Random.Range(3, 6), movement / distance);
                    _distance = 0f;
                }
            }
            _previous = current;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!isActiveAndEnabled || _particles == null || _body == null || collision.relativeVelocity.sqrMagnitude <= 0.01f) return;
            Vector2 point = collision.contactCount == 0 ? SurfaceCenter(_body.position) : collision.GetContact(0).point;
            if (!IsWater(point)) point = SurfaceCenter(_body.position);
            EmitSplash(point, 3);
        }

        private void EmitSplash(Vector2 point, int count, Vector2 direction = default)
        {
            bool moving = direction.sqrMagnitude > 0.001f;
            if (moving) point = SurfaceCenter(point);
            if (!IsWater(point)) return;
            Vector2 side = new Vector2(-direction.y, direction.x);
            float edgeRadius = SurfaceRadius();
            int emitted = 0;
            for (int i = 0; i < count && _particles.particleCount < Capacity; i++)
            {
                Vector2 outward = Vector2.zero;
                if (moving)
                {
                    // 排序仍在道具下方，将尾侧和两侧水纹放到图像边缘附近，避免被图像遮住。
                    outward = i % 3 == 0 ? -direction :
                        ((i % 3 == 1 ? side : -side) * 0.92f - direction * 0.38f).normalized;
                }
                Vector2 position = point + outward * edgeRadius + Random.insideUnitCircle * (_radius * 0.15f);
                if (!IsWater(position)) continue;
                Vector2 velocity = outward * 0.055f + Random.insideUnitCircle * 0.025f;
                var parameters = new ParticleSystem.EmitParams
                {
                    position = new Vector3(position.x, position.y, _waterTiles.transform.position.z - 0.01f),
                    velocity = new Vector3(velocity.x, velocity.y, 0f), startLifetime = _lifetime,
                    startSize = Mathf.Clamp(_radius * Random.Range(0.9f, 1.4f), 0.12f, 0.20f), startColor = Color.white,
                    rotation = Random.Range(-12f, 12f), applyShapeToPosition = false
                };
                _particles.Emit(parameters, 1); emitted++;
            }
            if (emitted != 0) EmittedSplashCount++;
        }

        private Vector2 SurfaceCenter(Vector2 bodyPosition)
        {
            return _circle == null ? bodyPosition : bodyPosition + (Vector2)_circle.transform.TransformVector(_circle.offset);
        }

        private float SurfaceRadius()
        {
            if (_circle == null) return _radius;
            Vector3 scale = _circle.transform.lossyScale;
            return Mathf.Max(_radius, _circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)) * 1.15f);
        }

        private bool IsWater(Vector2 point) => _waterTiles != null && _waterTiles.HasTile(_waterTiles.WorldToCell(point));
        private void OnDisable()
        {
            _hasSample = false; _distance = 0f;
            if (_particles != null) _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_renderer != null) _renderer.enabled = false;
            if (_worldVisuals != null) _worldVisuals.Unregister(_renderer);
        }
        private void OnDestroy()
        {
            if (_worldVisuals != null) _worldVisuals.Unregister(_renderer);
            if (_visual != null) Destroy(_visual);
            if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
        }
    }
}
