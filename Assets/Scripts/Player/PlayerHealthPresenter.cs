using Perception.UI;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>原型生命反馈，仅绘制 UI，不改变角色图片或世界显隐。</summary>
    [RequireComponent(typeof(Health), typeof(PlayerController))]
    public sealed class PlayerHealthPresenter : MonoBehaviour
    {
        [Tooltip("主场景已绑定 Canvas 生命视图；旧测试场景默认仍使用原型绘制。")]
        [SerializeField] private bool _useCanvasView;
        private Health _health;
        private PlayerController _player;
        private GUIStyle _style;
        private void Awake() { _health = GetComponent<Health>(); _player = GetComponent<PlayerController>(); }
        private void OnGUI()
        {
            if (_useCanvasView) return;
            if (!_player.isActiveAndEnabled) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.box) { font = EmergenceUIFont.Font, fontSize = 16, alignment = TextAnchor.MiddleCenter };
            string protection = _health.IsInvulnerable ? " · 保护中" : "";
            GUI.Box(new Rect(16, 16, 190, 34), "生命 " + _health.CurrentHealth + " / " + _health.MaxHealth + protection, _style);
        }
    }
}
