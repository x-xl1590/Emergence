using System.Collections;
using Perception.UI;
using TMPro;
using UnityEngine;

namespace Perception.World
{
    /// <summary>开场前置字幕与黑幕过渡；复用字幕打字机，不改变全局时间或游戏存档。</summary>
    public sealed class OpeningPrelude : MonoBehaviour
    {
        [SerializeField] private OpeningSequenceController _opening;
        [SerializeField] private CanvasGroup _blackout;
        [SerializeField] private ScreenTextPresenter _diagnosticsPresenter;
        [SerializeField] private ScreenTextPresenter _narrationPresenter;
        [SerializeField] private TMP_Text _movementHint;
        [SerializeField, TextArea(5, 10)] private string _diagnostics = "神经匹配率：200%\n个体生命形体：不稳定\n螺旋曲线：构成完了\n心理曲线：平直\n次元测定值：反转，变为负值";
        [SerializeField, TextArea(2, 4)] private string _narration = "没有声音，没有方向，仿佛宇宙初开之前的混沌";
        [SerializeField, Min(0f)] private float _blackPause = 0.8f;
        [SerializeField, Min(0f)] private float _revealSeconds = 1.5f;
        [SerializeField, Min(0f)] private float _hintDelay = 2f;
        [SerializeField] private string _hintText = "按 W";
        private bool _play;
        private bool _revealed;
        private bool _hasMoved;
        private float _idleTime;

        // LevelFlow 在 Awake 决定新游戏或继续，先于所有 Update 阻止开场抢跑。
        public void Prepare(bool play)
        {
            _play = play;
            _opening.PreludeBlocked = play;
            _opening.UseExternalPrompt = true;
            _blackout.gameObject.SetActive(play);
            _blackout.alpha = play ? 1f : 0f;
            _movementHint.gameObject.SetActive(false);
        }

        private IEnumerator Start()
        {
            if (!_play) yield break;
            // 所有 Awake 已结束，再调用已有打字机，避免被它的初始化 Clear 清掉。
            if (_diagnosticsPresenter.Show(_diagnostics))
                while (_diagnosticsPresenter.IsShowing) yield return null;
            yield return new WaitForSecondsRealtime(_blackPause);
            if (_narrationPresenter.Show(_narration))
                while (_narrationPresenter.IsShowing) yield return null;
            float elapsed = 0f;
            while (elapsed < _revealSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _blackout.alpha = 1f - Mathf.Clamp01(elapsed / _revealSeconds);
                yield return null;
            }
            _blackout.gameObject.SetActive(false);
            _opening.PreludeBlocked = false;
            _revealed = true;
        }

        private void LateUpdate()
        {
            if (!_revealed || _hasMoved || _opening.State == null) return;
            var phase = _opening.State.CurrentPhase;
            // 只认开场实际接受的移动；黑场期间提前按键不会取消教学。
            if (phase != OpeningSequenceState.Phase.FadeIn && phase != OpeningSequenceState.Phase.Waiting)
            {
                _hasMoved = true;
                _movementHint.gameObject.SetActive(false);
                return;
            }
            if (phase != OpeningSequenceState.Phase.Waiting) return;
            _idleTime += Time.deltaTime;
            if (_idleTime < _hintDelay) return;
            _movementHint.text = _hintText;
            _movementHint.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (_opening != null) _opening.PreludeBlocked = false;
            if (_blackout != null) _blackout.gameObject.SetActive(false);
            if (_movementHint != null) _movementHint.gameObject.SetActive(false);
        }
    }
}
