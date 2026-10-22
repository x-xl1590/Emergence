#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Audio;
using Perception.Ending;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>空 Play 场景中的衔接时序检查；不打开、保存或运行正式关卡。</summary>
    public static class StarNightArrivalSequenceChecks
    {
        private const string PoemOne = "POEM_ONE\r\nLIGHT_FALLS";
        private const string PoemOneNormalized = "POEM_ONE\nLIGHT_FALLS";
        private const string PoemTwo = "POEM_TWO_FORBIDDEN";
        private const string Instruction = "ORIGINAL_GAMEPLAY_INSTRUCTION";
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly List<string> Results = new List<string>();
        private static readonly List<Message> Messages = new List<Message>();
        private static readonly List<double> Starts = new List<double>();
        private static readonly Stack<IEnumerator> Routines = new Stack<IEnumerator>();
        private static string _output;
        private static double _started, _normalStarted, _queueStarted;
        private static int _stage, _lastFrame = -1, _normalStarts;
        private static float _oldTime;
        private static bool _oldPause;
        private static GameObject _root;
        private static SfxLibrary _sfxLibrary;
        private static MusicLibrary _musicLibrary;
        private static AudioClip _clip;
        private static EndingView _view;
        private static ScreenTextPresenter _presenter;
        private static CanvasGroup _curtain;
        private static TMP_Text _title;
        private static MusicManager _music;
        private static SfxManager _sfx;
        private static EndingAudioDirector _director;
        private static Image _imageTitle;
        private static Sprite _imageSprite;
        private static int _imageStartBaseline, _imageMessageBaseline;
        private static bool _imageMiddle, _imageFull, _imageFalling, _imageFinished, _imageBlack = true;
        private static float _imagePreviousAlpha;
        private static bool _titleStarted, _titleMiddle, _titleFull, _titleFalling, _titleFinished, _titleWasWhole;
        private static float _lastTitleAlpha;
        private static bool _blackThroughout = true;
        private static object _oldLoaded, _oldMusic, _oldEffects;
        private static FieldInfo _loadedField, _musicField, _effectsField;

        [Serializable] private sealed class Message
        {
            public string text, cueAtBegin;
            public int frame;
            public double time;
            public float curtain;
        }
        [Serializable] private sealed class Report
        {
            public bool passed, formalSceneLoaded, saveApiUsed, blackThroughoutPoemsAndTitle;
            public bool titleMiddle, titleFull, titleFalling, titleWholeWord;
            public int introductionDrumStarts;
            public int imageIntroductionDrumStarts;
            public bool imageTitleMiddle, imageTitleFull, imageTitleFalling, imageBlackThroughout;
            public float normalFinalAlpha, imageFinalAlpha;
            public int normalMaxVisibleCharacters;
            public string normalFinalTitle;
            public string error;
            public string[] checks;
            public Message[] messages;
            public double[] voiceStarts;
        }
        private static readonly Report Evidence = new Report();

        // -executeMethod Perception.EditorTests.StarNightArrivalSequenceChecks.RunBatch
        // -starNightArrivalChecksIsolated -starNightArrivalChecksOutput <报告目录>
        public static void RunBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!Application.isBatchMode || !args.Contains("-starNightArrivalChecksIsolated"))
                throw new InvalidOperationException("星野时序检查只允许显式隔离 batch 工程执行。");
            int index = Array.IndexOf(args, "-starNightArrivalChecksOutput");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("缺少报告目录。");
            _output = Path.GetFullPath(args[index + 1]); Directory.CreateDirectory(_output);
            Results.Clear(); Messages.Clear(); Starts.Clear(); Routines.Clear();
            _stage = 0; _lastFrame = -1; _started = EditorApplication.timeSinceStartup;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick; EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 65) throw new TimeoutException("星野时序隔离检查超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying || Time.frameCount == _lastFrame) return;
                _lastFrame = Time.frameCount;
                switch (_stage)
                {
                    case 0:
                        Check(string.IsNullOrEmpty(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path), "只在未保存的空 Play 场景验证");
                        CreateFixture();
                        Check(_curtain.alpha == 1f && _title.alpha == 0f, "Awake 已完全黑场，独立章节标题初始透明");
                        Check(Time.timeScale == 0f && AudioListener.pause, "真实外部冻结世界与 Listener 作为演出夹具");
                        _normalStarted = Time.realtimeSinceStartupAsDouble;
                        Routines.Push(_view.Introduction());
                        Pump(); CaptureStarts();
                        Check(Messages.Count == 0 && Starts.Count == 0, "开场先保持黑场一帧，不提前起诗或敲鼓");
                        _stage = 1;
                        break;
                    case 1:
                        Pump(); CaptureStarts(); ObserveTitle();
                        if (Routines.Count != 0) return;
                        ValidateNormal();
                        _presenter.Clear(); _presenter.ConfigureTiming(200, .65f, .03f, .2f);
                        Check(_presenter.Show("QUEUE_HEAD"), "排队边界：现有字幕先开始");
                        _queueStarted = Time.realtimeSinceStartupAsDouble;
                        Routines.Push(Say("QUEUED_POEM", true)); Pump(); CaptureStarts();
                        Check(_storySubscription != null && Starts.Count == _normalStarts, "诗仅入队时已订阅实际起句，尚未敲鼓");
                        _stage = 2;
                        break;
                    case 2:
                        Pump(); CaptureStarts();
                        if (Routines.Count != 0) return;
                        Check(Starts.Count == _normalStarts + 1, "排队诗实际开始后只增加一次鼓声");
                        var queued = Messages.Last(m => m.text == "QUEUED_POEM");
                        Check(queued.time - _queueStarted > .6 && Math.Abs(Starts.Last() - queued.time) < .05,
                            "鼓在句间等待后的真实起句时刻播放，不在入队时提前播放");
                        Check(_storySubscription == null, "排队诗正常结束也退订鼓声事件");
                        _presenter.Clear(); _presenter.ConfigureTiming(200, 20f, .03f, 0);
                        _presenter.Show("LONG_QUEUE_HEAD");
                        Routines.Push(Say("DISABLED_PENDING_POEM", true)); Pump(); CaptureStarts();
                        Check(_storySubscription != null, "禁用边界：诗仍在等待实际起句");
                        int beforeDisable = Starts.Count;
                        _view.enabled = false;
                        Check(_storySubscription == null && OwnerVoiceCount(_view) == 0, "禁用界面立即退订等待鼓声并清理其 owner 声部");
                        _presenter.Clear(); _presenter.Show("DISABLED_PENDING_POEM"); CaptureStarts();
                        Check(Starts.Count == beforeDisable, "禁用后字幕同文开始不会遗留敲鼓回调");
                        DisposeRoutines(); _presenter.Clear(); _view.enabled = true;
                        _presenter.ConfigureTiming(200, 20f, .03f, 0);
                        Check(_sfx.PlayOneShot("STAR_DRUM_HIT", _root, true, true), "独立 owner 音效作为清理保护夹具");
                        Routines.Push(Say("ACTIVE_DISABLE_POEM", true)); Pump(); CaptureStarts();
                        Check(OwnerVoiceCount(_view) == 1 && OwnerVoiceCount(_root) == 1,
                            "真实短音池同时含界面鼓声与另一个 owner 声部");
                        _title.alpha = .5f; _view.enabled = false;
                        Check(OwnerVoiceCount(_view) == 0 && OwnerVoiceCount(_root) == 1 && _title.alpha == 0f,
                            "禁用只停止界面自身鼓声，并隐藏标题，不停止其他 owner");
                        DisposeRoutines();
                        Check(Time.timeScale == 0f && AudioListener.pause, "字幕、标题与鼓声全程不改写外部暂停状态");
                        PrepareImageIntroduction();
                        _stage = 3;
                        break;
                    case 3:
                        Pump(); CaptureStarts(); ObserveImageTitle();
                        if (Routines.Count != 0) return;
                        ValidateImageIntroduction();
                        Finish(null); return;
                }
            }
            catch (Exception error) { Finish(error); }
        }

        private static void ValidateNormal()
        {
            _normalStarts = Starts.Count;
            Check(Messages.Count == 3 && Messages[0].text == PoemOne && Messages[1].text == PoemTwo && Messages[2].text == Instruction,
                "真实字幕事件严格按两段诗、原玩法提示排序，章节标题未进入打字机");
            Check(_normalStarts == 2, "整段衔接只启动两次真实鼓声");
            for (int i = 0; i < 2; i++)
                Check(Math.Abs(Starts[i] - Messages[i].time) < .05 && Messages[i].curtain == 1f,
                    "第 " + (i + 1) + " 段鼓声与实际起句同步，并处于纯黑幕");
            Check(Messages[0].cueAtBegin == "BGM06", "原 Intro 音频导演先开始星夜 BGM，再开始第一诗");
            Check(_music.CurrentCueId == "BGM06" && _music.GetComponents<AudioSource>().Any(s => s.ignoreListenerPause && s.loop),
                "TimeScale 与 Listener 暂停期间原星夜配乐仍以忽略暂停的循环声部保持");
            Check(_blackThroughout && _titleStarted && _titleMiddle && _titleFull && _titleFalling && _titleFinished,
                "两诗与标题期间始终黑幕，标题真实 alpha 经透明、中间值、全显与淡出");
            Evidence.normalFinalAlpha = _title.alpha;
            Evidence.normalFinalTitle = _title.text;
            Evidence.normalMaxVisibleCharacters = _title.maxVisibleCharacters;
            Check(_titleWasWhole && _title.text == "星野" && _title.alpha == 0f,
                "星野整词淡入淡出，不逐字显现，最后完全透明；实际 alpha=" + _title.alpha.ToString("R") +
                "，maxVisible=" + _title.maxVisibleCharacters + "，title=" + _title.text);
            Check(Messages[2].curtain == 0f && _curtain.alpha == 0f,
                "黑幕淡开完成后才开始原玩法提示，提示不敲鼓");
            Check(_storySubscription == null && !_presenter.HasPendingMessages,
                "正常结束没有残留鼓声订阅或字幕队列");
            Check(Time.realtimeSinceStartupAsDouble - _normalStarted >= 4.6,
                "真实默认标题淡入、持有、淡出与一秒揭幕按非缩放时间完成");
            Evidence.introductionDrumStarts = _normalStarts;
        }

        private static void ObserveTitle()
        {
            if (_title.text == "星野")
            {
                _titleStarted = true;
                _titleWasWhole &= _title.maxVisibleCharacters == int.MaxValue;
                float alpha = _title.alpha;
                if (alpha > .02f && alpha < .98f) _titleMiddle = true;
                if (alpha >= .999f) _titleFull = true;
                if (_titleFull && alpha + .001f < _lastTitleAlpha) _titleFalling = true;
                if (_titleFalling && alpha <= .0001f) _titleFinished = true;
                _lastTitleAlpha = alpha;
            }
            if (!_titleFinished && _curtain.alpha < .9999f) _blackThroughout = false;
        }

        private static void PrepareImageIntroduction()
        {
            _presenter.Clear(); _sfx.StopAll(); _view.enabled = true;
            // 只验证通用 Graphic/Image 淡入路径；正式艺术字 PNG 由独立场景/图片验收。
            var go = new GameObject("Whole Chapter Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(_title.transform.parent, false);
            _imageTitle = go.GetComponent<Image>();
            _imageSprite = Sprite.Create(Texture2D.whiteTexture,
                new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), Vector2.one * .5f);
            _imageTitle.sprite = _imageSprite;
            _imageTitle.color = new Color(.92f, .8f, .38f, 0f);
            _imageTitle.preserveAspect = true;
            Set(_view, "_chapterTitle", _imageTitle);
            Set(_view, "_chapterTitleFadeSeconds", .2f);
            Set(_view, "_chapterTitleHoldSeconds", .12f);
            Set(_view, "_chapterTitleFadeOutSeconds", .15f);
            Set(_view, "_introduction", "IMAGE_POEM_ONE");
            Set(_view, "_introductionContinuation", new[] { "IMAGE_POEM_TWO" });
            Set(_view, "_arrivalInstruction", "IMAGE_ORIGINAL_INSTRUCTION");
            _presenter.ConfigureTiming(100, .08f, .03f, .03f);
            _imageStartBaseline = Starts.Count; _imageMessageBaseline = Messages.Count;
            _imageMiddle = _imageFull = _imageFalling = _imageFinished = false;
            _imageBlack = true; _imagePreviousAlpha = 0;
            Check(_imageTitle.sprite != null && _imageTitle.color.a == 0f && _imageTitle.GetComponent<TMP_Text>() == null,
                "图片标题夹具使用真实有 Sprite 的 Image，整图初始透明，无 TMP 逐字组件");
            Routines.Push(_view.Introduction()); Pump(); CaptureStarts();
            Check(_curtain.alpha == 1f && Starts.Count == _imageStartBaseline && Messages.Count == _imageMessageBaseline,
                "Image 标题的完整 Introduction 同样先黑场一帧，不提前起诗或敲鼓");
        }

        private static void ObserveImageTitle()
        {
            float alpha = _imageTitle.color.a;
            if (alpha > .02f && alpha < .98f) _imageMiddle = true;
            if (alpha >= .999f) _imageFull = true;
            if (_imageFull && alpha + .001f < _imagePreviousAlpha) _imageFalling = true;
            if (_imageFalling && alpha <= .0001f) _imageFinished = true;
            _imagePreviousAlpha = alpha;
            if (!_imageFinished && _curtain.alpha < .9999f) _imageBlack = false;
        }

        private static void ValidateImageIntroduction()
        {
            int drumCount = Starts.Count - _imageStartBaseline;
            var messages = Messages.Skip(_imageMessageBaseline).ToArray();
            Check(messages.Length == 3 && messages[0].text == "IMAGE_POEM_ONE" &&
                messages[1].text == "IMAGE_POEM_TWO" && messages[2].text == "IMAGE_ORIGINAL_INSTRUCTION",
                "Image 分支仍严格两诗、原提示顺序，艺术字图片不进入字幕队列");
            Check(drumCount == 2, "Image 标题完整衔接仍仅有两次鼓声，不因整图淡入增加鼓声");
            for (int i = 0; i < 2; i++)
                Check(Math.Abs(Starts[_imageStartBaseline + i] - messages[i].time) < .05 && messages[i].curtain == 1f,
                    "Image 分支第 " + (i + 1) + " 诗真实起句同步敲鼓，背景保持黑场");
            Evidence.imageFinalAlpha = _imageTitle.color.a;
            Check(_imageBlack && _imageMiddle && _imageFull && _imageFalling && _imageFinished && _imageTitle.color.a == 0f,
                "有 Sprite 的 Image 整图真实经透明、中间值、全显和淡出，期间始终黑场");
            Color color = _imageTitle.color;
            Check(_imageTitle.sprite == _imageSprite && Mathf.Abs(color.r - .92f) < .001f &&
                Mathf.Abs(color.g - .8f) < .001f && Mathf.Abs(color.b - .38f) < .001f,
                "Image 淡入淡出只修改 alpha，保留同一 Sprite 与原金色色值");
            Check(messages[2].curtain == 0f && _curtain.alpha == 0f && _storySubscription == null && !_presenter.HasPendingMessages,
                "Image 分支黑幕淡开后才播原提示，最后无字幕/鼓声订阅残留");
            Check(Time.timeScale == 0f && AudioListener.pause,
                "Image 标题演出继续使用非缩放时间，不改变外部冻结状态");
            Evidence.imageIntroductionDrumStarts = drumCount;
            Evidence.imageTitleMiddle = _imageMiddle; Evidence.imageTitleFull = _imageFull;
            Evidence.imageTitleFalling = _imageFalling; Evidence.imageBlackThroughout = _imageBlack;
        }

        private static void CreateFixture()
        {
            _oldTime = Time.timeScale; _oldPause = AudioListener.pause;
            _loadedField = typeof(AudioPreferences).GetField("_loaded", BindingFlags.Static | BindingFlags.NonPublic);
            _musicField = typeof(AudioPreferences).GetField("_music", BindingFlags.Static | BindingFlags.NonPublic);
            _effectsField = typeof(AudioPreferences).GetField("_effects", BindingFlags.Static | BindingFlags.NonPublic);
            _oldLoaded = _loadedField.GetValue(null); _oldMusic = _musicField.GetValue(null); _oldEffects = _effectsField.GetValue(null);
            _loadedField.SetValue(null, true); _musicField.SetValue(null, 1f); _effectsField.SetValue(null, 1f);
            Time.timeScale = 0f; AudioListener.pause = true;
            _titleStarted = _titleMiddle = _titleFull = _titleFalling = _titleFinished = false;
            _titleWasWhole = _blackThroughout = true; _lastTitleAlpha = 0;
            _root = new GameObject("Isolated Star Night Arrival"); _root.SetActive(false);
            Child(_root, "Listener").AddComponent<AudioListener>();
            // 合成短素材只验证实际管理器请求与声部时点，不冒充用户正式音频试听。
            _clip = AudioClip.Create("Isolated timing tone", 24000, 1, 24000, false);
            var samples = new float[24000];
            for (int i = 0; i < samples.Length; i++) samples[i] = Mathf.Sin(i * 440 * Mathf.PI * 2 / 24000) * .001f;
            _clip.SetData(samples, 0);
            _sfxLibrary = ScriptableObject.CreateInstance<SfxLibrary>();
            Set(_sfxLibrary, "_cues", new List<AudioCue> { new AudioCue("STAR_DRUM_HIT", _clip) });
            _musicLibrary = ScriptableObject.CreateInstance<MusicLibrary>();
            Set(_musicLibrary, "_cues", new List<AudioCue> { new AudioCue("BGM06", _clip, true) });
            _sfx = Child(_root, "Sfx").AddComponent<SfxManager>(); Set(_sfx, "_library", _sfxLibrary);
            var musicObject = Child(_root, "Music");
            var primary = musicObject.AddComponent<AudioSource>(); var secondary = musicObject.AddComponent<AudioSource>();
            _music = musicObject.AddComponent<MusicManager>();
            Set(_music, "_library", _musicLibrary); Set(_music, "_primarySource", primary); Set(_music, "_secondarySource", secondary);
            var battleObject = Child(_root, "Intro state only"); battleObject.SetActive(false);
            var battle = battleObject.AddComponent<EndingBattle>(); // 不激活，因此不调用完整战斗 Awake/Start。
            _director = Child(_root, "Real Ending Audio Director").AddComponent<EndingAudioDirector>();
            Set(_director, "_battle", battle); Set(_director, "_music", _music); Set(_director, "_sfx", _sfx);
            var canvas = Child(_root, "Canvas").AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _curtain = Child(canvas.gameObject, "Black Curtain").AddComponent<CanvasGroup>();
            var curtainImage = _curtain.gameObject.AddComponent<Image>(); curtainImage.color = Color.black;
            var label = Text(canvas.gameObject, "Narration");
            _title = Text(canvas.gameObject, "Independent Chapter Title"); _title.text = string.Empty;
            _presenter = Child(_root, "Real Screen Text").AddComponent<ScreenTextPresenter>();
            Set(_presenter, "_label", label); _presenter.ConfigureTiming(100, .18f, .05f, .12f);
            _view = Child(_root, "Real Ending View").AddComponent<EndingView>();
            Set(_view, "_battle", battle); Set(_view, "_text", _presenter); Set(_view, "_curtain", _curtain);
            Set(_view, "_chapterTitle", _title); Set(_view, "_storySfx", _sfx);
            Set(_view, "_introduction", PoemOne); Set(_view, "_introductionContinuation", new[] { PoemTwo });
            Set(_view, "_arrivalInstruction", Instruction);
            Set(_view, "_menu", Child(canvas.gameObject, "Unused menu"));
            Set(_view, "_heading", Text(canvas.gameObject, "Unused heading"));
            Set(_view, "_description", Text(canvas.gameObject, "Unused description"));
            Set(_view, "_hud", Text(canvas.gameObject, "Unused hud"));
            foreach (string field in new[] { "_continue", "_abandon", "_back", "_confirm", "_resume", "_retry", "_title", "_pause" })
                Set(_view, field, Child(canvas.gameObject, "Unused " + field).AddComponent<Button>());
            Set(_view, "_senseButtons", new Button[0]);
            Set(_view, "_videoImage", Child(canvas.gameObject, "Unused Video Image").AddComponent<RawImage>());
            Set(_view, "_video", Child(_root, "Unused Video").AddComponent<VideoPlayer>());
            _presenter.MessageBegan += (text, priority) => Messages.Add(new Message
            { text = text, frame = Time.frameCount, time = Time.realtimeSinceStartupAsDouble, curtain = _curtain.alpha, cueAtBegin = _music.CurrentCueId });
            _root.SetActive(true);
        }

        // 真实 IEnumerator 按游戏帧递归推进：不改 Time、不代写字幕内部 elapsed。
        private static void Pump()
        {
            while (Routines.Count > 0)
            {
                var routine = Routines.Peek();
                if (!routine.MoveNext()) { (routine as IDisposable)?.Dispose(); Routines.Pop(); continue; }
                if (routine.Current is IEnumerator nested) { Routines.Push(nested); continue; }
                if (routine.Current != null) throw new InvalidOperationException("不支持的隔离等待对象：" + routine.Current.GetType());
                return;
            }
        }
        private static IEnumerator Say(string text, bool drum) =>
            (IEnumerator)typeof(EndingView).GetMethod("Say", Private).Invoke(_view, new object[] { text, drum });
        private static object _storySubscription => typeof(EndingView).GetField("_storyMessageBegan", Private).GetValue(_view);
        private static void CaptureStarts()
        {
            foreach (object voice in (IEnumerable)typeof(SfxManager).GetField("_voices", Private).GetValue(_sfx))
            {
                double started = (double)voice.GetType().GetField("Started").GetValue(voice);
                if (!Starts.Contains(started)) Starts.Add(started);
            }
        }
        private static int OwnerVoiceCount(Object owner)
        {
            int count = 0;
            foreach (object voice in (IEnumerable)typeof(SfxManager).GetField("_voices", Private).GetValue(_sfx))
                if (voice.GetType().GetField("Cue").GetValue(voice) != null &&
                    (int)voice.GetType().GetField("OwnerId").GetValue(voice) == owner.GetInstanceID()) count++;
            return count;
        }
        private static TMP_Text Text(GameObject parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent.transform, false);
            var label = go.GetComponent<TextMeshProUGUI>(); label.font = TMP_Settings.defaultFontAsset;
            label.rectTransform.sizeDelta = new Vector2(1000, 400); label.fontSize = 30; return label;
        }
        private static GameObject Child(GameObject parent, string name)
        { var go = new GameObject(name); go.transform.SetParent(parent.transform, false); return go; }
        private static void Set(object target, string field, object value)
        { var info = target.GetType().GetField(field, Private); if (info == null) throw new MissingFieldException(target.GetType().Name, field); info.SetValue(target, value); }
        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); Results.Add(message); }
        private static void DisposeRoutines()
        { while (Routines.Count > 0) (Routines.Pop() as IDisposable)?.Dispose(); }
        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            DisposeRoutines();
            Evidence.passed = error == null; Evidence.error = error?.ToString(); Evidence.checks = Results.ToArray();
            Evidence.messages = Messages.ToArray(); Evidence.voiceStarts = Starts.ToArray();
            Evidence.blackThroughoutPoemsAndTitle = _blackThroughout;
            Evidence.titleMiddle = _titleMiddle; Evidence.titleFull = _titleFull; Evidence.titleFalling = _titleFalling; Evidence.titleWholeWord = _titleWasWhole;
            Evidence.formalSceneLoaded = false; Evidence.saveApiUsed = false;
            if (_root != null) Object.DestroyImmediate(_root);
            if (_sfxLibrary != null) Object.DestroyImmediate(_sfxLibrary);
            if (_musicLibrary != null) Object.DestroyImmediate(_musicLibrary);
            if (_clip != null) Object.DestroyImmediate(_clip);
            if (_imageSprite != null) Object.DestroyImmediate(_imageSprite);
            if (_loadedField != null)
            { _loadedField.SetValue(null, _oldLoaded); _musicField.SetValue(null, _oldMusic); _effectsField.SetValue(null, _oldEffects); Time.timeScale = _oldTime; AudioListener.pause = _oldPause; }
            if (error != null) Debug.LogException(error);
            File.WriteAllText(Path.Combine(_output, "play-checks.json"), JsonUtility.ToJson(Evidence, true));
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
#endif
