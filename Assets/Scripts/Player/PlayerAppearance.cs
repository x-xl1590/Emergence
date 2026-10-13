using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>根据视觉状态切换角色图片与菱形，不改变移动、碰撞和感官规则。</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAppearance : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private DiamondVisual _diamond;
        [Tooltip("开启视觉时显示的角色 Sprite；未设置时仍显示菱形，避免主角消失。")]
        [SerializeField] private Sprite _visionSprite;
        [SerializeField] private Material _spriteMaterial;
        [Tooltip("仅调整图片大小，不改变玩家碰撞箱。图片原始世界尺寸由导入设置的 PPU 决定。")]
        [SerializeField, Min(0.01f)] private float _spriteScale = 1f;
        [Tooltip("图片相对玩家中心的位置，可用于对齐脚底或身体中心。")]
        [SerializeField] private Vector2 _spriteOffset;
        [Tooltip("可指定已有角色图片子对象；留空时沿用原来的运行时创建方式。")]
        [SerializeField] private SpriteRenderer _renderer;
        private Animator _spriteAnimator;
        private Vector2 _presentationScale = Vector2.one;

        public void SetUnlockCompression(float amount)
        {
            _presentationScale = new Vector2(1f + amount * 0.4f, 1f - amount);
            if (_renderer != null) _renderer.transform.localScale = new Vector3(_presentationScale.x, _presentationScale.y, 1f) * _spriteScale;
            if (_diamond != null) _diamond.PresentationScale = _presentationScale;
        }

        private void OnEnable()
        {
            if (_senses == null || _diamond == null)
            {
                Debug.LogError("PlayerAppearance 缺少感官状态或菱形引用。", this);
                enabled = false;
                return;
            }
            if (_renderer == null)
            {
                var child = new GameObject("Character Sprite", typeof(SpriteRenderer));
                child.transform.SetParent(transform, false);
                _renderer = child.GetComponent<SpriteRenderer>();
                _renderer.sortingOrder = 12;
                if (_spriteMaterial != null) _renderer.sharedMaterial = _spriteMaterial;
            }
            _spriteAnimator = _renderer.GetComponent<Animator>();
            _senses.Changed += OnChanged;
            Refresh();
        }

        private void OnDisable()
        {
            SetUnlockCompression(0f);
            if (_senses != null) _senses.Changed -= OnChanged;
            if (_renderer != null) _renderer.enabled = false;
            if (_diamond != null) _diamond.enabled = true;
        }

        private void OnChanged(SenseChange change)
        {
            if (change.Kind == SenseKind.Vision) Refresh();
        }

        public void Refresh()
        {
            if (!isActiveAndEnabled || _renderer == null) return;
            bool showSprite = _senses.IsEnabled(SenseKind.Vision) && _visionSprite != null;
            // 动画只改 sprite，感官只改显隐；切换视觉不能把动画帧改回静态图。
            if (_renderer.sprite == null || _spriteAnimator == null || _spriteAnimator.runtimeAnimatorController == null)
                _renderer.sprite = _visionSprite;
            _renderer.transform.localPosition = _spriteOffset;
            _renderer.transform.localScale = new Vector3(_presentationScale.x, _presentationScale.y, 1f) * _spriteScale;
            _renderer.enabled = showSprite;
            _diamond.enabled = !showSprite;
        }

        private void OnValidate()
        {
            _spriteScale = Mathf.Max(0.01f, _spriteScale);
            if (Application.isPlaying) Refresh();
        }

        private void Reset()
        {
            _senses = GetComponent<SenseController>();
            _diamond = GetComponent<DiamondVisual>();
        }
    }
}
