using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Ending
{
    /// <summary>
    /// 固定视口内绘制有界镜像循环格，原画中心与宽屏扩图两翼共用同一格坐标及羽化。
    /// Sequence 只沿 X 向左推进，Y 固定为零，山树不纵向倒置。
    /// 横向镜像只改变相邻格采样方向，不让任何图层往返移动。
    /// 仅绘制，不修改图片、时钟、输入或场景状态，不创建或回收额外 GameObject。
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
        private bool _blendCentre;
        private Vector2 _tileSize = new Vector2(6120f, 2040f);
        private Vector2 _scroll;
        private int _recycledColumns, _recycledRows;
        public Vector2 WrappedOffset => _scroll;
        public Vector2 TileSize => _tileSize;
        public int RecycledColumns => _recycledColumns;
        public int RecycledRows => _recycledRows;
        public int VisibleTileCount { get; private set; }

        public void Configure(Vector2 tileSize, float originalWidth, float featherWidth, bool originalCentre, bool blendCentre)
        {
            tileSize = new Vector2(Mathf.Max(1f, tileSize.x), Mathf.Max(1f, tileSize.y));
            float half = Mathf.Clamp(originalWidth * .5f, .01f, tileSize.x * .5f);
            float feather = Mathf.Clamp(featherWidth, .001f, half);
            if (_tileSize == tileSize && _originalHalfWidth == half && _featherWidth == feather &&
                _originalCentre == originalCentre && _blendCentre == blendCentre) return;
            _tileSize = tileSize; _originalHalfWidth = half; _featherWidth = feather;
            _originalCentre = originalCentre; _blendCentre = blendCentre;
            SetVerticesDirty();
        }

        public void SetScroll(Vector2 offset)
        {
            // 回收一个完整格，并保留该格奇偶，保证换回有界坐标时画面和速度连续。
            int columns = Mathf.FloorToInt(offset.x / _tileSize.x + .5f);
            int rows = Mathf.FloorToInt(offset.y / _tileSize.y + .5f);
            Vector2 wrapped = offset - new Vector2(columns * _tileSize.x, rows * _tileSize.y);
            if (_scroll == wrapped && _recycledColumns == columns && _recycledRows == rows) return;
            _scroll = wrapped; _recycledColumns = columns; _recycledRows = rows; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); VisibleTileCount = 0;
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) return;
            // Sequence 保证每格至少覆盖视口；裁到视口的网格不超过 3×3，长时间播放不会增长。
            int firstX = Mathf.FloorToInt((rect.xMin - _scroll.x) / _tileSize.x + .5f);
            int firstY = Mathf.FloorToInt((rect.yMin - _scroll.y) / _tileSize.y + .5f);
            for (int row = firstY; row <= firstY + 2; row++)
                for (int column = firstX; column <= firstX + 2; column++)
                {
                    Vector2 centre = _scroll + new Vector2(column * _tileSize.x, row * _tileSize.y);
                    float left = Mathf.Max(rect.xMin, centre.x - _tileSize.x * .5f);
                    float right = Mathf.Min(rect.xMax, centre.x + _tileSize.x * .5f);
                    float bottom = Mathf.Max(rect.yMin, centre.y - _tileSize.y * .5f);
                    float top = Mathf.Min(rect.yMax, centre.y + _tileSize.y * .5f);
                    if (right <= left || top <= bottom) continue;
                    VisibleTileCount++;
                    DrawTile(mesh, centre, left, right, bottom, top,
                        ((column - _recycledColumns) & 1) != 0, ((row - _recycledRows) & 1) != 0);
                }
        }

        private void DrawTile(VertexHelper mesh, Vector2 centre, float left, float right, float bottom, float top,
            bool mirrorX, bool mirrorY)
        {
            // 两种纹理始终按同一完整格定位。中心只改变纹理映射宽度，不改变格大小或运动。
            float inner = _originalHalfWidth - _featherWidth;
            _columns.Clear(); _columns.Add(left);
            if (_blendCentre)
            {
                for (int i = 0; i <= FeatherSegments; i++)
                    AddColumn(centre.x + Mathf.Lerp(-_originalHalfWidth, -inner, i / (float)FeatherSegments), left, right);
                for (int i = 0; i <= FeatherSegments; i++)
                    AddColumn(centre.x + Mathf.Lerp(inner, _originalHalfWidth, i / (float)FeatherSegments), left, right);
            }
            _columns.Add(right);
            float vBottom = (bottom - centre.y) / _tileSize.y + .5f;
            float vTop = (top - centre.y) / _tileSize.y + .5f;
            if (mirrorY) { vBottom = 1f - vBottom; vTop = 1f - vTop; }
            vBottom = Mathf.Lerp(uvRect.yMin, uvRect.yMax, vBottom);
            vTop = Mathf.Lerp(uvRect.yMin, uvRect.yMax, vTop);
            int start = mesh.currentVertCount;

            for (int i = 0; i < _columns.Count; i++)
            {
                float x = _columns[i], localX = x - centre.x;
                float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, _originalHalfWidth, Mathf.Abs(localX)));
                Color vertexColor = color;
                if (_blendCentre) vertexColor.a *= _originalCentre ? 1f - outside : outside;
                float sampleX = mirrorX ? -localX : localX;
                float u = sampleX / (_originalCentre ? _originalHalfWidth * 2f : _tileSize.x) + .5f;
                // UV 留在原图内；透明外区不采样边缘以外，原贴图 Clamp 设置无需更改。
                u = Mathf.Lerp(uvRect.xMin, uvRect.xMax, Mathf.Clamp01(u));
                mesh.AddVert(new Vector3(x, bottom, 0f), vertexColor, new Vector2(u, vBottom));
                mesh.AddVert(new Vector3(x, top, 0f), vertexColor, new Vector2(u, vTop));
                if (i == 0) continue;
                int previous = start + (i - 1) * 2;
                mesh.AddTriangle(previous, previous + 1, previous + 3);
                mesh.AddTriangle(previous + 3, previous + 2, previous);
            }
        }

        private void AddColumn(float x, float left, float right)
        {
            if (x > left && x < right && x > _columns[_columns.Count - 1] + .0001f)
                _columns.Add(x);
        }
    }
}
