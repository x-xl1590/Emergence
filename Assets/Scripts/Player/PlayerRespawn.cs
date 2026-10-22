using System.Collections;
using System.Collections.Generic;
using Perception.AI;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>当前房间的死亡复位流程；不重载场景、不重播开场、不重置已拾取感官。</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerRespawn : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private PlayerController _player;
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private Rigidbody2D _body;
        [SerializeField] private SenseController _senses;
        [SerializeField] private PlayerCameraFollow _cameraFollow;
        [Tooltip("拖入场景中的重生点。移动该空对象即可调整复活位置，旋转只使用 Z 轴。")]
        [SerializeField] private Transform _respawnPoint;
        [Tooltip("保留已有怪物引用；开局还会自动收集同场景旧版怪物，无需为复制的怪物逐个接线。")]
        [SerializeField] private EnemyBrain[] _enemies = new EnemyBrain[0];
        [SerializeField] private WallContactPresenter[] _wallFeedback = new WallContactPresenter[0];
        [SerializeField, Min(0f)] private float _deathDelay = 0.65f;
        [SerializeField, Min(0f)] private float _protectionSeconds = 1f;
        [Tooltip("常驻 UI 中的检查点过渡。目标点没有 RespawnTransition 时沿用即时切换。")]
        [SerializeField] private CheckpointTransitionPresenter _transitionPresenter;
        [SerializeField] private DeathTextRelay _deathText;
        private Perception.Level03.Chapter03EntranceSequence _activeChapter03Entrance;
        private EnemyPose[] _enemyPoses;
        private bool _playerWasEnabled;
        private bool _playerWasSimulated;
        private Collider2D[] _playerColliders;
        private readonly List<Collider2D> _arrivalOverlaps = new List<Collider2D>(16);
        private readonly List<LevelEnd> _arrivalEnds = new List<LevelEnd>();
        private int _lastTransferFrame = -1;
        private float _transitionTimeScale;
        private bool _transitionAudioPause;
        private CheckpointTransferSequence _activeTransferSequence;
        public bool IsRespawning { get; private set; }
        public bool IsTransitioning { get; private set; }
        public bool IsRetrying { get; private set; }
        public Transform CurrentRespawnPoint => _respawnPoint;
        public int PositionRevision { get; private set; }
        public event System.Action CheckpointChanged;

        private struct EnemyPose
        {
            public EnemyBrain Brain;
            public Rigidbody2D Body;
            public Vector3 Position;
            public Quaternion Rotation;
            public bool WasEnabled;
            public bool WasSimulated;
        }

        private void Awake()
        {
            if (_health == null || _player == null || _motor == null || _body == null ||
                _senses == null || _cameraFollow == null || _respawnPoint == null)
            {
                Debug.LogError("PlayerRespawn 缺少玩家、生命、镜头或重生点引用。", this);
                enabled = false;
                return;
            }
            _playerColliders = _body.GetComponentsInChildren<Collider2D>(true);
            // 开局只收集一次，包含暂时未启用的房间；不在每帧或每次死亡时搜索场景。
            var enemies = new HashSet<EnemyBrain>(_enemies);
            foreach (var enemy in FindObjectsOfType<EnemyBrain>(true))
                if (enemy.gameObject.scene == gameObject.scene) enemies.Add(enemy);
            var poses = new List<EnemyPose>(enemies.Count);
            foreach (var enemy in enemies)
            {
                // 暗视觉怪物监听 Health 自行复位，避免两个流程重复修改同一刚体。
                if (enemy == null || enemy.TryGetComponent<DarknessWatcher>(out _)) continue;
                poses.Add(new EnemyPose
                {
                    Brain = enemy,
                    Body = enemy.GetComponent<Rigidbody2D>(),
                    Position = enemy.transform.position,
                    Rotation = enemy.transform.rotation
                });
            }
            _enemyPoses = poses.ToArray();
        }

        private void OnEnable()
        {
            if (_health != null) _health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Died -= OnDied;
            StopAllCoroutines();
            EndCheckpointTransition();
            // 中途禁用流程组件也必须解除冻结，不能把玩家永久留在死亡状态。
            if (IsRespawning) CompleteRespawn();
        }

        /// <summary>主动重试走完整死亡事件与当前检查点复活，不重置箱子或本局开门进度。</summary>
        public bool TryRetry()
        {
            if (!isActiveAndEnabled || IsRespawning || IsTransitioning || _health == null || _health.IsDead || _player == null ||
                !_player.isActiveAndEnabled || _body == null || !_body.simulated || _respawnPoint == null) return false;
            // 复用死亡事件完成复位，但让表现端识别主动重试，不播放死亡提示。
            IsRetrying = true;
            try { return _health.TryEndLife(); }
            finally { IsRetrying = false; }
        }

        /// <summary>仅更新重生点，不移动玩家，也不修改生命、感官或镜头。</summary>
        public bool TrySetRespawnPoint(PlayerController player, Transform destination)
        {
            if (!CanChangeCheckpoint(player, destination)) return false;
            CommitCheckpoint(destination, null);
            return true;
        }

        private bool CanChangeCheckpoint(PlayerController player, Transform destination)
        {
            return isActiveAndEnabled && !IsRespawning && !IsTransitioning && player != null && player == _player &&
                player.isActiveAndEnabled && !_health.IsDead && _body.simulated && destination != null &&
                destination.gameObject.scene == player.gameObject.scene && !destination.IsChildOf(player.transform) &&
                _lastTransferFrame != Time.frameCount;
        }

        private void CommitCheckpoint(Transform destination, System.Action committed)
        {
            _respawnPoint = destination;
            // 一次性区域在真正提交的同一帧消耗，自动存档才能同时记录检查点和触发结果。
            committed?.Invoke();
            CheckpointChanged?.Invoke();
        }

        /// <summary>仅供游戏内检查点区域使用；读取存档和结局入口仍走同步 TrySetRespawnPoint。</summary>
        public bool TryActivateCheckpoint(PlayerController player, Transform destination, System.Action committed = null)
        {
            if (!CanChangeCheckpoint(player, destination) || Time.timeScale <= 0f) return false;
            if (TryBeginCheckpointTransition(destination, null, committed)) return true;
            CommitCheckpoint(destination, committed);
            _lastTransferFrame = Time.frameCount;
            return true;
        }

        /// <summary>新载入场景后复用重生定位与满血流程，不发出死亡事件、不重播死亡字幕。</summary>
        public bool RestoreCheckpoint(Transform destination)
        {
            if (!TrySetRespawnPoint(_player, destination)) return false;
            _playerWasEnabled = true;
            _playerWasSimulated = true;
            // 怪物已由场景重新创建，不能用尚未记录的死亡前状态覆盖它们。
            if (_enemyPoses != null)
                for (int i = 0; i < _enemyPoses.Length; i++)
                {
                    var pose = _enemyPoses[i];
                    pose.WasEnabled = pose.Brain != null && pose.Brain.enabled;
                    pose.WasSimulated = pose.Body != null && pose.Body.simulated;
                    _enemyPoses[i] = pose;
                }
            foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
                if (_senses.IsUnlocked(kind)) _senses.TrySetEnabled(kind, false);
            _body.simulated = false;
            CompleteRespawn();
            if (_player.TryGetComponent(out TouchInteractor touch)) touch.Refresh();
            return true;
        }

        /// <summary>同场景过关或返回：起点同时成为新的死亡重生点，保留生命与感官状态。</summary>
        public bool TryTransfer(PlayerController player, Transform destination, LevelEnd source)
        {
            if (!CanChangeCheckpoint(player, destination) || Time.timeScale <= 0f || source == null || _arrivalEnds.Contains(source)) return false;
            if (TryBeginCheckpointTransition(destination, source, null)) return true;
            CommitTransfer(destination);
            return true;
        }

        private void CommitTransfer(Transform destination)
        {
            // 先关闭重入窗口；同一物理步可能仍派发旧位置的其他碰撞回调。
            _lastTransferFrame = Time.frameCount;
            CommitCheckpoint(destination, null);
            if (_player.TryGetComponent(out InteractionController interaction)) interaction.EndConversation();
            if (_player.TryGetComponent(out HearingPresenter hearing)) hearing.Clear();
            foreach (var wall in _wallFeedback) if (wall != null) wall.ClearContact();
            _motor.Stop();
            _body.simulated = false;
            Teleport(_body, destination.position, destination.rotation);
            PositionRevision++;
            _body.simulated = true;
            Physics2D.SyncTransforms();
            if (_player.TryGetComponent(out TouchInteractor touch)) touch.Refresh();
            RememberArrivalEnds();
            _cameraFollow.SnapToTarget();
        }

        private bool TryBeginCheckpointTransition(Transform destination, LevelEnd source, System.Action committed)
        {
            destination.TryGetComponent(out CheckpointTransferSequence sequence);
            bool playSequence = sequence != null && sequence.isActiveAndEnabled && sequence.CanPlay(source);
            if ((destination == _respawnPoint && !playSequence) || _transitionPresenter == null || !_transitionPresenter.IsReady ||
                !destination.TryGetComponent(out RespawnTransition settings) || !settings.isActiveAndEnabled || !settings.PlayTransition) return false;
            // 可选目标演出明确接受该源时，才允许同检查点再次播放。
            _activeTransferSequence = playSequence ? sequence : null;
            // 先占用入口，再启动协程；同物理步的其他出口不能插入第二次切换。
            IsTransitioning = true;
            _lastTransferFrame = Time.frameCount;
            _transitionTimeScale = Time.timeScale; _transitionAudioPause = AudioListener.pause;
            if (_player.TryGetComponent(out InteractionController interaction)) interaction.EndConversation();
            _motor.Stop(); Time.timeScale = 0f; AudioListener.pause = true;
            // 只通知已接受的可选演出，重复碰撞和失败请求不会播放起始反馈。
            if (_activeTransferSequence != null)
            {
                try { _activeTransferSequence.OnStarted(source); }
                catch (System.Exception error) { Debug.LogException(error, _activeTransferSequence); }
            }
            StartCoroutine(PlayCheckpointTransition(destination, source, settings, committed));
            return true;
        }

        private IEnumerator PlayCheckpointTransition(Transform destination, LevelEnd source, RespawnTransition settings, System.Action committed)
        {
            bool teleport = source != null;
            bool playSequence = _activeTransferSequence != null;
            var entrance = settings.Chapter03Entrance;
            bool custom = entrance != null && entrance.IsReady;
            _activeChapter03Entrance = custom ? entrance : null;
            if (custom) entrance.Begin();
            yield return _transitionPresenter.Cover(settings);
            // 目标或表现被外部移除时只解除本次暂停，不能提交半次传送。
            if (destination == null || settings == null || _transitionPresenter == null || !_transitionPresenter.IsReady ||
                (teleport && source == null) || _health.IsDead)
            { EndCheckpointTransition(); yield break; }
            if (custom)
            {
                yield return entrance.Play();
                if (entrance == null || !entrance.Completed || destination == null || _health.IsDead ||
                    _transitionPresenter == null || !_transitionPresenter.IsReady)
                { EndCheckpointTransition(); yield break; }
            }
            if (playSequence)
            {
                if (_activeTransferSequence == null || !_activeTransferSequence.isActiveAndEnabled)
                { EndCheckpointTransition(); yield break; }
                yield return _activeTransferSequence.PlayBeforeCommit(source);
                // 取消或中途失效的演出不提交传送，也不能通知剧情成功落地。
                if (_activeTransferSequence == null || !_activeTransferSequence.isActiveAndEnabled ||
                    !_activeTransferSequence.FinishedNormally || !_activeTransferSequence.CanPlay(source) ||
                    destination == null || settings == null || _transitionPresenter == null || !_transitionPresenter.IsReady ||
                    (teleport && source == null) || _health.IsDead)
                { EndCheckpointTransition(); yield break; }
            }
            if (teleport) CommitTransfer(destination);
            else CommitCheckpoint(destination, committed);
            if (teleport && _activeTransferSequence != null) _activeTransferSequence.OnCommitted(source);
            if (custom) entrance.Clear();
            else
            {
                var messages = _activeTransferSequence != null ? _activeTransferSequence.ResolveMessages(source, settings.Messages) : settings.Messages;
                yield return _transitionPresenter.ShowMessages(settings, messages);
            }
            if (settings != null && _transitionPresenter != null && _transitionPresenter.IsReady)
                yield return _transitionPresenter.Reveal(settings);
            EndCheckpointTransition();
        }

        private void EndCheckpointTransition()
        {
            // OnDisable 停止协程也到此处，保证可选演出不会留下遮幕。
            if (_activeTransferSequence != null) _activeTransferSequence.Clear();
            _activeTransferSequence = null;
            if (!IsTransitioning) return;
            if (_activeChapter03Entrance != null) _activeChapter03Entrance.Clear();
            _activeChapter03Entrance = null;
            if (_transitionPresenter != null) _transitionPresenter.Clear();
            IsTransitioning = false;
            _lastTransferFrame = Time.frameCount;
            Time.timeScale = _transitionTimeScale; AudioListener.pause = _transitionAudioPause;
            if (_motor != null) _motor.Stop();
        }

        /// <summary>区域循环等普通位移：保留移动方向、生命、感官和重生点。</summary>
        public bool TryRelocate(PlayerController player, Vector2 destination)
        {
            if (!isActiveAndEnabled || IsRespawning || IsTransitioning || player != _player || !_player.isActiveAndEnabled ||
                _health.IsDead || !_body.simulated || _lastTransferFrame == Time.frameCount) return false;
            _lastTransferFrame = Time.frameCount;
            Vector2 velocity = _body.velocity;
            float angularVelocity = _body.angularVelocity;
            if (_player.TryGetComponent(out InteractionController interaction)) interaction.EndConversation();
            if (_player.TryGetComponent(out HearingPresenter hearing)) hearing.Clear();
            foreach (var wall in _wallFeedback) if (wall != null) wall.ClearContact();
            _body.simulated = false;
            Teleport(_body, new Vector3(destination.x, destination.y, _body.transform.position.z), _body.transform.rotation);
            PositionRevision++;
            _body.simulated = true;
            _body.velocity = velocity;
            _body.angularVelocity = angularVelocity;
            Physics2D.SyncTransforms();
            if (_player.TryGetComponent(out TouchInteractor touch)) touch.Refresh();
            RememberArrivalEnds();
            _cameraFollow.SnapToTarget();
            return true;
        }

        private void FixedUpdate()
        {
            if (_body == null || !_body.simulated) return;
            for (int i = _arrivalEnds.Count - 1; i >= 0; i--)
                if (_arrivalEnds[i] == null || !OverlapsPlayer(_arrivalEnds[i].Trigger)) _arrivalEnds.RemoveAt(i);
        }

        private bool OverlapsPlayer(Collider2D area)
        {
            if (area == null || !area.enabled || !area.gameObject.activeInHierarchy) return false;
            foreach (var collider in _playerColliders)
                if (collider != null && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy &&
                    collider.Distance(area).isOverlapped) return true;
            return false;
        }

        private void RememberArrivalEnds()
        {
            _arrivalEnds.Clear();
            // 落点若在返回触发区内，必须真正离开后再次进入才允许返回，避免两端来回弹跳。
            var filter = new ContactFilter2D { useTriggers = true };
            foreach (var collider in _playerColliders)
            {
                if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy) continue;
                collider.OverlapCollider(filter, _arrivalOverlaps);
                foreach (var overlap in _arrivalOverlaps)
                    if (overlap.TryGetComponent(out LevelEnd end) && !_arrivalEnds.Contains(end)) _arrivalEnds.Add(end);
            }
        }

        private void OnDied()
        {
            if (IsRespawning || !isActiveAndEnabled) return;
            IsRespawning = true;
            _playerWasEnabled = _player.enabled;
            _playerWasSimulated = _body.simulated;
            _player.enabled = false;
            _motor.Stop();
            _body.simulated = false;
            foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
                if (_senses.IsUnlocked(kind)) _senses.TrySetEnabled(kind, false);
            foreach (var wall in _wallFeedback) if (wall != null) wall.ClearContact();
            for (int i = 0; i < _enemyPoses.Length; i++)
            {
                var pose = _enemyPoses[i];
                if (pose.Brain == null || pose.Body == null) continue;
                pose.WasEnabled = pose.Brain.enabled;
                pose.WasSimulated = pose.Body.simulated;
                pose.Brain.enabled = false;
                pose.Body.velocity = Vector2.zero;
                pose.Body.angularVelocity = 0f;
                pose.Body.simulated = false;
                _enemyPoses[i] = pose;
            }
            StartCoroutine(WaitAndRespawn());
        }

        private IEnumerator WaitAndRespawn()
        {
            if (_deathDelay > 0f)
            {
                bool blackDeath = _deathText != null && (_health.LastDamageSource == Health.DamageSource.Projectile || _health.LastDamageSource == Health.DamageSource.StoneAngel ||
                    _health.LastDamageSource == Health.DamageSource.SnowGuard || _health.LastDamageSource == Health.DamageSource.SnowLost);
                if (blackDeath) yield return new WaitForSecondsRealtime(_deathDelay);
                else yield return new WaitForSeconds(_deathDelay);
            }
            while (_deathText != null && _deathText.BlocksRespawn) yield return null;
            CompleteRespawn();
        }

        private void CompleteRespawn()
        {
            // 暂停模拟期间同步刚体和图形位置，避免插值和镜头沿死亡路径滑回出生点。
            if (_body != null && _respawnPoint != null)
            {
                _motor.Stop();
                Teleport(_body, _respawnPoint.position, _respawnPoint.rotation);
                PositionRevision++;
            }
            if (_enemyPoses != null)
            {
                foreach (var pose in _enemyPoses)
                {
                    if (pose.Brain == null || pose.Body == null) continue;
                    Teleport(pose.Body, pose.Position, pose.Rotation);
                    pose.Body.simulated = pose.WasSimulated;
                    pose.Brain.enabled = pose.WasEnabled;
                }
            }
            if (_health != null) _health.Revive(_protectionSeconds);
            if (_body != null) _body.simulated = _playerWasSimulated;
            Physics2D.SyncTransforms();
            if (_body != null && _body.simulated) RememberArrivalEnds();
            if (_cameraFollow != null) _cameraFollow.SnapToTarget();
            IsRespawning = false;
            if (_player != null) _player.enabled = _playerWasEnabled;
        }

        private static void Teleport(Rigidbody2D body, Vector3 position, Quaternion rotation)
        {
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = position;
            body.rotation = rotation.eulerAngles.z;
            body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation.eulerAngles.z));
            // 即使传送距离很短，也不能把位移误记为玩家走过的气味路径。
            if (body.TryGetComponent(out ScentTrailEmitter scent)) scent.BreakTrail();
        }

        private void OnDrawGizmosSelected()
        {
            if (_respawnPoint == null) return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(_respawnPoint.position, 0.3f);
        }
    }
}
