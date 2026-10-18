using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Level02
{
    /// <summary>真实听觉拾取演出结束后请求一次主角独白；不接管暂停、拾取或感官提交。</summary>
    [DisallowMultipleComponent]
    public sealed class Level02HearingMonologue : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private SenseUnlockFlow _unlock;
        [SerializeField] private DialogueFlow _dialogue;
        [SerializeField] private DialogueTrigger _record;
        [SerializeField] private Health _health;
        [SerializeField, TextArea(2, 6)] private string _line = "（刚才那个，是声音的碎片吧。\n远处\n好像有人在唱歌\n歌声在唱着什么呢？）";
        private bool _pending;

        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnSenseChanged;
            if (_health != null) _health.Died += Cancel;
        }

        private void OnSenseChanged(SenseChange change)
        {
            // RestoreUnlocked 也发布 Changed，因此必须同时确认原拾取演出正在持有暂停。
            // 继续旧档、初始已解锁或调试切换均不会凭感官状态补播这句。
            if (change.Kind == SenseKind.Hearing && !change.WasUnlocked && change.IsUnlocked &&
                _unlock != null && _unlock.IsPresenting && SaveSession.PendingLoad == null)
                _pending = true;
        }

        private void Update()
        {
            if (!_pending || _record == null || _record.IsCompleted || _unlock == null ||
                _unlock.IsPresenting || _dialogue == null || _dialogue.IsPlaying ||
                _senses == null || !_senses.IsUnlocked(SenseKind.Hearing) ||
                _health == null || _health.IsDead || Time.timeScale <= 0f) return;
            if (_dialogue.TryBeginRegion(_record, new[]
            {
                new DialogueLine(DialogueSpeaker.Player,
                    _line)
            }, null, false)) _pending = false;
            // 原会话接纳后只播一次；Esc 取消不会在每帧重新夺取暂停。
        }

        private void Cancel() => _pending = false;

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_health != null) _health.Died -= Cancel;
            Cancel();
        }
    }
}
