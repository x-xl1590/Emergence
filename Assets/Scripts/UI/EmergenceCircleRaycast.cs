using UnityEngine;

namespace Perception.UI
{
    /// <summary>只保留圆形按钮内的点击区域，透明方形四角穿透到世界。</summary>
    [DisallowMultipleComponent]
    public sealed class EmergenceCircleRaycast : MonoBehaviour, ICanvasRaycastFilter
    {
        private RectTransform _rect;

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (_rect == null) _rect = transform as RectTransform;
            if (_rect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rect, screenPoint, eventCamera, out Vector2 local)) return false;
            Rect rect = _rect.rect;
            if (rect.width <= 0f || rect.height <= 0f) return false;
            Vector2 offset = local - rect.center;
            float x = offset.x / (rect.width * 0.5f);
            float y = offset.y / (rect.height * 0.5f);
            return x * x + y * y <= 1f;
        }
    }
}
