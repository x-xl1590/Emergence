using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>飞行中的四枚世界空间符号，错开开始、同时绘制；不控制镜头或感官。</summary>
    public sealed class OpeningSymbolSequence : MonoBehaviour
    {
        [Tooltip("顺序固定为视觉、听觉、嗅觉、触觉；位置由各子物体决定。")]
        [SerializeField] private SymbolStrokeReveal[] _symbols;
        [SerializeField, Min(0f)] private float _startDelay = 9f;
        [SerializeField, Min(0.01f)] private float _stagger = 1.1f;
        [SerializeField, Min(0.1f)] private float _drawDuration = 5f;
        [Tooltip("开始拉近时缓慢淡出，避免巨大图标突然越过镜头。")]
        [SerializeField] private float _fadeStart = 18.5f;
        [SerializeField, Min(0.1f)] private float _fadeDuration = 3f;

        /// <summary>只读原序列的实际显示区间，供外部音频观察；不推进绘制或另设演出时钟。</summary>
        public bool IsShowingAt(float flightTime) => isActiveAndEnabled && _symbols != null &&
            _symbols.Length > 0 && flightTime >= _startDelay && flightTime < _fadeStart + _fadeDuration;

        public void Evaluate(float flightTime)
        {
            if (_symbols == null) return;
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_fadeStart, _fadeStart + _fadeDuration, flightTime));
            for (int i = 0; i < _symbols.Length; i++)
                if (_symbols[i] != null)
                    _symbols[i].SetProgress((flightTime - _startDelay - i * _stagger) / _drawDuration, opacity);
        }
    }
}
