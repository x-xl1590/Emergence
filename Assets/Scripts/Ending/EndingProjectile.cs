using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perception.Ending
{
    /// <summary>结局感官危险。共享网格和材质绘制光芯、波包、碎片与薄雾，物理命中独立于装饰。</summary>
    public sealed class EndingProjectile : MonoBehaviour
    {
        [Header("共享粒子外观")]
        [SerializeField] private Material _particleMaterial;
        [Tooltip("柔光只作装饰，不扩大命中范围；无需开启全屏 Bloom。")]
        [SerializeField, Range(0f, 2f)] private float _glowIntensity = .65f;
        [SerializeField, Range(0f, 1f)] private float _trailOpacity = .5f;
        [SerializeField, Range(0f, 1f)] private float _detailAmount = .75f;

        private static Mesh _sharedQuad;
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int ParticleId = Shader.PropertyToID("_Particle");
        private static readonly int StyleId = Shader.PropertyToID("_Style");
        private static readonly int MotionId = Shader.PropertyToID("_Motion");
        private EndingBattle _battle;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private Vector2 _velocity, _originalVelocity, _lastPlayer;
        private Vector2 _turnInterval;
        private float _turnRate, _turnCountdown, _targetAngle;
        private Color _color;
        private float _radius, _age, _warning, _lifetime, _spin, _seed, _hitRatio, _heading, _ascent = -1f, _impact = -1f;
        public SenseKind Kind { get; private set; }
        public bool IsHarmless => _ascent >= 0f || _impact >= 0f || _age < _warning;

        public void ConfigureRandomFlight(Vector2 interval, float turnDegrees)
        {
            _turnInterval = new Vector2(Mathf.Max(.1f, interval.x), Mathf.Max(.1f, Mathf.Max(interval.x, interval.y)));
            _turnRate = Mathf.Max(1f, turnDegrees);
            _targetAngle = Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg;
            // 先沿初始方向进入场地，再随机转向，避免在场外预警时就拐走。
            _turnCountdown = UnityEngine.Random.Range(_turnInterval.x, _turnInterval.y);
        }

        public void Launch(EndingBattle battle, SenseKind kind, Vector2 velocity, float diameter,
            float hitRatio, float warning, float lifetime, Color color, float spin)
        {
            _battle = battle; Kind = kind; _velocity = velocity;
            _radius = diameter * .5f * hitRatio; _hitRatio = hitRatio;
            _warning = warning; _lifetime = warning + lifetime;
            _color = color; _spin = spin; _lastPlayer = battle.PlayerBody.position;
            _seed = Mathf.Abs(GetInstanceID() % 997) / 997f * 6.28f;
            _heading = velocity.sqrMagnitude > .0001f ? Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f : 0f;
            transform.rotation = Quaternion.Euler(0f, 0f, _heading);
            transform.localScale = Vector3.one * diameter;

            // 兼容原预制体；不创建独立 ParticleSystem 或材质实例。四种粒子共用一个 Quad。
            if (TryGetComponent<LineRenderer>(out var oldLine)) oldLine.enabled = false;
            if (!TryGetComponent<MeshFilter>(out var filter)) filter = gameObject.AddComponent<MeshFilter>();
            if (!TryGetComponent(out _renderer)) _renderer = gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = SharedQuad();
            _renderer.sharedMaterial = _particleMaterial;
            // 玩家菱形使用 11/12 层，始终浮在弹幕之上，密集交叉时仍能辨认自身。
            _renderer.sortingOrder = 10;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _properties = new MaterialPropertyBlock();
            UpdateAppearance();
        }

        /// <summary>供可选追踪控制器更新方向；警告、碰撞及消散仍由本组件负责。</summary>
        public void Steer(Vector2 velocity)
        {
            if(_ascent>=0f||_impact>=0f)return;
            _velocity=velocity;
            if(velocity.sqrMagnitude>.0001f){_heading=Mathf.Atan2(velocity.y,velocity.x)*Mathf.Rad2Deg-90f;transform.rotation=Quaternion.Euler(0,0,_heading);}
        }
        public void Ascend()
        {
            if (_ascent >= 0f) return;
            _ascent = 0f; _originalVelocity = _velocity;
            _lifetime = _age + 12f;
        }

        /// <summary>关闭对应感官时立即退出伤害判定，复用命中碎散，不直接删除表现。</summary>
        public void Shatter()
        {
            if (_impact >= 0f || _ascent >= 0f) return;
            _impact = 0f;
            UpdateAppearance();
        }

        private void FixedUpdate()
        {
            if (_battle == null || Time.timeScale <= 0f) return;
            if (!_battle.Senses.IsEnabled(Kind)) Shatter();
            float dt = Time.fixedDeltaTime;
            if (_impact >= 0f)
            {
                _impact += dt;
                UpdateAppearance();
                if (_impact >= .18f) Destroy(gameObject);
                return;
            }
            Vector2 origin = transform.position, player = _battle.PlayerBody.position;
            bool warning = _age < _warning;
            _age += dt;
            if (_age >= _lifetime) { Destroy(gameObject); return; }
            if (_ascent >= 0f)
            {
                _ascent += dt;
                _velocity = Vector2.Lerp(_originalVelocity, Vector2.up * _battle.Speed * .8f, Mathf.SmoothStep(0, 1, _ascent / 1.5f));
                if (_velocity.sqrMagnitude > .0001f)
                    _heading = Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, _heading);
            }
            else if (!warning && _turnRate > 0f)
            {
                _turnCountdown -= dt;
                if (_turnCountdown <= 0f)
                {
                    _targetAngle = UnityEngine.Random.Range(-180f, 180f);
                    _turnCountdown = UnityEngine.Random.Range(_turnInterval.x, _turnInterval.y);
                }
                float angle = Mathf.MoveTowardsAngle(Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg, _targetAngle, _turnRate * dt);
                float radians = angle * Mathf.Deg2Rad;
                _velocity = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * _velocity.magnitude;
                _heading = angle - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, _heading);
            }
            Vector2 next = origin + (warning && _ascent < 0 ? Vector2.zero : _velocity * dt);
            if (!warning && _ascent < 0 && _battle.CanTakeHits && _battle.Senses.IsEnabled(Kind))
            {
                // 相对坐标的整段扫掠同时考虑玩家位移；微光和尾迹永远不参与命中。
                Vector2 a = origin - _lastPlayer, b = next - player, segment = b - a;
                float t = segment.sqrMagnitude > .000001f ? Mathf.Clamp01(-Vector2.Dot(a, segment) / segment.sqrMagnitude) : 0f;
                float hitRadius = _radius + _battle.PlayerRadius;
                if ((a + segment * t).sqrMagnitude <= hitRadius * hitRadius)
                {
                    _battle.Health.TryApplyDamage(1, _battle.HitProtection, Health.DamageSource.Projectile);
                    // 原地短暂消光，不再结算碰撞；共享原粒子，不为命中创建额外对象。
                    _impact = 0f; UpdateAppearance(); return;
                }
            }
            _lastPlayer = player;
            transform.position = new Vector3(next.x, next.y, 0f);
            UpdateAppearance();
            if (_age >= _lifetime || (_ascent < 0 && _battle.IsOutsideView(next, 3f))) Destroy(gameObject);
        }

        private void UpdateAppearance()
        {
            // 只改变自身通道的表现，不因为失去视觉把其余危险藏起来。
            float type = Kind == SenseKind.Vision ? 0f : Kind == SenseKind.Hearing ? 1f : Kind == SenseKind.Touch ? 2f : 3f;
            float progress = Mathf.Clamp01(_age / Mathf.Max(.01f, _warning));
            bool warning = _age < _warning && _ascent < 0f && _impact < 0f;
            Color tint = _ascent >= 0f ? Color.Lerp(_color, new Color(1f, .91f, .69f, _color.a), Mathf.Clamp01(_ascent / 2f)) : _color;
            float fade = _ascent >= 0f ? 1f : Mathf.Clamp01((_lifetime - _age) / .3f);
            tint.a *= fade;
            _properties.SetColor(TintId, tint);
            _properties.SetVector(ParticleId, new Vector4(type, warning ? progress : -1f, _age, _hitRatio * .5f));
            _properties.SetVector(StyleId, new Vector4(_glowIntensity, _trailOpacity, _detailAmount, _seed));
            _properties.SetVector(MotionId, new Vector4(_spin * _age * Mathf.Deg2Rad, _ascent >= 0f ? 1f : 0f, _impact < 0f ? -1f : _impact / .18f, 0f));
            _renderer.SetPropertyBlock(_properties);
        }

        private static Mesh SharedQuad()
        {
            if (_sharedQuad != null) return _sharedQuad;
            _sharedQuad = new Mesh { name = "Ending Sense Particle Quad", hideFlags = HideFlags.HideAndDontSave };
            // 上半部为危险芯，较长的下半部留给无伤害的尾纹；所有弹丸复用这四个顶点。
            _sharedQuad.vertices = new[] { new Vector3(-1.2f, -2.1f), new Vector3(1.2f, -2.1f), new Vector3(1.2f, 1.2f), new Vector3(-1.2f, 1.2f) };
            _sharedQuad.uv = new[] { new Vector2(-1.2f, -2.1f), new Vector2(1.2f, -2.1f), new Vector2(1.2f, 1.2f), new Vector2(-1.2f, 1.2f) };
            _sharedQuad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _sharedQuad.RecalculateBounds();
            _sharedQuad.UploadMeshData(true);
            return _sharedQuad;
        }
    }
}
