using System;
using System.Collections.Generic;
using Perception.Player;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level04
{
    /// <summary>工厂落地后三句主角独白与可移动后的章节标题；复用原会话，不管理传送或第二套暂停。</summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class FactoryArrivalStory : MonoBehaviour, ICheckpointTransferStory
    {
        [SerializeField] private LevelEnd _source;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private PlayerController _player;
        [SerializeField] private Health _health;
        [SerializeField] private DialogueFlow _flow;
        [Tooltip("仅作原会话的完成令牌；区域碰撞保持关闭，不能提前触发。")]
        [SerializeField] private DialogueTrigger _completion;
        [SerializeField] private string[] _lines = new[] { "有人吗", "（好像没人回话呢）", "（唉，还是要自己寻找离开这里的方法）" };
        [SerializeField] private string _title = "雨幕如帘，檐下幽暗";
        [SerializeField] private TMP_FontAsset _titleFont;
        [SerializeField, Min(1f)] private float _titleSize = 76f;
        [SerializeField, Min(0f)] private float _titleDelay = .35f;
        [SerializeField, Min(.1f)] private float _titleHold = 3.5f;
        [Tooltip("正确入口落地、原三句对白完整结束后显示标题；已完成对白的再次正式进入只显示标题，不重复对白。")]
        [SerializeField] private bool _showTitleAtArrival = true;
        [Tooltip("关闭入场显示时才使用的旧模式：相对入口检查点的标题区域，进入上方宽阔主厂区后播放。")]
        [SerializeField] private Rect _titleArea = new Rect(-10.13f, 20.42f, 32f, 6f);
        private bool _pending, _ownsDialogue, _waitingForTitle;
        private float _titleElapsed = -1f;
        private Canvas _titleCanvas;
        private CanvasGroup _titleFade;
        private Material _titleMaterial;
        private RectTransform _safe;
        public bool WaitingForArrival => _pending;
        public bool IsDialogueOwner => _ownsDialogue;
        public bool WaitingForTitle => _waitingForTitle;
        public bool IsTitleVisible => _titleCanvas != null && _titleCanvas.isActiveAndEnabled && _titleFade.alpha > 0f;
        public float TitleElapsed => _titleElapsed;

        private void OnEnable() { if (_health != null) _health.Died += Cancel; }
        public void OnTransferCommitted(LevelEnd source)
        {
            if (!isActiveAndEnabled || source == null || source != _source || _completion == null) return;
            if (!_completion.IsCompleted)
            { _pending = true; _waitingForTitle = false; HideTitle(); }
            else if (_showTitleAtArrival)
            {
                // 只由本次原出口成功提交排队；读档、重生和普通检查点恢复不补播。
                _pending = false;
                _waitingForTitle = true;
                HideTitle();
            }
        }
        public IEnumerable<string> GetTransferMessages(LevelEnd source, IEnumerable<string> fallback) =>
            source == _source ? Array.Empty<string>() : fallback;

        private void Update()
        {
            if (_pending)
            {
                if (_respawn == null || _player == null || _health == null || _health.IsDead ||
                    _respawn.CurrentRespawnPoint != transform) { _pending = false; return; }
                // 原传送刚归还暂停的下一次Update先接会话，先于PlayerController读取移动输入。
                if (!_respawn.IsTransitioning && !_respawn.IsRespawning && Time.timeScale > 0f && _flow != null && _completion != null)
                {
                    var lines = new List<DialogueLine>();
                    foreach (string text in _lines)
                        if (!string.IsNullOrWhiteSpace(text)) lines.Add(new DialogueLine(DialogueSpeaker.Player, text));
                    if (lines.Count != 0 && _flow.TryBeginRegion(_completion, lines.ToArray(), null, false))
                    { _pending = false; _ownsDialogue = true; }
                }
            }
            if (_ownsDialogue && (_flow == null || !_flow.IsPlaying))
            {
                _ownsDialogue = false;
                if (_completion != null && _completion.IsCompleted && _health != null && !_health.IsDead)
                { _waitingForTitle = true; }
            }
            bool readable = _player != null && _player.CanToggleSenses && _health != null && !_health.IsDead &&
                _respawn != null && !_respawn.IsTransitioning && _respawn.CurrentRespawnPoint == transform &&
                (_flow == null || !_flow.IsPlaying);
            // 三句结束先恢复移动；入场模式不要求额外行走，旧区域模式仍可显式选择。
            if (_waitingForTitle && readable &&
                (_showTitleAtArrival || _titleArea.Contains((Vector2)transform.InverseTransformPoint(_player.transform.position))))
            { _waitingForTitle = false; EnsureTitle(); _titleElapsed = 0f; }
            if (_titleElapsed < 0f || _titleCanvas == null) return;
            _titleCanvas.enabled = readable;
            if (!readable) return;
            _titleElapsed += Time.unscaledDeltaTime;
            float t = _titleElapsed - _titleDelay;
            _titleFade.alpha = t < 0f ? 0f : t < .6f ? Mathf.SmoothStep(0f, 1f, t / .6f) :
                t < .6f + _titleHold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - .6f - _titleHold) / 1f);
            Rect area = Screen.safeArea;
            _safe.anchorMin = new Vector2(area.xMin / Mathf.Max(1, Screen.width), area.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(area.xMax / Mathf.Max(1, Screen.width), area.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            if (t >= .6f + _titleHold + 1f) HideTitle();
        }

        private void EnsureTitle()
        {
            if (_titleCanvas != null) return;
            var root = new GameObject("Factory Chapter Title (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            root.layer = 5; root.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            _titleCanvas = root.GetComponent<Canvas>(); _titleCanvas.renderMode = RenderMode.ScreenSpaceOverlay; _titleCanvas.sortingOrder = 1200;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f;
            _titleFade = root.GetComponent<CanvasGroup>(); _titleFade.alpha = 0f; _titleFade.interactable = _titleFade.blocksRaycasts = false;
            var safe = new GameObject("Safe Area", typeof(RectTransform)); safe.layer = 5; safe.transform.SetParent(root.transform, false); _safe = (RectTransform)safe.transform;
            var go = new GameObject("雨幕如帘，檐下幽暗", typeof(RectTransform), typeof(TextMeshProUGUI)); go.layer = 5; go.transform.SetParent(_safe, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = new Vector2(.06f, .82f); rect.anchorMax = new Vector2(.94f, .97f); rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = go.GetComponent<TextMeshProUGUI>(); label.text = NarrativeQuotation.Wrap(_title);
            label.font = _titleFont != null ? _titleFont : TMP_Settings.defaultFontAsset;
            // 标题独占材质，关闭字库预设描边；不修改同字库的NPC或其它文字。
            _titleMaterial = new Material(label.font.material) { name = "Factory Title Smiley Gold", hideFlags = HideFlags.DontSave };
            _titleMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            // 本字库使用像素描边 shader，旧 _OutlinePixels 独立于 TMP 的 OutlineWidth。
            if (_titleMaterial.HasProperty("_OutlinePixels")) _titleMaterial.SetFloat("_OutlinePixels", 0f);
            label.fontSharedMaterial = _titleMaterial;
            label.fontSize = _titleSize; label.enableAutoSizing = false; label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center; label.color = new Color32(225, 203, 132, 255); label.raycastTarget = false;
        }
        private void HideTitle()
        {
            _titleElapsed = -1f;
            if (_titleFade != null) _titleFade.alpha = 0f;
            if (_titleCanvas != null) _titleCanvas.enabled = false;
        }
        private void Cancel()
        {
            _pending = _waitingForTitle = false;
            if (_ownsDialogue && _flow != null && _flow.IsPlaying) _flow.Cancel();
            _ownsDialogue = false; HideTitle();
        }
        private void OnDisable() { if (_health != null) _health.Died -= Cancel; Cancel(); }
        private void OnDestroy()
        {
            Cancel();
            if (_titleCanvas != null)
            { if (Application.isPlaying) Destroy(_titleCanvas.gameObject); else DestroyImmediate(_titleCanvas.gameObject); }
            if (_titleMaterial != null)
            { if (Application.isPlaying) Destroy(_titleMaterial); else DestroyImmediate(_titleMaterial); }
        }
    }
}
