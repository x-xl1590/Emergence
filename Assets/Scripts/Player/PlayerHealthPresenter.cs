using Perception.World;
using Perception.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Player
{
    /// <summary>五滴生命与分级低血红边；只读生命，不改变角色受击闪色或世界显隐。</summary>
    [RequireComponent(typeof(Health), typeof(PlayerController))]
    public sealed class PlayerHealthPresenter : MonoBehaviour
    {
        [SerializeField, Tooltip("仅供调试查看生命；正式游玩默认关闭。")]
        private bool _showDebugHealth;
        [SerializeField] private Canvas _hudCanvas;
        [SerializeField] private Image[] _healthPips = new Image[0];
        [SerializeField] private LowHealthVignetteGraphic _vignette;
        [SerializeField] private Color _filledColor = new Color(.72f, .9f, .87f, 1f);
        [SerializeField] private Color _emptyColor = new Color(.17f, .25f, .25f, .8f);
        [SerializeField, Range(0f, 1f)] private float _twoHealthIntensity = .24f;
        [SerializeField, Range(0f, 1f)] private float _oneHealthIntensity = .64f;
        [SerializeField, Min(.01f)] private float _fadeSeconds = .25f;
        private Health _health;
        private PlayerController _player;
        private GUIStyle _style;

        private void Awake() { _health = GetComponent<Health>(); _player = GetComponent<PlayerController>(); }

        private void Update()
        {
            bool visible = _health != null && !_health.IsDead && _player != null &&
                _player.isActiveAndEnabled && Time.timeScale > 0f;
            if (_hudCanvas != null) _hudCanvas.enabled = visible;
            if (!visible) { if (_vignette != null) _vignette.SetIntensity(0f); return; }
            int current = _health.CurrentHealth;
            for (int i = 0; i < _healthPips.Length; i++)
            {
                if (_healthPips[i] == null) continue;
                _healthPips[i].enabled = i < _health.MaxHealth;
                _healthPips[i].color = i < current ? _filledColor : _emptyColor;
            }
            float target = current == 1 ? _oneHealthIntensity : current == 2 ? _twoHealthIntensity : 0f;
            if (_vignette != null)
                _vignette.SetIntensity(Mathf.MoveTowards(_vignette.Intensity, target, Time.unscaledDeltaTime / Mathf.Max(.01f, _fadeSeconds)));
        }

        private void OnDisable()
        {
            if (_hudCanvas != null) _hudCanvas.enabled = false;
            if (_vignette != null) _vignette.SetIntensity(0f);
        }

        private void OnGUI()
        {
            if (!_showDebugHealth || _player == null || !_player.isActiveAndEnabled) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            string protection = _health.IsInvulnerable ? " · 保护中" : "";
            GUI.Box(new Rect(16, 16, 190, 34), "生命 " + _health.CurrentHealth + " / " + _health.MaxHealth + protection, _style);
        }
    }
}
