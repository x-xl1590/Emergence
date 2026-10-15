using UnityEngine;

namespace Perception.UI
{
    /// <summary>只调整界面的安全区容器，不移动相机或玩法对象。</summary>
    public sealed class MobileSafeArea : MonoBehaviour
    {
        private Rect _last;
        private Vector2Int _size;
        private void LateUpdate()
        {
            var safe = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (safe == _last && size == _size) return;
            _last = safe; _size = size;
            if (size.x <= 0 || size.y <= 0) return;
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
            rect.anchorMax = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
