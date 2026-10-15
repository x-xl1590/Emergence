using Perception.Player;
using Perception.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>每次载入场景创建移动端操作层，桌面默认不创建。无需改动场景及存档身份。</summary>
    public sealed class MobileControls : MonoBehaviour
    {
        private PlayerController _player;
        private OpeningSequenceController _opening;
        private DialogueFlow _dialogue;
        private MobileStick _stick;
        private Button _interact;
        private bool _hasInteraction;
        private static Sprite _circle;

        private static Sprite Circle()
        {
            if (_circle != null) return _circle;
            // 编辑器内置皮肤不保证进入 Player，使用自有的轻量圆形 UI 纹理。
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Mobile Control Circle";
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size * .5f, size * .5f));
                    pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(size * .5f - distance));
                }
            texture.SetPixels(pixels); texture.Apply(false, true);
            _circle = Sprite.Create(texture, new UnityEngine.Rect(0, 0, size, size), new Vector2(.5f,.5f), 100, 0, SpriteMeshType.FullRect);
            return _circle;
        }

        public static bool Enabled => Application.isMobilePlatform ||
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mobilePreview") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            MobileInput.Clear();
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }
        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }
        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            MobileInput.Clear();
            if (!Enabled) return;
            foreach (var canvas in FindObjectsOfType<Canvas>(true))
            {
                if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                // 演出黑幕保持全屏；只有可交互菜单与 HUD 使用安全区。
                if (canvas.name != "Game HUD" && canvas.name != "UI" && !canvas.name.StartsWith("50_UI")) continue;
                var existingScaler = canvas.GetComponent<CanvasScaler>();
                if (existingScaler != null && existingScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                    existingScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                var children = new Transform[canvas.transform.childCount];
                for (int i = 0; i < children.Length; i++) children[i] = canvas.transform.GetChild(i);
                var safe = Rect("Mobile Safe Area", canvas.transform);
                safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.sizeDelta = Vector2.zero;
                foreach (var child in children) child.SetParent(safe, false);
                safe.gameObject.AddComponent<MobileSafeArea>();
            }
            var player = FindObjectOfType<PlayerController>(true);
            if (player == null) return;
            var root = new GameObject("Mobile Controls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvasRoot = root.GetComponent<Canvas>();
            canvasRoot.renderMode = RenderMode.ScreenSpaceOverlay; canvasRoot.sortingOrder = 150;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var safeRoot = Rect("Safe Area", root.transform);
            safeRoot.anchorMin = Vector2.zero; safeRoot.anchorMax = Vector2.one; safeRoot.sizeDelta = Vector2.zero;
            safeRoot.gameObject.AddComponent<MobileSafeArea>();
            var control = root.AddComponent<MobileControls>();
            control._player = player; control._opening = FindObjectOfType<OpeningSequenceController>(true);
            control._dialogue = FindObjectOfType<DialogueFlow>(true);
            control._hasInteraction = player.GetComponent<InteractionController>() != null;
            var pad = Rect("Move", safeRoot); pad.anchorMin = pad.anchorMax = Vector2.zero;
            pad.anchoredPosition = new Vector2(210, 210); pad.sizeDelta = new Vector2(260, 260);
            var background = pad.gameObject.AddComponent<Image>();
            background.sprite = Circle();
            background.color = new Color(.85f,.80f,.65f,.22f);
            control._stick = pad.gameObject.AddComponent<MobileStick>();
            var knob = Rect("Direction", pad); knob.sizeDelta = new Vector2(84,84);
            var knobImage = knob.gameObject.AddComponent<Image>(); knobImage.sprite = background.sprite;
            knobImage.color = new Color(.94f,.88f,.70f,.7f); knobImage.raycastTarget = false;
            control._stick.Knob = knob;
            var action = Rect("Interact", safeRoot); action.anchorMin = action.anchorMax = new Vector2(1,0);
            action.anchoredPosition = new Vector2(-180,300); action.sizeDelta = new Vector2(150,150);
            var actionImage = action.gameObject.AddComponent<Image>(); actionImage.sprite = background.sprite;
            actionImage.color = new Color(.25f,.27f,.28f,.85f);
            control._interact = action.gameObject.AddComponent<Button>();
            control._interact.targetGraphic = actionImage;
            control._interact.onClick.AddListener(() =>
            {
                if (control._dialogue != null && control._dialogue.IsPlaying) control._dialogue.Advance();
                else if (control._player != null && control._player.isActiveAndEnabled && Time.timeScale > 0f) MobileInput.Interact();
            });
            var label = Rect("Label", action); label.anchorMin = Vector2.zero; label.anchorMax = Vector2.one; label.sizeDelta = Vector2.zero;
            var text = label.gameObject.AddComponent<TextMeshProUGUI>(); text.text = "交互"; text.fontSize = 34;
            text.color = new Color(.94f,.88f,.70f);
            text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        }
        private void Update()
        {
            bool talking = _dialogue != null && _dialogue.IsPlaying;
            bool opening = _opening != null && _opening.isActiveAndEnabled && !_opening.PreludeBlocked &&
                _opening.State != null && (_opening.State.CurrentPhase == OpeningSequenceState.Phase.Waiting ||
                _opening.State.CurrentPhase == OpeningSequenceState.Phase.Rising ||
                _opening.State.CurrentPhase == OpeningSequenceState.Phase.Recoil ||
                _opening.State.CurrentPhase == OpeningSequenceState.Phase.Breaking);
            bool moving = !talking && Time.timeScale > 0f && ((_player != null && _player.isActiveAndEnabled) || opening);
            _stick.gameObject.SetActive(moving);
            _interact.gameObject.SetActive(!talking && _hasInteraction && _player != null &&
                _player.isActiveAndEnabled && Time.timeScale > 0f);
        }
        private void OnDestroy() => MobileInput.Clear();
    }
}
