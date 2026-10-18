using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>
    /// 将原画中心与宽屏扩图两翼以顶点透明度衔接。仅绘制，不修改图片、时钟、输入或场景状态。
    /// 由 BadEndingCgSequence 创建和配置，随 CG 层级销毁；不需要额外材质或 Inspector 接线。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BadEndingLandscapeGraphic : RawImage
    {
        private const int FeatherSegments = 8;
        private readonly List<float> _columns = new List<float>(20);
        private float _originalHalfWidth = 1050.5f;
        private float _featherWidth = 192f;
        private bool _originalCentre;

        public void Configure(float originalWidth, float featherWidth, bool originalCentre)
        {
            _originalHalfWidth = Mathf.Max(.01f, originalWidth * .5f);
            _featherWidth = Mathf.Clamp(featherWidth, .001f, _originalHalfWidth);
            _originalCentre = originalCentre;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) return;

            // 在原画左右各 192 源像素内分段渐隐；其余中心不采样扩图，外侧不采样原画。
            // 使用同一局部坐标，使父子图即使随视差平移/等比缩放也始终在同一边界交接。
            float inner = _originalHalfWidth - _featherWidth;
            _columns.Clear();
            _columns.Add(rect.xMin);
            for (int i = 0; i <= FeatherSegments; i++)
                AddColumn(Mathf.Lerp(-_originalHalfWidth, -inner, i / (float)FeatherSegments), rect);
            for (int i = 0; i <= FeatherSegments; i++)
                AddColumn(Mathf.Lerp(inner, _originalHalfWidth, i / (float)FeatherSegments), rect);
            _columns.Add(rect.xMax);

            for (int i = 0; i < _columns.Count; i++)
            {
                float x = _columns[i];
                float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, _originalHalfWidth, Mathf.Abs(x)));
                Color vertexColor = color;
                vertexColor.a *= _originalCentre ? 1f - outside : outside;
                float u = uvRect.x + (x - rect.xMin) / rect.width * uvRect.width;
                mesh.AddVert(new Vector3(x, rect.yMin, 0f), vertexColor, new Vector2(u, uvRect.yMin));
                mesh.AddVert(new Vector3(x, rect.yMax, 0f), vertexColor, new Vector2(u, uvRect.yMax));
                if (i == 0) continue;
                int left = (i - 1) * 2;
                mesh.AddTriangle(left, left + 1, left + 3);
                mesh.AddTriangle(left + 3, left + 2, left);
            }
        }

        private void AddColumn(float x, Rect rect)
        {
            if (x > rect.xMin && x < rect.xMax && x > _columns[_columns.Count - 1] + .0001f)
                _columns.Add(x);
        }
    }
}
