using UnityEngine;
using UnityEngine.UI;

namespace Perception.Player
{
    /// <summary>不依赖贴图或后处理的屏幕边缘渐红；中心完全透明，自动适配宽高比。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LowHealthVignetteGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            const int rings = 10;
            for (int i = 0; i <= rings; i++)
            {
                float t = (float)i / rings;
                float insetX = r.width * .18f * (1 - t);
                float insetY = r.height * .18f * (1 - t);
                Color c = color; c.a *= t * t;
                vh.AddVert(new Vector3(r.xMin + insetX, r.yMin + insetY), c, Vector2.zero);
                vh.AddVert(new Vector3(r.xMin + insetX, r.yMax - insetY), c, Vector2.zero);
                vh.AddVert(new Vector3(r.xMax - insetX, r.yMax - insetY), c, Vector2.zero);
                vh.AddVert(new Vector3(r.xMax - insetX, r.yMin + insetY), c, Vector2.zero);
                if (i == 0) continue;
                int outer = i * 4, inner = outer - 4;
                for (int j = 0; j < 4; j++)
                {
                    int k = (j + 1) % 4;
                    vh.AddTriangle(inner + j, outer + j, outer + k);
                    vh.AddTriangle(inner + j, outer + k, inner + k);
                }
            }
        }
    }
}
