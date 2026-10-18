using System.Collections;
using Perception.UI;
using Perception.Player;
using Perception.Senses;
using TMPro;
using UnityEngine;

namespace Perception.World
{
    /// <summary>开场前置字幕、黑幕过渡和首次操作提示；复用同一个底部提示，不改变玩家输入。</summary>
    [DefaultExecutionOrder(250)]
    public sealed class OpeningPrelude : MonoBehaviour
    {
        [SerializeField] private OpeningSequenceController _opening;
        [SerializeField] private CanvasGroup _blackout;
        [SerializeField] private ScreenTextPresenter _diagnosticsPresenter;
        [SerializeField] private ScreenTextPresenter _narrationPresenter;
        [SerializeField] private TMP_Text _movementHint;
        [SerializeField] private ScreenTextPresenter _screenText;
        [SerializeField] private PlayerController _player;
        [SerializeField] private SenseController _senses;
        [SerializeField] private SenseUnlockFlow _unlockFlow;
        [SerializeField, TextArea(5, 10)] private string _diagnostics = "神经匹配率：200%\n个体生命形体：不稳定\n螺旋曲线：构成完了\n心理曲线：平直\n次元测定值：反转，变为负值";
        [SerializeField, TextArea(2, 4)] private string _narration = "没有声音，没有方向，仿佛宇宙初开之前的混沌";
        [SerializeField, Min(0f)] private float _blackPause = 0.8f;
        [SerializeField, Min(0f)] private float _revealSeconds = 3f;
        [Tooltip("字幕队列完全结束后，等待多久才显示操作提示。")]
        [SerializeField, Min(0f)] private float _hintDelay = 2f;
        [SerializeField] private string _hintText = "按 W";
        [SerializeField] private string _visionOffHint = "按 1 关闭视觉";
        [SerializeField] private string _visionOnHint = "按 1 开启视觉";
        [Tooltip("仅开场诊断逐字播放的短数据音；可直接换片段，不给旁白或动画发声。")]
        [SerializeField] private AudioClip _diagnosticKeyClip;
        [SerializeField, Range(0f,1f)] private float _diagnosticKeyVolume = .22f;
        private AudioSource _diagnosticKeySource;
        private bool _diagnosticTyping;
        private bool _play;
        private bool _revealed;
        private bool _hasMoved;
        private float _idleTime;
        private int _visionStep; // 0 等待获得，1 等待关闭，2 等待开启，3 教学结束。

        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnSenseChanged;
            if (_diagnosticsPresenter != null)
            {
                _diagnosticsPresenter.SetCharacterAudioSync(true);
                _diagnosticsPresenter.CharacterRevealed += OnDiagnosticCharacter;
                _diagnosticsPresenter.MessageEnded += OnDiagnosticMessageEnded;
            }
        }

        private void OnSenseChanged(SenseChange change)
        {
            if (change.Kind != SenseKind.Vision || SaveSession.PendingLoad != null) return;
            if (!change.WasUnlocked && change.IsUnlocked && _visionStep == 0) _visionStep = 1;
            // 死亡自动关闭感官不算玩家学会了操作；键盘和 HUD 按钮都算有效操作。
            else if (_player != null && _player.CanToggleSenses && change.IsEnabled != change.WasEnabled)
            {
                if (_visionStep == 1 && !change.IsEnabled) _visionStep = 2;
                else if (_visionStep == 2 && change.IsEnabled) _visionStep = 3;
            }
            HideHint();
        }

        // LevelFlow 在 Awake 决定新游戏或继续，先于所有 Update 阻止开场抢跑。
        public void Prepare(bool play)
        {
            // 禁用的 MonoBehaviour 不会执行 Start，不能让它持有永远无法释放的开场阻挡。
            // 此调用来自其它组件的 Awake；本组件可能尚未 OnEnable，不能用 isActiveAndEnabled 判断。
            if (play && (!enabled || !gameObject.activeInHierarchy))
            {
                Debug.LogWarning("前置字幕或其父对象未启用，已跳过前置字幕以避免开场卡死。请启用 50_UI 界面。", this);
                play = false;
            }
            _play = play;
            _opening.PreludeBlocked = play;
            _opening.UseExternalPrompt = enabled && gameObject.activeInHierarchy;
            _blackout.gameObject.SetActive(play);
            _blackout.alpha = play ? 1f : 0f;
            _movementHint.gameObject.SetActive(false);
        }

        private IEnumerator Start()
        {
            // 已有能力的存档/测试配置不补播首次解锁教学。
            if (_senses != null && _senses.IsUnlocked(SenseKind.Vision) && _visionStep == 0) _visionStep = 3;
            if (!_play) yield break;
            // 所有 Awake 已结束，再调用已有打字机，避免被它的初始化 Clear 清掉。
            _diagnosticTyping = true;
            if (_diagnosticsPresenter.Show(_diagnostics))
                while (_diagnosticsPresenter.IsShowing) yield return null;
            _diagnosticTyping = false;
            if (_diagnosticKeySource != null) _diagnosticKeySource.Stop();
            yield return new WaitForSecondsRealtime(_blackPause);
            if (_narrationPresenter.Show(NarrativeQuotation.Wrap(_narration)))
                while (_narrationPresenter.IsShowing) yield return null;
            float elapsed = 0f;
            while (elapsed < _revealSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _blackout.alpha = 1f - Mathf.Clamp01(elapsed / _revealSeconds);
                yield return null;
            }
            _blackout.gameObject.SetActive(false);
            _blackout.alpha = 0f;
            _opening.PreludeBlocked = false;
            _revealed = true;
        }

        private void LateUpdate()
        {
            if (_diagnosticKeySource != null)
            {
                _diagnosticKeySource.volume = AudioPreferences.EffectsVolume(_diagnosticKeyVolume);
                // 暂停时取消短尾音，恢复时只响之后新出现的字。
                if (AudioListener.pause) _diagnosticKeySource.Stop();
            }
            string hint = null;
            if (_play && !_hasMoved)
            {
                if (!_revealed || _opening.State == null) { HideHint(); return; }
                var phase = _opening.State.CurrentPhase;
                // 只认开场实际接受的 W 输入，黑场期间提前按键不会跳过教学。
                if (phase != OpeningSequenceState.Phase.FadeIn && phase != OpeningSequenceState.Phase.Waiting)
                    _hasMoved = true;
                else if (phase == OpeningSequenceState.Phase.Waiting)
                    hint = Application.isMobilePlatform ? "按住屏幕" : _hintText;
            }
            if (hint == null && _player != null && _player.CanToggleSenses && _senses != null &&
                (_unlockFlow == null || !_unlockFlow.IsPresenting))
            {
                if (_visionStep == 1 && _senses.IsEnabled(SenseKind.Vision)) hint = _visionOffHint;
                else if (_visionStep == 2 && !_senses.IsEnabled(SenseKind.Vision)) hint = _visionOnHint;
            }
            // 在 OpeningTextCues(200) 之后检查，包含字幕句间的待播队列。
            if (hint == null || Time.timeScale <= 0f || (_screenText != null && _screenText.HasPendingMessages))
            { HideHint(); return; }
            _idleTime += Time.deltaTime;
            if (_idleTime < _hintDelay) return;
            if (_movementHint.text != hint) _movementHint.text = hint;
            var size = _movementHint.rectTransform.sizeDelta;
            size.x = _movementHint.preferredWidth + 32f;
            _movementHint.rectTransform.sizeDelta = size;
            _movementHint.gameObject.SetActive(true);
        }

        private void OnDiagnosticCharacter(char character, int priority)
        {
            if (!_play || !_diagnosticTyping || !isActiveAndEnabled || _diagnosticKeyClip == null ||
                AudioListener.pause || !char.IsLetterOrDigit(character)) return;
            if (_diagnosticKeySource == null)
            {
                var node = new GameObject("Diagnostic Character Audio");
                node.transform.SetParent(transform, false);
                _diagnosticKeySource = node.AddComponent<AudioSource>();
                _diagnosticKeySource.playOnAwake = false;
                _diagnosticKeySource.spatialBlend = 0f;
                _diagnosticKeySource.ignoreListenerPause = false;
                _diagnosticKeySource.loop = false;
            }
            // 同一声部重启，不用会叠加的 PlayOneShot，也不以节流丢弃已经显示的字。
            _diagnosticKeySource.Stop();
            _diagnosticKeySource.clip = _diagnosticKeyClip;
            _diagnosticKeySource.pitch = 1f;
            _diagnosticKeySource.volume = AudioPreferences.EffectsVolume(_diagnosticKeyVolume);
            _diagnosticKeySource.Play();
        }

        private void OnDiagnosticMessageEnded(int messageId, bool completed)
        {
            if (_diagnosticKeySource != null) _diagnosticKeySource.Stop();
        }

        private void HideHint()
        {
            _idleTime = 0f;
            if (_movementHint != null) _movementHint.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_diagnosticsPresenter != null)
            {
                _diagnosticsPresenter.CharacterRevealed -= OnDiagnosticCharacter;
                _diagnosticsPresenter.MessageEnded -= OnDiagnosticMessageEnded;
                _diagnosticsPresenter.SetCharacterAudioSync(false);
            }
            _diagnosticTyping = false;
            if (_diagnosticKeySource != null) _diagnosticKeySource.Stop();
            StopAllCoroutines();
            if (_opening != null)
            {
                _opening.PreludeBlocked = false;
                _opening.UseExternalPrompt = false;
            }
            if (_blackout != null) _blackout.gameObject.SetActive(false);
            if (_movementHint != null) _movementHint.gameObject.SetActive(false);
        }
    }
}
