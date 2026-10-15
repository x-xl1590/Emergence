using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    /// <summary>双压力板授权，区域内触觉蓄力；完成后仅锁定开门结果，不复位世界。</summary>
    [DefaultExecutionOrder(75)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class DualPlateCharge : MonoBehaviour
    {
        [SerializeField] private PressurePlate _plateA;
        [SerializeField] private PressurePlate _plateB;
        [SerializeField] private PlayerController _player;
        [SerializeField] private Door _door;
        [SerializeField, Min(0.1f)] private float _chargeSeconds = 5f;
        [SerializeField, Min(0.1f)] private float _drainSeconds = 3f;
        private BoxCollider2D _area;
        private Collider2D[] _playerColliders;
        private SenseController _senses;
        private Health _health;
        private float _progress;
        public bool IsCompleted { get; private set; }
        public bool IsCharging { get; private set; }
        // 天气只读取两块板的当前状态，不受蓄力是否完成或玩家是否在蓄力区影响。
        public int PressedPlateCount =>
            (_plateA != null && _plateA.isActiveAndEnabled && _plateA.IsPressed ? 1 : 0) +
            (_plateB != null && _plateB != _plateA && _plateB.isActiveAndEnabled && _plateB.IsPressed ? 1 : 0);
        public event System.Action Completed;
        public void RestoreCompleted() { IsCompleted = true; _progress = 0f; }
        public bool IsActivated => isActiveAndEnabled && _area != null && _area.enabled &&
            _plateA != null && _plateB != null && _plateA.isActiveAndEnabled && _plateB.isActiveAndEnabled &&
            _plateA.IsPressed && _plateB.IsPressed;
        public float Progress => IsActivated ? _progress : 0f;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

        private void Awake()
        {
            _area = GetComponent<BoxCollider2D>();
            if (_plateA == null || _plateB == null || _plateA == _plateB || _player == null || _door == null || !_area.isTrigger)
            {
                Debug.LogError("DualPlateCharge 需要两个不同压力板、Player、Door，并勾选区域 Is Trigger。", this);
                enabled = false;
                return;
            }
            _senses = _player.GetComponent<SenseController>();
            _health = _player.GetComponent<Health>();
            _playerColliders = _player.GetComponentsInChildren<Collider2D>(true);
            if (_senses == null || _health == null)
            {
                Debug.LogError("DualPlateCharge 的 Player 缺少 SenseController 或 Health。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_plateA != null) _plateA.PressedChanged += OnPlateChanged;
            if (_plateB != null) _plateB.PressedChanged += OnPlateChanged;
            if (_health != null) _health.Died += OnPlayerDied;
        }

        private void OnDisable()
        {
            IsCharging = false;
            if (_plateA != null) _plateA.PressedChanged -= OnPlateChanged;
            if (_plateB != null) _plateB.PressedChanged -= OnPlateChanged;
            if (_health != null) _health.Died -= OnPlayerDied;
            _progress = 0f;
        }

        private void OnPlateChanged(bool pressed)
        {
            if (!IsActivated) IsCharging = false;
            if (!IsActivated) _progress = 0f;
        }

        private void OnPlayerDied()
        {
            IsCharging = false;
            if (!IsCompleted) _progress = 0f;
        }

        private void FixedUpdate()
        {
            IsCharging = false;
            // 顺序 75：先读取压力板（50）的本步状态，再由门（100）处理碰撞。
            if (!IsActivated) { _progress = 0f; return; }
            if (IsCompleted) { _progress = 1f; return; }
            if (_health.IsDead) { _progress = 0f; return; }
            bool charging = _player.isActiveAndEnabled && _senses.isActiveAndEnabled &&
                _senses.IsEnabled(SenseKind.Touch) && OverlapsPlayer();
            IsCharging = charging;
            float seconds = charging ? _chargeSeconds : _drainSeconds;
            _progress = Mathf.MoveTowards(_progress, charging ? 1f : 0f, Time.fixedDeltaTime / Mathf.Max(0.1f, seconds));
            if (_progress < 1f || _door == null || !_door.isActiveAndEnabled) return;
            IsCompleted = true;
            _door.UnlockPermanently();
            Completed?.Invoke();
        }

        private bool OverlapsPlayer()
        {
            // 查询当前真实重叠，传送、重生和多个玩家碰撞体不会留下过期的“仍在区域内”标记。
            foreach (var collider in _playerColliders)
                if (collider != null && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy &&
                    collider.attachedRigidbody != null && collider.attachedRigidbody.simulated &&
                    collider.Distance(_area).isOverlapped) return true;
            return false;
        }
    }
}
