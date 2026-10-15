using System;
using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    /// <summary>首次进入区域时请求主角独白；存档负责恢复已完成状态。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class DialogueTrigger : MonoBehaviour
    {
        [SerializeField] private DialogueFlow _flow;
        [Tooltip("开启视觉后才触发；关闭时不消耗，留在区域开启视觉也会尝试。")]
        [SerializeField] private bool _requiresVision = true;
        [SerializeField] private DialogueLine[] _lines = Array.Empty<DialogueLine>();
        [Tooltip("可选。单目标在目标处读对白再返回；双目标先完整巡看并返回再读对白；留空直接显示。")]
        [SerializeField] private DialogueCameraSequence _camera;

        private BoxCollider2D _trigger;
        private Collider2D _occupantCollider;
        private PlayerController _occupant;
        private SenseController _occupantSenses;
        private bool _startedThisVisit;

        public bool IsCompleted { get; private set; }
        public event Action Completed;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

        private void Awake()
        {
            _trigger = GetComponent<BoxCollider2D>();
            if (!_trigger.isTrigger)
            {
                Debug.LogError("DialogueTrigger 的 BoxCollider2D 必须勾选 Is Trigger。", this);
                enabled = false;
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => TrackAndTry(other);
        private void OnTriggerStay2D(Collider2D other) => TrackAndTry(other);

        private void TrackAndTry(Collider2D other)
        {
            if (!isActiveAndEnabled || IsCompleted || other.isTrigger || other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent(out PlayerController player)) return;
            if (!IsActuallyOverlapping(other)) return;

            if (_occupant != player)
            {
                ClearOccupant();
                _occupant = player;
                _occupantSenses = player.GetComponent<SenseController>();
            }
            _occupantCollider = other;
            TryBegin();
        }

        private void Update()
        {
            if (_occupant == null) return;
            // 传送可能没有可靠的 Exit 回调；必须检查真实位置，不能凭旧触发消息播放。
            if (!IsActuallyOverlapping(_occupantCollider))
            {
                ClearOccupant();
                return;
            }
            TryBegin();
        }

        private void TryBegin()
        {
            if (IsCompleted || _startedThisVisit || Time.timeScale <= 0f || _flow == null ||
                _occupant == null || !_occupant.isActiveAndEnabled ||
                !IsActuallyOverlapping(_occupantCollider)) return;
            if (_requiresVision && (_occupantSenses == null || !_occupantSenses.IsEnabled(SenseKind.Vision))) return;

            // 忙碌时继续等待；成功发起后，中断也必须离区再进入，避免每帧强制重播。
            if (_flow.TryBeginRegion(this, _lines, _camera, _requiresVision)) _startedThisVisit = true;
        }

        private bool IsActuallyOverlapping(Collider2D other)
        {
            return _trigger != null && _trigger.enabled && _trigger.gameObject.activeInHierarchy &&
                other != null && other.enabled && other.gameObject.activeInHierarchy &&
                other.attachedRigidbody != null && other.attachedRigidbody.simulated &&
                other.Distance(_trigger).isOverlapped;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other == _occupantCollider && !IsActuallyOverlapping(other)) ClearOccupant();
        }

        private void ClearOccupant()
        {
            _occupantCollider = null;
            _occupant = null;
            _occupantSenses = null;
            _startedThisVisit = false;
        }

        public void MarkCompleted()
        {
            if (IsCompleted) return;
            IsCompleted = true;
            Completed?.Invoke();
        }

        /// <summary>载入存档时直接恢复，不再次发布剧情完成事件或触发自动保存。</summary>
        public void RestoreCompleted() => IsCompleted = true;

        private void OnDisable() => ClearOccupant();
    }
}
