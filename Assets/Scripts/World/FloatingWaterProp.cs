using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.World
{
    /// <summary>受碰撞推动的浮水道具：限速、水阻和水域边界约束。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class FloatingWaterProp : MonoBehaviour
    {
        private static readonly Vector2[] FootprintDirections =
        {
            Vector2.right, Vector2.left, Vector2.up, Vector2.down,
            new Vector2(0.7071068f, 0.7071068f), new Vector2(-0.7071068f, 0.7071068f),
            new Vector2(0.7071068f, -0.7071068f), new Vector2(-0.7071068f, -0.7071068f)
        };

        [SerializeField, InspectorName("水域瓦片")]
        [Tooltip("浮水道具可停留的水面 Tilemap；每次物理更新读取当前瓦片。")]
        private Tilemap _waterTiles;

        [SerializeField, InspectorName("道具刚体")]
        [Tooltip("本对象的 Dynamic Rigidbody2D；留空时在 Awake 自动取得。")]
        private Rigidbody2D _body;

        [SerializeField, InspectorName("岸边检查半径"), Min(0f)]
        [Tooltip("中心及周围八个采样点都在水域内才允许停留，应与实体碰撞半径相近。")]
        private float _shoreRadius = 0.08f;

        [SerializeField, InspectorName("最大漂移速度"), Min(0f)]
        [Tooltip("碰撞推动后的速度上限，单位为世界单位每秒。")]
        private float _maxSpeed = 1.5f;

        [SerializeField, InspectorName("水阻"), Min(0f)]
        [Tooltip("刚体线性阻力；松开推动后逐渐停下，不会主动漂动。")]
        private float _waterDrag = 3f;

        private CircleCollider2D _circle;
        private Vector2 _lastValidPosition;
        private bool _hasValidPosition;

        public Tilemap WaterTiles => _waterTiles;
        public Rigidbody2D Body => _body;

        private void Awake()
        {
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            _circle = GetComponent<CircleCollider2D>();
            if (_waterTiles == null || _body.bodyType != RigidbodyType2D.Dynamic)
            {
                Debug.LogError("浮水道具需要水面 Tilemap 和 Dynamic Rigidbody2D。", this);
                enabled = false;
                return;
            }

            _body.gravityScale = 0f;
            _body.freezeRotation = true;
            _body.drag = Mathf.Max(0f, _waterDrag);
            _lastValidPosition = _body.position;
            _hasValidPosition = IsFootprintOnWater(_lastValidPosition);
        }

        private void FixedUpdate()
        {
            Vector2 position = _body.position;
            Vector2 velocity = Vector2.ClampMagnitude(_body.velocity, Mathf.Max(0f, _maxSpeed));
            if (IsFootprintOnWater(position))
            {
                _lastValidPosition = position;
                _hasValidPosition = true;
            }
            else
            {
                // 只纠正到最近一次有效位置；水域被编辑移除时不搜索或传送到远处。
                if (!_hasValidPosition || !IsFootprintOnWater(_lastValidPosition))
                {
                    _hasValidPosition = false;
                    _body.velocity = Vector2.zero;
                    return;
                }
                _body.position = position = _lastValidPosition;
                velocity *= 0.25f;
            }

            float step = Time.fixedDeltaTime;
            if (!IsFootprintOnWater(position + velocity * step))
            {
                Vector2 horizontal = new Vector2(velocity.x, 0f);
                Vector2 vertical = new Vector2(0f, velocity.y);
                bool canMoveX = IsFootprintOnWater(position + horizontal * step);
                bool canMoveY = IsFootprintOnWater(position + vertical * step);
                // 凹角处两个单轴可能各自合法但合并后越界，因此每次只保留一个合法滑动轴。
                velocity = canMoveX && (!canMoveY || Mathf.Abs(velocity.x) >= Mathf.Abs(velocity.y))
                    ? horizontal : canMoveY ? vertical : Vector2.zero;
            }
            _body.velocity = velocity;
        }

        public bool IsFootprintOnWater(Vector2 position)
        {
            // 输入是刚体位置；碰撞中心可能因 Sprite 留白而设置了局部偏移。
            Vector2 center = position;
            if (_circle != null) center += (Vector2)_circle.transform.TransformVector(_circle.offset);
            if (_waterTiles == null || !HasWaterAt(center)) return false;
            float radius = Mathf.Max(0f, _shoreRadius);
            foreach (Vector2 direction in FootprintDirections)
            {
                if (!HasWaterAt(center + direction * radius)) return false;
            }
            return true;
        }

        private bool HasWaterAt(Vector2 position)
        {
            Vector3 worldPosition = new Vector3(position.x, position.y, _waterTiles.transform.position.z);
            return _waterTiles.HasTile(_waterTiles.WorldToCell(worldPosition));
        }
    }
}
