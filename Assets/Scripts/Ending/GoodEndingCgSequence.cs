using System;
using System.Collections;
using Perception.Senses;
using UnityEngine;

namespace Perception.Ending
{
    /// <summary>
    /// 好结局 PSD 分层插画的纯表现组件。由 EndingView 顺序等待各段，不自行启动协程，
    /// 不改变时间、感官、音频或存档。画布比例与图片坐标由预制体保留。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class GoodEndingCgSequence : MonoBehaviour
    {
        [Serializable]
        public sealed class LayerEntry
        {
            public CanvasGroup Group;
            public RectTransform Target;
            public SenseKind Sense;
            [Min(0f)] public float Delay;
            [Tooltip("基础画面随整个 CG 淡入；其余图层等对应感官旁白前再出现。")]
            public bool BaseLayer;
            [Tooltip("全部感官与原旁白完成后才出现；优先于 Base Layer，不依赖对象名称。")]
            public bool RevealAfterSenses;
            [Min(0f)] public float FloatAmplitude = 6f;
            [Min(.1f)] public float Period = 4.5f;
            [Tooltip("呼吸相位，单位为弧度；不同图层错开，避免整齐同步晃动。")]
            public float Phase;
        }

        [SerializeField] private CanvasGroup _root;
        [SerializeField] private LayerEntry[] _layers = new LayerEntry[0];
        [Header("淡入与逐团出现（未缩放秒）")]
        [SerializeField, Min(.01f)] private float _fadeInSeconds = 1.2f;
        [SerializeField, Min(.01f)] private float _layerFadeSeconds = 1.2f;
        [SerializeField, Min(0f)] private float _revealRise = 14f;
        [SerializeField, Min(0f)] private float _finalHoldSeconds = 4f;
        [SerializeField, Min(.01f)] private float _fadeOutSeconds = .8f;
        [Header("轻微呼吸，沿 PSD 原位置运动")]
        [SerializeField, Min(0f)] private float _rotationAmplitude = .35f;
        [SerializeField, Range(0f, .05f)] private float _scaleAmplitude = .006f;

        private sealed class LayerState
        {
            public LayerEntry Entry;
            public Vector2 Position;
            public Vector3 Scale;
            public Quaternion Rotation;
            public bool Revealed;
            public float RevealProgress;
        }

        private LayerState[] _states;
        private bool _initialized;
        private int _generation;
        private float _elapsed;

        public bool IsPresenting { get; private set; }
        public float Elapsed => _elapsed;
        /// <summary>当前实际可见图层数，包含基础画面；取消或整体透明时为零。</summary>
        public int VisibleLayerCount
        {
            get
            {
                if (!IsPresenting || _root == null || _root.alpha <= .001f || _states == null) return 0;
                int count = 0;
                foreach (var state in _states)
                    if (state != null && state.Entry.Group != null && state.Entry.Group.alpha > .001f) count++;
                return count;
            }
        }

        private void Awake() { EnsureInitialized(); Cancel(); }

        /// <summary>首次调用缓存 PSD 原变换。编辑器可在设置完序列化引用后调用。</summary>
        public void EnsureInitialized()
        {
            if (_initialized) return;
            if (_root == null) _root = GetComponent<CanvasGroup>();
            _root.blocksRaycasts = false;
            _root.interactable = false;
            _states = new LayerState[_layers == null ? 0 : _layers.Length];
            for (int i = 0; i < _states.Length; i++)
            {
                var entry = _layers[i];
                if (entry == null || entry.Group == null || entry.Target == null) continue;
                entry.Group.blocksRaycasts = false;
                entry.Group.interactable = false;
                _states[i] = new LayerState
                {
                    Entry = entry,
                    Position = entry.Target.anchoredPosition,
                    Scale = entry.Target.localScale,
                    Rotation = entry.Target.localRotation
                };
            }
            _initialized = true;
        }

        /// <summary>清空上次表现后显示基础层，完成整体淡入后交回 EndingView。</summary>
        public IEnumerator BeginSequence()
        {
            EnsureInitialized();
            Cancel();
            if (!isActiveAndEnabled) yield break;
            IsPresenting = true;
            int generation = _generation;
            foreach (var state in _states)
            {
                if (state == null) continue;
                state.Revealed = state.Entry.BaseLayer && !state.Entry.RevealAfterSenses;
                state.RevealProgress = state.Revealed ? 1f : 0f;
                state.Entry.Group.alpha = state.Revealed ? 1f : 0f;
            }
            yield return FadeRoot(1f, _fadeInSeconds, generation);
        }

        /// <summary>同一感官可对应多个团，使用各自 Delay 错峰出现；重复请求不会重播。</summary>
        public IEnumerator RevealSense(SenseKind sense)
        {
            int generation = _generation;
            yield return RevealLayers(sense, false, generation);
        }

        // 感官层与最后出现的人物共用同一套透明度/位姿进度，不在阶段边界重置呼吸时钟。
        private IEnumerator RevealLayers(SenseKind sense, bool afterSenses, int generation)
        {
            if (!CanPresent(generation)) yield break;
            float duration = 0f;
            bool found = false;
            var selected = new bool[_states.Length];
            for (int i = 0; i < _states.Length; i++)
            {
                var state = _states[i];
                if (state == null || state.Revealed) continue;
                var entry = state.Entry;
                bool matches = afterSenses
                    ? entry.RevealAfterSenses
                    : !entry.BaseLayer && !entry.RevealAfterSenses && (entry.Sense & sense) != 0;
                if (!matches) continue;
                selected[i] = true;
                found = true;
                duration = Mathf.Max(duration, Mathf.Max(0f, state.Entry.Delay) + Mathf.Max(.01f, _layerFadeSeconds));
            }
            if (!found) yield break;

            float elapsed = 0f;
            while (CanPresent(generation) && elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                for (int i = 0; i < _states.Length; i++)
                {
                    if (!selected[i]) continue;
                    var state = _states[i];
                    float progress = Mathf.Clamp01((elapsed - Mathf.Max(0f, state.Entry.Delay)) / Mathf.Max(.01f, _layerFadeSeconds));
                    state.RevealProgress = Mathf.SmoothStep(0f, 1f, progress);
                    state.Entry.Group.alpha = state.RevealProgress;
                }
                yield return null;
            }
            if (!CanPresent(generation)) yield break;
            for (int i = 0; i < _states.Length; i++)
            {
                if (!selected[i]) continue;
                _states[i].Revealed = true;
                _states[i].RevealProgress = 1f;
                _states[i].Entry.Group.alpha = 1f;
            }
        }

        /// <summary>显现人物并停留；结果页可保留完整画面和呼吸，直到原 View 取消或卸载。</summary>
        public IEnumerator EndSequence(bool keepVisible = false)
        {
            if (!IsPresenting) yield break;
            int generation = _generation;
            yield return RevealLayers(SenseKind.None, true, generation);
            if (!CanPresent(generation)) yield break;
            // 完整人物显现便交给结果页叠加标题和返回；LateUpdate 继续原呼吸。
            if (keepVisible) yield break;
            float elapsed = 0f;
            while (CanPresent(generation) && elapsed < _finalHoldSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!CanPresent(generation)) yield break;
            yield return FadeRoot(0f, _fadeOutSeconds, generation);
            if (generation == _generation) Cancel();
        }

        /// <summary>仅用户返回标题时淡出当前画面；不重复显现人物或等待最终停留。</summary>
        public IEnumerator FadeOutForReturn(float maximumSeconds = .8f)
        {
            if (!IsPresenting || !isActiveAndEnabled) yield break;
            // 失效尚未结束的逐层演出，避免旧协程回写同一透明度。
            int generation = ++_generation;
            yield return FadeRoot(0f, Mathf.Clamp(_fadeOutSeconds, .01f, Mathf.Max(.01f, maximumSeconds)), generation);
            // 原 View 在淡出完成后统一取消/释放，呼吸不在半途归零。
        }

        private IEnumerator FadeRoot(float target, float seconds, int generation)
        {
            float start = _root.alpha;
            float elapsed = 0f;
            seconds = Mathf.Max(.01f, seconds);
            while (CanPresent(generation) && elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _root.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / seconds));
                yield return null;
            }
            if (CanPresent(generation)) _root.alpha = target;
        }

        private bool CanPresent(int generation) => generation == _generation && IsPresenting && isActiveAndEnabled;

        // 协程在 Update 之后推进淡入；LateUpdate 使用同一帧 RevealProgress，避免首帧位姿落后一帧。
        private void LateUpdate()
        {
            if (!IsPresenting) return;
            _elapsed += Time.unscaledDeltaTime;
            foreach (var state in _states)
            {
                if (state == null || state.Entry.Target == null || state.Entry.Group == null || state.Entry.Group.alpha <= 0f) continue;
                var entry = state.Entry;
                float phase = _elapsed * Mathf.PI * 2f / Mathf.Max(.1f, entry.Period) + entry.Phase;
                float breath = Mathf.Sin(phase);
                float strength = state.RevealProgress;
                float rise = entry.BaseLayer && !entry.RevealAfterSenses ? 0f : -_revealRise * (1f - strength);
                entry.Target.anchoredPosition = state.Position + Vector2.up * (rise + breath * entry.FloatAmplitude * strength);
                // 固定背景可将 FloatAmplitude 设为零，同时关闭旋转与缩放。
                float motion = entry.FloatAmplitude > 0f ? strength : 0f;
                entry.Target.localRotation = state.Rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(phase * .73f) * _rotationAmplitude * motion);
                entry.Target.localScale = state.Scale * (1f + breath * _scaleAmplitude * motion);
            }
        }

        /// <summary>无论自然结束或被禁用，都隐藏图层并恢复原坐标，不留下独立运行的协程。</summary>
        public void Cancel()
        {
            _generation++;
            IsPresenting = false;
            _elapsed = 0f;
            if (_root != null) _root.alpha = 0f;
            if (_states == null) return;
            foreach (var state in _states)
            {
                if (state == null) continue;
                state.Revealed = false;
                state.RevealProgress = 0f;
                if (state.Entry.Group != null) state.Entry.Group.alpha = 0f;
                if (state.Entry.Target == null) continue;
                state.Entry.Target.anchoredPosition = state.Position;
                state.Entry.Target.localScale = state.Scale;
                state.Entry.Target.localRotation = state.Rotation;
            }
        }

        private void OnDisable() => Cancel();
        private void OnDestroy() => Cancel();
    }
}
