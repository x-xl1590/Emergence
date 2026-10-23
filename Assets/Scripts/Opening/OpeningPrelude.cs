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
        [Tooltip("原音频导演的章节静音规则；第一关诊断不绕过静音自行发声。")]
        [SerializeField] private Perception.Audio.GameplayAudioDirector _audioDirector;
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
        [Tooltip("仅诊断字幕使用的真实键盘单键录音，不给旁白或动画发声。")]
        [SerializeField] private AudioClip _diagnosticKeyClip;
        [SerializeField, Range(0f,1f)] private float _diagnosticKeyVolume = .22f;
        [SerializeField] private string _hearingOffHint = "按 2 关闭听觉";
        [SerializeField] private string _hearingOnHint = "按 2 开启听觉";
        [SerializeField] private string _touchOffHint = "按 3 关闭触觉";
        [SerializeField] private string _touchOnHint = "按 3 开启触觉";
        [SerializeField] private string _smellOffHint = "按 4 关闭嗅觉";
        [SerializeField] private string _smellOnHint = "按 4 开启嗅觉";
        [Header("手机感官教学")]
        [SerializeField] private string _mobileVisionOffHint = "点击视觉按钮，关闭视觉";
        [SerializeField] private string _mobileVisionOnHint = "点击视觉按钮，开启视觉";
        [SerializeField] private string _mobileHearingOffHint = "点击听觉按钮，关闭听觉";
        [SerializeField] private string _mobileHearingOnHint = "点击听觉按钮，开启听觉";
        [SerializeField] private string _mobileTouchOffHint = "点击触觉按钮，关闭触觉";
        [SerializeField] private string _mobileTouchOnHint = "点击触觉按钮，开启触觉";
        [SerializeField] private string _mobileSmellOffHint = "点击嗅觉按钮，关闭嗅觉";
        [SerializeField] private string _mobileSmellOnHint = "点击嗅觉按钮，开启嗅觉";
        [Tooltip("每条感官开关提示最多显示多少秒；超时不再重复提示该步骤。暂停/字幕期间不计时，不影响开场按 W 提示。")]
        [SerializeField, Min(0.1f)] private float _senseHintSeconds = 6f;
        private AudioSource _diagnosticKeySource;
        private bool _diagnosticTyping;
        private double _nextDiagnosticKey;
        private int _diagnosticKeyCount;
        private bool _play;
        private bool _revealed;
        private bool _hasMoved;
        private float _idleTime;
        private static readonly SenseKind[] SenseOrder = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
        // 每种感官独立推进：0 等待获得，1 等待关闭，2 等待开启，3 教学结束。
        private readonly int[] _senseSteps = new int[4];
        private readonly float[] _hintVisibleSeconds = new float[8];

        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnSenseChanged;
            if (_diagnosticsPresenter != null) _diagnosticsPresenter.CharacterRevealed += OnDiagnosticCharacter;
        }

        private void OnSenseChanged(SenseChange change)
        {
            int index = System.Array.IndexOf(SenseOrder, change.Kind);
            if (index < 0 || SaveSession.PendingLoad != null) return;
            if (!change.WasUnlocked && change.IsUnlocked && _senseSteps[index] == 0) _senseSteps[index] = 1;
            // 死亡自动关闭感官不算玩家学会了操作；键盘和 HUD 按钮都算有效操作。
            else if (_player != null && _player.CanToggleSenses && change.IsEnabled != change.WasEnabled)
            {
                if (_senseSteps[index] == 1 && !change.IsEnabled) _senseSteps[index] = 2;
                else if (_senseSteps[index] == 2 && change.IsEnabled) _senseSteps[index] = 3;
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
            for (int i = 0; i < SenseOrder.Length; i++)
                if (_senses != null && _senses.IsUnlocked(SenseOrder[i]) && _senseSteps[i] == 0) _senseSteps[i] = 3;
            if (!_play) yield break;
            // 所有 Awake 已结束，再调用已有打字机，避免被它的初始化 Clear 清掉。
            _diagnosticTyping = true;
            if (_diagnosticsPresenter.ShowTypewriter(_diagnostics))
                while (_diagnosticsPresenter.IsShowing) yield return null;
            _diagnosticTyping = false;
            if (_diagnosticKeySource != null) _diagnosticKeySource.Stop();
            yield return new WaitForSecondsRealtime(_blackPause);
            if (_narrationPresenter.ShowTypewriter(NarrativeQuotation.Wrap(_narration)))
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
            if (_audioDirector != null && _audioDirector.IsChapterAudioSuppressed && _diagnosticKeySource != null)
                _diagnosticKeySource.Stop();
            string hint = null;
            int hintSlot = -1;
            if (_play && !_hasMoved)
            {
                if (!_revealed || _opening.State == null) { HideHint(); return; }
                var phase = _opening.State.CurrentPhase;
                // 只认开场实际接受的 W 输入，黑场期间提前按键不会跳过教学。
                if (phase != OpeningSequenceState.Phase.FadeIn && phase != OpeningSequenceState.Phase.Waiting)
                    _hasMoved = true;
                else if (phase == OpeningSequenceState.Phase.Waiting) hint = Application.isMobilePlatform ? "按住屏幕" : _hintText;
            }
            if (hint == null && _player != null && _player.CanToggleSenses && _senses != null &&
                (_unlockFlow == null || !_unlockFlow.IsPresenting))
            {
                for (int i = 0; i < SenseOrder.Length; i++)
                {
                    int step = _senseSteps[i];
                    if (step != 1 && step != 2) continue;
                    int slot = i * 2 + step - 1;
                    if (_hintVisibleSeconds[slot] >= Mathf.Max(.1f, _senseHintSeconds) ||
                        !_senses.IsUnlocked(SenseOrder[i]) || _senses.IsEnabled(SenseOrder[i]) != (step == 1)) continue;
                    hint = SenseHint(i, step == 1);
                    if (string.IsNullOrWhiteSpace(hint)) continue;
                    hintSlot = slot;
                    break;
                }
            }
            // 在 OpeningTextCues(200) 之后检查，包含字幕句间的待播队列。
            if (string.IsNullOrWhiteSpace(hint) || Time.timeScale <= 0f || (_screenText != null && _screenText.HasPendingMessages))
            { HideHint(); return; }
            _idleTime += Time.deltaTime;
            if (_idleTime < _hintDelay) return;
            if (hintSlot >= 0)
            {
                _hintVisibleSeconds[hintSlot] += Time.deltaTime;
                if (_hintVisibleSeconds[hintSlot] >= Mathf.Max(.1f, _senseHintSeconds)) { HideHint(); return; }
            }
            if (_movementHint.text != hint) _movementHint.text = hint;
            var size = _movementHint.rectTransform.sizeDelta;
            size.x = _movementHint.preferredWidth + 32f;
            _movementHint.rectTransform.sizeDelta = size;
            _movementHint.gameObject.SetActive(true);
        }

        private void OnDiagnosticCharacter(char character, int priority)
        {
            if ((_audioDirector != null && _audioDirector.IsChapterAudioSuppressed) || !_play || !_diagnosticTyping || !isActiveAndEnabled || _diagnosticKeyClip == null || char.IsWhiteSpace(character) || char.IsPunctuation(character)) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextDiagnosticKey) return;
            if (_diagnosticKeySource == null)
            {
                var node = new GameObject("Diagnostic Keyboard Audio");
                node.transform.SetParent(transform, false);
                _diagnosticKeySource = node.AddComponent<AudioSource>();
                _diagnosticKeySource.playOnAwake = false;
                _diagnosticKeySource.spatialBlend = 0f;
                _diagnosticKeySource.ignoreListenerPause = true;
            }
            _diagnosticKeySource.pitch = .98f + (_diagnosticKeyCount % 3) * .02f;
            _diagnosticKeySource.PlayOneShot(_diagnosticKeyClip, AudioPreferences.EffectsVolume(_diagnosticKeyVolume));
            _diagnosticKeyCount++;
            _nextDiagnosticKey = now + .07;
        }

        private string SenseHint(int index, bool closing)
        {
            return SenseHintForPlatform(index, closing, Application.isMobilePlatform);
        }

        // 只选择文案；教学进度、六秒上限及读档跳过规则仍由原流程控制。
        private string SenseHintForPlatform(int index, bool closing, bool mobile)
        {
            if (mobile)
            {
                switch (index)
                {
                    case 0: return closing ? _mobileVisionOffHint : _mobileVisionOnHint;
                    case 1: return closing ? _mobileHearingOffHint : _mobileHearingOnHint;
                    case 2: return closing ? _mobileTouchOffHint : _mobileTouchOnHint;
                    default: return closing ? _mobileSmellOffHint : _mobileSmellOnHint;
                }
            }
            switch (index)
            {
                case 0: return closing ? _visionOffHint : _visionOnHint;
                case 1: return closing ? _hearingOffHint : _hearingOnHint;
                case 2: return closing ? _touchOffHint : _touchOnHint;
                default: return closing ? _smellOffHint : _smellOnHint;
            }
        }

        private void HideHint()
        {
            _idleTime = 0f;
            if (_movementHint != null) _movementHint.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_diagnosticsPresenter != null) _diagnosticsPresenter.CharacterRevealed -= OnDiagnosticCharacter;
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
