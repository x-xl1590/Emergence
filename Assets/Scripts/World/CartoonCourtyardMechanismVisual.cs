using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>只读取第一关机关状态并换图；原压板、门、拾取与碰撞继续负责全部规则。</summary>
    [DefaultExecutionOrder(600)]
    public sealed class CartoonCourtyardMechanismVisual : MonoBehaviour
    {
        [SerializeField] private WorldVisualGroup _world;
        [SerializeField] private PressurePlate _plate;
        [SerializeField] private Door _door;
        [SerializeField] private SensePickup _pickup;
        [SerializeField] private SpriteRenderer _plateVisual;
        [SerializeField] private SpriteRenderer _doorVisual;
        [SerializeField] private SpriteRenderer _pickupVisual;
        [SerializeField] private Sprite _plateIdle, _platePressed, _gateClosed, _gateOpen;
        [SerializeField] private Renderer[] _originalVisuals = new Renderer[0];
        private readonly Dictionary<Renderer, bool> _previousHidden = new Dictionary<Renderer, bool>();
        public SpriteRenderer PickupMarker => _pickupVisual;
        public SensePickup PickupSource => _pickup;

        public void Configure(WorldVisualGroup world, PressurePlate plate, Door door, SensePickup pickup,
            SpriteRenderer plateVisual, SpriteRenderer doorVisual, SpriteRenderer pickupVisual,
            Sprite plateIdle, Sprite platePressed, Sprite gateClosed, Sprite gateOpen, Renderer[] originals)
        {
            _world = world; _plate = plate; _door = door; _pickup = pickup;
            _plateVisual = plateVisual; _doorVisual = doorVisual; _pickupVisual = pickupVisual;
            _plateIdle = plateIdle; _platePressed = platePressed; _gateClosed = gateClosed; _gateOpen = gateOpen;
            _originalVisuals = originals;
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            _previousHidden.Clear();
            foreach (Renderer item in _originalVisuals) if (item != null) _previousHidden[item] = item.forceRenderingOff;
        }

        private void Start()
        {
            // 原拾取菱形的 LineRenderer 在 OnEnable 中创建；Start 时缓存一次，避免每帧层级查找。
            if (!Application.isPlaying || _pickup == null) return;
            var originals = new List<Renderer>(_originalVisuals);
            foreach (Renderer item in _pickup.GetComponentsInChildren<Renderer>(true))
            {
                if (item == null || originals.Contains(item)) continue;
                originals.Add(item); _previousHidden[item] = item.forceRenderingOff;
            }
            _originalVisuals = originals.ToArray();
            RefreshVisuals(_world != null && _world.IsVisible);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            // 原视觉的颜色/开门 enabled 仍由原组件写入；最后只隐藏其渲染，绝不禁用承载逻辑的对象。
            foreach (Renderer item in _originalVisuals) if (item != null) item.forceRenderingOff = true;
            RefreshVisuals(_world != null && _world.IsVisible);
        }

        public void RefreshVisuals(bool worldVisible)
        {
            if (_plateVisual != null && _plate != null)
            {
                _plateVisual.transform.position = _plate.transform.position;
                _plateVisual.sprite = _plate.IsPressed ? _platePressed : _plateIdle;
                _plateVisual.gameObject.SetActive(_plate.gameObject.activeInHierarchy);
                _plateVisual.forceRenderingOff = !worldVisible;
            }
            if (_doorVisual != null && _door != null)
            {
                _doorVisual.transform.position = _door.transform.position + new Vector3(0f, 0.25f, 0f);
                _doorVisual.sprite = _door.IsOpen ? _gateOpen : _gateClosed;
                _doorVisual.gameObject.SetActive(_door.gameObject.activeInHierarchy);
                _doorVisual.forceRenderingOff = !worldVisible;
            }
            if (_pickupVisual != null && _pickup != null)
            {
                _pickupVisual.transform.position = _pickup.transform.position;
                _pickupVisual.gameObject.SetActive(_pickup.gameObject.activeInHierarchy);
                // 未取得视觉前，必要拾取标记沿用原菱形的始终可见例外。
                _pickupVisual.forceRenderingOff = false;
            }
        }

        private void OnDisable()
        {
            foreach (var pair in _previousHidden) if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
            _previousHidden.Clear();
        }
    }
}
