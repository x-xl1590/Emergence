using System.Collections;
using Perception.Audio;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Level03
{
    /// <summary>第二关至狐狸关的独立演出。只管取景、对白和声音；暂停与传送仍由 PlayerRespawn 持有。</summary>
    [DisallowMultipleComponent]
    public sealed class Chapter03EntranceSequence : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _cover;
        [SerializeField] private RectTransform _viewport;
        [SerializeField] private Image _art;
        [SerializeField] private CanvasGroup _artGroup;
        [SerializeField] private CanvasGroup _dialogue;
        [SerializeField] private TMP_Text _speaker;
        [SerializeField] private TMP_Text _line;
        [SerializeField] private Image _portrait;
        [SerializeField] private SingingNpc _fox;
        [SerializeField] private GameplayAudioDirector _director;
        [SerializeField] private MusicManager _music;
        [SerializeField] private SfxManager _sfx;
        [SerializeField] private AudioSource _windSource;
        [SerializeField] private AudioSource _chantSource;
        [Tooltip("雪中行走已用于庭院至雪地时关闭此项；此处仍保留原狐狸吟诗、合唱与风声。")]
        [SerializeField] private bool _playSnowWalk = true;
        [SerializeField] private string _windCue = "WORLD_WIND_LOOP";
        [Tooltip("使用音频库现有的真人雪地吟唱，不能用狐狸笑声或占位合成音代替。")]
        [SerializeField] private string _chantCue = "NPC_SNOWMAN_CHANT";
        [SerializeField] private string _fallbackPreviousMusic = "L02_NORMAL_loop_file";
        [SerializeField, TextArea(1, 3)] private string[] _verses =
        {
            "它落在凶手的手上，和孩子金色的头上",
            "它落在爱人的床上，和孤独的面包上。",
            "而那雪，那白色、那沉默、那柔软、那致命的雪",
            "用遗忘与睡眠的裹尸布覆盖了整个世界。"
        };
        [SerializeField, Min(0f)] private float _blackHoldSeconds = .6f;
        [SerializeField, Min(0f)] private float _artFadeSeconds = 1.6f;
        [SerializeField, Min(0f)] private float _panSeconds = 10f;
        [SerializeField, Min(0f)] private float _topHoldSeconds = .8f;
        [SerializeField, Min(0f)] private float _artOutSeconds = 1.2f;
        [SerializeField, Min(1f)] private float _charactersPerSecond = 16f;
        [SerializeField, Min(0f)] private float _verseHoldSeconds = 1.8f;
        [SerializeField, Min(0f)] private float _dialogueFadeSeconds = .35f;
        private AudioCue _wind, _chant;
        private float _windGain, _chantGain;
        private float _pan;
        private int _generation;
        private bool _begun;
        private string _continuationMusic;

        public bool IsReady => isActiveAndEnabled && _cover != null && _viewport != null &&
            _art != null && _art.sprite != null && _artGroup != null && _dialogue != null &&
            _speaker != null && _line != null && _portrait != null && _fox != null &&
            _director != null && _music != null && _sfx != null && _windSource != null && _chantSource != null;
        public bool IsRunning => _begun;
        public bool Completed { get; private set; }
        public float PanProgress => _pan;
        public string Stage { get; private set; } = "Idle";

        private void Awake() => Clear();

        /// <summary>在原黑幕渐入之前接管旧配乐，保持播放位置并允许它穿过 Listener 暂停。</summary>
        public void Begin()
        {
            Clear();
            if (!IsReady) return;
            _begun = true;
            Stage = "Cover";
            string cue = string.IsNullOrEmpty(_music.CurrentCueId) ? _fallbackPreviousMusic : _music.CurrentCueId;
            string loop = cue.Replace("_cue_file", "_loop_file");
            _continuationMusic = _music.Library.Resolve(loop)?.Loop == true ? loop : _fallbackPreviousMusic;
            if (_director.RequestMusic(this, cue, 80, requiresHearing: false, ignorePause: true))
                _music.Play(cue, ignoreListenerPause: true);
        }

        public IEnumerator Play()
        {
            if (!_begun || !IsReady) yield break;
            int generation = _generation;
            _cover.alpha = 1f;
            _cover.blocksRaycasts = true;
            _cover.interactable = false;
            _artGroup.alpha = _dialogue.alpha = 0f;
            _pan = 0f;
            FrameArt();
            _wind = _sfx.Library.Resolve(_windCue);
            _chant = _sfx.Library.Resolve(_chantCue);
            if (_wind?.Clip != null) AudioCuePlayback.Begin(_windSource, _wind, true, true);
            Stage = "Black";
            yield return Hold(_blackHoldSeconds, generation);
            if (_playSnowWalk)
            {
                Stage = "ArtFadeIn";
                yield return Animate(_artFadeSeconds, generation, t => { _artGroup.alpha = t; _windGain = t; });
                Stage = "PanUp";
                // 取景中心从原画底端移到顶端；仅沿 Y 平移，不旋转、反色或拆分原画。
                yield return Animate(_panSeconds, generation, t => { _pan = Mathf.SmoothStep(0f, 1f, t); FrameArt(); });
                yield return Hold(_topHoldSeconds, generation);
                Stage = "ArtFadeOut";
                yield return Animate(_artOutSeconds, generation, t => _artGroup.alpha = 1f - t);
            }
            else if (Current(generation)) _windGain = 1f;
            Stage = "PoemBlack";
            yield return Hold(_blackHoldSeconds, generation);
            if (!Current(generation)) yield break;
            _speaker.text = _fox.DisplayName;
            _portrait.sprite = _fox.Portrait;
            _portrait.enabled = _portrait.sprite != null;
            _line.text = "";
            _line.maxVisibleCharacters = 0;
            if (_chant?.Clip != null) AudioCuePlayback.Begin(_chantSource, _chant, true, true);
            Stage = "FoxPoem";
            yield return Animate(_dialogueFadeSeconds, generation, t => { _dialogue.alpha = t; _chantGain = t; });
            foreach (string verse in _verses)
            {
                if (!Current(generation)) yield break;
                _line.text = NarrativeQuotation.Wrap(verse);
                _line.maxVisibleCharacters = int.MaxValue;
                _line.ForceMeshUpdate(true);
                int count = _line.textInfo.characterCount;
                _line.maxVisibleCharacters = 0;
                float elapsed = 0f;
                while (Current(generation) && _line.maxVisibleCharacters < count)
                {
                    elapsed += Time.unscaledDeltaTime;
                    _line.maxVisibleCharacters = Mathf.Min(count, Mathf.FloorToInt(elapsed * Mathf.Max(1f, _charactersPerSecond)));
                    yield return null;
                }
                yield return Hold(_verseHoldSeconds, generation);
            }
            yield return Animate(_dialogueFadeSeconds, generation, t =>
            { _dialogue.alpha = 1f - t; _chantGain = 1f - t; _windGain = 1f - t; });
            yield return Hold(_blackHoldSeconds, generation);
            if (Current(generation)) { Completed = true; Stage = "CompleteBlack"; }
            // 留住黑场，PlayerRespawn 在这一帧提交落点后才归还原转场的渐出。
        }

        private void FrameArt()
        {
            if (_viewport == null || _art == null || _art.sprite == null) return;
            float aspect = _art.sprite.rect.width / _art.sprite.rect.height;
            float width = Mathf.Max(1f, Mathf.Max(_viewport.rect.width, _viewport.rect.height * aspect));
            float height = width / aspect;
            RectTransform rect = _art.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0f, Mathf.Lerp((height - _viewport.rect.height) * .5f,
                -(height - _viewport.rect.height) * .5f, _pan));
        }

        private void LateUpdate()
        {
            if (!_begun) return;
            // 第二关原曲是 16 秒引子；自然播完后接同主题循环，不能在诗中途静音或重播引子。
            string currentMusic = _music.CurrentCueId;
            bool endingIntro = currentMusic != _continuationMusic &&
                _music.Library.Resolve(currentMusic)?.Loop == false && _music.CurrentSecondsRemaining <= .2f;
            if ((string.IsNullOrEmpty(currentMusic) || endingIntro) && !string.IsNullOrEmpty(_continuationMusic))
            {
                if (_director.RequestMusic(this, _continuationMusic, 80, requiresHearing: false, ignorePause: true))
                    _music.Play(_continuationMusic, .2f, ignoreListenerPause: true);
            }
            FrameArt();
            Mix(_windSource, _wind, _windGain * .7f);
            Mix(_chantSource, _chant, _chantGain);
        }

        private void Mix(AudioSource source, AudioCue cue, float gain)
        {
            if (source == null || cue == null || _sfx == null) return;
            source.volume = AudioPreferences.EffectsVolume(_sfx.Volume * cue.Volume) * gain;
            source.mute = _sfx.Muted;
            AudioCuePlayback.Tick(source, cue, true);
        }

        private IEnumerator Hold(float seconds, int generation) => Animate(seconds, generation, null);
        private IEnumerator Animate(float seconds, int generation, System.Action<float> apply)
        {
            float elapsed = 0f;
            while (Current(generation) && elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                apply?.Invoke(Mathf.Clamp01(elapsed / seconds));
                yield return null;
            }
            if (Current(generation)) apply?.Invoke(1f);
        }
        private bool Current(int generation) => generation == _generation && _begun && IsReady;

        public void Clear()
        {
            _generation++;
            if (_begun && _director != null) _director.ReleaseMusic(this);
            if (_begun && _music != null && !string.IsNullOrEmpty(_music.CurrentCueId))
                _music.Play(_music.CurrentCueId, ignoreListenerPause: false);
            _begun = false;
            Completed = false;
            Stage = "Idle";
            _windGain = _chantGain = 0f;
            _wind = _chant = null;
            _continuationMusic = null;
            if (_windSource != null) { _windSource.Stop(); _windSource.clip = null; }
            if (_chantSource != null) { _chantSource.Stop(); _chantSource.clip = null; }
            if (_cover != null) { _cover.alpha = 0f; _cover.blocksRaycasts = false; }
            if (_artGroup != null) _artGroup.alpha = 0f;
            if (_dialogue != null) _dialogue.alpha = 0f;
            if (_line != null) _line.text = "";
        }
        private void OnDisable() => Clear();
    }
}
