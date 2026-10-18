using System;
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
        [Tooltip("上一句完全淡出后的间隔，也用于手动换行后的打字停顿。设为 0 则直接衔接；自动折行不停顿。")]
        [SerializeField, Min(0f)] private float _messageGapSeconds = 0.8f;
        private readonly Queue<string> _pending = new Queue<string>();
        private readonly List<int> _lineBreaks = new List<int>();
        private float _gapRemaining;
        private float _elapsed;
        // 仅显式配置的专用字幕启用；旧序列化实例仍默认逐字显示。
        private bool _wholeLineFade;
        private bool _synchronizeCharacterAudio;
        private float _fadeInSeconds;
        private Func<float> _audioClock;
        private float _audioTypingEnd, _audioFadeStart, _audioEnd;
        private int _audioFirstCharacters;
        /// <summary>仅专用演出启用。原声时间驱动这一个消息，不改实例默认节奏或全局暂停。</summary>
        public bool ShowAudioTimed(string text, Func<float> clock, float typingEnd, float endSeconds)
        {
            if (clock == null || !isActiveAndEnabled || _label == null || string.IsNullOrWhiteSpace(text)) return false;
            Clear(); BeginMessage(text, 0);
            _audioClock = clock;
            _audioEnd = Mathf.Max(.1f, endSeconds);
            _audioTypingEnd = Mathf.Clamp(typingEnd, .01f, _audioEnd);
            _audioFadeStart = Mathf.Max(_audioTypingEnd, _audioEnd - Mathf.Min(.45f, _audioEnd * .12f));
            _audioFirstCharacters = 1;
            for (int i = 0; i < _characterCount; i++)
                if (char.IsLetterOrDigit(_label.textInfo.characterInfo[i].character)) { _audioFirstCharacters = i + 1; break; }
            UpdateAudioTimed();
            return true;
        }
        private void UpdateAudioTimed()
        {
            _elapsed = Mathf.Max(_elapsed, _audioClock());
            int visible = Mathf.Clamp(_audioFirstCharacters + Mathf.FloorToInt((_characterCount - _audioFirstCharacters) *
                Mathf.Clamp01(_elapsed / _audioTypingEnd)), _audioFirstCharacters, _characterCount);
            _label.maxVisibleCharacters = visible;
            for (int i = visible - 1; i >= _visibleCharacters; i--)
            {
                char c = _label.textInfo.characterInfo[i].character;
                if (!char.IsLetterOrDigit(c)) continue;
                CharacterRevealed?.Invoke(c, _priority); break;
            }
            _visibleCharacters = visible;
            _label.alpha = _elapsed <= _audioFadeStart ? 1f : 1f - Mathf.Clamp01((_elapsed - _audioFadeStart) / Mathf.Max(.01f, _audioEnd - _audioFadeStart));
            if (_elapsed >= _audioEnd) HideCurrent(true);
        }
        private int _characterCount;
        private int _visibleCharacters;
        private int _priority;
        private int _nextMessageId;
        private int _currentMessageId;
        /// <summary>只读取得现有字幕样式，供 CG 编排播放器与编辑器预览复用。</summary>
        public TMP_Text Label => _label;
        public bool IsShowing { get; private set; }
        // 句间空隙不代表全部播完，按键教学需要同时等待队列清空。
        public bool HasPendingMessages => IsShowing || _pending.Count > 0;
        public int CurrentPriority => _priority;
        public int CurrentMessageId => IsShowing ? _currentMessageId : 0;
        /// <summary>对应的句子完全淡出或被清除后通知；bool 为 true 表示自然播放结束。</summary>
        public event Action<int, bool> MessageEnded;
        /// <summary>实际开始显示整句时通知音频表现，排队入队不会提前发声。</summary>
        public event Action<string, int> MessageBegan;
        /// <summary>真实显现字符的表现通知；略过空白与标点，掉帧时一帧至多通知一次。</summary>
        public event Action<char, int> CharacterRevealed;

        private void Awake()
        {
            if (_label != null) _label.raycastTarget = false;
            Clear();
        }

        /// <summary>诊断字音专用：每帧至多显一个字，随音频暂停；其他字幕保持原节奏。</summary>
        public void SetCharacterAudioSync(bool enabled) => _synchronizeCharacterAudio = enabled;

        /// <summary>独立过渡字幕复用同一打字逻辑；只配置此实例，不改普通字幕或全局时间。</summary>
        public void ConfigureTiming(float charactersPerSecond, float holdSeconds, float fadeSeconds, float messageGapSeconds)
        {
            _wholeLineFade = false;
            _charactersPerSecond = Mathf.Max(1f, charactersPerSecond);
            _holdSeconds = Mathf.Max(0f, holdSeconds);
            _fadeSeconds = Mathf.Max(0f, fadeSeconds);
            _messageGapSeconds = Mathf.Max(0f, messageGapSeconds);
        }

        /// <summary>专用字幕整句淡入、停留、淡出；不逐字发声，也不改变其他实例或世界时间。</summary>
        public void ConfigureWholeLineFade(float fadeInSeconds, float holdSeconds, float fadeOutSeconds, float messageGapSeconds)
        {
            _wholeLineFade = true;
            _fadeInSeconds = Mathf.Max(0f, fadeInSeconds);
            _holdSeconds = Mathf.Max(0f, holdSeconds);
            _fadeSeconds = Mathf.Max(0f, fadeOutSeconds);
            _messageGapSeconds = Mathf.Max(0f, messageGapSeconds);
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
            _label.text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            _label.maxVisibleCharacters = int.MaxValue;
            _label.ForceMeshUpdate();
            _characterCount = _label.textInfo.characterCount;
            _lineBreaks.Clear();
            // 使用 TMP 解析后的字符位置，富文本标签不计字数，自动排版折行也不会误停。
            for (int i = 0; i < _characterCount - 1; i++)
                if (_label.textInfo.characterInfo[i].character == '\n') _lineBreaks.Add(i + 1);
            _label.maxVisibleCharacters = _wholeLineFade ? int.MaxValue : 0;
            _visibleCharacters = 0;
            _label.alpha = _wholeLineFade && _fadeInSeconds > 0f ? 0f : 1f;
            _elapsed = 0f;
            _priority = priority;
            _currentMessageId = ++_nextMessageId;
            IsShowing = true;
            MessageBegan?.Invoke(text, priority);
        }

        public void Clear()
        {
            _pending.Clear();
            _gapRemaining = 0f;
            HideCurrent();
        }

        private void HideCurrent(bool completed = false)
        {
            _audioClock = null;
            int endedId = IsShowing ? _currentMessageId : 0;
            IsShowing = false;
            _priority = 0;
            _currentMessageId = 0;
            _visibleCharacters = 0;
            if (_label != null)
            {
                _label.text = string.Empty;
                _label.alpha = 0f;
            }
            if (endedId != 0) MessageEnded?.Invoke(endedId, completed);
        }

        private void Update()
        {
            if (_label == null) return;
            if (IsShowing && _audioClock != null) { UpdateAudioTimed(); return; }
            if (_synchronizeCharacterAudio && AudioListener.pause) return;
            if (!IsShowing)
            {
                _gapRemaining = Mathf.Max(0f, _gapRemaining - Time.unscaledDeltaTime);
                if (_gapRemaining <= 0f && _pending.Count > 0) BeginMessage(_pending.Dequeue(), 0);
                return;
            }
            // 字幕跨越重生继续播放；只使用自己的计时，不修改 Time.timeScale。
            _elapsed += Time.unscaledDeltaTime;
            if (_wholeLineFade)
            {
                UpdateWholeLineFade();
                return;
            }
            float speed = Mathf.Max(1f, _charactersPerSecond);
            int visibleCharacters = Mathf.Min(_characterCount, Mathf.FloorToInt(_elapsed * speed));
            float typingTime = _elapsed;
            float lineGap = Mathf.Max(0f, _messageGapSeconds);
            foreach (int lineBreak in _lineBreaks)
            {
                if (visibleCharacters < lineBreak) break;
                typingTime -= lineGap;
                // 停顿期间保留上一行，下一行首字等待完整间隔后才出现。
                visibleCharacters = Mathf.Clamp(Mathf.FloorToInt(typingTime * speed), lineBreak, _characterCount);
            }
            // 掉帧时延后本字幕的时钟，避免一次跳出多个字却只响一次，也避免提前淡出。
            if (_synchronizeCharacterAudio && visibleCharacters > _visibleCharacters + 1)
            {
                int capped = _visibleCharacters + 1;
                _elapsed -= (visibleCharacters - capped) / speed;
                visibleCharacters = capped;
            }
            _label.maxVisibleCharacters = visibleCharacters;
            // TMP 的字符索引已去掉富文本标记；只通知本帧真实出现的一个可发声字符。
            for (int i = visibleCharacters - 1; i >= _visibleCharacters; i--)
            {
                char character = _label.textInfo.characterInfo[i].character;
                if (!char.IsLetterOrDigit(character)) continue;
                CharacterRevealed?.Invoke(character, _priority);
                break;
            }
            _visibleCharacters = visibleCharacters;
            float fadeTime = _elapsed - _characterCount / speed - _lineBreaks.Count * lineGap - Mathf.Max(0f, _holdSeconds);
            if (fadeTime < 0f) return;
            if (_fadeSeconds <= 0f || fadeTime >= _fadeSeconds)
            {
                HideCurrent(true);
                _gapRemaining = Mathf.Max(0f, _messageGapSeconds);
            }
            else _label.alpha = 1f - fadeTime / _fadeSeconds;
        }

        private void UpdateWholeLineFade()
        {
            if (_fadeInSeconds > 0f && _elapsed < _fadeInSeconds)
            {
                _label.alpha = Mathf.Clamp01(_elapsed / _fadeInSeconds);
                return;
            }
            float fadeTime = _elapsed - _fadeInSeconds - Mathf.Max(0f, _holdSeconds);
            if (fadeTime < 0f)
            {
                _label.alpha = 1f;
                return;
            }
            if (_fadeSeconds <= 0f || fadeTime >= _fadeSeconds)
            {
                HideCurrent(true);
                _gapRemaining = Mathf.Max(0f, _messageGapSeconds);
            }
            else _label.alpha = 1f - fadeTime / _fadeSeconds;
        }

        private void OnDisable() => Clear();
    }
}
