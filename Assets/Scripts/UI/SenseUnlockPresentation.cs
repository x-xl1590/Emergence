using Perception.Player;
using Perception.Level01;
using UnityEngine;
using UnityEngine.Events;

namespace Perception.UI
{
    /// <summary>黑底文字、符号、感官觉醒的表现编排；感官提交和暂停仍交给 SenseUnlockFlow。</summary>
    public sealed class SenseUnlockPresentation : MonoBehaviour
    {
        public enum Step { None, Blackout, Text, Symbol, Awakening, VisionCg }
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private SymbolStrokeReveal[] _symbols;
        [SerializeField, Min(0.1f)] private float _drawDuration = 2.8f;
        [SerializeField, Min(0f)] private float _holdDuration = 1.2f;
        [SerializeField, Min(0.1f)] private float _fadeDuration = 0.8f;
        [Header("黑底前奏与中央金色文字")]
        [SerializeField] private Material _backdropMaterial;
        [SerializeField, Min(0f)] private float _backdropFadeIn = .6f;
        [SerializeField, Min(0f)] private float _backdropFadeOut = .8f;
        [SerializeField] private ScreenTextPresenter _textPresenter;
        [Tooltip("仅临时隐藏 Canvas，不禁用 UI 逻辑；结束或中断后恢复原状态。")]
        [SerializeField] private Canvas[] _gameplayCanvases;
        [Tooltip("旧 OnGUI 提示的纯表现组件。不要放入玩家控制、感官或机关逻辑。")]
        [SerializeField] private Behaviour[] _gameplayOverlays;
        [Header("符号之后的感官觉醒")]
        [SerializeField, Min(.5f)] private float _awakeningDuration = 2.8f;
        [SerializeField] private HearingPresenter _hearing;
        [SerializeField] private SmellPresenter _smell;
        [SerializeField] private PlayerAppearance _playerVisual;
        [Tooltip("触觉表现的压缩量，只缩放图片与菱形，不缩放玩家碰撞箱。")]
        [SerializeField, Range(0f, .25f)] private float _touchCompression = .12f;
        [SerializeField, Min(.1f)] private float _pulseRadius = .85f;
        [SerializeField] private UnityEvent _started = new UnityEvent();
        [SerializeField] private UnityEvent _completed = new UnityEvent();
        [Header("第一关可选视觉 CG")]
        [Tooltip("仅首次视觉正向解锁使用；为空时保留原四感官流程。暂停与能力提交仍由原 Flow 持有。")]
        [SerializeField] private Level01VisionCgSequence _visionCg;
        private bool _cgRevealed;
        private Mesh _backdropMesh;
        private MeshRenderer _backdrop;
        private MaterialPropertyBlock _backdropProperties;
        private bool[] _canvasStates;
        private bool[] _overlayStates;
        private string[] _messages;
        private float _elapsed;
        private int _index;
        private bool _reverse;
        private bool _symbolDrawCompleted;
        public Step CurrentStep { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool FinishedNormally { get; private set; }
        public event System.Action RevealWorld;
        /// <summary>仅正向首次获得：真正进入符号绘制后通知，不包含黑幕、文字和结局倒放。</summary>
        public event System.Action<int, float> SymbolDrawingStarted;
        /// <summary>符号第一次绘制完整时通知；停留、淡出和后续 CG 不重复触发。</summary>
        public event System.Action<int> SymbolDrawingCompleted;
        public UnityEvent Started => _started;
        public UnityEvent Completed => _completed;
        private float FadeIn => _backdropMaterial != null ? _backdropFadeIn : 0f;
        private float SymbolDuration => _drawDuration + _holdDuration + _fadeDuration;

        public bool Play(int index, string[] messages = null)
        {
            if (!isActiveAndEnabled || IsPlaying || _viewCamera == null || _symbols == null || index < 0 || index >= _symbols.Length || _symbols[index] == null) return false;
            _index = index;
            _reverse = false;
            _symbolDrawCompleted = false;
            _cgRevealed = false;
            // 可视编排默认只播放列表里的字幕，避免旧拾取黑场在 CG 之前再插一句。
            _messages = index == 0 && _visionCg != null && !_visionCg.PlayPickupPrelude ? null : messages;
            FinishedNormally = false;
            IsPlaying = true;
            ChangeStep(Step.Blackout);
            HideAll();
            if (_textPresenter != null) _textPresenter.Clear();
            if (_gameplayCanvases != null)
            {
                _canvasStates = new bool[_gameplayCanvases.Length];
                for (int i = 0; i < _gameplayCanvases.Length; i++)
                {
                    if (_gameplayCanvases[i] == null) continue;
                    _canvasStates[i] = _gameplayCanvases[i].enabled;
                    _gameplayCanvases[i].enabled = false;
                }
            }
            if (_gameplayOverlays != null)
            {
                _overlayStates = new bool[_gameplayOverlays.Length];
                for (int i = 0; i < _gameplayOverlays.Length; i++)
                {
                    if (_gameplayOverlays[i] == null) continue;
                    _overlayStates[i] = _gameplayOverlays[i].enabled;
                    _gameplayOverlays[i].enabled = false;
                }
            }
            _started.Invoke();
            return true;
        }

        /// <summary>结局放弃感官：复用原笔画时间图倒放，不提交解锁、不播放觉醒。</summary>
        public bool PlayReverse(int index)
        {
            if (!Play(index)) return false;
            _reverse = true;
            return true;
        }

        private void Awake() => HideAll();
        private void ChangeStep(Step step)
        {
            CurrentStep = step;
            _elapsed = 0f;
            if (step == Step.Symbol && !_reverse) SymbolDrawingStarted?.Invoke(_index, _drawDuration);
        }
        private void Update()
        {
            if (!IsPlaying) return;
            _elapsed += Time.unscaledDeltaTime;
            if (_reverse)
            {
                float eraseTime = _elapsed - FadeIn - _holdDuration;
                float remaining = Mathf.Clamp(_drawDuration - eraseTime, 0f, _drawDuration);
                DrawSymbol(_index, remaining);
                float exit = Mathf.Clamp01((eraseTime - _drawDuration) / Mathf.Max(.001f, _backdropFadeOut));
                SetBackdrop(Mathf.SmoothStep(0f, 1f, _elapsed / Mathf.Max(.001f, FadeIn)) * (1f - exit));
                if (eraseTime >= _drawDuration + _backdropFadeOut) Finish(true);
                return;
            }
            switch (CurrentStep)
            {
                case Step.Blackout:
                    SetBackdrop(Mathf.SmoothStep(0f, 1f, _elapsed / Mathf.Max(.001f, FadeIn)));
                    if (_elapsed < FadeIn) return;
                    SetBackdrop(1f);
                    // 视觉拾取也先显示该拾取物的触光旁白，再进入既有符号与漫画 CG。
                    ChangeStep(Step.Text);
                    if (_textPresenter != null && _messages != null)
                        foreach (string message in _messages) _textPresenter.Show(NarrativeQuotation.Wrap(message));
                    break;
                case Step.Text:
                    // 等待打字、停留、淡出和队列全部结束，绝不按估计字数抢播符号。
                    if (_textPresenter != null && _textPresenter.HasPendingMessages) return;
                    if (_index == 0 && _visionCg != null && _visionCg.UsesEditableTimeline && !_visionCg.PlayVisionSymbol)
                    {
                        if (_visionCg.Begin()) ChangeStep(Step.VisionCg);
                        else Finish(false);
                        return;
                    }
                    ChangeStep(Step.Symbol);
                    break;
                case Step.Symbol:
                    DrawSymbol(_index, _elapsed);
                    if (!_symbolDrawCompleted && _elapsed >= _drawDuration)
                    {
                        _symbolDrawCompleted = true;
                        SymbolDrawingCompleted?.Invoke(_index);
                    }
                    if (_elapsed < SymbolDuration) return;
                    HideAll();
                    if (_index == 0 && _visionCg != null && _visionCg.Begin())
                    {
                        ChangeStep(Step.VisionCg);
                        break;
                    }
                    if (_index == 0 && _visionCg != null && _visionCg.UsesEditableTimeline)
                    {
                        // 配置无效时回滚本次拾取，避免看不到 CG 却永久消耗视觉拾取物。
                        Finish(false);
                        return;
                    }
                    ChangeStep(Step.Awakening);
                    if (_index == 1 && _hearing != null) _hearing.SetUnlockProgress(0f);
                    if (_index == 2 && _smell != null) _smell.SetUnlockRadius(0f);
                    // 先设置表现门控，再开启真实感官，防止在同帧闪出完整声纹或气味。
                    RevealWorld?.Invoke();
                    break;
                case Step.VisionCg:
                    if (_visionCg == null || !_visionCg.isActiveAndEnabled) { Finish(false); return; }
                    _visionCg.Tick(Time.unscaledDeltaTime);
                    if (_visionCg.RevealRequested && !_cgRevealed)
                    {
                        _cgRevealed = true;
                        RevealWorld?.Invoke();
                    }
                    SetBackdrop(_visionCg.BackdropOpacity);
                    if (_visionCg.IsComplete) Finish(_visionCg.FinishedNormally);
                    break;
                case Step.Awakening:
                    DrawAwakening(_index, Mathf.Clamp01(_elapsed / Mathf.Max(.5f, _awakeningDuration)));
                    if (_elapsed >= _awakeningDuration) Finish(true);
                    break;
            }
        }

        private void DrawSymbol(int index, float time)
        {
            HideAll();
            var symbol = _symbols[index];
            if (symbol == null) return;
            symbol.transform.position = _viewCamera.ViewportToWorldPoint(new Vector3(.5f, .5f, 5f));
            float size = Mathf.Min(_viewCamera.orthographicSize * 2f, _viewCamera.orthographicSize * 2f * _viewCamera.aspect) * .48f;
            float spriteSize = symbol.GetComponent<SpriteRenderer>().sprite.bounds.size.y;
            symbol.transform.localScale = Vector3.one * size / spriteSize;
            float fade = Mathf.InverseLerp(_drawDuration + _holdDuration, SymbolDuration, time);
            symbol.SetProgress(time / _drawDuration, 1f - Mathf.SmoothStep(0f, 1f, fade));
        }

        private void DrawAwakening(int index, float progress)
        {
            if (index == 0)
            {
                // 中央柔光先扩大再轻收，最后揭开全屏；始终显示实际世界，不加白闪。
                float radius = progress < .4f ? Mathf.Lerp(0f, .22f, Mathf.SmoothStep(0f, 1f, progress / .4f))
                    : progress < .56f ? Mathf.Lerp(.22f, .17f, Mathf.SmoothStep(0f, 1f, (progress - .4f) / .16f))
                    : Mathf.Lerp(.17f, new Vector2(_viewCamera.aspect, 1f).magnitude * .5f + .15f, Mathf.SmoothStep(0f, 1f, (progress - .56f) / .44f));
                SetBackdrop(1f, radius);
                return;
            }
            float backdrop = 1f - Mathf.SmoothStep(0f, 1f, _elapsed / Mathf.Max(.001f, _backdropFadeOut));
            // 背景淡完后仍保留这一张透明 Quad，只画短暂的贴身声纹/细环/薄雾。
            SetBackdrop(Mathf.Max(.0001f, backdrop), -1f, index == 1 ? 1 : index == 3 ? 2 : 3, progress);
            if (index == 1 && _hearing != null) _hearing.SetUnlockProgress(progress);
            if (index == 2 && _smell != null)
            {
                Vector2 offset = _playerVisual != null ? (Vector2)(_playerVisual.transform.position - _viewCamera.transform.position) : Vector2.zero;
                float distance = offset.magnitude + _viewCamera.orthographicSize * new Vector2(_viewCamera.aspect, 1f).magnitude + 2f;
                _smell.SetUnlockRadius(Mathf.SmoothStep(0f, 1f, progress) * distance);
            }
            if (index == 3 && _playerVisual != null)
            {
                float squeeze = progress < .35f ? Mathf.Sin(progress / .35f * Mathf.PI * .5f)
                    : progress < .7f ? Mathf.Lerp(1f, -.3f, Mathf.SmoothStep(0f, 1f, (progress - .35f) / .35f))
                    : Mathf.Lerp(-.3f, 0f, Mathf.SmoothStep(0f, 1f, (progress - .7f) / .3f));
                _playerVisual.SetUnlockCompression(squeeze * _touchCompression);
            }
        }

        // 无文字的确定性预览；不提交感官或发出完成事件。
        public void Evaluate(int index, float elapsed)
        {
            if (_viewCamera == null || _symbols == null || index < 0 || index >= _symbols.Length) return;
            HideAll();
            if (elapsed < FadeIn) SetBackdrop(Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(.001f, FadeIn)));
            else if (elapsed < FadeIn + SymbolDuration) { SetBackdrop(1f); DrawSymbol(index, elapsed - FadeIn); }
            else SetBackdrop(1f - Mathf.SmoothStep(0f, 1f, (elapsed - FadeIn - SymbolDuration) / Mathf.Max(.001f, _backdropFadeOut)));
        }

        public void Cancel() => Finish(false);
        private void Finish(bool completed)
        {
            bool wasPlaying = IsPlaying;
            if (_visionCg != null) _visionCg.Cancel();
            IsPlaying = false;
            FinishedNormally = completed;
            CurrentStep = Step.None;
            HideAll();
            SetBackdrop(0f);
            if (_textPresenter != null) _textPresenter.Clear();
            if (_index == 1 && _hearing != null) _hearing.SetUnlockProgress(-1f);
            if (_index == 2 && _smell != null) _smell.SetUnlockRadius(-1f);
            if (_playerVisual != null) _playerVisual.SetUnlockCompression(0f);
            if (_canvasStates != null && _gameplayCanvases != null)
                for (int i = 0; i < Mathf.Min(_canvasStates.Length, _gameplayCanvases.Length); i++)
                    if (_gameplayCanvases[i] != null) _gameplayCanvases[i].enabled = _canvasStates[i];
            _canvasStates = null;
            if (_overlayStates != null && _gameplayOverlays != null)
                for (int i = 0; i < Mathf.Min(_overlayStates.Length, _gameplayOverlays.Length); i++)
                    if (_gameplayOverlays[i] != null) _gameplayOverlays[i].enabled = _overlayStates[i];
            _overlayStates = null;
            _messages = null;
            if (wasPlaying) _completed.Invoke();
        }
        private void OnDisable() => Cancel();
        private void HideAll()
        {
            if (_symbols == null) return;
            foreach (var symbol in _symbols) if (symbol != null) symbol.SetProgress(0f);
        }

        private void SetBackdrop(float opacity, float radius = -1f, int effect = 0, float progress = 0f)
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
            _backdropProperties.SetFloat("_RevealRadius", radius);
            _backdropProperties.SetFloat("_Aspect", _viewCamera.aspect);
            Vector3 center = _playerVisual != null ? _viewCamera.WorldToViewportPoint(_playerVisual.transform.position) : new Vector3(.5f, .5f);
            _backdropProperties.SetVector("_EffectCenter", new Vector4(center.x, center.y, 0f, 0f));
            _backdropProperties.SetFloat("_Effect", effect);
            _backdropProperties.SetFloat("_EffectProgress", progress);
            _backdropProperties.SetFloat("_PulseRadius", _pulseRadius / (_viewCamera.orthographicSize * 2f));
            _backdrop.SetPropertyBlock(_backdropProperties);
        }

        private void OnDestroy()
        {
            if (_backdrop != null) Destroy(_backdrop.gameObject);
            if (_backdropMesh != null) Destroy(_backdropMesh);
        }
    }
}
