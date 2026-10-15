using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    public sealed class SensePickup : MonoBehaviour
    {
        [SerializeField] private SenseKind _sense = SenseKind.Vision;
        [SerializeField] private bool _enableOnPickup = true;
        [SerializeField] private SenseUnlockFlow _unlockFlow;
        [Tooltip("首次拾取时，在符号动画前逐句显示。每项是一句，支持换行；留空跳过文字。")]
        [SerializeField, TextArea(2, 6)] private string[] _unlockMessages = new string[0];
        public string[] UnlockMessages => _unlockMessages;
        private bool _collected;
        public bool IsCollected => _collected;
        public SenseKind Sense => _sense;
        public void RestoreCollected() { _collected = true; gameObject.SetActive(false); }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryCollect(other);
        }

        private void OnTriggerStay2D(Collider2D other) => TryCollect(other);

        public void RestoreAfterCanceledUnlock()
        {
            _collected = false;
            gameObject.SetActive(true);
        }

        private void TryCollect(Collider2D other)
        {
            if (_collected || Time.timeScale <= 0f || other.attachedRigidbody == null) return;
            var actor = other.attachedRigidbody;
            if (!actor.TryGetComponent(out PlayerController player) || !player.isActiveAndEnabled ||
                !actor.TryGetComponent(out SenseController senses)) return;
            if (_unlockFlow != null)
            {
                if (!_unlockFlow.TryBegin(this, _sense, _enableOnPickup)) return;
            }
            else
            {
                senses.Unlock(_sense);
                if (_enableOnPickup) senses.TrySetEnabled(_sense, true);
            }
            _collected = true;
            gameObject.SetActive(false);
        }
    }
}
