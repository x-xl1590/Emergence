using Perception.AI;
using Perception.World;
using UnityEngine;

namespace Perception.Audio
{
    /// <summary>读取实体的真实状态并发布空间声音；不修改移动、追逐、压力板或蓄力规则。</summary>
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    public sealed class WorldAudioRelay : MonoBehaviour
    {
        [Header("可选：玩家生命，只用于死亡/重生时断开影兽脚步采样")]
        [SerializeField] private Health _playerHealth;

        [Header("推箱：按实际刚体位移启停，不读取玩家触觉")]
        [SerializeField] private PushableBox _box;
        [SerializeField] private Rigidbody2D _boxBody;
        [SerializeField] private SoundEmitter _boxStartEmitter;
        [SerializeField] private SoundEmitter _boxMovementEmitter;
        [SerializeField] private SoundEmitter _boxStopEmitter;
        [SerializeField, Min(0.001f)] private float _boxMinimumSpeed = 0.04f;
        [SerializeField, Min(0f)] private float _boxStopGraceSeconds = 0.08f;

        [Header("双板蓄力：四个独立声源，避免开始音覆盖持续音")]
        [SerializeField] private DualPlateCharge _charge;
        [SerializeField] private SoundEmitter _chargeStartEmitter;
        [SerializeField] private SoundEmitter _chargeLoopEmitter;
        [SerializeField] private SoundEmitter _chargeReleaseEmitter;
        [SerializeField] private SoundEmitter _chargeCompleteEmitter;

        [Header("影兽：发现变化与真实步伐；不因听觉开关重播")]
        [SerializeField] private EnemyBrain _enemy;
        [SerializeField] private Rigidbody2D _enemyBody;
        [SerializeField] private SoundEmitter _enemyNoticeEmitter;
        [SerializeField] private SoundEmitter[] _enemyStepEmitters = new SoundEmitter[0];
        [Tooltip("实际移动多少世界单位发出下一步；卡墙和静止不会继续发声。")]
        [SerializeField, Min(0.01f)] private float _enemyStepDistance = 0.22f;
        [Tooltip("超过此单步位移按传送处理，不补发脚步。")]
        [SerializeField, Min(0.1f)] private float _maximumSampleDistance = 1.5f;

        private Vector2 _previousBoxPosition;
        private Vector2 _previousEnemyPosition;
        private bool _hasBoxSample;
        private bool _wasBoxMoving;
        private bool _hasEnemySample;
        private bool _wasCharging;
        private bool _wasCompleted;
        private bool _wasChasing;
        private float _lastBoxMotionTime;
        private float _enemyWalkedDistance;
        private int _nextEnemyStep;

        private void Awake()
        {
            // 只补同对象的必然关联，不搜索全场景，也不代替 Inspector 的跨对象接线。
            if (_box != null && _boxBody == null) _boxBody = _box.GetComponent<Rigidbody2D>();
            if (_enemy != null && _enemyBody == null) _enemyBody = _enemy.GetComponent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            if (_playerHealth != null)
            {
                _playerHealth.Died += ResetEnemySampling;
                _playerHealth.Revived += ResetEnemySampling;
            }
            _hasBoxSample = false;
            _wasBoxMoving = false;
            _wasCharging = false;
            _wasCompleted = _charge != null && _charge.IsCompleted;
            _lastBoxMotionTime = float.NegativeInfinity;
            ResetEnemySampling();
        }

        private void OnDisable()
        {
            if (_playerHealth != null)
            {
                _playerHealth.Died -= ResetEnemySampling;
                _playerHealth.Revived -= ResetEnemySampling;
            }
            Stop(_boxStartEmitter);
            Stop(_boxMovementEmitter);
            Stop(_boxStopEmitter);
            Stop(_chargeStartEmitter);
            Stop(_chargeLoopEmitter);
            Stop(_chargeReleaseEmitter);
            Stop(_chargeCompleteEmitter);
            ResetEnemySampling();
            _hasBoxSample = false;
            _wasBoxMoving = false;
            _wasCharging = false;
        }

        private void FixedUpdate()
        {
            UpdateBoxSound();
            UpdateEnemySteps();
        }

        private void LateUpdate()
        {
            // UI 暂停时只由 AudioListener 暂停播放，不能制造一次蓄力放开或重新发现。
            if (Time.timeScale <= 0f) return;
            UpdateChargeSound();
            UpdateEnemyNotice();
        }

        private void UpdateBoxSound()
        {
            if (_box == null || !_box.isActiveAndEnabled || _boxBody == null || !_boxBody.simulated)
            {
                _hasBoxSample = false;
                _wasBoxMoving = false;
                Stop(_boxMovementEmitter);
                return;
            }
            Vector2 position = _boxBody.position;
            if (!_hasBoxSample)
            {
                _previousBoxPosition = position;
                _hasBoxSample = true;
                return;
            }
            float distance = Vector2.Distance(position, _previousBoxPosition);
            _previousBoxPosition = position;
            if (distance > _maximumSampleDistance)
            {
                _lastBoxMotionTime = float.NegativeInfinity;
                _wasBoxMoving = false;
                Stop(_boxMovementEmitter);
                return;
            }
            bool moving = distance > _boxMinimumSpeed * Mathf.Max(0.001f, Time.fixedDeltaTime);
            if (moving) _lastBoxMotionTime = Time.time;
            bool playing = moving || Time.time - _lastBoxMotionTime < _boxStopGraceSeconds;
            if (playing && !_wasBoxMoving) Emit(_boxStartEmitter);
            else if (!playing && _wasBoxMoving) Emit(_boxStopEmitter);
            if (playing) { if (_boxMovementEmitter != null) _boxMovementEmitter.StartLoop(); }
            else Stop(_boxMovementEmitter);
            _wasBoxMoving = playing;
        }

        private void UpdateChargeSound()
        {
            if (_charge == null || !_charge.isActiveAndEnabled ||
                (_playerHealth != null && _playerHealth.IsDead))
            {
                _wasCharging = false;
                Stop(_chargeLoopEmitter);
                return;
            }
            bool completed = _charge.IsCompleted;
            bool charging = !completed && _charge.IsCharging;
            if (completed && !_wasCompleted)
            {
                // 完成取代同一帧的放开声，门本身继续由已有 MechanismSoundRelay 发声。
                Stop(_chargeLoopEmitter);
                Emit(_chargeCompleteEmitter);
            }
            else if (charging && !_wasCharging)
            {
                Emit(_chargeStartEmitter);
                if (_chargeLoopEmitter != null) _chargeLoopEmitter.StartLoop();
            }
            else if (!charging && _wasCharging)
            {
                Stop(_chargeLoopEmitter);
                Emit(_chargeReleaseEmitter);
            }
            if (charging && _chargeLoopEmitter != null && !_chargeLoopEmitter.IsLooping)
                _chargeLoopEmitter.StartLoop();
            _wasCharging = charging;
            _wasCompleted = completed;
        }

        private void UpdateEnemyNotice()
        {
            if (_enemy == null || !_enemy.isActiveAndEnabled ||
                (_playerHealth != null && _playerHealth.IsDead))
            {
                _wasChasing = false;
                return;
            }
            bool chasing = _enemy.CurrentState == EnemyBrain.State.Chase;
            if (chasing && !_wasChasing) Emit(_enemyNoticeEmitter);
            _wasChasing = chasing;
        }

        private void UpdateEnemySteps()
        {
            if (_enemy == null || !_enemy.isActiveAndEnabled || _enemyBody == null || !_enemyBody.simulated ||
                (_playerHealth != null && _playerHealth.IsDead))
            {
                _hasEnemySample = false;
                _enemyWalkedDistance = 0f;
                return;
            }
            Vector2 position = _enemyBody.position;
            if (!_hasEnemySample)
            {
                _previousEnemyPosition = position;
                _hasEnemySample = true;
                return;
            }
            float distance = Vector2.Distance(position, _previousEnemyPosition);
            _previousEnemyPosition = position;
            if (distance > _maximumSampleDistance)
            {
                _enemyWalkedDistance = 0f;
                return;
            }
            if (distance <= 0.0001f) return;
            _enemyWalkedDistance += distance;
            if (_enemyWalkedDistance < _enemyStepDistance) return;
            // 每个物理步最多一个落脚声，短暂卡顿也不把漏掉的声音挤到同一帧。
            _enemyWalkedDistance %= Mathf.Max(0.01f, _enemyStepDistance);
            if (_enemyStepEmitters == null || _enemyStepEmitters.Length == 0) return;
            Emit(_enemyStepEmitters[_nextEnemyStep % _enemyStepEmitters.Length]);
            _nextEnemyStep++;
        }

        private void ResetEnemySampling()
        {
            _hasEnemySample = false;
            _enemyWalkedDistance = 0f;
            _nextEnemyStep = 0;
            _wasChasing = _enemy != null && _enemy.isActiveAndEnabled &&
                _enemy.CurrentState == EnemyBrain.State.Chase;
            Stop(_enemyNoticeEmitter);
            if (_enemyStepEmitters != null)
                foreach (var emitter in _enemyStepEmitters) Stop(emitter);
        }

        private static void Emit(SoundEmitter emitter) { if (emitter != null) emitter.EmitOnce(); }
        private static void Stop(SoundEmitter emitter) { if (emitter != null) emitter.Stop(); }
    }
}
