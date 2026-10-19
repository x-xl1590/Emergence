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
        [Tooltip("仅好结局使用的分层 CG；留空时保留原视频或文字流程。")]
        [SerializeField] private GoodEndingCgSequence _goodEndingCgPrefab;
        [SerializeField] private BirthMoment[] _birth =
        {
            new BirthMoment { Sense = SenseKind.Vision, Text = "你睁开眼。模糊的光，慢慢有了形状。" },
            new BirthMoment { Sense = SenseKind.Hearing, Text = "你听见医生说：欢迎来到这个世界。" },
            new BirthMoment { Sense = SenseKind.Smell, Text = "空气里，有消毒水的气味。" },
            new BirthMoment { Sense = SenseKind.Touch, Text = "你伸出手，抓住了妈妈的手指。" }
        };
        [SerializeField, TextArea(2, 5)] private string[] _introductionContinuation = new string[0];
        [SerializeField, TextArea(2, 5)] private string[] _deathNarrations = new string[0];
        [SerializeField] private Perception.Audio.SfxManager _storySfx;
        [SerializeField] private string _storyDrumCue = "STAR_DRUM_HIT";
        [Header("星野开场鼓声：与配乐并播，不控制字幕或标题时序")]
        [SerializeField] private string _firstIntroDrumCue = "L05_INTRO_DRUM_FIRST";
        [SerializeField] private string _secondIntroDrumCue = "L05_INTRO_DRUM_SECOND";
        private int _introPlaybackVersion;
        [Header("星野章节标题")]
        [SerializeField] private Graphic _chapterTitle;
        [SerializeField, Min(.1f)] private float _chapterTitleFadeSeconds = 1.2f;
        [SerializeField, Min(0f)] private float _chapterTitleHoldSeconds = 2f;
        [SerializeField, Min(.1f)] private float _chapterTitleFadeOutSeconds = .6f;
        [SerializeField, TextArea(2, 4)] private string _arrivalInstruction = string.Empty;
        private static readonly SenseKind[] Kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
        private SenseKind _retained, _selected;
        private int _continueCount;
        private bool _videoFailed, _videoEnded;
        private RenderTexture _videoTexture;
        private Action<string, int> _storyMessageBegan;
        private Action<int, bool> _endingMessageEnded;
        private GoodEndingCgSequence _goodEndingCgInstance;
        [SerializeField] private BadEndingCgSequence _badEndingCgPrefab;
        [Tooltip("坏结局文字演出首句由现有音乐管理器起播，连续进入 CG，歌曲结束后收束画面。")]
        [SerializeField] private Perception.Audio.EndingAudioDirector _endingAudio;
        private BadEndingCgSequence _badEndingCgInstance;
        private bool _badCgReturnVisible;
        private bool _badEndingMusicRequested;
        private Action<string, int> _badEndingNarrationBegan;
        private int _endingPlaybackVersion;
        private bool _endingNarrativeCompleted;
        private EndingBattle.Outcome _narratedOutcome;
        private CaptionState _cgCaption;
        private TMP_Text _chapterQuoteLeft, _chapterQuoteRight;
        private Material _chapterQuoteMaterial;
        private GoodResultLayout _goodResultLayout;
        private Coroutine _returnToTitleRoutine;
        private bool _returningToTitle, _titleWasInteractable;

        // 好结局结果页临时使用原菜单对象；离开该表现后恢复，避免影响死亡与其它结局。
        private sealed class ResultRect
        {
            private readonly RectTransform _rect;
            private readonly Vector2 _min, _max, _size, _position;
            public ResultRect(RectTransform rect)
            { _rect = rect; _min = rect.anchorMin; _max = rect.anchorMax; _size = rect.sizeDelta; _position = rect.anchoredPosition; }
            public void Restore()
            {
                if (_rect == null) return;
                _rect.anchorMin = _min; _rect.anchorMax = _max; _rect.sizeDelta = _size; _rect.anchoredPosition = _position;
            }
        }
        private sealed class GoodResultLayout
        {
            public ResultRect Header, Heading, Footer;
            public Graphic Backdrop, ButtonBackground;
            public TMP_Text HeadingLabel, ButtonLabel;
            public Color BackdropColor, ButtonBackgroundColor, HeadingColor, ButtonColor;
            public float FontSize, MinFont, MaxFont;
            public bool AutoSize;
        }

        // 只在好结局 CG 期间调整原字幕，结束/取消均原样恢复，不改共用字幕预制体。
        private sealed class CaptionState
        {
            public TMP_Text Label;
            public Transform Parent;
            public int SiblingIndex;
            public Vector2 AnchorMin, AnchorMax, Pivot, SizeDelta;
            public Vector3 AnchoredPosition, Scale;
            public Quaternion Rotation;
            public Color Color;
            public float FontSize, FontSizeMin, FontSizeMax;
            public bool AutoSize, WordWrapping, Reparented;
            public TextAlignmentOptions Alignment;
        }

        private void Awake()
        {
            _continue.onClick.AddListener(_battle.ContinueAfterDeath); _abandon.onClick.AddListener(_battle.ChooseAbandon);
            // 保留旧序列化引用供场景迁移，但不再提供暂停、HUD 或主动重试入口。
            _pause.gameObject.SetActive(false); _hud.gameObject.SetActive(false);
            _curtain.alpha = 1f; _curtain.blocksRaycasts = false;
            SetChapterTitleAlpha(0f);
            _resume.gameObject.SetActive(false); _retry.gameObject.SetActive(false);
            _title.onClick.AddListener(ReturnToTitle);
            _back.onClick.AddListener(() => ShowDeath(_continueCount, _retained));
            _confirm.onClick.AddListener(() => _battle.Abandon(_selected));
            for (int i = 0; i < Mathf.Min(Kinds.Length, _senseButtons.Length); i++)
            { int index = i; _senseButtons[i].onClick.AddListener(() => ShowConfirm(index)); Label(_senseButtons[i], SenseName(i)); }
            Label(_continue, _continueLabel); Label(_abandon, _abandonLabel); Label(_back, _backLabel);
            Label(_confirm, _confirmLabel); Label(_resume, _resumeLabel); Label(_retry, _retryLabel);
            Label(_title, _titleLabel); Label(_pause, _pauseLabel);
            _video.errorReceived += OnVideoError; _video.loopPointReached += OnVideoEnded;
            _video.playOnAwake = false; _video.isLooping = false;
            _videoImage.gameObject.SetActive(false); HideMenu();
        }
        private static void Label(Button button, string text)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
        }
        private string SenseName(int index) => index < _senseNames.Length ? _senseNames[index] : Kinds[index].ToString();
        public void ClearText() => _text.Clear();
        private void ReturnToTitle()
        {
            if (_returningToTitle) return;
            bool hasCg = (_goodEndingCgInstance != null && _goodEndingCgInstance.IsPresenting) ||
                (_badEndingCgInstance != null && _badEndingCgInstance.IsPresenting);
            if (!hasCg || !isActiveAndEnabled)
            {
                CancelEndingPresentation();
                _battle.ReturnToTitle();
                return;
            }
            _returningToTitle = true;
            if (_title != null) { _titleWasInteractable = _title.interactable; _title.interactable = false; }
            // 退出中的旧演出只能结束，不能重建结果页、重启字幕或抢回 CG 透明度。
            _introPlaybackVersion++; _endingPlaybackVersion++;
            ClearEndingTextSubscription(); ClearBadEndingNarrativeMusicSubscription();
            _returnToTitleRoutine = StartCoroutine(FadeCgAndReturnToTitle(_endingPlaybackVersion));
        }
        private IEnumerator FadeCgAndReturnToTitle(int playback)
        {
            if (_goodEndingCgInstance != null && _goodEndingCgInstance.IsPresenting)
                yield return _goodEndingCgInstance.FadeOutForReturn(.8f);
            else if (_badEndingCgInstance != null && _badEndingCgInstance.IsPresenting)
                yield return _badEndingCgInstance.FadeOutForReturn(.8f);
            if (!_returningToTitle || !CanContinueEnding(playback)) yield break;
            _returnToTitleRoutine = null;
            // 沿原取消/切场景路径释放音乐与图层，只延后最多 .8 个未缩放秒。
            CancelEndingPresentation();
            _battle.ReturnToTitle();
        }
        private void CancelPendingReturnToTitle()
        {
            bool wasReturning = _returningToTitle;
            _returningToTitle = false;
            if (_returnToTitleRoutine != null)
            { StopCoroutine(_returnToTitleRoutine); _returnToTitleRoutine = null; }
            if (wasReturning && _title != null) _title.interactable = _titleWasInteractable;
        }
        public void CancelEndingPresentation()
        {
            _introPlaybackVersion++;
            _storySfx?.StopOwner(this);
            ClearStoryDrumSubscription(); SetChapterTitleAlpha(0f);
            _endingPlaybackVersion++;
            _endingNarrativeCompleted = false;
            _text?.Clear();
            ClearEndingTextSubscription();
            CancelGoodEndingCg();
        }
        public void HideMenu() { _menu.SetActive(false); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }
        public void ShowStage(int index) { if (index < _stageMessages.Length) _text.Show(_stageMessages[index]); }
        public void ShowEmptyWalk() => _text.Show(NarrativeQuotation.Wrap(_emptyWalk));

        private void Menu(string heading, string description, params Button[] visible)
        {
            RestoreGoodResultLayout();
            _text.Clear(); _menu.SetActive(true); _heading.text = heading; _description.text = description;
            _heading.gameObject.SetActive(false); _description.gameObject.SetActive(false);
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
            Label(_abandon, retained == SenseKind.None ? "放弃精神力" : _abandonLabel);
            string question = _deathQuestions.Length > 0 ? _deathQuestions[Mathf.Min(count, _deathQuestions.Length - 1)] : "";
            string description = _deathDescription;
            if (_battle.Health.LastDamageSource == Health.DamageSource.Projectile && !string.IsNullOrWhiteSpace(_projectileDeathText))
                description = NarrativeQuotation.Wrap(_projectileDeathText) + "\n\n" + description;
            Menu(NarrativeQuotation.Wrap(question), description, _continue, _abandon);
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
            Label(_confirm, _confirmLabel);
            Menu(_confirmHeading.Replace("{感官}", SenseName(index)), _confirmDescription, _confirm, _back);
        }

        public void ShowSpiritConfirm()
        {
            _selected = SenseKind.None;
            Label(_confirm, "放弃精神力");
            Menu(_confirmHeading.Replace("{感官}", "精神力"), _confirmDescription, _confirm, _back);
        }

        public void ShowResult(EndingBattle.Outcome result)
        {
            if (_returningToTitle) return;
            if (result != EndingBattle.Outcome.True && _goodEndingCgInstance != null) CancelGoodEndingCg();
            bool hasGoodCg = result == EndingBattle.Outcome.True && _goodEndingCgInstance != null && _goodEndingCgInstance.IsPresenting;
            string title = result == EndingBattle.Outcome.True ? _trueTitle : result == EndingBattle.Outcome.None ? _noneTitle : _partialTitle;
            // 原文已在 CG 前完整播放时，结果页只保留标题与返回，避免再次重复结局旁白。
            string body = hasGoodCg || (_endingNarrativeCompleted && _narratedOutcome == result) ? string.Empty : QuoteParagraphs(EndingDescription(result));
            Menu(NarrativeQuotation.Wrap(title), body, _title);
            // 直接进入结果页时仍显示原文；正常演出结束后，旁白已播过，不再重复。
            foreach (TMP_Text label in new[] { _heading, _description })
                for (Transform current = label.transform; current != null && current != _menu.transform; current = current.parent)
                    current.gameObject.SetActive(true);
            _description.rectTransform.anchoredPosition = new Vector2(_description.rectTransform.anchoredPosition.x, -140f);
            _description.rectTransform.sizeDelta = new Vector2(_description.rectTransform.sizeDelta.x, 300f);
            _description.enableAutoSizing = true; _description.fontSizeMin = 22f; _description.fontSizeMax = 28f;
            _description.enableWordWrapping = true;
            _description.gameObject.SetActive(!string.IsNullOrWhiteSpace(body));
            if (hasGoodCg) ApplyGoodResultLayout();
        }

        private void ApplyGoodResultLayout()
        {
            var header = _heading.transform.parent as RectTransform;
            var footer = _title.transform.parent as RectTransform;
            if (header == null || footer == null) return;
            var backdrop = _menu.GetComponent<Graphic>();
            var buttonBackground = _title.GetComponent<Image>();
            var buttonLabel = _title.GetComponentInChildren<TMP_Text>(true);
            _goodResultLayout = new GoodResultLayout
            {
                Header = new ResultRect(header), Heading = new ResultRect(_heading.rectTransform), Footer = new ResultRect(footer),
                Backdrop = backdrop, BackdropColor = backdrop != null ? backdrop.color : Color.clear,
                ButtonBackground = buttonBackground, ButtonBackgroundColor = buttonBackground != null ? buttonBackground.color : Color.clear,
                HeadingLabel = _heading, HeadingColor = _heading.color, ButtonLabel = buttonLabel,
                ButtonColor = buttonLabel != null ? buttonLabel.color : Color.white,
                FontSize = _heading.fontSize, MinFont = _heading.fontSizeMin, MaxFont = _heading.fontSizeMax, AutoSize = _heading.enableAutoSizing
            };
            // 只透出原 CG，菜单仍接收射线；原返回按钮及其事件不重建。
            if (backdrop != null) backdrop.color = Color.clear;
            header.anchorMin = new Vector2(.1f, .89f); header.anchorMax = new Vector2(.9f, .98f);
            header.anchoredPosition = header.sizeDelta = Vector2.zero;
            var heading = _heading.rectTransform;
            heading.anchorMin = Vector2.zero; heading.anchorMax = Vector2.one; heading.anchoredPosition = heading.sizeDelta = Vector2.zero;
            _heading.color = new Color32(40, 84, 90, 255);
            _heading.enableAutoSizing = true; _heading.fontSize = _heading.fontSizeMax = 42f; _heading.fontSizeMin = 28f;
            footer.anchorMin = footer.anchorMax = new Vector2(.5f, .07f); footer.anchoredPosition = Vector2.zero;
            if (buttonBackground != null) buttonBackground.color = new Color(.94f, .97f, .92f, .92f);
            if (buttonLabel != null) buttonLabel.color = new Color32(40, 84, 90, 255);
        }
        private void RestoreGoodResultLayout()
        {
            var saved = _goodResultLayout; _goodResultLayout = null;
            if (saved == null) return;
            saved.Header.Restore(); saved.Heading.Restore(); saved.Footer.Restore();
            if (saved.Backdrop != null) saved.Backdrop.color = saved.BackdropColor;
            if (saved.ButtonBackground != null) saved.ButtonBackground.color = saved.ButtonBackgroundColor;
            if (saved.ButtonLabel != null) saved.ButtonLabel.color = saved.ButtonColor;
            if (saved.HeadingLabel != null)
            {
                saved.HeadingLabel.color = saved.HeadingColor; saved.HeadingLabel.fontSize = saved.FontSize;
                saved.HeadingLabel.fontSizeMin = saved.MinFont; saved.HeadingLabel.fontSizeMax = saved.MaxFont; saved.HeadingLabel.enableAutoSizing = saved.AutoSize;
            }
        }
        public IEnumerator Introduction()
        {
            if (!isActiveAndEnabled) yield break;
            int generation = ++_introPlaybackVersion;
            _curtain.alpha = 1f; _curtain.blocksRaycasts = false;
            ClearText();
            // 保持黑场一帧，让原 EndingAudioDirector 先启动星夜，再开始第一段与鼓声。
            yield return null;
            if (!isActiveAndEnabled || generation != _introPlaybackVersion) yield break;
            yield return SayIntroduction(NarrativeQuotation.Wrap(_introduction), _firstIntroDrumCue, generation);
            if (!isActiveAndEnabled || generation != _introPlaybackVersion) yield break;
            for (int i = 0; i < _introductionContinuation.Length; i++)
            {
                if (i == 0) yield return SayIntroduction(NarrativeQuotation.Wrap(_introductionContinuation[i]), _secondIntroDrumCue, generation);
                else yield return SayIntroduction(NarrativeQuotation.Wrap(_introductionContinuation[i]), null, generation);
                if (!isActiveAndEnabled || generation != _introPlaybackVersion) yield break;
            }
            yield return ShowChapterTitle(generation);
            if (!isActiveAndEnabled || generation != _introPlaybackVersion) yield break;
            yield return FadeIntroductionCurtain(generation);
            if (!isActiveAndEnabled || generation != _introPlaybackVersion) yield break;
            if (!string.IsNullOrWhiteSpace(_arrivalInstruction)) yield return SayIntroduction(_arrivalInstruction, null, generation);
        }
        private bool CanContinueIntroduction(int generation) => isActiveAndEnabled && generation == _introPlaybackVersion;
        private IEnumerator SayIntroduction(string text, string cueId, int generation)
        {
            if (!CanContinueIntroduction(generation) || _text == null || !_text.isActiveAndEnabled || string.IsNullOrWhiteSpace(text)) yield break;
            // 音效只跟随真实起句一次；字幕仍由原 Presenter 独立打字、停留和淡出。
            SubscribeStoryDrum(text, cueId);
            try
            {
                if (!_text.Show(text)) yield break;
                while (CanContinueIntroduction(generation) && _text.HasPendingMessages) yield return null;
            }
            finally { if (generation == _introPlaybackVersion) ClearStoryDrumSubscription(); }
        }
        private IEnumerator FadeIntroductionCurtain(int generation)
        {
            float start = _curtain.alpha, elapsed = 0f;
            while (CanContinueIntroduction(generation) && elapsed < 1f)
            {
                elapsed += Time.unscaledDeltaTime;
                _curtain.alpha = Mathf.Lerp(start, 0f, Mathf.SmoothStep(0f, 1f, elapsed));
                yield return null;
            }
            if (CanContinueIntroduction(generation)) _curtain.alpha = 0f;
        }
        private void SubscribeStoryDrum(string text, string cueId)
        {
            ClearStoryDrumSubscription();
            if (_text == null || string.IsNullOrWhiteSpace(cueId)) return;
            string expected = text.Replace("\r\n", "\n").Replace('\r', '\n');
            _storyMessageBegan = (message, priority) =>
            {
                if (message?.Replace("\r\n", "\n").Replace('\r', '\n') != expected) return;
                ClearStoryDrumSubscription();
                // 原声自然播放尾音，不等音效曲终、不改变 BGM、字幕参数或世界时间。
                _storySfx?.PlayOneShot(cueId, this, true, true);
            };
            _text.MessageBegan += _storyMessageBegan;
        }
        /// <summary>按实际丢失的感官选择诗句；None 仅由额外的精神力确认调用。</summary>
        public IEnumerator SenseLossNarration(SenseKind kind)
        {
            int passage = kind == SenseKind.Vision ? 1 : kind == SenseKind.Hearing ? 2 :
                kind == SenseKind.Smell ? 3 : kind == SenseKind.Touch ? 4 : kind == SenseKind.None ? 5 : 0;
            if (passage > 0) yield return DeathNarration(passage);
        }

        /// <summary>复用既有五段黑场诗句表现，序号由感官映射决定，不再由死亡次数调用。</summary>
        public IEnumerator DeathNarration(int deathCount)
        {
            if (_deathNarrations == null || _deathNarrations.Length == 0) yield break;
            HideMenu(); ClearText();
            yield return Fade(1f, .35f);
            yield return Say(NarrativeQuotation.Wrap(_deathNarrations[Mathf.Clamp(deathCount - 1, 0, _deathNarrations.Length - 1)]));
            yield return Fade(0f, .35f);
        }
        private IEnumerator Say(string text, bool playDrum = false)
        {
            if (_text == null || string.IsNullOrWhiteSpace(text)) yield break;
            if (playDrum) SubscribeStoryDrum(text, _storyDrumCue);
            try
            {
                if (!_text.Show(text)) yield break;
                while (_text.HasPendingMessages) yield return null;
            }
            finally { if (playDrum) ClearStoryDrumSubscription(); }
        }
        private void ClearStoryDrumSubscription()
        {
            if (_text != null && _storyMessageBegan != null) _text.MessageBegan -= _storyMessageBegan;
            _storyMessageBegan = null;
        }
        private IEnumerator ShowChapterTitle(int generation)
        {
            if (!CanContinueIntroduction(generation)) yield break;
            ClearText();
            if (_chapterTitle == null) { yield return SayIntroduction(NarrativeQuotation.Wrap("星野"), null, generation); yield break; }
            if (_chapterTitle is TMP_Text label)
            {
                label.text = NarrativeQuotation.Wrap("星野");
                label.maxVisibleCharacters = int.MaxValue;
            }
            else EnsureChapterTitleQuotes();
            _chapterTitle.gameObject.SetActive(true);
            SetChapterTitleAlpha(0f);
            try
            {
                yield return FadeChapterTitle(1f, _chapterTitleFadeSeconds, generation);
                float held = 0f;
                while (CanContinueIntroduction(generation) && held < _chapterTitleHoldSeconds) { held += Time.unscaledDeltaTime; yield return null; }
                if (CanContinueIntroduction(generation)) yield return FadeChapterTitle(0f, _chapterTitleFadeOutSeconds, generation);
            }
            finally { if (generation == _introPlaybackVersion) SetChapterTitleAlpha(0f); }
        }
        private void SetChapterTitleAlpha(float alpha)
        {
            // 图片与两侧符号共用原淡入淡出，不另起计时器；禁用时也统一清零。
            if (_chapterQuoteLeft != null) _chapterQuoteLeft.alpha = alpha;
            if (_chapterQuoteRight != null) _chapterQuoteRight.alpha = alpha;
            if (_chapterTitle == null) return;
            // TMP 的 color 比较使用近似相等；直接写 alpha 确保旧标题最后归零。
            if (_chapterTitle is TMP_Text label) { label.alpha = alpha; return; }
            Color color = _chapterTitle.color; color.a = alpha; _chapterTitle.color = color;
        }
        private void EnsureChapterTitleQuotes()
        {
            if (_chapterTitle == null || _chapterTitle is TMP_Text ||
                (_chapterQuoteLeft != null && _chapterQuoteRight != null)) return;
            TMP_FontAsset font = _heading != null && _heading.font != null ? _heading.font : TMP_Settings.defaultFontAsset;
            if (font == null) return;
            // 只为引号复制材质，不改原字库、标题 PNG 或其它字幕的描边。
            if (_chapterQuoteMaterial == null)
            {
                _chapterQuoteMaterial = new Material(font.material)
                { name = "Starfield Quote Gold", hideFlags = HideFlags.DontSave };
                _chapterQuoteMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
                _chapterQuoteMaterial.DisableKeyword("UNDERLAY_ON");
                _chapterQuoteMaterial.DisableKeyword("UNDERLAY_INNER");
            }
            if (_chapterQuoteLeft == null) _chapterQuoteLeft = CreateChapterTitleQuote("“", true, font);
            if (_chapterQuoteRight == null) _chapterQuoteRight = CreateChapterTitleQuote("”", false, font);
        }

        private TMP_Text CreateChapterTitleQuote(string symbol, bool left, TMP_FontAsset font)
        {
            var go = new GameObject(left ? "Chapter Quote Left" : "Chapter Quote Right", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = _chapterTitle.gameObject.layer; go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(_chapterTitle.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(left ? 0f : 1f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(left ? -44f : 44f, 0f);
            rect.sizeDelta = new Vector2(144f, 180f);
            var quote = go.GetComponent<TextMeshProUGUI>();
            quote.font = font; quote.fontSharedMaterial = _chapterQuoteMaterial;
            quote.text = symbol; quote.fontSize = 120f; quote.enableAutoSizing = false;
            quote.enableWordWrapping = false; quote.alignment = TextAlignmentOptions.Center;
            // 使用原艺术字主色；只补外围符号，保持原 700×354 图片和星轨构图。
            quote.color = new Color32(224, 213, 170, 0);
            quote.maxVisibleCharacters = int.MaxValue; quote.raycastTarget = false;
            return quote;
        }

        private void DestroyChapterTitleQuotes()
        {
            foreach (TMP_Text quote in new[] { _chapterQuoteLeft, _chapterQuoteRight })
                if (quote != null)
                {
                    if (Application.isPlaying) Destroy(quote.gameObject); else DestroyImmediate(quote.gameObject);
                }
            _chapterQuoteLeft = _chapterQuoteRight = null;
            if (_chapterQuoteMaterial != null)
            {
                if (Application.isPlaying) Destroy(_chapterQuoteMaterial); else DestroyImmediate(_chapterQuoteMaterial);
                _chapterQuoteMaterial = null;
            }
        }

        private IEnumerator FadeChapterTitle(float target, float seconds, int generation)
        {
            if (!CanContinueIntroduction(generation)) yield break;
            float start = _chapterTitle.color.a, elapsed = 0f;
            seconds = Mathf.Max(.01f, seconds);
            while (CanContinueIntroduction(generation) && elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                SetChapterTitleAlpha(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / seconds)));
                yield return null;
            }
            if (CanContinueIntroduction(generation)) SetChapterTitleAlpha(target);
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
            CancelGoodEndingCg();
            _endingNarrativeCompleted = false;
            int playback = ++_endingPlaybackVersion;
            bool keepGoodResult = false;
            try
            {
                HideMenu(); ClearText(); yield return Fade(1f, 1.2f);
                if (!CanContinueEnding(playback)) yield break;
                // 字幕队列自然结束（含打字、停留、淡出）后，才创建或启动任何 CG。
                // 字幕不可用时留给结果页显示原文，不静默跳过文字直接播放媒体。
                if (_text == null || !_text.isActiveAndEnabled) yield break;
                yield return PlayEndingNarrative(outcome, retained, playback);
                if (!CanContinueEnding(playback) || !_endingNarrativeCompleted) yield break;
                if (outcome == EndingBattle.Outcome.True && CreateGoodEndingCg())
                {
                    yield return _goodEndingCgInstance.BeginSequence();
                    if (!CanContinueCg(playback)) yield break;
                    foreach (var moment in _birth)
                        if ((retained & moment.Sense) != 0)
                        {
                            yield return _goodEndingCgInstance.RevealSense(moment.Sense);
                            if (!CanContinueCg(playback)) yield break;
                        }
                    yield return _goodEndingCgInstance.EndSequence(true);
                    keepGoodResult = CanContinueCg(playback);
                }
                else if (outcome == EndingBattle.Outcome.Partial && CreateBadEndingCg())
                {
                    // 完整黑场原文结束后才播放昼夜/山体/雨丝；不在CG中重复字幕。
                    Menu(string.Empty, string.Empty, _title);
                    ApplyGoodResultLayout();
                    _badCgReturnVisible = true;
                    // 正文已起播时继续同一曲；自然曲终不误作配置缺失，也不重新播放。
                    bool hasMusic = _badEndingMusicRequested;
                    if (!hasMusic)
                        hasMusic = _badEndingMusicRequested = _endingAudio != null && _endingAudio.BeginBadEndingCgMusic(this);
                    if (hasMusic)
                    {
                        float cgStart = _endingAudio != null ? _endingAudio.BadEndingCgElapsed(this) : 0f;
                        yield return _badEndingCgInstance.PlayLoop(
                            () => CanContinueEnding(playback) && _endingAudio != null && _endingAudio.IsBadEndingCgMusicPlaying(this),
                            () => _endingAudio != null ? Mathf.Max(0f, _endingAudio.BadEndingCgElapsed(this) - cgStart) : 0f);
                    }
                    else yield return _badEndingCgInstance.PlaySequence();
                }
                else if (outcome == EndingBattle.Outcome.None)
                {
                    if (_noSelfCg != null) yield return PlayClip(_noSelfCg, false);
                }
                else foreach (var moment in _birth)
                    if ((retained & moment.Sense) != 0)
                    {
                        if (moment.Clip != null) yield return PlayClip(moment.Clip, (retained & SenseKind.Hearing) != 0);
                        if (!CanContinueEnding(playback)) yield break;
                    }
            }
            finally
            {
                if (playback == _endingPlaybackVersion && !keepGoodResult) CancelGoodEndingCg();
            }
        }
        private string EndingDescription(EndingBattle.Outcome outcome) =>
            outcome == EndingBattle.Outcome.True ? _trueDescription :
            outcome == EndingBattle.Outcome.None ? _noneDescription : _partialDescription;

        private static string QuoteParagraphs(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            // 结果页回退与逐段演出一致，每一段完整包引号，同时保留原空行。
            string[] paragraphs = text.Replace("\r\n", "\n").Replace('\r', '\n').Split(new[] { "\n\n" }, StringSplitOptions.None);
            for (int i = 0; i < paragraphs.Length; i++) paragraphs[i] = NarrativeQuotation.Wrap(paragraphs[i]);
            return string.Join("\n\n", paragraphs);
        }

        private IEnumerator PlayEndingNarrative(EndingBattle.Outcome outcome, SenseKind retained, int playback)
        {
            bool interrupted = false;
            Action<int, bool> ended = (id, natural) => { if (!natural) interrupted = true; };
            ClearEndingTextSubscription();
            _endingMessageEnded = ended;
            _text.MessageEnded += ended;
            bool firstBadEndingText = outcome == EndingBattle.Outcome.Partial;
            try
            {
                if (outcome != EndingBattle.Outcome.None)
                    foreach (var moment in _birth)
                        if ((retained & moment.Sense) != 0)
                        {
                            string quoted = NarrativeQuotation.Wrap(moment.Text);
                            if (firstBadEndingText && !string.IsNullOrWhiteSpace(quoted))
                            {
                                firstBadEndingText = false;
                                ArmBadEndingNarrativeMusic(quoted, playback);
                            }
                            try { yield return Say(quoted); }
                            finally { if (playback == _endingPlaybackVersion) ClearBadEndingNarrativeMusicSubscription(); }
                            if (interrupted || !CanContinueEndingNarrative(playback)) yield break;
                        }
                string description = EndingDescription(outcome);
                if (!string.IsNullOrWhiteSpace(description))
                    foreach (string paragraph in description.Replace("\r\n", "\n").Replace('\r', '\n')
                        .Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string quoted = NarrativeQuotation.Wrap(paragraph);
                        if (firstBadEndingText && !string.IsNullOrWhiteSpace(quoted))
                        {
                            firstBadEndingText = false;
                            ArmBadEndingNarrativeMusic(quoted, playback);
                        }
                        try { yield return Say(quoted); }
                        finally { if (playback == _endingPlaybackVersion) ClearBadEndingNarrativeMusicSubscription(); }
                        if (interrupted || !CanContinueEndingNarrative(playback)) yield break;
                    }
                _narratedOutcome = outcome;
                _endingNarrativeCompleted = true;
            }
            finally { if (_endingMessageEnded == ended) ClearEndingTextSubscription(); }
        }
        private void ArmBadEndingNarrativeMusic(string text, int playback)
        {
            ClearBadEndingNarrativeMusicSubscription();
            if (_text == null || _badEndingMusicRequested) return;
            string expected = text.Replace("\r\n", "\n").Replace('\r', '\n');
            _badEndingNarrationBegan = (message, priority) =>
            {
                if (!CanContinueEnding(playback) || message?.Replace("\r\n", "\n").Replace('\r', '\n') != expected) return;
                ClearBadEndingNarrativeMusicSubscription();
                // 整个坏结局文字演出的首条实际消息起播，包含保留感官的出生片段；选择/无害行走不提前。
                _badEndingMusicRequested = _endingAudio != null && _endingAudio.BeginBadEndingCgMusic(this);
            };
            _text.MessageBegan += _badEndingNarrationBegan;
        }
        private void ClearBadEndingNarrativeMusicSubscription()
        {
            if (_text != null && _badEndingNarrationBegan != null) _text.MessageBegan -= _badEndingNarrationBegan;
            _badEndingNarrationBegan = null;
        }
        private bool CanContinueEndingNarrative(int playback) =>
            CanContinueEnding(playback) && _text != null && _text.isActiveAndEnabled;
        private void ClearEndingTextSubscription()
        {
            if (_text != null && _endingMessageEnded != null) _text.MessageEnded -= _endingMessageEnded;
            _endingMessageEnded = null;
        }
        private bool CanContinueEnding(int playback) => isActiveAndEnabled && playback == _endingPlaybackVersion;
        private bool CanContinueCg(int playback) => CanContinueEnding(playback) && _goodEndingCgInstance != null && _goodEndingCgInstance.IsPresenting;

        private bool CreateBadEndingCg()
        {
            if (_badEndingCgPrefab == null || !_badEndingCgPrefab.IsReady) return false;
            Transform parent = _curtain != null ? _curtain.transform.parent : null;
            if (!(parent is RectTransform))
            {
                var canvas = GetComponentInParent<Canvas>();
                parent = canvas != null ? canvas.transform : null;
            }
            if (parent == null) return false;
            _badEndingCgInstance = Instantiate(_badEndingCgPrefab, parent, false);
            _badEndingCgInstance.name = "BadEndingCG 夜海昼夜画面";
            var rect = (RectTransform)_badEndingCgInstance.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
            _badEndingCgInstance.gameObject.SetActive(true); _badEndingCgInstance.EnsureInitialized();
            int insertion = parent.childCount - 1;
            Transform narration = DirectChild(parent, _text != null ? _text.transform : null);
            Transform menu = DirectChild(parent, _menu != null ? _menu.transform : null);
            if (narration != null) insertion = Mathf.Min(insertion, narration.GetSiblingIndex());
            if (menu != null) insertion = Mathf.Min(insertion, menu.GetSiblingIndex());
            _badEndingCgInstance.transform.SetSiblingIndex(insertion);
            return true;
        }

        private bool CreateGoodEndingCg()
        {
            if (_goodEndingCgPrefab == null) return false;
            Transform parent = _curtain != null ? _curtain.transform.parent : null;
            if (!(parent is RectTransform))
            {
                var canvas = GetComponentInParent<Canvas>();
                parent = canvas != null ? canvas.transform : null;
            }
            if (parent == null) return false;
            _goodEndingCgInstance = Instantiate(_goodEndingCgPrefab, parent, false);
            _goodEndingCgInstance.name = "GoodEndingCG 好结局分层画面";
            // 预制体资产以有效固定尺寸保存；加入实际 Canvas 后再展开为全屏，供子层等比适配。
            var cgRect = (RectTransform)_goodEndingCgInstance.transform;
            cgRect.anchorMin = Vector2.zero; cgRect.anchorMax = Vector2.one;
            cgRect.offsetMin = Vector2.zero; cgRect.offsetMax = Vector2.zero;
            cgRect.localScale = Vector3.one;
            _goodEndingCgInstance.gameObject.SetActive(true);
            _goodEndingCgInstance.EnsureInitialized();
            // 放在黑幕/旧视频之后、原旁白和菜单之前，保证黑底承接及功能按钮可见。
            int insertion = parent.childCount - 1;
            Transform narration = DirectChild(parent, _text != null ? _text.transform : null);
            Transform menu = DirectChild(parent, _menu != null ? _menu.transform : null);
            if (narration != null) insertion = Mathf.Min(insertion, narration.GetSiblingIndex());
            if (menu != null) insertion = Mathf.Min(insertion, menu.GetSiblingIndex());
            _goodEndingCgInstance.transform.SetSiblingIndex(insertion);
            return true;
        }
        private static Transform DirectChild(Transform parent, Transform child)
        {
            if (child == null || child == parent) return null;
            while (child.parent != null && child.parent != parent) child = child.parent;
            return child.parent == parent ? child : null;
        }
        private void ApplyCgCaption(Transform canvasParent)
        {
            if (_text == null) return;
            TMP_Text label = _text.GetComponent<TMP_Text>();
            if (label == null) label = _text.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            RectTransform rect = label.rectTransform;
            _cgCaption = new CaptionState
            {
                Label = label, Parent = rect.parent, SiblingIndex = rect.GetSiblingIndex(),
                AnchorMin = rect.anchorMin, AnchorMax = rect.anchorMax, Pivot = rect.pivot,
                SizeDelta = rect.sizeDelta, AnchoredPosition = rect.anchoredPosition3D,
                Scale = rect.localScale, Rotation = rect.localRotation, Color = label.color,
                FontSize = label.fontSize, FontSizeMin = label.fontSizeMin, FontSizeMax = label.fontSizeMax,
                AutoSize = label.enableAutoSizing, WordWrapping = label.enableWordWrapping, Alignment = label.alignment,
                Reparented = rect.parent != canvasParent
            };
            if (_cgCaption.Reparented)
            {
                rect.SetParent(canvasParent, false);
                rect.SetSiblingIndex(_goodEndingCgInstance.transform.GetSiblingIndex() + 1);
            }
            rect.anchorMin = new Vector2(.08f, .03f); rect.anchorMax = new Vector2(.92f, .14f);
            rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition3D = Vector3.zero; rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
            label.color = new Color32(40, 84, 90, 255);
            label.fontSize = 30f; label.fontSizeMin = 24f; label.fontSizeMax = 30f;
            label.enableAutoSizing = true; label.enableWordWrapping = true; label.alignment = TextAlignmentOptions.Center;
        }
        private void RestoreCgCaption()
        {
            var saved = _cgCaption; _cgCaption = null;
            if (saved == null || saved.Label == null) return;
            TMP_Text label = saved.Label; RectTransform rect = label.rectTransform;
            if (saved.Reparented && saved.Parent != null)
            {
                rect.SetParent(saved.Parent, false);
                rect.SetSiblingIndex(saved.SiblingIndex);
            }
            rect.anchorMin = saved.AnchorMin; rect.anchorMax = saved.AnchorMax; rect.pivot = saved.Pivot;
            rect.sizeDelta = saved.SizeDelta; rect.anchoredPosition3D = saved.AnchoredPosition;
            rect.localScale = saved.Scale; rect.localRotation = saved.Rotation;
            label.color = saved.Color; label.fontSize = saved.FontSize;
            label.fontSizeMin = saved.FontSizeMin; label.fontSizeMax = saved.FontSizeMax;
            label.enableAutoSizing = saved.AutoSize; label.enableWordWrapping = saved.WordWrapping; label.alignment = saved.Alignment;
        }
        private void CancelGoodEndingCg()
        {
            CancelPendingReturnToTitle();
            ClearBadEndingNarrativeMusicSubscription();
            _badEndingMusicRequested = false;
            if (_endingAudio != null) _endingAudio.StopBadEndingCgMusic(this);
            if (_badCgReturnVisible) { _badCgReturnVisible = false; HideMenu(); }
            RestoreGoodResultLayout();
            // 取消期间清掉尚未播完的 CG 旁白，避免恢复金色样式后闪回旧位置。
            if (_cgCaption != null && _text != null) _text.Clear();
            RestoreCgCaption();
            if (_badEndingCgInstance != null)
            {
                _badEndingCgInstance.Cancel();
                Destroy(_badEndingCgInstance.gameObject);
                _badEndingCgInstance = null;
            }
            if (_goodEndingCgInstance == null) return;
            _goodEndingCgInstance.Cancel();
            Destroy(_goodEndingCgInstance.gameObject);
            _goodEndingCgInstance = null;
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
            _videoAudio.volume = AudioPreferences.EffectsVolume(1f);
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
        private void OnDisable()
        {
            _introPlaybackVersion++;
            CancelEndingPresentation();
            ClearStoryDrumSubscription();
            _storySfx?.StopOwner(this);
            SetChapterTitleAlpha(0f);
        }
        private void OnDestroy()
        {
            _introPlaybackVersion++;
            DestroyChapterTitleQuotes();
            _endingPlaybackVersion++;
            ClearEndingTextSubscription();
            CancelGoodEndingCg();
            ClearStoryDrumSubscription();
            _storySfx?.StopOwner(this);
            if (_video != null) { _video.errorReceived -= OnVideoError; _video.loopPointReached -= OnVideoEnded; _video.Stop(); }
            if (_videoTexture != null) { _videoTexture.Release(); Destroy(_videoTexture); }
        }
    }
}
