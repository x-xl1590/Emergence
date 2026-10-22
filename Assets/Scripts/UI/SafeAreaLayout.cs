using UnityEngine;

namespace Perception.UI
{
    /// <summary>把全屏父节点下的 UI 锚点映射到安全区；不管理显隐、输入或暂停。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaLayout : MonoBehaviour
    {
        [Tooltip("本全屏节点的直接子对象。只填写操作或文字根，不填写全屏黑幕、背景，也不要重复填写父子对象。")]
        [SerializeField] private RectTransform[] _targets = new RectTransform[0];

        private AnchorState[] _states;
        private Rect _lastArea;
        private Vector2 _lastScreen;
        private bool _applied;

        private struct AnchorState
        {
            public RectTransform Target;
            public Vector2 Min;
            public Vector2 Max;
        }

        private void OnEnable()
        {
            _states = new AnchorState[_targets.Length];
            for (int i = 0; i < _targets.Length; i++)
            {
                RectTransform target = _targets[i];
                if (target == null) continue;
                if (target.parent != transform)
                {
                    Debug.LogError("安全区目标必须是当前全屏节点的直接子对象。", target);
                    continue;
                }
                _states[i] = new AnchorState { Target = target, Min = target.anchorMin, Max = target.anchorMax };
            }
            _applied = false;
            Refresh();
        }

        // LateUpdate 不依赖 timeScale；暂停菜单打开时及左右横屏切换后仍更新布局。
        private void LateUpdate() => Refresh();

        private void Refresh() => ApplySafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height));

        private void ApplySafeArea(Rect area, Vector2 screen)
        {
            if (_states == null || screen.x <= 0f || screen.y <= 0f) return;
            if (area.width <= 0f || area.height <= 0f) area = new Rect(Vector2.zero, screen);
            if (_applied && area == _lastArea && screen == _lastScreen) return;
            _lastArea = area;
            _lastScreen = screen;
            _applied = true;
            Vector2 min = new Vector2(Mathf.Clamp01(area.xMin / screen.x), Mathf.Clamp01(area.yMin / screen.y));
            Vector2 max = new Vector2(Mathf.Clamp01(area.xMax / screen.x), Mathf.Clamp01(area.yMax / screen.y));
            foreach (AnchorState state in _states)
            {
                if (state.Target == null) continue;
                // 永远从启用时的原锚点计算，避免屏幕旋转或反复刷新后累计缩小。
                // 保留尺寸、像素边距和位置，让 Inspector 排版继续作为唯一来源。
                state.Target.anchorMin = min + Vector2.Scale(max - min, state.Min);
                state.Target.anchorMax = min + Vector2.Scale(max - min, state.Max);
            }
        }

        private void OnDisable()
        {
            if (_states == null) return;
            foreach (AnchorState state in _states)
            {
                if (state.Target == null) continue;
                state.Target.anchorMin = state.Min;
                state.Target.anchorMax = state.Max;
            }
            _states = null;
            _applied = false;
        }
    }
}
