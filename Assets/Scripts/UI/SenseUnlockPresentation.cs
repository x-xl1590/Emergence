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
        [Header("正式解锁背景，留空保持原测试演出")]
        [SerializeField] private Material _backdropMaterial;
        [SerializeField, Min(0f)] private float _backdropFadeIn = .6f;
        [SerializeField, Min(0f)] private float _backdropFadeOut = .8f;
        private Mesh _backdropMesh;
        private MeshRenderer _backdrop;
        private MaterialPropertyBlock _backdropProperties;
        private bool _worldRevealed;
        public bool FinishedNormally { get; private set; }
        public event System.Action RevealWorld;
        private float FadeIn => _backdropMaterial != null ? _backdropFadeIn : 0f;
        private float FadeOut => _backdropMaterial != null ? _backdropFadeOut : 0f;
        private float SymbolEnd => FadeIn + _drawDuration + _holdDuration + _fadeDuration;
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
            if (!isActiveAndEnabled || IsPlaying || _viewCamera == null || _symbols == null || index < 0 || index >= _symbols.Length || _symbols[index] == null) return false;
            _index = index;
            _elapsed = 0f;
            FinishedNormally = false;
            _worldRevealed = false;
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
            if (!_worldRevealed && _elapsed >= SymbolEnd)
            {
                _worldRevealed = true;
                RevealWorld?.Invoke();
            }
            if (_elapsed >= SymbolEnd + FadeOut)
            {
                IsPlaying = false;
                FinishedNormally = true;
                HideAll();
                SetBackdrop(0f);
                _completed.Invoke();
            }
        }

        // 可用于 Timeline 或确定性预览；调用方负责时间，方法自身不会发出流程事件。
        public void Evaluate(int index, float elapsed)
        {
            if (_viewCamera == null || _symbols == null || index < 0 || index >= _symbols.Length) return;
            HideAll();
            float backdropAlpha = elapsed < FadeIn ? Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(.001f, FadeIn))
                : 1f - Mathf.SmoothStep(0f, 1f, (elapsed - SymbolEnd) / Mathf.Max(.001f, FadeOut));
            SetBackdrop(backdropAlpha);
            var symbol = _symbols[index];
            if (symbol == null) return;
            symbol.transform.position = _viewCamera.ViewportToWorldPoint(new Vector3(.5f, .5f, 5f));
            float size = Mathf.Min(_viewCamera.orthographicSize * 2f, _viewCamera.orthographicSize * 2f * _viewCamera.aspect) * .48f;
            float spriteSize = symbol.GetComponent<SpriteRenderer>().sprite.bounds.size.y;
            symbol.transform.localScale = Vector3.one * size / spriteSize;
            float localTime = elapsed - FadeIn;
            float fade = Mathf.InverseLerp(_drawDuration + _holdDuration, _drawDuration + _holdDuration + _fadeDuration, localTime);
            symbol.SetProgress(localTime / _drawDuration, 1f - Mathf.SmoothStep(0f, 1f, fade));
        }

        public void Cancel()
        {
            bool wasPlaying = IsPlaying;
            IsPlaying = false;
            FinishedNormally = false;
            HideAll();
            SetBackdrop(0f);
            if (wasPlaying) _completed.Invoke();
        }

        private void OnDisable() => Cancel();
        private void HideAll()
        {
            if (_symbols == null) return;
            foreach (var symbol in _symbols) if (symbol != null) symbol.SetProgress(0f);
        }

        private void SetBackdrop(float opacity)
        {
            // 退出运行/禁用时只隐藏已有背景，不能在对象销毁过程中反而创建子对象。
            if (opacity <= 0f)
            {
                if (_backdrop != null) _backdrop.enabled = false;
                return;
            }
            if (_backdropMaterial == null || _viewCamera == null) return;
            if (_backdrop == null)
            {
                var go = new GameObject("Unlock Charcoal Backdrop", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                _backdropMesh = new Mesh { name = "Unlock Backdrop Quad" };
                _backdropMesh.vertices = new[] { new Vector3(-.5f,-.5f), new Vector3(-.5f,.5f), new Vector3(.5f,.5f), new Vector3(.5f,-.5f) };
                _backdropMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                _backdropMesh.triangles = new[] { 0,1,2,0,2,3 };
                _backdropMesh.RecalculateBounds();
                go.GetComponent<MeshFilter>().sharedMesh = _backdropMesh;
                _backdrop = go.GetComponent<MeshRenderer>();
                _backdrop.sharedMaterial = _backdropMaterial;
                _backdrop.sortingOrder = 30000;
                _backdropProperties = new MaterialPropertyBlock();
            }
            _backdrop.enabled = opacity > 0f;
            _backdrop.transform.position = _viewCamera.ViewportToWorldPoint(new Vector3(.5f,.5f,6f));
            _backdrop.transform.localScale = new Vector3(_viewCamera.orthographicSize * 2f * _viewCamera.aspect, _viewCamera.orthographicSize * 2f, 1f);
            _backdropProperties.SetFloat("_Opacity", Mathf.Clamp01(opacity));
            _backdrop.SetPropertyBlock(_backdropProperties);
        }

        private void OnDestroy()
        {
            if (_backdrop != null) Destroy(_backdrop.gameObject);
            if (_backdropMesh != null) Destroy(_backdropMesh);
        }
    }
}
