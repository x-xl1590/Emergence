using Perception.Player;
using Perception.World;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.Level02
{
    /// <summary>第二关积雪上的纯视觉脚印；按真实行走距离消退，不写入气味或玩法状态。</summary>
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    public sealed class Level02SnowFootprints : MonoBehaviour
    {
        [Tooltip("读取原地图格子大小，不修改 Grid、PPU 或玩家尺度。")]
        [SerializeField] private Grid _grid;
        [Tooltip("积雪底图。只有存在积雪且没有铺路、墙格的位置才能留下脚印。")]
        [SerializeField] private Tilemap _snowTiles;
        [SerializeField] private Tilemap _pavingTiles;
        [SerializeField] private Tilemap _wallTiles;
        [SerializeField] private Rigidbody2D _body;
        [Tooltip("读取位移修订号，正常传送与重生不计为走路。")]
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private Health _health;
        [Tooltip("脚印随世界视觉隐藏，闭眼仍继续采样和按行走距离消退。")]
        [SerializeField] private WorldVisualGroup _worldVisuals;
        [Tooltip("单只朝上的右脚透明图片；左脚用同一图片水平翻转。")]
        [SerializeField] private Sprite _footprintSprite;
        [Tooltip("建议引用本关既有 Sprite Unlit 材质；不生成或修改共享材质。")]
        [SerializeField] private Material _footprintMaterial;
        [Tooltip("脚下接触点相对刚体中心的世界偏移，仅影响画面。")]
        [SerializeField] private Vector2 _footOffset = new Vector2(0f, -0.13f);
        [Tooltip("每走多少格迈出下一只脚；默认半格，停下不会重复落印。")]
        [SerializeField, Range(0.5f, 2f)] private float _stepSpacingInCells = 0.5f;
        [Tooltip("一个脚印生成后再累计走多少格彻底消失；默认 15 格，不是秒数。")]
        [SerializeField, Range(1f, 30f)] private float _trailLengthInCells = 15f;
        [Tooltip("寿命最后多少格逐渐淡出；默认第 12～15 格淡出。")]
        [SerializeField, Min(0f)] private float _fadeLengthInCells = 3f;
        [Tooltip("脚印宽、高，单位为地图格子，各限制在 0.05～1 格；与图片导入 PPU 无关。")]
        [SerializeField] private Vector2 _footprintSizeInCells = new Vector2(0.24f, 0.44f);
        [Tooltip("左右脚相对行进中线的横向距离，单位为地图格子。")]
        [SerializeField, Range(0f, 0.4f)] private float _footSideOffsetInCells = 0.12f;
        [SerializeField] private Color _footprintColor = Color.white;
        [Tooltip("在积雪和过渡瓦片上、角色与树篱下面绘制。")]
        [SerializeField] private int _sortingOrder = -10;
        [Tooltip("过滤碰撞的微小抖动；只读取真实速度，不修改移动输入。")]
        [SerializeField, Min(0f)] private float _minimumMoveSpeed = 0.02f;
        [Tooltip("额外排除未经过 PlayerRespawn 的异常瞬移；单物理步超过此格数就断轨。")]
        [SerializeField, Min(1f)] private float _maximumSampleDistanceInCells = 3f;

        public const int FootprintCapacity = 64;
        private const int MaximumCoveredCellsPerAxis = 4;
        private readonly Footprint[] _footprints = new Footprint[FootprintCapacity];
        private Vector2 _previousPosition;
        private double _walkedDistance;
        private float _distanceSinceStep;
        private float _cellWorldSize;
        private int _positionRevision;
        private int _nextFootprint;
        private bool _nextFootIsLeft = true;
        private bool _hasSample;
        private bool _poolCreated;

        public double WalkedDistance => _walkedDistance;
        public int EmittedFootprintCount { get; private set; }
        public int PoolCapacity => FootprintCapacity;
        public float CellWorldSize => _cellWorldSize;
        public float TrailLengthWorld => Mathf.Clamp(_trailLengthInCells, 1f, 30f) * _cellWorldSize;
        public float StepDistanceWorld => Mathf.Clamp(_stepSpacingInCells, 0.5f, 2f) * _cellWorldSize;
        public float FadeStartDistanceWorld => Mathf.Max(0f, TrailLengthWorld - FadeLengthWorld);
        private float FadeLengthWorld => Mathf.Clamp(_fadeLengthInCells, 0f,
            Mathf.Clamp(_trailLengthInCells, 1f, 30f)) * _cellWorldSize;

        public int ActiveFootprintCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < FootprintCapacity; i++)
                    if (_footprints[i].Active) count++;
                return count;
            }
        }

        private struct Footprint
        {
            public SpriteRenderer Renderer;
            public bool Active;
            public double BirthDistance;
            public bool IsLeft;
            public int Sequence;
        }

        private void OnEnable()
        {
            if (_grid == null || _snowTiles == null || _pavingTiles == null || _wallTiles == null ||
                _body == null || _respawn == null || _health == null || _worldVisuals == null ||
                _footprintSprite == null)
            {
                Debug.LogError("Level02SnowFootprints 缺少 Grid、雪地/铺路/墙 Tilemap、玩家、生命、重生、世界视觉或脚印图片引用。", this);
                enabled = false;
                return;
            }

            // 当前地图是方格，取实际世界 X 格宽；场景接入时不改变原 Grid 配置。
            _cellWorldSize = _grid.transform.TransformVector(new Vector3(_grid.cellSize.x, 0f, 0f)).magnitude;
            if (_cellWorldSize <= 0.0001f)
            {
                Debug.LogError("Level02SnowFootprints 的 Grid 格宽必须大于零。", this);
                enabled = false;
                return;
            }

            CreatePool();
            for (int i = 0; i < FootprintCapacity; i++) _worldVisuals.Register(_footprints[i].Renderer);
            _health.Died += ClearFootprints;
            _health.Revived += ClearFootprints;
            ClearFootprints();
        }

        private void CreatePool()
        {
            if (_poolCreated) return;
            TilemapRenderer snowRenderer = _snowTiles.GetComponent<TilemapRenderer>();
            for (int i = 0; i < FootprintCapacity; i++)
            {
                var visual = new GameObject("Level02 Footprint " + i.ToString("00") + " (Runtime)", typeof(SpriteRenderer));
                // 挂在本关独立世界对象上，不能跟着玩家移动。
                visual.transform.SetParent(transform, false);
                var renderer = visual.GetComponent<SpriteRenderer>();
                renderer.enabled = false;
                renderer.sprite = _footprintSprite;
                if (_footprintMaterial != null) renderer.sharedMaterial = _footprintMaterial;
                if (snowRenderer != null) renderer.sortingLayerID = snowRenderer.sortingLayerID;
                renderer.sortingOrder = _sortingOrder;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _footprints[i].Renderer = renderer;
            }
            _poolCreated = true;
        }

        private void FixedUpdate()
        {
            if (!_poolCreated || _body == null || _respawn == null || _health == null) return;
            Vector2 current = _body.position + _footOffset;
            int revision = _respawn.PositionRevision;
            if (!_hasSample || revision != _positionRevision || !_body.simulated || _health.IsDead ||
                _respawn.IsRespawning || !_body.gameObject.activeInHierarchy)
            {
                ResetSampling(current, revision);
                return;
            }

            // 与 FourDirectionAnimator 一样，读取上一物理步的已解算位置，顶墙不计走路。
            Vector2 previous = _previousPosition;
            Vector2 movement = current - previous;
            _previousPosition = current;
            float distance = movement.magnitude;
            if (distance > Mathf.Max(1f, _maximumSampleDistanceInCells) * _cellWorldSize)
            {
                ResetSampling(current, revision);
                return;
            }
            if (distance <= _minimumMoveSpeed * Mathf.Max(0.0001f, Time.fixedDeltaTime)) return;

            double before = _walkedDistance;
            _walkedDistance += distance;
            Vector2 direction = movement / distance;
            float stepDistance = StepDistanceWorld;
            float consumed = 0f;
            float untilStep = Mathf.Max(0f, stepDistance - _distanceSinceStep);
            // 路面只影响是否落印，累计距离一直前进；离开雪地仍会消退旧印。
            while (consumed + untilStep <= distance)
            {
                consumed += untilStep;
                Vector2 point = previous + direction * consumed;
                EmitFootprint(point, direction, before + consumed, _nextFootIsLeft);
                _nextFootIsLeft = !_nextFootIsLeft;
                _distanceSinceStep = 0f;
                untilStep = stepDistance;
            }
            _distanceSinceStep += Mathf.Max(0f, distance - consumed);
            FadeAndExpireFootprints();
        }

        private void ResetSampling(Vector2 position, int revision)
        {
            _previousPosition = position;
            _positionRevision = revision;
            _distanceSinceStep = 0f;
            _hasSample = true;
        }

        private bool IsSnow(Vector2 worldPosition)
        {
            return _snowTiles.HasTile(_snowTiles.WorldToCell(worldPosition)) &&
                !_pavingTiles.HasTile(_pavingTiles.WorldToCell(worldPosition)) &&
                !_wallTiles.HasTile(_wallTiles.WorldToCell(worldPosition));
        }

        private bool IsEntireBoundsSnow(Vector2 minimum, Vector2 maximum)
        {
            // 旋转脚印的四顶点都在雪上，仍可能有边中段切进格子角的石板。
            // 保守检查整个世界 AABB；会省略少量贴边合法印，确保不污染非雪路面。
            return CoveredCellsMatch(_snowTiles, minimum, maximum, true) &&
                CoveredCellsMatch(_pavingTiles, minimum, maximum, false) &&
                CoveredCellsMatch(_wallTiles, minimum, maximum, false);
        }

        private static bool CoveredCellsMatch(Tilemap tilemap, Vector2 minimum, Vector2 maximum, bool requireTile)
        {
            float z = tilemap.transform.position.z;
            Vector3Int a = tilemap.WorldToCell(new Vector3(minimum.x, minimum.y, z));
            Vector3Int b = tilemap.WorldToCell(new Vector3(minimum.x, maximum.y, z));
            Vector3Int c = tilemap.WorldToCell(new Vector3(maximum.x, minimum.y, z));
            Vector3Int d = tilemap.WorldToCell(new Vector3(maximum.x, maximum.y, z));
            int minX = Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x));
            int maxX = Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x));
            int minY = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y));
            int maxY = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            // 本关方格和默认印幅最多覆盖 4 格；拒绝错误尺寸或变换导致的大范围查询。
            if (a.z != b.z || a.z != c.z || a.z != d.z ||
                (long)maxX - minX >= MaximumCoveredCellsPerAxis ||
                (long)maxY - minY >= MaximumCoveredCellsPerAxis) return false;
            int sizeX = (int)((long)maxX - minX + 1L);
            int sizeY = (int)((long)maxY - minY + 1L);
            for (int y = 0; y < sizeY; y++)
            {
                for (int x = 0; x < sizeX; x++)
                    if (tilemap.HasTile(new Vector3Int(minX + x, minY + y, a.z)) != requireTile) return false;
            }
            return true;
        }

        private void EmitFootprint(Vector2 point, Vector2 direction, double birthDistance, bool isLeft)
        {
            Vector2 right = new Vector2(direction.y, -direction.x);
            Vector2 center = point + right * ((isLeft ? -1f : 1f) * _footSideOffsetInCells * _cellWorldSize);
            Vector2 halfRight = right * (Mathf.Clamp(_footprintSizeInCells.x, 0.05f, 1f) * _cellWorldSize * 0.5f);
            Vector2 halfUp = direction * (Mathf.Clamp(_footprintSizeInCells.y, 0.05f, 1f) * _cellWorldSize * 0.5f);
            Vector2 extent = new Vector2(Mathf.Abs(halfRight.x) + Mathf.Abs(halfUp.x),
                Mathf.Abs(halfRight.y) + Mathf.Abs(halfUp.y));
            if (!IsSnow(center) || !IsEntireBoundsSnow(center - extent, center + extent)) return;

            SpriteRenderer renderer = _footprints[_nextFootprint].Renderer;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            renderer.transform.SetPositionAndRotation(new Vector3(center.x, center.y, _snowTiles.transform.position.z),
                Quaternion.Euler(0f, 0f, angle));
            Vector3 spriteSize = _footprintSprite.bounds.size;
            renderer.transform.localScale = new Vector3(
                halfRight.magnitude * 2f / Mathf.Max(0.0001f, spriteSize.x),
                halfUp.magnitude * 2f / Mathf.Max(0.0001f, spriteSize.y), 1f);
            renderer.flipX = isLeft;
            renderer.color = _footprintColor;
            renderer.enabled = true;
            _footprints[_nextFootprint] = new Footprint
            {
                Renderer = renderer,
                Active = true,
                BirthDistance = birthDistance,
                IsLeft = isLeft,
                Sequence = ++EmittedFootprintCount
            };
            _nextFootprint = (_nextFootprint + 1) % FootprintCapacity;
        }

        private void FadeAndExpireFootprints()
        {
            float lifetime = TrailLengthWorld;
            float fadeStart = FadeStartDistanceWorld;
            float fadeLength = FadeLengthWorld;
            for (int i = 0; i < FootprintCapacity; i++)
            {
                if (!_footprints[i].Active) continue;
                double age = _walkedDistance - _footprints[i].BirthDistance;
                if (age >= lifetime)
                {
                    _footprints[i].Active = false;
                    _footprints[i].Renderer.enabled = false;
                    continue;
                }
                Color color = _footprintColor;
                if (fadeLength > 0f && age > fadeStart)
                    color.a *= 1f - Mathf.Clamp01((float)(age - fadeStart) / fadeLength);
                _footprints[i].Renderer.color = color;
            }
        }

        private void ClearFootprints()
        {
            for (int i = 0; i < FootprintCapacity; i++)
            {
                _footprints[i].Active = false;
                if (_footprints[i].Renderer != null) _footprints[i].Renderer.enabled = false;
            }
            _walkedDistance = 0d;
            _nextFootprint = 0;
            _nextFootIsLeft = true;
            _hasSample = false;
            _distanceSinceStep = 0f;
            if (_body != null)
                ResetSampling(_body.position + _footOffset, _respawn != null ? _respawn.PositionRevision : 0);
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Died -= ClearFootprints;
                _health.Revived -= ClearFootprints;
            }
            ClearFootprints();
            _hasSample = false;
            for (int i = 0; i < FootprintCapacity; i++)
                if (_worldVisuals != null) _worldVisuals.Unregister(_footprints[i].Renderer);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < FootprintCapacity; i++)
            {
                SpriteRenderer renderer = _footprints[i].Renderer;
                if (_worldVisuals != null) _worldVisuals.Unregister(renderer);
                if (renderer != null) Destroy(renderer.gameObject);
            }
        }

        private void OnValidate()
        {
            _stepSpacingInCells = Mathf.Clamp(_stepSpacingInCells, 0.5f, 2f);
            _trailLengthInCells = Mathf.Clamp(_trailLengthInCells, 1f, 30f);
            _fadeLengthInCells = Mathf.Clamp(_fadeLengthInCells, 0f, _trailLengthInCells);
            _footprintSizeInCells.x = Mathf.Clamp(_footprintSizeInCells.x, 0.05f, 1f);
            _footprintSizeInCells.y = Mathf.Clamp(_footprintSizeInCells.y, 0.05f, 1f);
            _footSideOffsetInCells = Mathf.Clamp(_footSideOffsetInCells, 0f, 0.4f);
            _minimumMoveSpeed = Mathf.Max(0f, _minimumMoveSpeed);
            _maximumSampleDistanceInCells = Mathf.Max(1f, _maximumSampleDistanceInCells);
        }
    }
}

