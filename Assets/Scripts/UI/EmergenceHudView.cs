using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>HUD 的布局显隐与生命表现；感官状态仍只来自 SenseController。</summary>
    [DefaultExecutionOrder(200)]
    public sealed class EmergenceHudView : MonoBehaviour
    {
        [SerializeField] private PlayerController _player;
        [SerializeField] private SenseController _senses;
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private Health _health;
        [SerializeField] private CanvasGroup _gameHud;
        [SerializeField] private GameObject _senseSlots;
        [SerializeField] private GameObject _handle;
        [SerializeField] private GameObject _interact;
        [SerializeField] private Image _handleImage;
        [SerializeField] private Sprite _handleExpanded;
        [SerializeField] private Sprite _handleCollapsed;
        [SerializeField] private Image _lifeFill;
        [SerializeField] private Image _lifeGlow;
        private bool _expanded = true;
        private bool _wasTalking;
        public bool IsExpanded => _expanded;

        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnSenseChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
        }

        // 解锁/切换可能刚发生在流程交接帧；与按钮同一事件刷新父 CanvasGroup，避免首帧仍不可交互。
        private void OnSenseChanged(SenseChange change) => Refresh();

        public void ToggleCluster()
        {
            if (_player == null || !_player.CanToggleSenses || (_interaction != null && _interaction.IsTalking)) return;
            _expanded = !_expanded;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            bool talking = _interaction != null && _interaction.IsTalking;
            if (talking && !_wasTalking) _expanded = false;
            _wasTalking = talking;
            bool visible = _player != null && _player.isActiveAndEnabled && Time.timeScale > 0f;
            if (_gameHud != null)
            {
                _gameHud.alpha = visible ? 1f : 0f;
                _gameHud.blocksRaycasts = visible;
                _gameHud.interactable = visible;
            }
            bool showSlots = _expanded && !talking;
            if (_senseSlots != null && _senseSlots.activeSelf != showSlots) _senseSlots.SetActive(showSlots);
            if (_interact != null && _interact.activeSelf == talking) _interact.SetActive(!talking);
            bool anySense = _senses != null && _senses.Unlocked != SenseKind.None;
            if (_handle != null && _handle.activeSelf != anySense) _handle.SetActive(anySense);
            if (_handleImage != null) _handleImage.sprite = _expanded ? _handleExpanded : _handleCollapsed;
            if (_lifeFill != null && _health != null)
            {
                float fraction = (float)_health.CurrentHealth / _health.MaxHealth;
                _lifeFill.fillAmount = fraction;
                _lifeFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            }
            if (_lifeGlow != null && _health != null)
                _lifeGlow.color = new Color(0.78f, 0.96f, 0.98f, _health.IsInvulnerable ? 0.55f + Mathf.Sin(Time.unscaledTime * 9f) * 0.2f : 1f);
        }
    }
}
