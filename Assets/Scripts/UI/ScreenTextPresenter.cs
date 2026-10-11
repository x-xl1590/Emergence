using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>顺序播放屏幕字幕：打字、停留、淡出、句间等待；不接管输入或世界时间。</summary>
    [DisallowMultipleComponent]
    public sealed class ScreenTextPresenter : MonoBehaviour
    {
        [SerializeField] private TMP_Text _label;
        [SerializeField, Min(1f)] private float _charactersPerSecond = 12f;
        [SerializeField, Min(0f)] private float _holdSeconds = 3f;
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.8f;
        [Tooltip("上一句完全淡出后，等待多少秒再播放下一句普通提示。设为 0 则直接衔接。")]
        [SerializeField, Min(0f)] private float _messageGapSeconds = 0.8f;
        private readonly Queue<string> _pending = new Queue<string>();
        private float _gapRemaining;
        private float _elapsed;
        private int _characterCount;
        private int _priority;
        public bool IsShowing { get; private set; }
        public int CurrentPriority => _priority;

        private void Awake()
        {
            if (_label != null) _label.raycastTarget = false;
            Clear();
        }

        /// <summary>普通提示按触发顺序排队；高优先级提示立即打断并清空队列。</summary>
        public bool Show(string text, int priority = 0)
        {
            if (!isActiveAndEnabled || _label == null || string.IsNullOrWhiteSpace(text) ||
                (IsShowing && priority < _priority)) return false;
            if (priority == 0 && (IsShowing || _gapRemaining > 0f || _pending.Count > 0))
            {
                _pending.Enqueue(text);
                return true;
            }
            if (priority > 0) Clear();
            BeginMessage(text, priority);
            return true;
        }

        private void BeginMessage(string text, int priority)
        {
            _label.text = text;
            _label.maxVisibleCharacters = int.MaxValue;
            _label.ForceMeshUpdate();
            _characterCount = _label.textInfo.characterCount;
            _label.maxVisibleCharacters = 0;
            _label.alpha = 1f;
            _elapsed = 0f;
            _priority = priority;
            IsShowing = true;
        }

        public void Clear()
        {
            _pending.Clear();
            _gapRemaining = 0f;
            HideCurrent();
        }

        private void HideCurrent()
        {
            IsShowing = false;
            _priority = 0;
            if (_label == null) return;
            _label.text = string.Empty;
            _label.alpha = 0f;
        }

        private void Update()
        {
            if (_label == null) return;
            if (!IsShowing)
            {
                _gapRemaining = Mathf.Max(0f, _gapRemaining - Time.unscaledDeltaTime);
                if (_gapRemaining <= 0f && _pending.Count > 0) BeginMessage(_pending.Dequeue(), 0);
                return;
            }
            // 字幕跨越重生继续播放；只使用自己的计时，不修改 Time.timeScale。
            _elapsed += Time.unscaledDeltaTime;
            float speed = Mathf.Max(1f, _charactersPerSecond);
            _label.maxVisibleCharacters = Mathf.Min(_characterCount, Mathf.FloorToInt(_elapsed * speed));
            float fadeTime = _elapsed - _characterCount / speed - Mathf.Max(0f, _holdSeconds);
            if (fadeTime < 0f) return;
            if (_fadeSeconds <= 0f || fadeTime >= _fadeSeconds)
            {
                HideCurrent();
                _gapRemaining = Mathf.Max(0f, _messageGapSeconds);
            }
            else _label.alpha = 1f - fadeTime / _fadeSeconds;
        }

        private void OnDisable() => Clear();
    }
}
