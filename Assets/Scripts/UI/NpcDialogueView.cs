using Perception.Player;
using Perception.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>对话的立绘、文字与打字机表现；交流许可、暂停和镜头均由流程负责。</summary>
    [DisallowMultipleComponent]
    public sealed class NpcDialogueView : MonoBehaviour
    {
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private GameObject _dialogueRoot;
        [SerializeField] private TMP_Text _speakerName;
        [SerializeField] private TMP_Text _line;
        [SerializeField] private TMP_Text _prompt;
        [Tooltip("可选歌者上方提示，仅接管组件列表内的 NPC；密码等底部提示保留。 ")]
        [SerializeField] private SingingNpcPromptView _npcPrompt;
        [Tooltip("共用对话流程；留空时兼容原交互控制器的文字对话。")]
        [SerializeField] private DialogueFlow _flow;
        [Tooltip("左侧主角完整立绘，按比例缩放，不裁剪。")]
        [SerializeField] private Image _playerPortrait;
        [Tooltip("右侧 NPC 立绘；独白时隐藏。")]
        [SerializeField] private Image _npcPortrait;
        [SerializeField] private TMP_Text _continueHint;
        [Tooltip("挂在对话面板根上的 CanvasGroup，用于立绘与文字一起淡入淡出。")]
        [SerializeField] private CanvasGroup _panelGroup;
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.2f;
        [Tooltip("每秒显示字符数量，暂停世界时仍按真实时间打字。")]
        [SerializeField, Min(1f)] private float _charactersPerSecond = 32f;

        private bool _halfBodyLayout;
        private Vector2 _portraitAnchorMin, _portraitAnchorMax, _portraitPivot, _portraitPosition, _portraitSize;
        private Vector3 _portraitScale;

        private float _visibleCharacters;
        private int _characterCount;
        private float _targetAlpha;
        private bool _hideAfterFade;
        public bool IsTyping { get; private set; }
        public bool IsVisible => _dialogueRoot != null && _dialogueRoot.activeSelf;

        private void Awake() => Hide();
        private void OnDisable() => Hide();

        private void Update()
        {
            if (_panelGroup != null && _flow != null)
            {
                float step = _fadeSeconds > 0f ? Time.unscaledDeltaTime / _fadeSeconds : 1f;
                _panelGroup.alpha = Mathf.MoveTowards(_panelGroup.alpha, _targetAlpha, step);
                if (_hideAfterFade && _panelGroup.alpha <= 0f) HideDialogue();
            }
            if (!IsTyping || _line == null) return;
            _visibleCharacters += Mathf.Max(1f, _charactersPerSecond) * Time.unscaledDeltaTime;
            _line.maxVisibleCharacters = Mathf.Min(_characterCount, Mathf.FloorToInt(_visibleCharacters));
            if (_line.maxVisibleCharacters >= _characterCount) CompleteLine();
        }

        private void LateUpdate()
        {
            if (_flow != null)
            {
                // 流程显式显示每句；暂停和镜头移动期间不能被旧 UI 的隐藏逻辑覆盖。
                if (_flow.IsPlaying)
                {
                    SetPrompt("");
                    return;
                }
                HideDialogue();
                SetPrompt(CanShowPrompt ? _interaction.Prompt : "");
                return;
            }

            if (_interaction == null || !_interaction.isActiveAndEnabled || Time.timeScale <= 0f)
            {
                Hide();
                return;
            }
            bool talking = _interaction.IsTalking;
            if (_dialogueRoot != null) _dialogueRoot.SetActive(talking);
            if (_panelGroup != null)
            {
                _panelGroup.alpha = talking ? 1f : 0f;
                _panelGroup.interactable = talking;
                _panelGroup.blocksRaycasts = talking;
            }
            SetText(_speakerName, talking ? _interaction.CurrentSpeaker.DisplayName : "");
            SetText(_line, _interaction.CurrentLine);
            if (_line != null) _line.maxVisibleCharacters = int.MaxValue;
            SetPrompt(_interaction.Prompt);
        }

        /// <summary>仅本次半身图使用左下完整取景；隐藏对话时归还原布局。</summary>
        public void UseHalfBodyPortrait()
        {
            if (_playerPortrait == null || _playerPortrait.sprite == null || _halfBodyLayout) return;
            var rect = _playerPortrait.rectTransform;
            _portraitAnchorMin = rect.anchorMin; _portraitAnchorMax = rect.anchorMax;
            _portraitPivot = rect.pivot; _portraitPosition = rect.anchoredPosition;
            _portraitSize = rect.sizeDelta; _portraitScale = rect.localScale;
            _halfBodyLayout = true;
            float width = rect.parent is RectTransform parent ? parent.rect.width * 0.25f : 480f;
            width = Mathf.Max(1f, width);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(12f, 0f);
            rect.sizeDelta = new Vector2(width, width * _playerPortrait.sprite.rect.height / _playerPortrait.sprite.rect.width);
            rect.localScale = Vector3.one;
        }

        private void RestorePortraitLayout()
        {
            if (!_halfBodyLayout || _playerPortrait == null) return;
            var rect = _playerPortrait.rectTransform;
            rect.anchorMin = _portraitAnchorMin; rect.anchorMax = _portraitAnchorMax;
            rect.pivot = _portraitPivot; rect.anchoredPosition = _portraitPosition;
            rect.sizeDelta = _portraitSize; rect.localScale = _portraitScale;
            _halfBodyLayout = false;
        }

        public void ShowLine(DialogueLine line, string playerName, Sprite playerPortrait,
            string npcName, Sprite npcPortrait, bool monologue)
        {
            line = line ?? new DialogueLine(DialogueSpeaker.Player, "");
            bool playerSpeaking = monologue || line.Speaker == DialogueSpeaker.Player;
            bool firstLine = _dialogueRoot != null && !_dialogueRoot.activeSelf;
            if (_dialogueRoot != null) _dialogueRoot.SetActive(true);
            _hideAfterFade = false;
            _targetAlpha = 1f;
            if (_panelGroup != null)
            {
                if (firstLine) _panelGroup.alpha = _fadeSeconds > 0f ? 0f : 1f;
                _panelGroup.interactable = true;
                _panelGroup.blocksRaycasts = true;
            }
            SetPrompt("");
            SetText(_speakerName, playerSpeaking ? playerName : npcName);
            SetPortrait(_playerPortrait, playerSpeaking && line.Portrait != null ? line.Portrait : playerPortrait,
                true, playerSpeaking);
            SetPortrait(_npcPortrait, !playerSpeaking && line.Portrait != null ? line.Portrait : npcPortrait,
                !monologue, !playerSpeaking);

            _visibleCharacters = 0f;
            _characterCount = 0;
            if (_line != null)
            {
                // 只在换句时重建文字；逐帧仅改变可见字符数，支持 TMP 富文本。
                _line.text = line.Text;
                _line.maxVisibleCharacters = int.MaxValue;
                _line.ForceMeshUpdate(true);
                _characterCount = _line.textInfo.characterCount;
                _line.maxVisibleCharacters = 0;
            }
            IsTyping = _characterCount > 0;
            UpdateContinueHint();
        }

        public void CompleteLine()
        {
            IsTyping = false;
            _visibleCharacters = _characterCount;
            if (_line != null) _line.maxVisibleCharacters = int.MaxValue;
            UpdateContinueHint();
        }

        public void HideDialogue()
        {
            RestorePortraitLayout();
            IsTyping = false;
            _targetAlpha = 0f;
            _hideAfterFade = false;
            if (_panelGroup != null)
            {
                _panelGroup.alpha = 0f;
                _panelGroup.interactable = false;
                _panelGroup.blocksRaycasts = false;
            }
            if (_dialogueRoot != null) _dialogueRoot.SetActive(false);
        }

        public void FadeOutDialogue()
        {
            IsTyping = false;
            if (_panelGroup == null || _fadeSeconds <= 0f)
            {
                HideDialogue();
                return;
            }
            _targetAlpha = 0f;
            _hideAfterFade = true;
            _panelGroup.interactable = false;
            _panelGroup.blocksRaycasts = false;
        }

        public void Continue()
        {
            if (_flow != null) _flow.Advance();
            else if (_interaction != null) _interaction.HandleInput(true, false);
        }

        public void Close()
        {
            // 新演出必须逐句完成；保留按钮方法，避免旧场景丢失序列化事件。
            if (_flow == null && _interaction != null) _interaction.HandleInput(false, true);
        }

        private bool CanShowPrompt => _interaction != null && _interaction.isActiveAndEnabled && Time.timeScale > 0f;

        private void UpdateContinueHint()
        {
            SetText(_continueHint, (IsTyping ? "E / 点击 · 显示完整句子" : "E / 点击 · 继续"));
        }

        private static void SetPortrait(Image image, Sprite sprite, bool visible, bool speaking)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.preserveAspect = true;
            image.color = speaking ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.8f);
            image.gameObject.SetActive(visible && sprite != null);
        }

        private void SetPrompt(string text)
        {
            bool aboveNpc = false;
            if (_npcPrompt != null)
            {
                SingingNpc npc = CanShowPrompt ? _interaction.InteractionNpc : null;
                aboveNpc = _npcPrompt.Present(npc, text);
                // 模态开始或焦点转向终端时立即清掉背景提示；普通离开才淡出。
                if (!CanShowPrompt || _interaction.IsTalking ||
                    (!aboveNpc && !string.IsNullOrEmpty(text))) _npcPrompt.HideImmediately();
            }
            string bottomText = aboveNpc ? "" : text;
            SetText(_prompt, bottomText);
            if (_prompt != null) _prompt.gameObject.SetActive(!string.IsNullOrEmpty(bottomText));
        }

        private static void SetText(TMP_Text target, string text)
        {
            if (target != null && target.text != (text ?? "")) target.text = text ?? "";
        }

        private void Hide()
        {
            HideDialogue();
            SetPrompt("");
            if (_npcPrompt != null) _npcPrompt.HideImmediately();
        }
    }
}
