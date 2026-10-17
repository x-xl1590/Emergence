using UnityEngine;
using UnityEngine.UI;

namespace Perception.Level01
{
    /// <summary>万花筒拼合前的固定中心点；白外缘使黑底阶段也可读，不创建额外纹理。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ComicCenterPointGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Disc(vh, 11f, new Color(1,1,1,color.a));
            Disc(vh, 5.5f, new Color(0,0,0,color.a));
        }
        private static void Disc(VertexHelper vh, float radius, Color tint)
        {
            const int segments=24;
            int center=vh.currentVertCount;
            vh.AddVert(Vector3.zero,tint,Vector2.zero);
            for(int i=0;i<=segments;i++)
            {
                float angle=i*Mathf.PI*2/segments;
                vh.AddVert(new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius,0),tint,Vector2.zero);
                if(i>0)vh.AddTriangle(center,center+i,center+i+1);
            }
        }
    }
}
