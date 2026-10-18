using System;
using System.Collections.Generic;
using Perception.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.Level01
{
    /// <summary>编排数据的纯表现播放器，由既有解锁流程调用 Tick；不修改感官、存档、暂停或音频。</summary>
    internal sealed class Level01CgTimelinePlayback : IDisposable
    {
        private readonly Level01CgTimeline _timeline;
        private readonly Canvas _canvas;
        private readonly RectTransform _safe;
        private readonly Image _backdrop;
        private readonly TextMeshProUGUI _caption;
        private readonly List<RawImage> _images = new List<RawImage>();
        private readonly List<Level01CgLayout.Frame> _frames = new List<Level01CgLayout.Frame>();
        public int Index { get; private set; } = -1;
        public float Elapsed { get; private set; }
        public bool Complete { get; private set; }
        public bool CommitRequested { get; private set; }
        public float BackdropOpacity { get; private set; } = 1f;
        public float Progress => Complete ? 1f : Index < 0 ? 0f : Mathf.Clamp01(Elapsed / _timeline.Shots[Index].Duration);

        public Level01CgTimelinePlayback(Level01CgTimeline timeline, Transform host, TMP_Text style)
        {
            _timeline = timeline;
            var go = new GameObject("Level01 CG Editable Timeline (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.layer = 5; go.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(go, host.gameObject.scene);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32702;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            RectTransform backdrop = Rect("Backdrop", go.transform);
            backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            _backdrop = backdrop.gameObject.AddComponent<Image>(); _backdrop.color = Color.black; _backdrop.raycastTarget = false;
            _safe = Rect("Safe Area", go.transform);
            _safe.anchorMin = Vector2.zero; _safe.anchorMax = Vector2.one;
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            RectTransform caption = Rect("CG Subtitle", _safe);
            _caption = caption.gameObject.AddComponent<TextMeshProUGUI>();
            _caption.font = style.font; _caption.fontSharedMaterial = style.fontSharedMaterial;
            _caption.fontStyle = style.fontStyle;
            _caption.alignment = TextAlignmentOptions.Center;
            _caption.enableWordWrapping = true;
            _caption.useMaxVisibleDescender = false;
            _caption.overflowMode = TextOverflowModes.Overflow;
            _caption.raycastTarget = false;
            _caption.color = timeline.SubtitleColor;
            _caption.fontSize = timeline.SubtitleSize;
            Canvas.ForceUpdateCanvases();
            Enter(_timeline.NextEnabled(-1));
        }

        public void Tick(float delta)
        {
            if (Complete || _canvas == null) return;
            if (float.IsNaN(delta) || float.IsInfinity(delta)) return;
            Elapsed += Mathf.Max(0f, delta);
            if (Elapsed >= _timeline.Shots[Index].Duration)
            {
                // 每帧最多推进一项；即使帧率骤降，下一张的字幕仍从零开始得到真实一帧。
                Enter(_timeline.NextEnabled(Index));
            }
            Render();
        }
        private void Enter(int index)
        {
            Index = index; Elapsed = 0f;
            if (index < 0)
            {
                Complete = true; BackdropOpacity = 0f;
                _canvas.gameObject.SetActive(false); return;
            }
            var shot = _timeline.Shots[index];
            CommitRequested |= shot.CommitVision;
            _caption.text = shot.Quotes ? NarrativeQuotation.Wrap(shot.Subtitle) : shot.Subtitle;
            _caption.maxVisibleCharacters = int.MaxValue;
            _caption.ForceMeshUpdate();
            _caption.transform.SetAsLastSibling();
            Render();
        }
        private void Render()
        {
            if (Complete) return;
            Rect safe = Screen.safeArea;
            _safe.anchorMin = new Vector2(safe.xMin / Mathf.Max(1, Screen.width), safe.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(safe.xMax / Mathf.Max(1, Screen.width), safe.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            Rect screen = new Rect(0, 0, Mathf.Max(1f, _safe.rect.width), Mathf.Max(1f, _safe.rect.height));
            var shot = _timeline.Shots[Index];
            BackdropOpacity = shot.Animation == Level01CgTimeline.Effect.RevealWorld ? 1f - Level01CgLayout.Ease(Elapsed / shot.Duration) : 1f;
            _backdrop.color = new Color(0, 0, 0, BackdropOpacity);
            Level01CgLayout.Build(_timeline, Index, Elapsed, screen, _frames);
            while (_images.Count < _frames.Count)
            {
                var rect = Rect("CG Layer " + (_images.Count + 1), _safe);
                var image = rect.gameObject.AddComponent<RawImage>(); image.raycastTarget = false;
                _images.Add(image);
            }
            for (int i = 0; i < _images.Count; i++)
            {
                var image = _images[i]; image.gameObject.SetActive(i < _frames.Count);
                if (i >= _frames.Count) continue;
                var frame = _frames[i]; image.texture = frame.Texture; image.uvRect = frame.Uv;
                image.color = new Color(1, 1, 1, frame.Alpha);
                Position(image.rectTransform, frame.Destination);
            }
            Rect caption = shot.Animation == Level01CgTimeline.Effect.Black
                ? new Rect(screen.width * .12f, screen.height * .35f, screen.width * .76f, screen.height * .3f)
                : Level01CgLayout.CaptionRect(screen);
            Position(_caption.rectTransform, caption);
            _caption.maxVisibleCharacters = Level01CgSubtitleReveal.VisibleCharacters(_timeline, shot, Elapsed, _caption.textInfo.characterCount);
            _caption.alpha = Level01CgLayout.Alpha(shot, Elapsed);
            _caption.transform.SetAsLastSibling();
        }
        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            return rect;
        }
        private static void Position(RectTransform rect, Rect position)
        {
            rect.anchoredPosition = new Vector2(position.x, -position.y);
            rect.sizeDelta = position.size;
        }
        public void Dispose()
        {
            if (_canvas == null) return;
            _canvas.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(_canvas.gameObject);
            else UnityEngine.Object.DestroyImmediate(_canvas.gameObject);
        }
    }
}
