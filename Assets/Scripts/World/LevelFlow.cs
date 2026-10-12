using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>开场、自动撞墙、玩家接管；房间与玩家的位置完全由场景决定，不编排任何解谜结果。</summary>
    public sealed class LevelFlow : MonoBehaviour
    {
        public enum Phase { Opening, ApproachWall, ContactPause, Playing }
        [Tooltip("测试时跳过开场和自动撞墙，直接交还移动控制；取消勾选恢复完整流程。")]
        [SerializeField] private bool _skipOpening;
        [SerializeField] private OpeningSequenceController _opening;
        [SerializeField] private OpeningPrelude _prelude;
        [SerializeField] private Transform _worldRoot;
        [SerializeField] private PlayerController _player;
        [SerializeField] private DiamondVisual _diamond;
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private WallContactProbe _probe;
        [SerializeField] private WallOutline _arrivalWall;
        [SerializeField] private PlayerCameraFollow _cameraFollow;
        [SerializeField, Range(0.05f, 1f)] private float _approachInput = 0.45f;
        [Tooltip("自动接近阶段的世界方向，应指向 Arrival Wall。改动玩家出生点或墙体位置后要同步调整；长度不影响速度。")]
        [SerializeField] private Vector2 _approachDirection = Vector2.up;
        [SerializeField, Min(0f)] private float _impactPause = 0.3f;
        private float _phaseTime;
        public Phase CurrentPhase { get; private set; }
        public event System.Action GameplayStarted;

        private void Awake()
        {
            if (SaveSession.HasLaunchRequest) _skipOpening = SaveSession.PendingLoad != null;
            if (_prelude != null) _prelude.Prepare(!_skipOpening);
            if (_opening == null || _worldRoot == null || _player == null || _diamond == null ||
                _motor == null || _probe == null || _arrivalWall == null || _cameraFollow == null)
            {
                Debug.LogError("LevelFlow 缺少开场、玩家、墙体或镜头引用。", this);
                enabled = false;
                return;
            }
            // 玩家和房间的编辑期位置就是正式布局：告诉开场对齐到出生点，之后不再搬动任何对象。
            _opening.SetSpawnTarget(_player.transform.position);
            _opening.SetExitSpeed(_motor.MoveSpeed * Mathf.Clamp01(_approachDirection.magnitude * _approachInput));
            _player.enabled = false;
            _player.gameObject.SetActive(false);
            _worldRoot.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (_probe != null) _probe.Contact += OnContact;
        }

        private void OnDisable()
        {
            if (_probe != null) _probe.Contact -= OnContact;
            if (_motor != null) _motor.Stop();
        }

        private void LateUpdate()
        {
            if (CurrentPhase == Phase.Opening && _skipOpening)
            {
                _opening.SkipToGameplay(_diamond);
                HandOverToGameplay();
                StartPlaying();
                return;
            }
            _phaseTime += Time.deltaTime;
            if (CurrentPhase == Phase.Opening && _opening.IsReadyForHandoff)
            {
                _opening.ReleaseTo(_diamond);
                Vector2 intent = Vector2.ClampMagnitude(_approachDirection * _approachInput, 1f);
                HandOverToGameplay(_opening.UsesReferenceFlight ? (Vector3)(intent * _motor.MoveSpeed) : Vector3.zero);
                _motor.BeginMoving(intent);
                CurrentPhase = Phase.ApproachWall;
                _phaseTime = 0f;
            }
            else if (CurrentPhase == Phase.ApproachWall && _phaseTime > 6f)
            {
                
                StartPlaying();
            }
            else if (CurrentPhase == Phase.ContactPause && _phaseTime >= _impactPause)
            {
                StartPlaying();
            }
        }

        private void OnContact(WallOutline wall, Vector2 point)
        {
            if (CurrentPhase != Phase.ApproachWall || wall != _arrivalWall) return;
            _motor.Stop();
            CurrentPhase = Phase.ContactPause;
            _phaseTime = 0f;
        }

        /// <summary>接管瞬间的交接：启用房间与玩家，并当场锁定镜头跟随偏移。</summary>
        private void HandOverToGameplay(Vector3 velocity = default)
        {
            // 位置完全交给场景：房间与玩家保持编辑期布局，交接只负责启用。
            _worldRoot.gameObject.SetActive(true);
            _player.gameObject.SetActive(true);
            // 顺序要求：此刻镜头正停在开场终点构图，玩家还没有开始自动接近。
            // 偏移必须在这里锁定；若等到撞墙后（玩家已移动）才锁定，接近距离会被算进偏移，角色会一直偏在画面一侧。
            _cameraFollow.BeginFollowing(_player.transform, velocity);
        }

        private void StartPlaying()
        {
            _motor.Stop();
            CurrentPhase = Phase.Playing;
            _player.enabled = true;
            GameplayStarted?.Invoke();
        }
    }
}
