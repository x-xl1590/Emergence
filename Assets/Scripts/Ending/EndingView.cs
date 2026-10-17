using System;
using System.Collections;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Perception.Ending
{
    /// <summary>常驻 UGUI 与结局媒体表现；文案和空 CG 槽位均由 Inspector 配置。</summary>
    public sealed class EndingView : MonoBehaviour
    {
        [Serializable]
        public sealed class BirthMoment
        {
            public SenseKind Sense;
            [TextArea(2,5)] public string Text;
            public VideoClip Clip;
        }
        [Serializable]
        public sealed class ButtonMotionSettings
        {
            [Min(0f), Tooltip("待机左右位移幅度，Canvas单位；0关闭位移。")]
            public float SwayDistance = 2f;
            [Min(0f), Tooltip("待机左右倾斜角度；0关闭倾斜。")]
            public float SwayAngle = .8f;
            [Min(0f), Tooltip("摇晃速度，弧度/秒；0停止摇晃。")]
            public float SwaySpeed = 1.7f;
            [Min(0f), Tooltip("按下回弹时的额外位移幅度。")]
            public float ClickDistance = 5f;
            [Min(0f), Tooltip("按下回弹时的额外倾斜角度。")]
            public float ClickAngle = 2.5f;
        }
        [Header("按钮动效调节：三个选项分别配置")]
        [SerializeField] private ButtonMotionSettings _continueMotion = new ButtonMotionSettings { SwayAngle = .25f, ClickAngle = 1f };
        [SerializeField] private ButtonMotionSettings _abandonMotion = new ButtonMotionSettings();
        [SerializeField] private ButtonMotionSettings _confirmMotion = new ButtonMotionSettings();
        [Header("上方文字循环缩放")]
        [SerializeField, Range(0f, .15f), Tooltip("标题缩放幅度：0.04表示上下浮动4%。")]
        private float _headingScaleAmplitude = .04f;
        [SerializeField, Range(0f, .15f)] private float _descriptionScaleAmplitude = .02f;
        [SerializeField, Min(0f), Tooltip("每秒缩放循环次数；0停止。")]
        private float _textScaleSpeed = .35f;
        private Vector3 _headingBaseScale, _descriptionBaseScale;
        private float _textAnimationStart;
        [SerializeField] private EndingBattle _battle;
        [SerializeField] private ScreenTextPresenter _text;
        [SerializeField] private CanvasGroup _curtain;
        [SerializeField] private GameObject _menu;
        [SerializeField] private TMP_Text _heading, _description, _hud;
        [SerializeField] private Button _continue, _abandon, _back, _confirm, _resume, _retry, _title, _pause;
        [SerializeField] private Button[] _senseButtons;
        [Header("菜单分区：只切换显示，不承载战斗逻辑")]
        [SerializeField] private GameObject[] _actionPanels;
        [SerializeField] private GameObject _sensePanel;
        [SerializeField] private RawImage _videoImage;
        [SerializeField] private VideoPlayer _video;
        [SerializeField] private AudioSource _videoAudio;
        [Header("流程文案")]
        [SerializeField, TextArea(2,5)] private string _introduction = "每一种感知，都让世界与你产生联系。\n在这里坚持三个阶段，每阶段60秒。\n失败后，你可以选择继续，或放弃一种感官。";
        [SerializeField] private string[] _deathQuestions = { "你还要继续感受这个世界吗？", "即使会受伤？", "即使无法理解？", "即使无法保证结果？", "那么，继续感受吧。" };
        [SerializeField, TextArea] private string _deathDescription = "保留感官，重试当前阶段；或放弃一种感官，减少一种危险。";
        [Tooltip("弹幕致死时显示在选择说明上方；不替换继续/放弃询问与按钮。")]
        [SerializeField, TextArea] private string _projectileDeathText = "若你选择触碰，便要接受疼痛";
        [SerializeField] private string _chooseHeading = "你愿意放弃什么？";
        [SerializeField, TextArea] private string _chooseDescription = "本次挑战中，放弃的感官无法恢复。";
        [SerializeField] private string _confirmHeading = "放弃{感官}？";
        [SerializeField, TextArea] private string _confirmDescription = "它将不再伤害你。你也将失去与世界的这一份联系。\n本次挑战中无法恢复。";
        [SerializeField] private string[] _senseNames = { "视觉", "听觉", "触觉", "嗅觉" };
        [SerializeField] private string[] _stageMessages = { "光会转向，声音会回响。", "走过的路，也留下了你的气息。", "带着全部的感受，坚持下去。" };
        [SerializeField, TextArea] private string _emptyWalk = "已经没有什么能够伤害你。";
        [SerializeField] private string _pauseHeading = "暂停";
        [SerializeField, TextArea] private string _pauseDescription = "重试会清零当前阶段的计时，保留已完成阶段与已经做出的选择。";
        [Tooltip("可用：{生命}、{上限}、{阶段}、{总阶段}、{剩余}、{感官}。剩余时间按整秒更新。")]
        [SerializeField] private string _hudFormat = "生命 {生命}/{上限}    阶段 {阶段}/{总阶段} · 剩余 {剩余}秒    {感官}";
        [Header("按钮文字")]
        [SerializeField] private string _continueLabel = "继续感受";
        [SerializeField] private string _abandonLabel = "放弃一种感官";
        [SerializeField] private string _backLabel = "返回";
        [SerializeField] private string _confirmLabel = "确认放弃";
        [SerializeField] private string _resumeLabel = "继续";
        [SerializeField] private string _retryLabel = "重试当前阶段";
        [SerializeField] private string _titleLabel = "返回标题";
        [SerializeField] private string _pauseLabel = "暂停";
        [Header("结局与 CG：空引用时使用文字，不阻塞流程")]
        [SerializeField] private string _trueTitle = "你好，世界";
        [SerializeField] private string _partialTitle = "普通结局";
        [SerializeField] private string _noneTitle = "行至无我";
        [SerializeField, TextArea] private string _trueDescription = "你选择带着全部感知，来到这个世界。";
        [SerializeField, TextArea] private string _partialDescription = "你来到了世界。仍有一些联系，留在了来时的路上。";
        [SerializeField, TextArea] private string _noneDescription = "所有危险都已远去。所有联系，也随之消散。";
        [SerializeField] private VideoClip _noSelfCg;
        [SerializeField] private BirthMoment[] _birth =
        {
            new BirthMoment { Sense = SenseKind.Vision, Text = "你睁开眼。模糊的光，慢慢有了形状。" },
            new BirthMoment { Sense = SenseKind.Hearing, Text = "你听见医生说：欢迎来到这个世界。" },
            new BirthMoment { Sense = SenseKind.Smell, Text = "空气里，有消毒水的气味。" },
            new BirthMoment { Sense = SenseKind.Touch, Text = "你伸出手，抓住了妈妈的手指。" }
        };
        private static readonly SenseKind[] Kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
        private SenseKind _retained, _selected;
        private int _continueCount;
        private bool _videoFailed, _videoEnded;
        private RenderTexture _videoTexture;
        private bool _choicePlaying;

        public GameObject NavigationRoot => isActiveAndEnabled && _menu != null && _menu.activeInHierarchy ? _menu : null;
        public int NavigationVersion { get; private set; }
        public bool NavigationLocked => _choicePlaying;
        public Selectable PreferredNavigationTarget
        {
            get
            {
                if (NavigationRoot == null || _choicePlaying) return null;
                // 放弃确认先选返回；死亡菜单先选继续，防延续上一帧的确认。
                if (_confirm != null && _confirm.gameObject.activeInHierarchy) return _back;
                if (_continue != null && _continue.gameObject.activeInHierarchy) return _continue;
                if (_title != null && _title.gameObject.activeInHierarchy) return _title;
                if (_senseButtons != null)
                    foreach (var button in _senseButtons)
                        if (button != null && button.gameObject.activeInHierarchy && button.IsInteractable()) return button;
                return _back;
            }
        }
        public bool HandleGamepadBack()
        {
            if (NavigationRoot == null || _choicePlaying || _back == null ||
                !_back.gameObject.activeInHierarchy || !_back.IsInteractable()) return false;
            _back.onClick.Invoke();
            return true;
        }

        private void Awake()
        {
            _continue.onClick.AddListener(_battle.ContinueAfterDeath); _abandon.onClick.AddListener(() => PlayChoice(_abandon, _battle.ChooseAbandon));
            // 保留旧序列化引用供场景迁移，但不再提供暂停、HUD 或主动重试入口。
            _pause.gameObject.SetActive(false); _hud.gameObject.SetActive(false);
            _curtain.alpha = 0f; _curtain.blocksRaycasts = false;
            _resume.gameObject.SetActive(false); _retry.gameObject.SetActive(false);
            _title.onClick.AddListener(_battle.ReturnToTitle);
            _back.onClick.AddListener(() => ShowDeath(_continueCount, _retained));
            _confirm.onClick.AddListener(() => PlayChoice(_confirm, () => _battle.Abandon(_selected)));
            for (int i = 0; i < Mathf.Min(Kinds.Length, _senseButtons.Length); i++)
            { int index = i; _senseButtons[i].onClick.AddListener(() => ShowConfirm(index)); Label(_senseButtons[i], SenseName(i)); }
            Label(_continue, _continueLabel); Label(_abandon, _abandonLabel); Label(_back, _backLabel);
            Label(_confirm, _confirmLabel); Label(_resume, _resumeLabel); Label(_retry, _retryLabel);
            Label(_title, _titleLabel); Label(_pause, _pauseLabel);
            if (!_continue.TryGetComponent<EndingContinueAnimation>(out var continueAnimation))
                continueAnimation = _continue.gameObject.AddComponent<EndingContinueAnimation>();
            continueAnimation.ConfigureMotion(_continueMotion);
            continueAnimation.Initialize();
            SetupChoiceAnimation(_abandon, false, _abandonMotion);
            SetupChoiceAnimation(_confirm, true, _confirmMotion);
            _headingBaseScale = _heading.rectTransform.localScale;
            _descriptionBaseScale = _description.rectTransform.localScale;
            _video.errorReceived += OnVideoError; _video.loopPointReached += OnVideoEnded;
            _video.playOnAwake = false; _video.isLooping = false;
            _videoImage.gameObject.SetActive(false); HideMenu();
        }
        private static void SetupChoiceAnimation(Button button, bool confirmation, ButtonMotionSettings motion)
        {
            if (!button.TryGetComponent<EndingAbandonAnimation>(out var animation))
                animation = button.gameObject.AddComponent<EndingAbandonAnimation>();
            animation.ConfigureMotion(motion);
            animation.Initialize(confirmation);
        }

        private void PlayChoice(Button button, Action action)
        {
            if (_choicePlaying) return;
            var animation = button.GetComponent<EndingAbandonAnimation>();
            if (animation == null || !animation.Ready) { action(); return; }
            _choicePlaying = true;
            StartCoroutine(AnimateChoice(button, animation, action));
        }

        private IEnumerator AnimateChoice(Button button, EndingAbandonAnimation animation, Action action)
        {
            // 锁住整个菜单，避免播放时点击返回/继续，或重复提交不可逆选择。
            var group = _menu.GetComponent<CanvasGroup>();
            if (group == null) group = _menu.AddComponent<CanvasGroup>();
            bool wasInteractable = group.interactable;
            int version = animation.VisibilityVersion;
            try
            {
                group.interactable = false;
                yield return animation.PlayClick();
            }
            finally
            {
                if (group != null) group.interactable = wasInteractable;
                _choicePlaying = false;
            }
            // 菜单被外部关闭或重新打开时，旧演出不得提交选择。
            if (animation != null && version == animation.VisibilityVersion && button.gameObject.activeInHierarchy)
                action();
        }
        private void LateUpdate()
        {
            if (_menu == null || !_menu.activeInHierarchy) return;
            float wave = Mathf.Sin((Time.unscaledTime - _textAnimationStart) * Mathf.Max(0f, _textScaleSpeed) * Mathf.PI * 2f);
            _heading.rectTransform.localScale = _headingBaseScale * (1f + wave * _headingScaleAmplitude);
            _description.rectTransform.localScale = _descriptionBaseScale * (1f + wave * _descriptionScaleAmplitude);
        }

        private void RestoreTextScale()
        {
            if (_heading != null) _heading.rectTransform.localScale = _headingBaseScale;
            if (_description != null) _description.rectTransform.localScale = _descriptionBaseScale;
        }

        private void OnDisable() => RestoreTextScale();
        private static void Label(Button button, string text)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
        }
        private string SenseName(int index) => index < _senseNames.Length ? _senseNames[index] : Kinds[index].ToString();
        public void ClearText() => _text.Clear();
        public void HideMenu() { NavigationVersion++; RestoreTextScale(); _menu.SetActive(false); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }
        public void ShowStage(int index) { if (index < _stageMessages.Length) _text.Show(_stageMessages[index]); }
        public void ShowEmptyWalk() => _text.Show(_emptyWalk);

        private void Menu(string heading, string description, params Button[] visible)
        {
            NavigationVersion++;
            _textAnimationStart = Time.unscaledTime;
            RestoreTextScale();
            _text.Clear(); _menu.SetActive(true); _heading.text = heading; _description.text = description;
            foreach (var button in new[] { _continue, _abandon, _back, _confirm, _resume, _retry, _title }) button.gameObject.SetActive(false);
            foreach (var button in _senseButtons) button.gameObject.SetActive(false);
            if (_actionPanels != null)
                foreach (var panel in _actionPanels) if (panel != null) panel.SetActive(false);
            foreach (var button in visible)
            {
                // 按钮仍使用原引用和事件，仅启用所属的功能分区。
                button.transform.parent.gameObject.SetActive(true);
                button.gameObject.SetActive(true);
            }
            // 不默认选中“放弃”，避免上一轮确认键延续导致误操作。
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        public void ShowDeath(int count, SenseKind retained)
        {
            _continueCount = count; _retained = retained;
            string question = _deathQuestions.Length > 0 ? _deathQuestions[Mathf.Min(count, _deathQuestions.Length - 1)] : "";
            string description = _deathDescription;
            if (_battle.Health.LastDamageSource == Health.DamageSource.Projectile && !string.IsNullOrWhiteSpace(_projectileDeathText))
                description = _projectileDeathText + "\n\n" + description;
            Menu(question, description, _continue, _abandon);
        }
        public void ShowSenses(SenseKind retained)
        {
            _retained = retained; Menu(_chooseHeading, _chooseDescription, _back);
            if (_sensePanel != null) _sensePanel.SetActive(true);
            for (int i = 0; i < Mathf.Min(4, _senseButtons.Length); i++) _senseButtons[i].gameObject.SetActive((retained & Kinds[i]) != 0);
        }
        private void ShowConfirm(int index)
        {
            _selected = Kinds[index];
            Menu(_confirmHeading.Replace("{感官}", SenseName(index)), _confirmDescription, _confirm, _back);
        }

        public void ShowResult(EndingBattle.Outcome result)
        {
            string title = result == EndingBattle.Outcome.True ? _trueTitle : result == EndingBattle.Outcome.None ? _noneTitle : _partialTitle;
            string body = result == EndingBattle.Outcome.True ? _trueDescription : result == EndingBattle.Outcome.None ? _noneDescription : _partialDescription;
            Menu(title, body, _title);
        }
        public IEnumerator Introduction()
        {
            _curtain.alpha = 1f; _curtain.blocksRaycasts = false;
            yield return Say(_introduction);
            yield return Fade(0f, 1f);
        }
        private IEnumerator Say(string text)
        {
            _text.Show(text);
            while (_text.HasPendingMessages) yield return null;
        }
        private IEnumerator Fade(float target, float seconds)
        {
            float start = _curtain.alpha, elapsed = 0f;
            while (elapsed < seconds)
            { elapsed += Time.unscaledDeltaTime; _curtain.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, elapsed / seconds)); yield return null; }
            _curtain.alpha = target;
        }
        public IEnumerator PlayEnding(EndingBattle.Outcome outcome, SenseKind retained)
        {
            ClearText(); yield return Fade(1f, 1.2f);
            if (outcome == EndingBattle.Outcome.None)
            {
                if (_noSelfCg != null) yield return PlayClip(_noSelfCg, false);
                else yield return Say(_noneDescription);
            }
            // 正式剧本：放弃任意感官的结局停留于夜海，只有真结局进入出生演出。
            else if (outcome == EndingBattle.Outcome.Partial) yield return Say(_partialDescription);
            else foreach (var moment in _birth)
                if ((retained & moment.Sense) != 0)
                {
                    if (moment.Clip != null) yield return PlayClip(moment.Clip, (retained & SenseKind.Hearing) != 0);
                    else yield return Say(moment.Text);
                }
        }
        private IEnumerator PlayClip(VideoClip clip, bool audible)
        {
            _videoFailed = _videoEnded = false;
            if (_videoTexture == null) { _videoTexture = new RenderTexture(1280, 720, 0); _videoTexture.Create(); }
            _video.targetTexture = _videoTexture; _videoImage.texture = _videoTexture;
            _video.clip = clip; _video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _video.controlledAudioTrackCount = 1; _video.SetTargetAudioSource(0, _videoAudio);
            _videoAudio.ignoreListenerPause = true; _videoAudio.mute = !audible;
            _videoAudio.volume = AudioPreferences.Effects;
            _video.Prepare();
            float start = Time.realtimeSinceStartup;
            while (!_video.isPrepared && !_videoFailed && Time.realtimeSinceStartup - start < 10f) yield return null;
            if (!_videoFailed && _video.isPrepared)
            {
                _videoImage.gameObject.SetActive(true); _video.Play();
                start = Time.realtimeSinceStartup;
                while (!_videoEnded && !_videoFailed && Time.realtimeSinceStartup - start < Mathf.Max(5f, (float)clip.length + 5f)) yield return null;
            }
            _video.Stop(); _videoImage.gameObject.SetActive(false); _videoAudio.Stop(); _videoAudio.ignoreListenerPause = false;
        }
        private void OnVideoError(VideoPlayer source, string message) { _videoFailed = true; Debug.LogWarning("结局 CG 播放失败，继续结局：" + message, this); }
        private void OnVideoEnded(VideoPlayer source) => _videoEnded = true;
        private void OnDestroy()
        {
            if (_video != null) { _video.errorReceived -= OnVideoError; _video.loopPointReached -= OnVideoEnded; _video.Stop(); }
            if (_videoTexture != null) { _videoTexture.Release(); Destroy(_videoTexture); }
        }
    }
}
