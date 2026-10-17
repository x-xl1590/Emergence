using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Perception.Player;
using Perception.UI;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Perception.Starfield.Valdi.Presentation;

namespace Perception.Starfield.Valdi
{
    /// <summary>The Unity presentation and input layer. BoardModel is engine independent.</summary>
    public sealed class ValdiGame : MonoBehaviour
    {
        [Header("Presentation")]
        [SerializeField] private float moveDuration = .5f;
        [SerializeField] private Vector2 referenceSize = new Vector2(1440, 900);
        [SerializeField] private bool showTutorials = true;

        private static readonly Color Ink = Hex(0xE4EEE9), Mint = Hex(0x9FE1C6),
            Muted = Hex(0x83999E), Gold = Hex(0xE6BD7C), Red = Hex(0xEC6966);
        private readonly BoardModel board = new BoardModel();
        private List<LevelData> levels;
        private int levelIndex, unlocked = 1, helpIndex;
        private readonly HashSet<int> completed = new HashSet<int>();
        private readonly Dictionary<int, int> best = new Dictionary<int, int>();
        private readonly List<int> helpPages = new List<int>();
        private readonly List<string> visibleText = new List<string>();
        private readonly List<VectorGraphic> animated = new List<VectorGraphic>();
        private readonly List<RectTransform> shadowActors = new List<RectTransform>();
        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        private readonly Dictionary<string, AudioSource> sounds = new Dictionary<string, AudioSource>();
        private readonly List<Particle> particles = new List<Particle>();
        private readonly List<UiRecord> auditRecords = new List<UiRecord>();
        private RectTransform design, content, effects, boardRoot, playerActor;
        // 只读取探索主角素材；UI 棋子不拥有 Rigidbody 或另一个玩家控制器。
        private Sprite avatarSprite;
        private SpriteRenderer avatarSampler;
        private float avatarPlaybackSpeed = 1f;
        private int avatarDirection;
        private readonly List<int> shadowDirections = new List<int>();
        private readonly Dictionary<string, AnimationClip> avatarClips = new Dictionary<string, AnimationClip>();
        private readonly List<AvatarGraphic> avatarGraphics = new List<AvatarGraphic>();
        private static readonly string[] AvatarDirections = { "Down", "Up", "Left", "Right" };
        private sealed class AvatarGraphic { public Image image; public int actor; }
        private Font font;
        private Sprite roundSprite;
        private AudioSource ambience;
        private string screen = "menu", modal = "", feedback = "";
        private int feedbackToken;
        private bool muted, original, automated, moving, failed, mobileLayout;
        private Rect lastSafeArea;
        private Vector4? simulatedSafeInsets;
        private int swipeFinger = -1;
        private Vector2 swipeStart;
        private bool swipeStartedOnButton;
        private float moveTime;
        private MoveResult motion;
        private Dictionary<GridPos, char> beforeCells;
        private Dictionary<GridPos, int> beforeHits;
        private Vector2 origin, step;
        private int totalCrystals, lastWidth, lastHeight;
        private string isolatedSavePath;
        private readonly string[][] help = {
            new[]{"移动", "WASD 或方向键"},
            new[]{"白砖", "离开后破碎"},
            new[]{"绿砖", "每格可踩两次"},
            new[]{"红砖", "离开一块，全场红砖消失"},
            new[]{"橙砖", "可以反复经过"},
            new[]{"影子", "挡路，也会消耗地砖"},
            new[]{"影子", "遇空停住，你照常移动"},
            new[]{"星门", "收齐水晶，再抵达星门"}
        };

        [Serializable] private sealed class SaveData
        {
            public int unlocked = 1;
            public int[] completed = new int[0];
            public int[] bestLevel = new int[0];
            public int[] bestMoves = new int[0];
            public bool muted;
        }
        [Serializable] private sealed class UiRecord { public string state; public int functionalCharacters; public int narrativeCharacters; public string[] strings; public float minButtonSize; public bool insideSafeArea; }
        [Serializable] private sealed class AuditData { public UiRecord[] states; public int maxCharacters; public string resolution; public float minButtonSize; public bool insideSafeArea; public bool mobileLayout; }
        private sealed class Particle { public RectTransform rect; public VectorGraphic art; public Vector2 start, velocity; public float age, duration, size; }
        private string SavePath { get { return isolatedSavePath ?? Path.Combine(Application.persistentDataPath, "unity-progress.json"); } }

        private System.Action<bool> _onReturn;
        private EventSystem _eventSystem;
        private bool _previousNavigation;
        private GameObject _ownedEventSystem;
        public int CurrentLevelId => levelIndex + 1;
        public bool WantsGamepadNavigation => design != null && (screen != "game" || modal.Length != 0);
        public GameObject NavigationRoot => content != null ? content.gameObject : null;
        private Vector2Int _padDirection;
        private float _padRepeatAt;
        private void OnEnable() => GamepadUiNavigator.RegisterValdi(this);
        private void OnDisable() => GamepadUiNavigator.UnregisterValdi(this);
        public void HandleGamepadBack() => HandleKey(KeyCode.Escape);

        /// <summary>宿主在 Begin 前传入同场景主角素材，不更改原 Animator 或感官显隐。</summary>
        public void ConfigurePlayerAppearance(Sprite sprite, RuntimeAnimatorController controller, float playbackSpeed = 1f)
        {
            avatarSprite = sprite;
            avatarPlaybackSpeed = Mathf.Max(.01f, playbackSpeed);
            avatarClips.Clear();
            if (controller == null) return;
            foreach (var clip in controller.animationClips)
                if (clip != null && !avatarClips.ContainsKey(clip.name)) avatarClips.Add(clip.name, clip);
            // 现有 Walk/Idle 动画只包含 Sprite 曲线。采样到私有且不渲染的对象，
            // 然后交给 UGUI Image；世界暂停期间仍使用小游戏的未缩放移动时间。
            if (avatarSampler == null)
            {
                var sample = new GameObject("主角动画取样", typeof(SpriteRenderer));
                sample.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
                sample.transform.SetParent(transform, false);
                avatarSampler = sample.GetComponent<SpriteRenderer>();
                avatarSampler.enabled = false;
            }
            if (avatarSprite == null) avatarSprite = SampleAvatar(0, false);
        }

        // The host starts this view explicitly; no menu, command-line launch or shared save file.
        public void Begin(int levelId, System.Action<bool> onReturn)
        {
            if (levelId != 3 && levelId != 5) throw new ArgumentOutOfRangeException(nameof(levelId));
            _onReturn = onReturn;
            mobileLayout = Application.isMobilePlatform;
            if (mobileLayout) { referenceSize = new Vector2(1440, 720); help[0][1] = "轻触方向或滑动移动"; }
            font = Resources.Load<Font>("StarfieldValdi/font");
            levels = LevelData.ParseMany(Resources.Load<TextAsset>("StarfieldValdi/levels").text);
            CreateCanvas(); CreateAudio(); StartLevel(levelId - 1, false);
            ShowHelp(levelId == 5 ? new[] {0,1,2,3,4,5,6,7} : new[] {0,1,2,3,7});
        }

        private void ReturnToWorld(bool completedLevel)
        {
            var callback = _onReturn; _onReturn = null;
            callback?.Invoke(completedLevel);
        }

        private void OnDestroy()
        {
            if (_eventSystem != null) _eventSystem.sendNavigationEvents = _previousNavigation;
            if (_ownedEventSystem != null) Destroy(_ownedEventSystem);
            if (roundSprite != null) { Destroy(roundSprite.texture); Destroy(roundSprite); }
        }

        private void Update()
        {
            if (design == null) return;
            if (Screen.width != lastWidth || Screen.height != lastHeight || LayoutSafeArea() != lastSafeArea) FitDesign();
            foreach (var art in animated)
                if (art != null) { art.phase = Time.unscaledTime; art.SetVerticesDirty(); }
            UpdateParticles();
            if (moving && modal.Length == 0)
            {
                moveTime += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(moveTime / moveDuration), eased = t * t * (3 - 2 * t);
                PlaceActor(playerActor, Lerp(motion.From, motion.To, eased), Mathf.Sin(t * Mathf.PI) * 16);
                for (int i = 0; i < shadowActors.Count; i++)
                    PlaceActor(shadowActors[i], Lerp(motion.ShadowFrom[i], motion.ShadowTo[i], eased), motion.ShadowFrom[i] == motion.ShadowTo[i] ? 0 : Mathf.Sin(t * Mathf.PI) * 12);
                if (t >= 1) { moving = false; FinishMotion(); }
            }
            if (modal.Length == 0) RefreshAvatarGraphics();
            if (!automated)
            {
                HandleTouch();
                HandleGamepad();
                foreach (var key in new[] { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.UpArrow, KeyCode.LeftArrow, KeyCode.DownArrow, KeyCode.RightArrow, KeyCode.Z, KeyCode.R, KeyCode.H, KeyCode.F1, KeyCode.Escape, KeyCode.Return, KeyCode.Space, KeyCode.M, KeyCode.F11 })
                    if (Input.GetKeyDown(key)) HandleKey(key);
            }
        }

        private void HandleGamepad()
        {
            if (!Application.isFocused) return;
            // 模态中的 A/B 只交给导航桥，棋盘方向一按一步，长按延迟重复。
            if (!WantsGamepadNavigation && (GamepadInput.ConsumePause() || GamepadInput.ConsumeCancel()))
            { HandleKey(KeyCode.Escape); return; }
            if (WantsGamepadNavigation) { _padDirection = Vector2Int.zero; return; }
            Vector2 value = GamepadInput.Navigation;
            Vector2Int direction = value.sqrMagnitude < .2f ? Vector2Int.zero :
                Mathf.Abs(value.x) > Mathf.Abs(value.y) ? new Vector2Int(value.x > 0 ? 1 : -1, 0) :
                new Vector2Int(0, value.y > 0 ? 1 : -1);
            if (direction == Vector2Int.zero) { _padDirection = direction; return; }
            bool changed = direction != _padDirection;
            if (!changed && Time.unscaledTime < _padRepeatAt) return;
            _padDirection = direction;
            _padRepeatAt = Time.unscaledTime + (changed ? .35f : .16f);
            HandleKey(direction.x != 0 ? (direction.x > 0 ? KeyCode.RightArrow : KeyCode.LeftArrow) :
                (direction.y > 0 ? KeyCode.UpArrow : KeyCode.DownArrow));
        }

        private void HandleTouch()
        {
            if (!mobileLayout) return;
            if (screen != "game" || modal.Length != 0) { swipeFinger = -1; return; }
            float pixelsPerDp = Screen.dpi > 0 ? Screen.dpi / 160f : 1f;
            foreach (var touch in Input.touches)
                HandleTouchSample(touch.fingerId, touch.phase, touch.position, pixelsPerDp,
                    touch.phase == TouchPhase.Began && TouchHitsButton(touch.position));
        }

        // Production touch input and deterministic regression tests share this state machine.
        private void HandleTouchSample(int fingerId, TouchPhase phase, Vector2 position, float pixelsPerDp, bool hitsButton)
        {
            if (screen != "game" || modal.Length != 0) { swipeFinger = -1; return; }
            if (phase == TouchPhase.Began && swipeFinger == -1)
            {
                swipeFinger = fingerId; swipeStart = position; swipeStartedOnButton = hitsButton;
            }
            if (fingerId != swipeFinger) return;
            if (phase == TouchPhase.Canceled) { swipeFinger = -1; return; }
            if (phase != TouchPhase.Ended) return;
            swipeFinger = -1;
            if (swipeStartedOnButton) return;
            Vector2 delta = position - swipeStart;
            if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) < 30f * Mathf.Max(.1f, pixelsPerDp)) return;
            Attempt(Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? (delta.x > 0 ? GridPos.Right : GridPos.Left) : (delta.y > 0 ? GridPos.Up : GridPos.Down));
        }

        private static bool TouchHitsButton(Vector2 position)
        {
            if (EventSystem.current == null) return false;
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, results);
            return results.Any(hit => hit.gameObject.GetComponentInParent<Button>() != null);
        }

        private void HandleKey(KeyCode key)
        {
            if (key == KeyCode.F11) { Screen.fullScreen = !Screen.fullScreen; return; }
            if (key == KeyCode.M) { Action("sound"); return; }
            if (key == KeyCode.Escape)
            {
                if (modal == "pause" || modal == "help") { modal = ""; Rebuild(); }
                else if (screen == "game" && modal.Length == 0) { modal = "pause"; Rebuild(); }
                else if (modal.Length == 0) { screen = "menu"; Rebuild(); }
                return;
            }
            if (key == KeyCode.Return || key == KeyCode.Space)
            {
                if (modal == "help") Action("help-next");
                else if (modal == "win" || modal == "final") Action("next");
                else if (modal == "pause") Action("resume");
                else if (screen == "menu") Action("start");
                return;
            }
            if (modal.Length != 0 || screen != "game") return;
            switch (key)
            {
                case KeyCode.W: case KeyCode.UpArrow: Attempt(GridPos.Up); break;
                case KeyCode.A: case KeyCode.LeftArrow: Attempt(GridPos.Left); break;
                case KeyCode.S: case KeyCode.DownArrow: Attempt(GridPos.Down); break;
                case KeyCode.D: case KeyCode.RightArrow: Attempt(GridPos.Right); break;
                case KeyCode.Z: case KeyCode.R: ResetBoard(); break;
                case KeyCode.H: case KeyCode.F1: ShowHelp(Enumerable.Range(0, help.Length)); break;
            }
        }

        private void Action(string id)
        {
            Play("click");
            if (id.StartsWith("level-"))
            {
                int i = int.Parse(id.Substring(6));
                if (i < unlocked) StartLevel(i);
                return;
            }
            switch (id)
            {
                case "start": StartLevel(Mathf.Min(unlocked - 1, levels.Count - 1)); break;
                case "select": ReturnToWorld(false); break;
                case "home": ReturnToWorld(false); break;
                case "quit": ReturnToWorld(false); break;
                case "sound": muted = !muted; foreach (var source in GetComponents<AudioSource>()) source.mute = muted; Rebuild(); break;
                case "fullscreen": Screen.fullScreen = !Screen.fullScreen; break;
                case "pause": modal = "pause"; Rebuild(); break;
                case "resume": modal = ""; Rebuild(); break;
                case "reset": modal = ""; ResetBoard(); break;
                case "help": ShowHelp(Enumerable.Range(0, help.Length)); break;
                case "close": modal = ""; Rebuild(); break;
                case "help-next": if (++helpIndex >= helpPages.Count) modal = ""; Rebuild(); break;
                case "next": if (board.Won) ReturnToWorld(true); break;
                case "up": Attempt(GridPos.Up); break;
                case "down": Attempt(GridPos.Down); break;
                case "left": Attempt(GridPos.Left); break;
                case "right": Attempt(GridPos.Right); break;
            }
        }

        private void StartLevel(int index, bool tutorial = true)
        {
            levelIndex = index;
            board.LoadLevel(levels[index]);
            avatarDirection = 0;
            shadowDirections.Clear();
            for (int i = 0; i < board.Shadows.Count; i++) shadowDirections.Add(0);
            totalCrystals = levels[index].Crystals.Count;
            screen = "game"; modal = ""; moving = false; failed = false; feedback = ""; feedbackToken++; swipeFinger = -1;
            float unit = mobileLayout ? Mathf.Min(84, 640f / board.Width, 500f / board.Height) : Mathf.Min(87, 670f / board.Width, 610f / board.Height);
            step = new Vector2(unit, unit * .88f);
            origin = (mobileLayout ? new Vector2(720, 355) : new Vector2(790, 456)) - new Vector2(board.Width - 1, board.Height - 1) * step * .5f;
            ClearParticles();
            if (showTutorials && tutorial && !completed.Contains(index + 1))
            {
                if (index == 0) SetHelp(new[] { 0, 1, 2, 4, 7 });
                else if (index == 1) SetHelp(new[] { 3 });
                else if (index == 4) SetHelp(new[] { 5, 6 });
            }
            Rebuild();
        }

        private void LeaveGame(string destination)
        {
            moving = false; failed = false; feedback = ""; feedbackToken++; swipeFinger = -1;
            screen = destination; modal = ""; ClearParticles(); Rebuild();
        }

        private void ShowHelp(IEnumerable<int> pages) { SetHelp(pages); Rebuild(); }
        private void SetHelp(IEnumerable<int> pages) { helpPages.Clear(); helpPages.AddRange(pages); helpIndex = 0; modal = "help"; }

        private void Attempt(GridPos direction)
        {
            if (screen != "game" || modal.Length != 0 || moving || failed) return;
            beforeCells = new Dictionary<GridPos, char>(board.Cells);
            beforeHits = new Dictionary<GridPos, int>(board.GreenHits);
            motion = board.TryMove(direction);
            if (!motion.Accepted)
            {
                feedback = motion.Reason.Contains("影") ? "影子挡住了去路" : motion.Reason;
                Rebuild(); StartCoroutine(ClearFeedback(++feedbackToken)); return;
            }
            avatarDirection = Facing(motion.From, motion.To, avatarDirection);
            for (int i = 0; i < motion.ShadowFrom.Count; i++)
                shadowDirections[i] = Facing(motion.ShadowFrom[i], motion.ShadowTo[i], shadowDirections[i]);
            moving = true; moveTime = 0; feedback = ""; feedbackToken++;
            Play("step");
        }

        private IEnumerator ClearFeedback(int token)
        {
            yield return new WaitForSecondsRealtime(1.2f);
            if (feedbackToken == token && !moving) { feedback = ""; Rebuild(); }
        }

        private void FinishMotion()
        {
            Rebuild();
            foreach (var pos in motion.Removed)
            {
                SpawnBurst(Point(pos), TileColor(beforeCells[pos]), 8, 85);
                var remnant = MakeArt(effects, "Falling Tile", TileGlyph(beforeCells[pos]), Point(pos), new Vector2(70, 62) * (step.x / 86), false);
                particles.Add(new Particle { rect = remnant.rectTransform, art = remnant, start = Point(pos), velocity = new Vector2(0, 18), duration = .55f, size = 62 });
            }
            if (motion.Removed.Count != 0) Play("break");
            foreach (var pos in motion.Collected) { SpawnBurst(Point(pos) + Vector2.up * -34, Mint, 22, 160); Play("crystal"); }
            if (board.Won) Complete();
            else if (board.Dead || board.IsStuck())
            {
                failed = true;
                feedback = board.Dead ? "坠落 · 重来" : "无路可走 · 重来";
                Play("reset"); Rebuild(); StartCoroutine(ResetAfterFailure(++feedbackToken));
            }
        }

        private IEnumerator ResetAfterFailure(int token)
        {
            float elapsed = 0;
            while (elapsed < 1.15f)
            {
                if (feedbackToken != token || screen != "game" || !failed) yield break;
                if (modal.Length == 0) elapsed += Time.unscaledDeltaTime;
                if (board.Dead && playerActor != null) { PlaceActor(playerActor, new Vector2(board.Player.X, board.Player.Y), -elapsed * elapsed * 125); playerActor.GetComponent<Graphic>().color = new Color(1, 1, 1, Mathf.Clamp01(1 - elapsed)); }
                yield return null;
            }
            if (feedbackToken == token && screen == "game") ResetBoard();
        }

        private void ResetBoard()
        {
            if (screen != "game") return;
            avatarDirection = 0;
            for (int i = 0; i < shadowDirections.Count; i++) shadowDirections[i] = 0;
            board.Reset(); moving = false; failed = false; feedback = ""; feedbackToken++; swipeFinger = -1;
            ClearParticles(); Play("reset"); Rebuild();
        }

        private void Complete()
        {
            int id = levelIndex + 1;
            completed.Add(id); unlocked = Mathf.Max(unlocked, Mathf.Min(id + 1, levels.Count));
            if (!best.ContainsKey(id) || best[id] > board.Moves) best[id] = board.Moves;
            Save(); modal = id == levels.Count ? "final" : "win"; Play("win"); Rebuild();
            SpawnBurst(new Vector2(720, 440), Gold, 70, 230);
        }

        private void Save() { }

        private void CreateCanvas()
        {
            var canvasObj = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);
            canvasObj.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.GetComponent<Canvas>().pixelPerfect = false;
            canvasObj.GetComponent<Canvas>().sortingOrder = 30000;
            design = Layer(canvasObj.transform, "1440 × 900 Design", referenceSize);
            var backdrop = Layer(design, "Night Backdrop", referenceSize);
            backdrop.gameObject.AddComponent<NightBackdrop>().raycastTarget = false;
            effects = Layer(design, "Effects", referenceSize);
            roundSprite = RoundedSprite();
            if (FindObjectOfType<EventSystem>() == null)
                _ownedEventSystem = new GameObject("Ice Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            // Keyboard movement and submit have one owner, so Enter cannot skip two help pages.
            _eventSystem = FindObjectOfType<EventSystem>();
            _previousNavigation = _eventSystem.sendNavigationEvents;
            _eventSystem.sendNavigationEvents = false;
            FitDesign();
        }

        private void FitDesign()
        {
            lastWidth = Screen.width; lastHeight = Screen.height;
            lastSafeArea = LayoutSafeArea();
            design.localScale = Vector3.one * Mathf.Min(lastSafeArea.width / referenceSize.x, lastSafeArea.height / referenceSize.y);
            design.anchoredPosition = lastSafeArea.center - new Vector2(Screen.width, Screen.height) * .5f;
        }

        private Rect LayoutSafeArea()
        {
            if (simulatedSafeInsets.HasValue)
            {
                var inset = simulatedSafeInsets.Value;
                return new Rect(inset.x, inset.y, Mathf.Max(1, Screen.width - inset.x - inset.z), Mathf.Max(1, Screen.height - inset.y - inset.w));
            }
            return mobileLayout ? Screen.safeArea : new Rect(0, 0, Screen.width, Screen.height);
        }

        private void CreateAudio()
        {
            foreach (string id in new[] { "click", "step", "crystal", "break", "reset", "win" })
            {
                var source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; source.clip = Resources.Load<AudioClip>("StarfieldValdi/" + id); sounds[id] = source;
            }
            ambience = gameObject.AddComponent<AudioSource>(); ambience.playOnAwake = false; ambience.clip = Resources.Load<AudioClip>("StarfieldValdi/ambient"); ambience.loop = true; ambience.volume = .75f;
            foreach (var source in GetComponents<AudioSource>()) source.ignoreListenerPause = true;
            if (!Application.isBatchMode) ambience.Play();
        }
        private void Play(string id) { if (!Application.isBatchMode && sounds.ContainsKey(id)) sounds[id].Play(); }

        private void Rebuild()
        {
            if (content != null) { content.gameObject.SetActive(false); Destroy(content.gameObject); }
            content = Layer(design, "Screen " + screen, referenceSize); content.SetSiblingIndex(1);
            visibleText.Clear(); buttons.Clear(); animated.Clear(); shadowActors.Clear(); avatarGraphics.Clear();
            if (screen == "menu") DrawMenu();
            else if (screen == "select") DrawSelect();
            else { DrawBoard(); if (modal.Length == 0) DrawHud(); }
            if (modal.Length != 0) DrawModal();
            int count = visibleText.Sum(CountCharacters);
            if (count > 20) throw new InvalidOperationException("Functional text budget exceeded: " + count + " (" + string.Join(" | ", visibleText) + ")");
        }

        private void DrawMenu()
        {
            Label("VALDI", new Rect(135, mobileLayout ? 130 : 238, 525, 105), 81, Ink);
            Label("SHADOWS", new Rect(135, mobileLayout ? 219 : 327, 550, 105), 81, Ink);
            Bar(new Rect(140, mobileLayout ? 340 : 449, 60, 3), Gold);
            for (int i = 0; i < 5; i++) MakeArt(content, "Progress", Glyph.Diamond, new Vector2(145 + i * 21, mobileLayout ? 370 : 490), Vector2.one * 8, false, i < unlocked ? Mint : Hex(0x304A52));
            var preview = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(2, 1), new Vector2(0, 2), new Vector2(0, 3), new Vector2(-1, 3), new Vector2(-2, 3), new Vector2(0, 4), new Vector2(0, 5), new Vector2(1, 5), new Vector2(2, 5) };
            for (int i = 0; i < preview.Length; i++)
            {
                Vector2 point = new Vector2(1000, 220) + preview[i] * new Vector2(88, 76);
                var tile = i == 9 ? Glyph.TileOrange : (new[] { 1, 2, 5, 6 }.Contains(i) ? Glyph.TileGreen : Glyph.TileWhite);
                MakeArt(content, "Preview Tile", tile, point + new Vector2(0, 6), new Vector2(80, 69), false);
                if (i == 3 || i == 7) MakeArt(content, "Preview Crystal", Glyph.Crystal, point + new Vector2(0, -38), new Vector2(45, 56));
            }
            MakeArt(content, "Preview Player", Glyph.Player, new Vector2(1000, 190), new Vector2(64, 80));
            MakeArt(content, "Preview Gate", Glyph.Portal, new Vector2(1176, 601), new Vector2(76, 66));
            TextButton("start", mobileLayout ? new Rect(135, 400, 265, 96) : new Rect(135, 560, 265, 68), "开始", true);
            TextButton("select", mobileLayout ? new Rect(135, 520, 265, 96) : new Rect(135, 645, 126, 51), "返回");
            if (!mobileLayout) TextButton("quit", new Rect(275, 645, 125, 51), "退出");
            IconButton("sound", mobileLayout ? new Vector2(1344, 95) : new Vector2(1290, 105), muted ? Glyph.Muted : Glyph.Sound, "声音");
            if (!mobileLayout) IconButton("fullscreen", new Vector2(1350, 105), Glyph.FullScreen, "全屏");
        }

        private void DrawSelect()
        {
            Label("关卡", new Rect(127, mobileLayout ? 75 : 116, 300, 70), 38, Ink);
            for (int i = 0; i < levels.Count; i++)
            {
                int index = i; var rect = new Rect(127 + i * 236, mobileLayout ? 220 : 285, 214, mobileLayout ? 300 : 325);
                var panel = Panel(content, "Level " + (i + 1), rect, Hex(0x10212B));
                panel.gameObject.AddComponent<Outline>().effectColor = i < unlocked ? Hex(0x577C74) : Hex(0x233841);
                Label("0" + (i + 1), new Rect(rect.x + 24, rect.y + 17, 100, 48), 30, i < unlocked ? Ink : Muted);
                DrawMiniMap(i, rect.center + Vector2.up * 14, i < unlocked);
                if (completed.Contains(i + 1)) MakeArt(content, "Completed", Glyph.Check, rect.position + new Vector2(107, 280), Vector2.one * 32, false);
                else if (i >= unlocked) MakeArt(content, "Locked", Glyph.Lock, rect.position + new Vector2(107, 280), Vector2.one * 32, false, Muted);
                else MakeArt(content, "Current", Glyph.Diamond, rect.position + new Vector2(107, 280), Vector2.one * 10, false, Gold);
                if (i < unlocked) RegisterButton("level-" + i, panel.gameObject, () => StartLevel(index));
            }
            TextButton("home", mobileLayout ? new Rect(127, 580, 220, 96) : new Rect(127, 691, 150, 53), "返回");
            IconButton("sound", mobileLayout ? new Vector2(1344, 95) : new Vector2(1330, 105), muted ? Glyph.Muted : Glyph.Sound, "声音");
        }

        private void DrawMiniMap(int index, Vector2 center, bool active)
        {
            var rows = levels[index].Rows; float unit = Mathf.Min(18, 150f / Math.Max(rows[0].Length, rows.Count));
            var start = center - new Vector2(rows[0].Length - 1, rows.Count - 1) * unit * .5f;
            for (int y = 0; y < rows.Count; y++) for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] != '.') Bar(new Rect(start.x + x * unit - unit * .36f, start.y + y * unit - unit * .36f, unit * .72f, unit * .72f), active ? TileColor(rows[y][x]) : Hex(0x30434A));
        }

        private void DrawBoard()
        {
            boardRoot = Layer(content, "Board", referenceSize);
            var cells = moving ? beforeCells : board.Cells;
            var hits = moving ? beforeHits : board.GreenHits;
            for (int y = 0; y < board.Height; y++) for (int x = 0; x < board.Width; x++)
                if (levels[levelIndex].Rows[y][x] != '.') MakeArt(boardRoot, "Socket", Glyph.Diamond, Point(new GridPos(x, y)) + new Vector2(0, 16), Vector2.one * 4, false, new Color(.3f, .55f, .6f, .2f));
            foreach (var cell in cells)
            {
                if (cell.Value == 'e') continue;
                var art = MakeArt(boardRoot, "Tile " + cell.Key + " " + cell.Value, TileGlyph(cell.Value), Point(cell.Key) + new Vector2(0, 6), new Vector2(78, 67) * (step.x / 86), false);
                art.hits = hits.ContainsKey(cell.Key) ? hits[cell.Key] : 0;
            }
            var portal = MakeArt(boardRoot, "Star Gate", Glyph.Portal, Point(board.Goal) + new Vector2(0, 7), new Vector2(76, 65)); portal.active = board.Crystals.Count == 0;
            foreach (var crystal in board.Crystals) MakeArt(boardRoot, "Crystal " + crystal, Glyph.Crystal, Point(crystal) + new Vector2(0, -35), new Vector2(42, 52) * (step.x / 86));
            for (int i = 0; i < board.Shadows.Count; i++)
            {
                var pos = moving ? motion.ShadowFrom[i] : board.Shadows[i];
                shadowActors.Add(MakeActor(boardRoot, "Shadow " + i, Point(pos) + new Vector2(0, -29), new Vector2(62, 78) * Mathf.Min(1, step.x / 83), i));
            }
            var playerPos = moving ? motion.From : board.Player;
            playerActor = MakeActor(boardRoot, "Player", Point(playerPos) + new Vector2(0, -29), new Vector2(62, 78) * Mathf.Min(1, step.x / 83));
            if (moving)
            {
                float t = Mathf.Clamp01(moveTime / moveDuration), eased = t * t * (3 - 2 * t);
                PlaceActor(playerActor, Lerp(motion.From, motion.To, eased), Mathf.Sin(t * Mathf.PI) * 16);
                for (int i = 0; i < shadowActors.Count; i++)
                    PlaceActor(shadowActors[i], Lerp(motion.ShadowFrom[i], motion.ShadowTo[i], eased), motion.ShadowFrom[i] == motion.ShadowTo[i] ? 0 : Mathf.Sin(t * Mathf.PI) * 12);
            }
        }

        private void DrawHud()
        {
            if (mobileLayout)
            {
                Label("0" + (levelIndex + 1), new Rect(60, 100, 280, 105), 76, Ink);
                Label(levels[levelIndex].Title, new Rect(65, 200, 300, 45), 28, Mint);
                Bar(new Rect(68, 265, 50, 2), Gold);
                int acquired = totalCrystals - board.Crystals.Count;
                for (int i = 0; i < totalCrystals; i++) MakeArt(content, "Inventory Crystal", i < acquired ? Glyph.Crystal : Glyph.DiamondOutline, new Vector2(80 + i % 3 * 45, 315 + i / 3 * 50), Vector2.one * 34, false, i < acquired ? Mint : Hex(0x3C5B61));
                Label(feedback.Length != 0 ? feedback : "滑动移动", new Rect(60, 590, 360, 64), 28, failed ? Red : feedback.Length != 0 ? Gold : Muted);
                IconButton("select", new Vector2(1120, 95), Glyph.Grid, "返回星野");
                IconButton("help", new Vector2(1232, 95), Glyph.Help, "玩法帮助");
                IconButton("pause", new Vector2(1344, 95), Glyph.Pause, "暂停");
                IconButton("reset", new Vector2(1344, 224), Glyph.Reset, "重来");
                IconButton("up", new Vector2(1260, 480), Glyph.Up, "向上", true);
                IconButton("left", new Vector2(1140, 600), Glyph.Left, "向左", true);
                IconButton("down", new Vector2(1260, 600), Glyph.Down, "向下", true);
                IconButton("right", new Vector2(1380, 600), Glyph.Right, "向右", true);
                return;
            }
            Label("0" + (levelIndex + 1), new Rect(126, 174, 220, 105), 76, Ink);
            Label(levels[levelIndex].Title, new Rect(131, 272, 280, 45), 24, Mint);
            Bar(new Rect(133, 339, 50, 2), Gold);
            int collected = totalCrystals - board.Crystals.Count;
            for (int i = 0; i < totalCrystals; i++) MakeArt(content, "Inventory Crystal", i < collected ? Glyph.Crystal : Glyph.DiamondOutline, new Vector2(142 + i % 3 * 39, 394 + i / 3 * 45), Vector2.one * 28, false, i < collected ? Mint : Hex(0x3C5B61));
            if (feedback.Length != 0) Label(feedback, new Rect(130, 723, 280, 44), 20, failed ? Red : Gold);
            else { Label("WASD移动", new Rect(130, 716, 250, 34), 19, Muted); Label("Z重来", new Rect(130, 748, 250, 34), 19, Muted); }
            IconButton("select", new Vector2(1210, 108), Glyph.Grid, "返回星野");
            IconButton("help", new Vector2(1270, 108), Glyph.Help, "玩法帮助");
            IconButton("pause", new Vector2(1330, 108), Glyph.Pause, "暂停");
            IconButton("reset", new Vector2(1330, 213), Glyph.Reset, "重来");
            IconButton("up", new Vector2(1285, 676), Glyph.Up, "向上", true);
            IconButton("left", new Vector2(1230, 733), Glyph.Left, "向左", true);
            IconButton("down", new Vector2(1285, 733), Glyph.Down, "向下", true);
            IconButton("right", new Vector2(1340, 733), Glyph.Right, "向右", true);
        }

        private void DrawModal()
        {
            if (mobileLayout) { DrawMobileModal(); return; }
            Panel(content, "Modal Shade", new Rect(0, 0, 1440, 900), new Color(.015f, .035f, .055f, .90f), false);
            Panel(content, "Modal", new Rect(440, 220, 560, 460), Hex(0x142A33));
            Bar(new Rect(690, 220, 60, 3), Gold);
            if (modal == "help")
            {
                int page = helpPages[helpIndex]; CenterLabel(help[page][0], 275, 29, Ink);
                if (page >= 1 && page <= 4) MakeArt(content, "Rule Tile", new[] { Glyph.TileWhite, Glyph.TileGreen, Glyph.TileRed, Glyph.TileOrange }[page - 1], new Vector2(720, 415), new Vector2(120, 105), false).hits = page == 2 ? 2 : 0;
                else if (page == 5 || page == 6) { MakeActor(content, "Rule Player", new Vector2(678, 405), new Vector2(62, 78), -2); MakeActor(content, "Rule Shadow", new Vector2(768, 405), new Vector2(62, 78), -3); }
                else if (page == 7) MakeArt(content, "Rule Gate", Glyph.Portal, new Vector2(720, 420), new Vector2(85, 72));
                else { MakeArt(content, "Move Up", Glyph.Up, new Vector2(720, 377), Vector2.one * 28, false); MakeArt(content, "Move Down", Glyph.Down, new Vector2(720, 442), Vector2.one * 28, false); MakeArt(content, "Move Left", Glyph.Left, new Vector2(685, 408), Vector2.one * 28, false); MakeArt(content, "Move Right", Glyph.Right, new Vector2(755, 408), Vector2.one * 28, false); }
                CenterLabel(help[page][1], 479, 24, Mint);
                TextButton("help-next", new Rect(628, 565, 184, 60), "继续", true);
                IconButton("close", new Vector2(951, 263), Glyph.Close, "关闭");
            }
            else if (modal == "pause")
            {
                CenterLabel("暂停", 276, 34, Ink);
                TextButton("resume", new Rect(590, 360, 260, 60), "继续", true);
                TextButton("reset", new Rect(590, 440, 260, 55), "重来");
                TextButton("select", new Rect(590, 515, 260, 55), "返回");
                IconButton("sound", new Vector2(720, 620), muted ? Glyph.Muted : Glyph.Sound, "声音");
            }
            else
            {
                for (int i = 0; i < 5; i++) MakeArt(content, "Completion", Glyph.Diamond, new Vector2(656 + i * 32, 311), Vector2.one * 12, false, i <= levelIndex ? Gold : Muted);
                CenterLabel("冰台完成", 348, 38, Ink);
                MakeArt(content, "Complete Gate", Glyph.Portal, new Vector2(720, 470), new Vector2(85, 72));
                TextButton("next", new Rect(590, 540, 260, 60), "返回星野", true);
                if (modal != "final") IconButton("reset", new Vector2(720, 638), Glyph.Reset, "重来");
            }
        }

        private void DrawMobileModal()
        {
            Panel(content, "Modal Shade", new Rect(0, 0, 1440, 720), new Color(.015f, .035f, .055f, .90f), false);
            Panel(content, "Modal", new Rect(440, 90, 560, 610), Hex(0x142A33));
            Bar(new Rect(690, 90, 60, 3), Gold);
            if (modal == "help")
            {
                int page = helpPages[helpIndex]; CenterLabel(help[page][0], 140, 34, Ink);
                if (page >= 1 && page <= 4) MakeArt(content, "Rule Tile", new[] { Glyph.TileWhite, Glyph.TileGreen, Glyph.TileRed, Glyph.TileOrange }[page - 1], new Vector2(720, 310), new Vector2(120, 105), false).hits = page == 2 ? 2 : 0;
                else if (page == 5 || page == 6) { MakeActor(content, "Rule Player", new Vector2(678, 310), new Vector2(62, 78), -2); MakeActor(content, "Rule Shadow", new Vector2(768, 310), new Vector2(62, 78), -3); }
                else if (page == 7) MakeArt(content, "Rule Gate", Glyph.Portal, new Vector2(720, 310), new Vector2(85, 72));
                else { MakeArt(content, "Move Up", Glyph.Up, new Vector2(720, 270), Vector2.one * 38, false); MakeArt(content, "Move Down", Glyph.Down, new Vector2(720, 350), Vector2.one * 38, false); MakeArt(content, "Move Left", Glyph.Left, new Vector2(680, 310), Vector2.one * 38, false); MakeArt(content, "Move Right", Glyph.Right, new Vector2(760, 310), Vector2.one * 38, false); }
                CenterLabel(help[page][1], 392, 28, Mint);
                TextButton("help-next", new Rect(590, 500, 260, 96), "继续", true);
                IconButton("close", new Vector2(951, 145), Glyph.Close, "关闭");
            }
            else if (modal == "pause")
            {
                CenterLabel("暂停", 140, 38, Ink);
                TextButton("resume", new Rect(590, 245, 260, 96), "继续", true);
                TextButton("reset", new Rect(590, 355, 260, 96), "重来");
                TextButton("select", new Rect(590, 465, 260, 96), "返回");
                IconButton("sound", new Vector2(720, 630), muted ? Glyph.Muted : Glyph.Sound, "声音");
            }
            else
            {
                for (int i = 0; i < 5; i++) MakeArt(content, "Completion", Glyph.Diamond, new Vector2(656 + i * 32, 200), Vector2.one * 12, false, i <= levelIndex ? Gold : Muted);
                CenterLabel("冰台完成", 240, 38, Ink);
                MakeArt(content, "Complete Gate", Glyph.Portal, new Vector2(720, 375), new Vector2(85, 72));
                TextButton("next", new Rect(590, 500, 260, 96), "返回星野", true);
                if (modal != "final") IconButton("reset", new Vector2(720, 650), Glyph.Reset, "重来");
            }
        }

        private RectTransform Layer(Transform parent, string name, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = size; return rect;
        }
        private RectTransform RectNode(Transform parent, string name, Vector2 center, Vector2 size)
        {
            var rect = Layer(parent, name, size); rect.anchoredPosition = ToLocal(center); return rect;
        }
        private Image Panel(Transform parent, string name, Rect box, Color color, bool rounded = true)
        {
            var rect = RectNode(parent, name, box.center, box.size); var image = rect.gameObject.AddComponent<Image>(); image.color = color;
            if (rounded) { image.sprite = roundSprite; image.type = Image.Type.Sliced; }
            image.raycastTarget = true; return image;
        }
        private void Bar(Rect rect, Color color) { Panel(content, "Decoration", rect, color, false).raycastTarget = false; }
        private Text Label(string value, Rect rect, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var transform = RectNode(content, "Text " + value, rect.center, rect.size); var text = transform.gameObject.AddComponent<Text>(); text.font = font; text.text = value; text.fontSize = size; text.color = color; text.alignment = alignment; text.raycastTarget = false; text.horizontalOverflow = HorizontalWrapMode.Overflow; text.verticalOverflow = VerticalWrapMode.Overflow; visibleText.Add(value); return text;
        }
        private void CenterLabel(string value, float top, int size, Color color) { Label(value, new Rect(460, top, 520, 60), size, color, TextAnchor.MiddleCenter); }
        private Button TextButton(string id, Rect rect, string title, bool primary = false)
        {
            var image = Panel(content, title, rect, primary ? Hex(0xB8DFCC) : Hex(0x152B34));
            var text = Label(title, rect, mobileLayout ? 32 : primary ? 24 : 20, primary ? Hex(0x14312E) : Ink, TextAnchor.MiddleCenter); text.transform.SetAsLastSibling();
            return RegisterButton(id, image.gameObject, () => Action(id));
        }
        private Button RegisterButton(string id, GameObject obj, UnityEngine.Events.UnityAction callback)
        {
            var button = obj.AddComponent<Button>(); var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(.85f, 1, .94f); colors.pressedColor = new Color(.65f, .8f, .76f); colors.selectedColor = new Color(.9f, 1, .91f); button.colors = colors; button.onClick.AddListener(callback); buttons[id] = button; return button;
        }
        private void IconButton(string id, Vector2 point, Glyph glyph, string accessibleName, bool arrow = false)
        {
            if (glyph == Glyph.Help) visibleText.Add("?"); // The mesh-drawn question mark also consumes one character.
            float target = mobileLayout ? (arrow ? 112 : 96) : 48;
            var image = Panel(content, accessibleName, new Rect(point.x - target * .5f, point.y - target * .5f, target, target), arrow ? Hex(0x142832) : new Color(0, 0, 0, .001f));
            MakeArt(content, accessibleName + " Icon", glyph, point, Vector2.one * (mobileLayout ? (arrow ? 52 : 48) : (arrow ? 27 : 34)), false, Muted);
            RegisterButton(id, image.gameObject, () => Action(id));
        }
        private VectorGraphic MakeArt(Transform parent, string name, Glyph glyph, Vector2 point, Vector2 size, bool animate = true, Color? tint = null)
        {
            var rect = RectNode(parent, name, point, size); var art = rect.gameObject.AddComponent<VectorGraphic>(); art.raycastTarget = false; art.Set(glyph, 0, true, Time.unscaledTime, tint); if (animate) animated.Add(art); return art;
        }
        // actor: -1 为棋盘主角，0 及以上为影子；-2/-3 为帮助页的静态示例。
        private RectTransform MakeActor(Transform parent, string name, Vector2 point, Vector2 size, int actor = -1)
        {
            bool shadow = actor >= 0 || actor == -3;
            if (avatarSprite == null)
                return MakeArt(parent, name, shadow ? Glyph.Shadow : Glyph.Player, point, size).rectTransform;
            var rect = RectNode(parent, name, point, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.color = shadow ? new Color(.28f, .46f, .55f, .9f) : Color.white;
            image.sprite = avatarSprite;
            avatarGraphics.Add(new AvatarGraphic { image = image, actor = actor });
            RefreshAvatarGraphics();
            return rect;
        }

        private void RefreshAvatarGraphics()
        {
            foreach (var graphic in avatarGraphics)
            {
                int actor = graphic.actor;
                int direction = actor >= 0 ? shadowDirections[actor] : actor == -1 ? avatarDirection : 0;
                bool walking = moving && (actor == -1 ? motion.From != motion.To :
                    actor >= 0 && motion.ShadowFrom[actor] != motion.ShadowTo[actor]);
                graphic.image.sprite = SampleAvatar(direction, walking);
            }
        }

        private Sprite SampleAvatar(int direction, bool walking)
        {
            if (avatarSampler == null) return avatarSprite;
            string suffix = AvatarDirections[Mathf.Clamp(direction, 0, AvatarDirections.Length - 1)];
            if (!avatarClips.TryGetValue((walking ? "Walk" : "Idle") + suffix, out var clip))
                avatarClips.TryGetValue("Walk" + suffix, out clip);
            if (clip == null) return avatarSprite;
            float phase = walking && clip.length > 0f ? Mathf.Repeat(moveTime * avatarPlaybackSpeed, clip.length) : 0f;
            clip.SampleAnimation(avatarSampler.gameObject, phase);
            avatarSampler.enabled = false;
            return avatarSampler.sprite != null ? avatarSampler.sprite : avatarSprite;
        }

        private static int Facing(GridPos from, GridPos to, int previous)
        {
            if (from == to) return previous;
            // 棋盘行向下递增，和世界坐标的 Y 朝向相反。
            return to.X != from.X ? (to.X > from.X ? 3 : 2) : (to.Y > from.Y ? 0 : 1);
        }

        private void PlaceActor(RectTransform actor, Vector2 grid, float hop)
        {
            if (actor != null) actor.anchoredPosition = ToLocal(origin + grid * step + new Vector2(0, -29 - hop));
        }
        private Vector2 Point(GridPos pos) { return origin + new Vector2(pos.X, pos.Y) * step; }
        private Vector2 ToLocal(Vector2 point) { return new Vector2(point.x - referenceSize.x * .5f, referenceSize.y * .5f - point.y); }
        private static Vector2 Lerp(GridPos a, GridPos b, float t) { return Vector2.Lerp(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), t); }
        private static Color Hex(uint value) { return new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255); }
        private static Glyph TileGlyph(char type) { switch (type) { case 'g': return Glyph.TileGreen; case 'o': return Glyph.TileOrange; case 'r': return Glyph.TileRed; default: return Glyph.TileWhite; } }
        private static Color TileColor(char type) { switch (type) { case 'g': return Hex(0x6BA88A); case 'o': return Hex(0xD8A75D); case 'r': return Hex(0xCF5B62); case 'e': return Gold; default: return Hex(0xD3DDD9); } }
        private static int CountCharacters(string value) { int n = 0; for (int i = 0; i < value.Length; i++) if (!char.IsWhiteSpace(value, i)) { n++; if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) i++; } return n; }

        private Sprite RoundedSprite()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false); tex.name = "Procedural Rounded Panel"; tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float dx = Mathf.Max(0, Mathf.Abs(x - 31.5f) - 20), dy = Mathf.Max(0, Mathf.Abs(y - 31.5f) - 20); tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(12 - Mathf.Sqrt(dx * dx + dy * dy)))); }
            tex.Apply(false, true); return Sprite.Create(tex, new Rect(0, 0, 64, 64), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 16);
        }

        private void SpawnBurst(Vector2 point, Color color, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var art = MakeArt(effects, "Particle", Glyph.Diamond, point, Vector2.one * UnityEngine.Random.Range(3, 8), false, color);
                particles.Add(new Particle { rect = art.rectTransform, art = art, start = point, velocity = UnityEngine.Random.insideUnitCircle * speed, duration = UnityEngine.Random.Range(.35f, 1f), size = art.rectTransform.sizeDelta.x });
            }
        }
        private void UpdateParticles()
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i]; p.age += Time.unscaledDeltaTime;
                if (p.age >= p.duration || p.rect == null) { if (p.rect != null) Destroy(p.rect.gameObject); particles.RemoveAt(i); continue; }
                p.rect.anchoredPosition = ToLocal(p.start + p.velocity * p.age + new Vector2(0, 90 * p.age * p.age));
                p.rect.localScale = Vector3.one * (1 - p.age / p.duration * .5f); p.art.color = new Color(1, 1, 1, 1 - p.age / p.duration);
            }
        }
        private void ClearParticles() { foreach (var p in particles) if (p.rect != null) Destroy(p.rect.gameObject); particles.Clear(); }
    }

    /// <summary>One native UI mesh for the night gradient, star field and hairline frame.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NightBackdrop : MaskableGraphic
    {
        public override Texture mainTexture => Texture2D.whiteTexture;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var rect = GetPixelAdjustedRect();
            AddQuad(vh, new Rect(rect.x, rect.y, rect.width, rect.height * .5f), new Color32(8, 15, 27, 255), new Color32(17, 36, 45, 255));
            AddQuad(vh, new Rect(rect.x, 0, rect.width, rect.height * .5f), new Color32(17, 36, 45, 255), new Color32(8, 15, 27, 255));
            var random = new System.Random(77310);
            for (int i = 0; i < 120; i++) { float x = (float)random.NextDouble() * 1440 - 720, y = (float)random.NextDouble() * 900 - 450; var c = new Color(.65f, .85f, .86f, (float)random.NextDouble() * .18f + .04f); AddQuad(vh, new Rect(x, y, 1.3f, 1.3f), c, c); }
            var line = new Color(.4f, .6f, .62f, .13f); AddQuad(vh, new Rect(-670, 386, 1340, 1), line, line); AddQuad(vh, new Rect(-670, -386, 1340, 1), line, line);
        }
        private static void AddQuad(VertexHelper vh, Rect r, Color bottom, Color top)
        {
            int n = vh.currentVertCount; vh.AddVert(new Vector3(r.xMin, r.yMin), bottom, Vector2.zero); vh.AddVert(new Vector3(r.xMax, r.yMin), bottom, Vector2.zero); vh.AddVert(new Vector3(r.xMax, r.yMax), top, Vector2.zero); vh.AddVert(new Vector3(r.xMin, r.yMax), top, Vector2.zero); vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3);
        }
    }
}
