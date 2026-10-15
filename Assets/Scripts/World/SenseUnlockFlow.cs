using Perception.Senses;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>持有一次拾取演出的暂停和待提交结果；感官状态仍只由 SenseController 管理。</summary>
    [DisallowMultipleComponent]
    public sealed class SenseUnlockFlow : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private ActorMotor2D _motor;
        [SerializeField] private Health _health;
        [SerializeField] private SenseUnlockPresentation _presentation;
        private SensePickup _pending;
        private SenseKind _kind;
        private bool _enableOnPickup;
        private bool _ownsPause;
        private bool _committed;
        private float _previousTimeScale;
        private bool _previousAudioPause;
        public bool IsPresenting => _ownsPause;

        private void OnEnable()
        {
            if (_presentation != null)
            {
                _presentation.RevealWorld += Commit;
                _presentation.Completed.AddListener(OnCompleted);
            }
            if (_health != null) _health.Died += Abort;
        }

        public bool TryBegin(SensePickup pickup, SenseKind kind, bool enableOnPickup)
        {
            int index = kind == SenseKind.Vision ? 0 : kind == SenseKind.Hearing ? 1 : kind == SenseKind.Smell ? 2 : kind == SenseKind.Touch ? 3 : -1;
            if (!isActiveAndEnabled || _ownsPause || Time.timeScale <= 0f || _senses == null || _motor == null || _presentation == null ||
                _health == null || _health.IsDead || pickup == null || index < 0) return false;
            if (_senses.IsUnlocked(kind)) return true; // 重复拾取不重播，也不擅自打开玩家已关闭的感官。
            _pending = pickup;
            _kind = kind;
            _enableOnPickup = enableOnPickup;
            _committed = false;
            _previousTimeScale = Time.timeScale;
            _previousAudioPause = AudioListener.pause;
            _ownsPause = true;
            _motor.Stop();
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (_presentation.Play(index, pickup.UnlockMessages)) return true;
            _pending = null;
            RestorePause();
            return false;
        }

        private void Commit()
        {
            if (!_ownsPause || _committed || _health.IsDead) return;
            _senses.Unlock(_kind);
            if (_enableOnPickup) _senses.TrySetEnabled(_kind, true);
            _committed = true;
            _pending = null;
        }

        private void OnCompleted()
        {
            if (!_ownsPause) return;
            if (_presentation.FinishedNormally) Commit();
            else RollBack();
            RestorePause();
        }

        private void RollBack()
        {
            if (!_committed && _pending != null) _pending.RestoreAfterCanceledUnlock();
            _pending = null;
        }

        private void RestorePause()
        {
            if (!_ownsPause) return;
            _ownsPause = false;
            Time.timeScale = _previousTimeScale;
            AudioListener.pause = _previousAudioPause;
        }

        private void Abort()
        {
            if (!_ownsPause) return;
            if (_presentation != null) _presentation.Cancel();
            RollBack();
            RestorePause();
        }

        private void OnDisable()
        {
            if (_presentation != null)
            {
                _presentation.RevealWorld -= Commit;
                _presentation.Completed.RemoveListener(OnCompleted);
            }
            if (_health != null) _health.Died -= Abort;
            Abort();
        }
    }
}
