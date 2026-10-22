using System.Collections;
using System.Collections.Generic;
using Perception.World;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>检查点切换的常驻 UGUI 表现；暂停、传送提交和重入限制交给 PlayerRespawn。</summary>
    [DisallowMultipleComponent]
    public sealed class CheckpointTransitionPresenter : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _cover;
        [Tooltip("背景图片层。背后的全屏黑色 Image 常驻，图片留空时只显示黑底。")]
        [SerializeField] private Image _image;
        [Tooltip("此演出专用的字幕实例，不与普通教学、死亡提示共用队列。")]
        [SerializeField] private ScreenTextPresenter _text;
        private int _generation;

        public bool IsReady => isActiveAndEnabled && _cover != null && _image != null &&
            _text != null && _text.isActiveAndEnabled;

        private void Awake() => Clear();

        public IEnumerator Cover(RespawnTransition config)
        {
            Clear();
            if (!IsReady || config == null) yield break;
            int generation = _generation;
            _image.sprite = config.Background;
            _image.enabled = config.Background != null;
            _image.preserveAspect = true;
            _image.raycastTarget = false;
            _cover.blocksRaycasts = true;
            yield return Fade(1f, config.FadeInSeconds, generation);
        }

        public IEnumerator ShowMessages(RespawnTransition config, IEnumerable<string> messages = null)
        {
            if (!IsReady || config == null) yield break;
            int generation = _generation;
            _text.Clear();
            _text.ConfigureTiming(config.CharactersPerSecond, config.HoldSeconds, .25f, config.MessageGapSeconds);
            bool hasMessages = false;
            var selectedMessages = messages ?? config.Messages;
            if (selectedMessages != null)
            {
                // 一次入队，由原字幕组件处理上一句淡出、句间等待及手动换行停顿。
                foreach (string message in selectedMessages)
                    if (!string.IsNullOrWhiteSpace(message) && _text.Show(NarrativeQuotation.Wrap(message))) hasMessages = true;
            }
            if (hasMessages)
            {
                while (IsCurrent(generation) && _text.HasPendingMessages) yield return null;
            }
            else
            {
                float elapsed = 0f;
                while (IsCurrent(generation) && elapsed < config.HoldSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
        }

        public IEnumerator Reveal(RespawnTransition config)
        {
            if (!IsReady || config == null) { Clear(); yield break; }
            int generation = _generation;
            yield return Fade(0f, config.FadeOutSeconds, generation);
            if (generation == _generation) Clear();
        }

        public void Clear()
        {
            // 外部可能仍在迭代旧协程；版本号使它下一帧退出，不能重新盖住画面。
            _generation++;
            if (_text != null) _text.Clear();
            if (_cover != null)
            {
                _cover.alpha = 0f;
                _cover.blocksRaycasts = false;
                _cover.interactable = false;
            }
            if (_image != null)
            {
                _image.sprite = null;
                _image.enabled = false;
                _image.raycastTarget = false;
            }
        }

        private IEnumerator Fade(float target, float seconds, int generation)
        {
            if (!IsCurrent(generation)) yield break;
            float start = _cover.alpha;
            float elapsed = 0f;
            while (IsCurrent(generation) && elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _cover.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / seconds));
                yield return null;
            }
            if (IsCurrent(generation)) _cover.alpha = target;
        }

        private bool IsCurrent(int generation) => generation == _generation && IsReady;
        private void OnDisable() => Clear();
    }
}
