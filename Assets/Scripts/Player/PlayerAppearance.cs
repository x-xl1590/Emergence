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
        [Tooltip("角色图片子节点，只切换渲染显隐，不停用其 Animator 或角色逻辑。")]
        [SerializeField] private SpriteRenderer _renderer;
        [Tooltip("角色的初始 Sprite；已接动画时后续帧由 Animator 控制，缺少图片时保留菱形。")]
        [SerializeField] private Sprite _visionSprite;
        [SerializeField] private Material _spriteMaterial;
        [Tooltip("仅调整图片大小，不改变玩家碰撞箱。图片原始世界尺寸由导入设置的 PPU 决定。")]
        [SerializeField, Min(0.01f)] private float _spriteScale = 1f;
        [Tooltip("图片相对玩家中心的位置，可用于对齐脚底或身体中心。")]
        [SerializeField] private Vector2 _spriteOffset;

        public SpriteRenderer CharacterRenderer => _renderer;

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
                Transform visual = transform.Find("Character Sprite");
                if (visual != null) _renderer = visual.GetComponent<SpriteRenderer>();
                if (_renderer == null)
                {
                    var child = new GameObject("Character Sprite", typeof(SpriteRenderer));
                    child.transform.SetParent(transform, false);
                    _renderer = child.GetComponent<SpriteRenderer>();
                    _renderer.sortingOrder = 12;
                }
            }
            if (_spriteMaterial != null) _renderer.sharedMaterial = _spriteMaterial;
            if (_renderer.sprite == null) _renderer.sprite = _visionSprite;
            _senses.Changed += OnChanged;
            Refresh();
        }

        private void OnDisable()
        {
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
            bool showSprite = _senses.IsEnabled(SenseKind.Vision) && _renderer.sprite != null;
            // SpriteRenderer.sprite 由 Animator 驱动，感官切换不能把它反写回正面初帧。
            _renderer.transform.localPosition = _spriteOffset;
            _renderer.transform.localScale = Vector3.one * _spriteScale;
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
