using System;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>统一拥有 HUD 显隐和感官托盘展开状态；感官规则仍只来自原控制器。</summary>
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
        [SerializeField] private EmergenceUILayout _layout;
        private bool _expanded = true;
        private bool _leftExpanded = true;
        private bool _rightExpanded = true;
        private bool _wasTalking;

        public bool IsExpanded => _expanded;
        public bool IsLeftExpanded => _leftExpanded;
        public bool IsRightExpanded => _rightExpanded;
        public bool CanOperateTray => _player != null && _player.CanToggleSenses &&
            (_interaction == null || !_interaction.IsTalking);

        /// <summary>真实用户操作只通知一次；参数是本次操作的展开结果，自动收起不发事件。</summary>
        public event Action<bool> UserExpansionChanged;

        private void OnEnable()
        {
            if (_senses != null) _senses.Changed += OnSenseChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnSenseChanged;
        }

        // 解锁可能刚发生在交接帧，同步刷新父 CanvasGroup，避免首帧仍不可操作。
        private void OnSenseChanged(SenseChange change) => Refresh();

        public void ToggleCluster()
        {
            if (!CanOperateTray) return;
            _expanded = !_expanded;
            _leftExpanded = _rightExpanded = _expanded;
            Refresh();
            UserExpansionChanged?.Invoke(_expanded);
        }

        public void ToggleLeftTray()
        {
            if (!CanOperateTray) return;
            _leftExpanded = !_leftExpanded;
            _expanded = _leftExpanded || _rightExpanded;
            Refresh();
            UserExpansionChanged?.Invoke(_leftExpanded);
        }

        public void ToggleRightTray()
        {
            if (!CanOperateTray) return;
            _rightExpanded = !_rightExpanded;
            _expanded = _leftExpanded || _rightExpanded;
            Refresh();
            UserExpansionChanged?.Invoke(_rightExpanded);
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            bool talking = _interaction != null && _interaction.IsTalking;
            if (talking && !_wasTalking) _expanded = _leftExpanded = _rightExpanded = false;
            _wasTalking = talking;
            bool visible = _player != null && _player.isActiveAndEnabled && Time.timeScale > 0f;
            if (_gameHud != null)
            {
                _gameHud.alpha = visible ? 1f : 0f;
                _gameHud.blocksRaycasts = visible;
                _gameHud.interactable = visible;
            }
            bool anySense = _senses != null && _senses.Unlocked != SenseKind.None;
            if (_layout != null && _layout.isActiveAndEnabled)
            {
                _layout.RefreshPresentation(_expanded, _leftExpanded, _rightExpanded, talking, visible, anySense);
            }
            else
            {
                bool showSlots = _expanded && !talking;
                if (_senseSlots != null && _senseSlots.activeSelf != showSlots) _senseSlots.SetActive(showSlots);
                if (_handle != null && _handle.activeSelf != anySense) _handle.SetActive(anySense);
            }
            if (_interact != null && _interact.activeSelf == talking) _interact.SetActive(!talking);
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
