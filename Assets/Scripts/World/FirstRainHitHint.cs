using Perception.Player;
using Perception.Senses;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>触觉解锁后的首次雨滴受伤提示，复用原对话与一次性剧情存档。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DialogueTrigger), typeof(SaveIdentity))]
    public sealed class FirstRainHitHint : MonoBehaviour
    {
        [SerializeField] private TouchDamageReceiver _receiver;
        [SerializeField] private SenseController _senses;
        [SerializeField] private Health _health;
        [SerializeField] private DialogueFlow _flow;
        [SerializeField] private NpcDialogueView _view;
        [Tooltip("只记录本提示是否已显示，关闭它的区域碰撞，避免走进区域提前播放。")]
        [SerializeField] private DialogueTrigger _completion;
        [SerializeField] private Sprite _portrait;
        [SerializeField] private string _line = string.Empty;
        [Tooltip("先完整展示受击红闪和命中音，再申请原对话暂停；菜单暂停期间不计时。")]
        [SerializeField, Min(0f)] private float _feedbackDelay = 0.5f;
        private bool _pending;
        private float _feedbackElapsed;
        private int _hitFrame;
        public bool HasShown => _completion != null && _completion.IsCompleted;

        private void OnEnable()
        {
            if (_receiver != null) _receiver.RainDamageApplied += OnRainDamage;
            if (_health != null) { _health.Died += ClearPending; _health.Revived += ClearPending; }
        }

        private void OnRainDamage(bool fatal)
        {
            if (fatal || _pending || HasShown || string.IsNullOrWhiteSpace(_line) ||
                _senses == null || !_senses.IsUnlocked(SenseKind.Touch)) return;
            _pending = true;
            _feedbackElapsed = 0f;
            _hitFrame = Time.frameCount;
        }

        private void Update()
        {
            if (string.IsNullOrWhiteSpace(_line) || !_pending || HasShown || Time.timeScale <= 0f || _health == null || _health.IsDead ||
                _flow == null || _completion == null) return;
            // 命中当帧已开始红闪/音效；不把命中前的帧时间计入等待，也不提前暂停世界。
            if (Time.frameCount <= _hitFrame) return;
            _feedbackElapsed += Time.deltaTime;
            if (_feedbackElapsed < _feedbackDelay) return;
            if (!_flow.TryBeginRegion(_completion, new[] { new DialogueLine(DialogueSpeaker.Player, _line, _portrait) }, null, false)) return;
            if (_view != null) _view.UseHalfBodyPortrait();
            _pending = false;
            // 出现即消费，取消、死亡、读档均不重播；原存档事件会在帧末保存。
            _completion.MarkCompleted();
        }

        private void ClearPending()
        {
            _pending = false;
            _feedbackElapsed = 0f;
        }
        private void OnDisable()
        {
            if (_receiver != null) _receiver.RainDamageApplied -= OnRainDamage;
            if (_health != null) { _health.Died -= ClearPending; _health.Revived -= ClearPending; }
            ClearPending();
        }
    }
}
