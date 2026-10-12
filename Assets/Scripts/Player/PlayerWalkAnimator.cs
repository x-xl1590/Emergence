using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>只把移动意图转换为 Animator 参数；不驱动物理，也不管理感官显隐。</summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class PlayerWalkAnimator : MonoBehaviour
    {
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private Animator _animator;
        [Tooltip("相对素材 5 FPS 的播放倍率，不改变玩家移动速度。")]
        [SerializeField, Min(0.01f)] private float _playbackSpeed = 1f;
        private static readonly int DirectionId = Animator.StringToHash("Direction");
        private static readonly int WalkingId = Animator.StringToHash("Walking");
        private int _direction; // 0 正面/下，1 背面/上，2 左，3 右。

        private void Awake()
        {
            if (_motor == null) _motor = GetComponent<ActorMotor2D>();
            if (_motor == null || _animator == null || _animator.runtimeAnimatorController == null)
            {
                Debug.LogError("PlayerWalkAnimator 需要移动组件和已配置 Controller 的 Animator。", this);
                enabled = false;
            }
        }
        private void Update()
        {
            // 使用缩放时间的 Animator 随世界暂停，保持当前帧，不在暂停时跳回站立帧。
            if (Time.timeScale <= 0f) return;
            Vector2 intent = _motor.isActiveAndEnabled ? _motor.MoveIntent : Vector2.zero;
            bool walking = intent.sqrMagnitude > 0.0001f;
            if (walking)
            {
                float x = Mathf.Abs(intent.x), y = Mathf.Abs(intent.y);
                if (!Mathf.Approximately(x, y)) _direction = x > y ? (intent.x > 0 ? 3 : 2) : (intent.y > 0 ? 1 : 0);
            }
            _animator.speed = Mathf.Max(0.01f, _playbackSpeed);
            _animator.SetInteger(DirectionId, _direction);
            _animator.SetBool(WalkingId, walking);
        }
    }
}
