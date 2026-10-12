using Perception.Player;
using Perception.World;
using UnityEngine;

namespace Perception.Level05
{
    /// <summary>数字墙只让嗅觉轨迹间接描边；拦截其碰撞金线，不改碰撞、感官或轨迹数据。</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class Level05HiddenNumberFeedback : MonoBehaviour
    {
        [SerializeField] private WallContactProbe _probe;
        [SerializeField] private WallOutline _walls;
        [SerializeField] private LineRenderer _contactLine;
        [Tooltip("四组数字的世界坐标范围，仅用于识别数字墙接触。")]
        [SerializeField] private Rect[] _numberBounds;
        private bool _suppress;
        public bool IsNumberContact => _suppress;
        private void OnEnable() { if (_probe != null) _probe.Contact += OnContact; }
        private void OnDisable() { if (_probe != null) _probe.Contact -= OnContact; _suppress = false; }
        private void OnContact(WallOutline wall, Vector2 point)
        {
            _suppress = false;
            if (wall != _walls || _numberBounds == null) return;
            foreach (Rect bounds in _numberBounds)
                if (bounds.Contains(point)) { _suppress = true; break; }
        }
        private void LateUpdate()
        {
            // 原 WallContactPresenter 已更新，渲染前只压掉数字墙的金线；普通墙反馈不变。
            if (_suppress && _contactLine != null) _contactLine.enabled = false;
        }
    }
}
