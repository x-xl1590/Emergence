using System.Collections.Generic;
using Perception.World;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.Player
{
    /// <summary>只在接线的第一关池塘水面，用原瓦片裁出的水纹表现踩水；不修改玩法规则。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(ActorMotor2D))]
    public sealed class PlayerWaterSplash : MonoBehaviour
    {
        [Tooltip("只在这张 Tilemap 有瓦片的地方踩出水花，新增或擦除水面瓦片会自动生效。")]
        [SerializeField] private Tilemap _waterTiles;
        [Tooltip("沿用世界视觉开关，闭眼时隐藏水花但继续计算衰减。")]
        [SerializeField] private WorldVisualGroup _worldVisuals;
        [SerializeField] private Rigidbody2D _body;
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private PlayerController _player;
        [Tooltip("读取位移修订号，传送和重生后断开脚步采样。")]
        [SerializeField] private PlayerRespawn _respawn;
        [Tooltip("引用项目内的泡沫材质，确保内置着色器随游戏打包；运行时使用独立副本。")]
        [SerializeField] private Material _foamMaterial;
        [Tooltip("直接从本关池塘原瓦片裁出的透明水纹；全部 Sprite 使用同一张裁片图集。")]
        [SerializeField] private Sprite[] _waterSprites = new Sprite[0];
        [Tooltip("脚下接触点相对刚体中心的世界偏移，不改变角色或碰撞体。")]
        [SerializeField] private Vector2 _footOffset = new Vector2(0f, -0.055f);
        [Tooltip("水中实际移动多少世界单位产生下一步；当前人物身高为 0.25。")]
        [SerializeField, Min(0.04f)] private float _stepDistance = 0.18f;
        [Tooltip("单次水花从出现到消失的秒数，暂停时冻结。")]
        [SerializeField, Range(0.2f, 1.5f)] private float _lifetime = 0.68f;
        [Tooltip("原图水纹裁片向外散开的最大距离；范围限于第一关的池塘水面。")]
        [SerializeField, Range(0.06f, 0.4f)] private float _rippleRadius = 0.22f;
        [Tooltip("白色保持池塘裁片的原色，可调透明度和整体颜色。")]
        [SerializeField] private Color _foamColor = Color.white;
        [Tooltip("水花在水面上、主角下面绘制。")]
        [SerializeField] private int _sortingOrder = 4;

        public const int SplashCapacity = 16;
        private const int Droplets = 5;
        private readonly Splash[] _splashes = new Splash[SplashCapacity];
        private readonly List<Vector3> _vertices = new List<Vector3>(6144);
        private readonly List<Color> _colors = new List<Color>(6144);
        private readonly List<Vector2> _uvs = new List<Vector2>(6144);
        private readonly List<int> _triangles = new List<int>(9216);
        private Rect[] _spriteUvs;
        private float[] _spriteHeightRatios;
        private GameObject _visual;
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private Material _material;
        private Vector2 _previousPosition;
        private float _walkedDistance;
        private int _revision;
        private int _nextSplash;
        private bool _hasSample;
        private bool _wasWater;

        public int EmittedSplashCount { get; private set; }
        public Renderer SplashRenderer => _renderer;
        public int ActiveSplashCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < SplashCapacity; i++) if (_splashes[i].Active) count++;
                return count;
            }
        }

        private struct Splash
        {
            public bool Active;
            public Vector2 Position;
            public Vector2 Direction;
            public float Age;
            public float Phase;
        }

        private void Reset()
        {
            CacheReferences();
        }

        private void Awake()
        {
            CacheReferences();
        }

        private void CacheReferences()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            if (_motor == null) _motor = GetComponent<ActorMotor2D>();
            if (_player == null) _player = GetComponent<PlayerController>();
            if (_respawn == null) _respawn = GetComponent<PlayerRespawn>();
        }

        private void OnEnable()
        {
            _hasSample = false;
            if (_waterTiles == null || _worldVisuals == null || _body == null || _motor == null || _player == null || _respawn == null ||
                _waterSprites == null || _waterSprites.Length < 6)
            {
                Debug.LogError("PlayerWaterSplash 缺少第一关水面、原图裁片或玩家组件引用。", this);
                enabled = false;
                return;
            }
            if (!CreateVisual())
            {
                enabled = false;
                return;
            }
            _renderer.enabled = true;
            _worldVisuals.Register(_renderer);
        }

        private bool CreateVisual()
        {
            if (_visual != null) return true;
            Texture2D texture = _waterSprites[0] != null ? _waterSprites[0].texture : null;
            _spriteUvs = new Rect[_waterSprites.Length];
            _spriteHeightRatios = new float[_waterSprites.Length];
            for (int i = 0; i < _waterSprites.Length; i++)
            {
                Sprite sprite = _waterSprites[i];
                if (sprite == null || texture == null || sprite.texture != texture)
                {
                    Debug.LogError("池塘水花的所有裁片必须来自同一张 WaterTileSplash 图集。", this);
                    return false;
                }
                Rect rect = sprite.textureRect;
                _spriteUvs[i] = new Rect(rect.x / texture.width, rect.y / texture.height,
                    rect.width / texture.width, rect.height / texture.height);
                _spriteHeightRatios[i] = rect.height / Mathf.Max(1f, rect.width);
            }
            Shader shader = _foamMaterial != null ? _foamMaterial.shader : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogError("池塘水花找不到项目内置的 Sprite 着色器。", this);
                return false;
            }
            _material = _foamMaterial != null ? new Material(_foamMaterial) : new Material(shader);
            _material.name = "Pool Water Foam (Runtime)";
            if (_material.HasProperty("_MainTex")) _material.SetTexture("_MainTex", texture);
            _mesh = new Mesh { name = "Pool Water Splashes (Runtime)" };
            _mesh.MarkDynamic();
            // 画面挂在水面下，而非人物下；人物离开后，原处的涟漪继续自然消散。
            _visual = new GameObject("Pond Tile Splash Crops (Runtime)", typeof(MeshFilter), typeof(MeshRenderer));
            _visual.transform.SetParent(_waterTiles.transform, false);
            _visual.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _visual.GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            var waterRenderer = _waterTiles.GetComponent<TilemapRenderer>();
            if (waterRenderer != null) _renderer.sortingLayerID = waterRenderer.sortingLayerID;
            _renderer.sortingOrder = _sortingOrder;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            return true;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;
            for (int i = 0; i < SplashCapacity; i++)
            {
                if (!_splashes[i].Active) continue;
                _splashes[i].Age += deltaTime;
                if (_splashes[i].Age >= _lifetime) _splashes[i].Active = false;
            }
            SampleMovement();
            DrawSplashes();
        }

        private void SampleMovement()
        {
            Vector2 current = _body.position + _footOffset;
            int revision = _respawn.PositionRevision;
            if (!_hasSample || revision != _revision || !_body.simulated || !_motor.isActiveAndEnabled ||
                !_player.gameObject.activeInHierarchy || _respawn.IsRespawning)
            {
                ResetSample(current, revision);
                return;
            }
            Vector2 movement = current - _previousPosition;
            float distance = movement.magnitude;
            // 额外拦住直接改 Transform 的大跳变；正式位移优先用 PositionRevision 识别。
            if (distance > Mathf.Max(0.75f, _motor.MoveSpeed * Time.deltaTime * 3f))
            {
                ResetSample(current, revision);
                return;
            }
            if (distance > 0.0005f)
            {
                Vector2 direction = movement / distance;
                int samples = Mathf.Clamp(Mathf.CeilToInt(distance / 0.06f), 1, 16);
                for (int i = 1; i <= samples; i++)
                {
                    Vector2 point = Vector2.Lerp(_previousPosition, current, (float)i / samples);
                    bool water = IsWater(point);
                    if (water)
                    {
                        _walkedDistance += distance / samples;
                        if (!_wasWater || _walkedDistance >= Mathf.Max(0.04f, _stepDistance))
                        {
                            EmitSplash(point, direction);
                            _walkedDistance = 0f;
                        }
                    }
                    else _walkedDistance = 0f;
                    _wasWater = water;
                }
            }
            _previousPosition = current;
        }

        private void ResetSample(Vector2 position, int revision)
        {
            _previousPosition = position;
            _revision = revision;
            _walkedDistance = 0f;
            _wasWater = IsWater(position);
            _hasSample = true;
        }

        private bool IsWater(Vector2 position)
        {
            return _waterTiles != null && _waterTiles.HasTile(_waterTiles.WorldToCell(position));
        }

        private void EmitSplash(Vector2 position, Vector2 direction)
        {
            float side = (EmittedSplashCount & 1) == 0 ? -1f : 1f;
            Vector2 foot = position + new Vector2(-direction.y, direction.x) * (side * 0.038f);
            if (!IsWater(foot)) foot = position;
            _splashes[_nextSplash] = new Splash
            {
                Active = true,
                Position = foot - direction * 0.025f,
                Direction = direction,
                Phase = EmittedSplashCount * 2.399963f
            };
            _nextSplash = (_nextSplash + 1) % SplashCapacity;
            EmittedSplashCount++;
        }

        private void DrawSplashes()
        {
            _vertices.Clear();
            _colors.Clear();
            _uvs.Clear();
            _triangles.Clear();
            for (int i = 0; i < SplashCapacity; i++)
            {
                if (!_splashes[i].Active) continue;
                Splash splash = _splashes[i];
                float t = Mathf.Clamp01(splash.Age / Mathf.Max(0.01f, _lifetime));
                float fade = (1f - t) * (1f - t);
                float spread = 1f - (1f - t) * (1f - t);
                Vector2 side = new Vector2(-splash.Direction.y, splash.Direction.x);
                // 所有可见形状都来自池塘原图：放大、漂移和淡出裁片，不再画程序圆环。
                Vector2 wake = splash.Position - splash.Direction * (0.025f + spread * 0.045f);
                int longCrop = (i & 1) == 0 ? 2 : 5;
                AddCrop(wake, longCrop, 0.075f + _rippleRadius * 1.25f * spread,
                    Mathf.Sin(splash.Phase) * 7f, fade * 0.62f);
                for (int edge = -1; edge <= 1; edge += 2)
                {
                    Vector2 center = wake + side * (edge * _rippleRadius * 0.42f * spread);
                    center -= splash.Direction * (0.02f * spread);
                    AddCrop(center, edge < 0 ? 1 : 4, 0.06f + _rippleRadius * 0.55f * spread,
                        edge * (5f + spread * 9f), fade * 0.8f);
                }
                float dropletTime = t / 0.62f;
                if (dropletTime >= 1f) continue;
                for (int drop = 0; drop < Droplets; drop++)
                {
                    float angle = splash.Phase + drop * Mathf.PI * 2f / Droplets;
                    Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f);
                    Vector2 center = splash.Position + (outward - splash.Direction * 0.35f) *
                        (_rippleRadius * 0.8f * dropletTime);
                    center.y += Mathf.Sin(dropletTime * Mathf.PI) * 0.065f;
                    float width = (0.043f + (drop % 2) * 0.012f) * (1f - dropletTime * 0.4f);
                    AddCrop(center, (drop & 1) == 0 ? 3 : 0, width,
                        Mathf.Sin(angle) * (18f + dropletTime * 15f), (1f - dropletTime) * 0.95f);
                }
            }
            _mesh.Clear(false);
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_triangles, 0, true);
        }

        private void AddCrop(Vector2 center, int cropIndex, float width, float angle, float alpha)
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector2 right = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * (width * 0.5f);
            Vector2 up = new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians)) *
                (width * _spriteHeightRatios[cropIndex] * 0.5f);
            Vector2 a = center - right - up;
            Vector2 b = center - right + up;
            Vector2 c = center + right + up;
            Vector2 d = center + right - up;
            // 裁片四角都落在接线的第一关池塘中才绘制，岸边不会出现方形水底。
            if (!IsWater(a) || !IsWater(b) || !IsWater(c) || !IsWater(d)) return;
            int start = _vertices.Count;
            _vertices.Add(_visual.transform.InverseTransformPoint(new Vector3(a.x, a.y, 0f)));
            _vertices.Add(_visual.transform.InverseTransformPoint(new Vector3(b.x, b.y, 0f)));
            _vertices.Add(_visual.transform.InverseTransformPoint(new Vector3(c.x, c.y, 0f)));
            _vertices.Add(_visual.transform.InverseTransformPoint(new Vector3(d.x, d.y, 0f)));
            Rect uv = _spriteUvs[cropIndex];
            _uvs.Add(new Vector2(uv.xMin, uv.yMin));
            _uvs.Add(new Vector2(uv.xMin, uv.yMax));
            _uvs.Add(new Vector2(uv.xMax, uv.yMax));
            _uvs.Add(new Vector2(uv.xMax, uv.yMin));
            Color color = _foamColor;
            color.a *= alpha;
            for (int i = 0; i < 4; i++) _colors.Add(color);
            _triangles.Add(start);
            _triangles.Add(start + 1);
            _triangles.Add(start + 2);
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 3);
        }


        private void OnDisable()
        {
            _hasSample = false;
            for (int i = 0; i < SplashCapacity; i++) _splashes[i].Active = false;
            if (_mesh != null) _mesh.Clear();
            if (_renderer != null) _renderer.enabled = false;
            if (_worldVisuals != null) _worldVisuals.Unregister(_renderer);
        }

        private void OnDestroy()
        {
            if (_visual != null) Destroy(_visual);
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
