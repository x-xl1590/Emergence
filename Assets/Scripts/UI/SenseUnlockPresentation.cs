using UnityEngine;
using UnityEngine.Events;

namespace Perception.UI
{
    /// <summary>可独立调用的居中解锁演出；通过事件交还流程，不直接修改玩家或感官。</summary>
    public sealed class SenseUnlockPresentation : MonoBehaviour
    {
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private SymbolStrokeReveal[] _symbols;
        [SerializeField, Min(0.1f)] private float _drawDuration = 2.8f;
        [SerializeField, Min(0f)] private float _holdDuration = 1.2f;
        [SerializeField, Min(0.1f)] private float _fadeDuration = 0.8f;
        [Tooltip("调用方在开始时锁定操作，完成后可继续下一段演出或恢复控制。")]
        [SerializeField] private UnityEvent _started = new UnityEvent();
        [SerializeField] private UnityEvent _completed = new UnityEvent();
        public bool IsPlaying { get; private set; }
        public UnityEvent Started => _started;
        public UnityEvent Completed => _completed;
        private float _elapsed;
        private int _index;

        public bool Play(int index)
        {
            if (IsPlaying || _viewCamera == null || _symbols == null || index < 0 || index >= _symbols.Length || _symbols[index] == null) return false;
            _index = index;
            _elapsed = 0f;
            IsPlaying = true;
            HideAll();
            _started.Invoke();
            return true;
        }

        private void Awake() => HideAll();
        private void Update()
        {
            if (!IsPlaying) return;
            _elapsed += Time.unscaledDeltaTime;
            Evaluate(_index, _elapsed);
            if (_elapsed >= _drawDuration + _holdDuration + _fadeDuration)
            {
                IsPlaying = false;
                HideAll();
                _completed.Invoke();
            }
        }

        // 可用于 Timeline 或确定性预览；调用方负责时间，方法自身不会发出流程事件。
        public void Evaluate(int index, float elapsed)
        {
            if (_viewCamera == null || _symbols == null || index < 0 || index >= _symbols.Length) return;
            HideAll();
            var symbol = _symbols[index];
            if (symbol == null) return;
            symbol.transform.position = _viewCamera.ViewportToWorldPoint(new Vector3(.5f, .5f, 5f));
            float size = Mathf.Min(_viewCamera.orthographicSize * 2f, _viewCamera.orthographicSize * 2f * _viewCamera.aspect) * .48f;
            float spriteSize = symbol.GetComponent<SpriteRenderer>().sprite.bounds.size.y;
            symbol.transform.localScale = Vector3.one * size / spriteSize;
            float fade = Mathf.InverseLerp(_drawDuration + _holdDuration, _drawDuration + _holdDuration + _fadeDuration, elapsed);
            symbol.SetProgress(elapsed / _drawDuration, 1f - Mathf.SmoothStep(0f, 1f, fade));
        }

        public void Cancel()
        {
            bool wasPlaying = IsPlaying;
            IsPlaying = false;
            HideAll();
            if (wasPlaying) _completed.Invoke();
        }

        private void OnDisable() => Cancel();
        private void HideAll()
        {
            if (_symbols == null) return;
            foreach (var symbol in _symbols) if (symbol != null) symbol.SetProgress(0f);
        }
    }
}
