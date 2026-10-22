using Perception.Senses;
using Perception.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>弹丸实际受伤后的轻闪（所有场景均不显示伤害浮字）；只读生命事件，短暂染红已接线的角色图，不管理伤害、暂停或玩家形体。</summary>
    [DisallowMultipleComponent]
    public sealed class ProjectileHitPresenter : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private SenseController _senses;
        [SerializeField] private Transform _player;
        [SerializeField] private Camera _camera;
        [Tooltip("常驻的 Screen Space Overlay 画布；浮字偏移按 CanvasScaler 参考像素计算。")]
        [SerializeField] private Canvas _canvas;
        [SerializeField] private Image _flash;
        [SerializeField] private TMP_Text _damageLabel;
        [Tooltip("普通关卡仅当受伤时已开启视觉才显示；结局挑战关闭此限制。")]
        [SerializeField] private bool _requireVision = true;
        [SerializeField] private Color _flashColor = new Color(1f, .16f, .12f, .12f);
        [SerializeField, Min(0f)] private float _flashSeconds = .22f;
        [SerializeField] private Color _numberColor = new Color(1f, .69f, .57f, 1f);
        [SerializeField, Min(0f)] private float _numberSeconds = .55f;
        [SerializeField] private Vector2 _offset = new Vector2(0f, 45f);
        [SerializeField, Min(0f)] private float _risePixels = 30f;
        [Tooltip("可选：原角色图片，仅在受击时短暂染红；不改材质、形体或显隐。")]
        [SerializeField] private SpriteRenderer _characterRenderer;
        [SerializeField] private Color _characterHitColor = new Color(1f, .24f, .20f, 1f);
        private Color _characterOriginalColor;
        private bool _characterTinted;
        private Health _listenedHealth;

        private float _elapsed;
        private bool _showing;

        private void Awake() => Clear();

        private void OnEnable()
        {
            Clear();

            _listenedHealth = _health;
            if (_listenedHealth == null) return;
            _listenedHealth.Damaged += OnDamaged;
            _listenedHealth.Revived += Clear;
        }

        private void OnDisable()
        {
            if (_listenedHealth != null)
            {
                _listenedHealth.Damaged -= OnDamaged;
                _listenedHealth.Revived -= Clear;
                _listenedHealth = null;
            }
            Clear();
        }

        private void OnDamaged(int actualDamage, Health.DamageSource source)
        {
            if (!isActiveAndEnabled || source != Health.DamageSource.Projectile || actualDamage <= 0 ||
                (_requireVision && (_senses == null || !_senses.IsEnabled(SenseKind.Vision)))) return;
            // 只采样受伤当时的视觉。致死后原流程关闭感官，已触发的短反馈仍可自然淡出。
            if (_characterRenderer != null && !_characterTinted)
            {
                _characterOriginalColor = _characterRenderer.color;
                _characterTinted = true;
            }
            _elapsed = 0f; _showing = true;
            // 旧浮字引用保留用于清理已有场景，不再写字或启用。
            Refresh();

        }

        private void Update()
        {
            if (!_showing) return;
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _flashSeconds) { Clear(); return; }
            Refresh();
        }

        private void Refresh()
        {
            if (_characterTinted && _characterRenderer != null)
            {
                Color hit = _characterHitColor;
                hit.a = _characterOriginalColor.a;
                _characterRenderer.color = Color.Lerp(hit, _characterOriginalColor,
                    Mathf.Clamp01(_elapsed / Mathf.Max(.001f, _flashSeconds)));
            }
            if (_flash != null)
            {
                Color color = _flashColor;
                color.a *= Mathf.Clamp01(1f - _elapsed / Mathf.Max(.001f, _flashSeconds));
                _flash.color = color;
                _flash.enabled = _elapsed < _flashSeconds;
            }

        }

        public void Clear()
        {
            if (_characterTinted && _characterRenderer != null) _characterRenderer.color = _characterOriginalColor;
            _characterTinted = false;
            _showing = false; _elapsed = 0f;
            if (_flash != null)
            {
                _flash.raycastTarget = false;
                _flash.enabled = false;
            }
            if (_damageLabel != null)
            {
                _damageLabel.raycastTarget = false;
                _damageLabel.enabled = false;
                _damageLabel.text = string.Empty;
            }
        }
    }
}
