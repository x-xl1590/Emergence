using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Level01
{
    /// <summary>只变形第三页的地面贴图网格；建筑、喷泉与独立人物不参与旋转。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ComicCourtyardFloorGraphic : MaskableGraphic
    {
        private const float PageWidth = 1080f, PageHeight = 1625f, GroundForeshortening = .62f;
        private static readonly Vector2 Center = new Vector2(750, 500);
        // 原图逻辑坐标，从左上角开始。四个凸区避开喷泉、墙面与远处建筑。
        private static readonly Vector2[][] FloorRegions =
        {
            new[] { new Vector2(235,535), new Vector2(420,275), new Vector2(640,125), new Vector2(970,100),
                new Vector2(1000,350), new Vector2(970,680), new Vector2(870,715), new Vector2(250,715) },
            new[] { new Vector2(770,760), new Vector2(985,785), new Vector2(1030,1050), new Vector2(855,1060) },
            new[] { new Vector2(855,1060), new Vector2(1030,1050), new Vector2(975,1330), new Vector2(860,1340) },
            new[] { new Vector2(860,1340), new Vector2(975,1330), new Vector2(920,1625), new Vector2(830,1625) }
        };
        private sealed class Tile
        {
            public Vector2[] Source, Projected;
            public Vector2 Direction, Hinge;
            public float Distance, Lift;
            public bool Anchored;
        }
        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly List<Vector2[]> _surround = new List<Vector2[]>();
        private Texture _texture;
        private float _time, _spinDegrees, _liftDegrees;
        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;
        public int TileCount => _tiles.Count;
        public float SpinAngle { get; private set; }
        public float MaximumLift { get; private set; }

        public void Initialize(Texture texture)
        {
            _texture = texture;
            raycastTarget = false;
            if (_tiles.Count == 0) BuildPieces();
            SetMaterialDirty();
            SetVerticesDirty();
        }

        /// <summary>沿用漫画的非缩放时钟，不创建 Update、协程或共享材质。</summary>
        public void SetPose(float elapsed, float spinDegrees, float liftDegrees)
        {
            _time = Mathf.Max(0, elapsed);
            _spinDegrees = Mathf.Clamp(spinDegrees, 0, 540);
            _liftDegrees = Mathf.Clamp(liftDegrees, 0, 85);
            SpinAngle = _spinDegrees * (Ease((_time - 1f) / 3.2f) + (28f/360f) * Ease((_time - 4.2f) / 1.8f));
            MaximumLift = 0;
            foreach (Tile tile in _tiles)
            {
                tile.Lift = tile.Anchored ? 0 : _liftDegrees * Ease((_time - 3f - Mathf.Clamp01(tile.Distance / 1400f) * 1.15f) / 1.8f);
                MaximumLift = Mathf.Max(MaximumLift, tile.Lift);
            }
            SetVerticesDirty();
        }

        private void BuildPieces()
        {
            // 大块错缝铺装，保留原画 UV；切口只是几何，不修改或重画原 PNG。
            const float stepX = 158f, stepY = 118f;
            for (int row = 0; row < 14; row++)
            {
                float offset = row % 2 == 0 ? 0 : stepX * .5f;
                for (int col = -1; col < 7; col++)
                {
                    float x = col * stepX + offset, y = row * stepY;
                    Vector2[] cell = { new Vector2(x,y), new Vector2(x+stepX,y), new Vector2(x+stepX,y+stepY), new Vector2(x,y+stepY) };
                    foreach (var region in FloorRegions)
                    {
                        var polygon = new List<Vector2>(cell);
                        for (int edge = 0; edge < region.Length && polygon.Count >= 3; edge++)
                            polygon = Clip(polygon, region[edge], region[(edge+1)%region.Length], true);
                        if (polygon.Count < 3 || Area(polygon) < 160) continue;
                        Vector2 center = Ground(new Vector2(x+stepX*.5f, y+stepY*.5f));
                        Vector2 direction = center.sqrMagnitude < 1 ? Vector2.up : center.normalized;
                        float minimum = float.MaxValue;
                        foreach (var point in polygon) minimum = Mathf.Min(minimum, Vector2.Dot(Ground(point)-center,direction));
                        _tiles.Add(new Tile { Source=polygon.ToArray(), Projected=new Vector2[polygon.Count],
                            Direction=direction, Hinge=center+direction*minimum, Distance=center.magnitude,
                            Anchored=center.magnitude<145 });
                    }
                }
            }
            // 原画中不属于地面的部分再覆盖一遍，防止旋转面片切碎或擦掉喷泉与墙体。
            var remaining = new List<List<Vector2>> { new List<Vector2> { Vector2.zero, new Vector2(PageWidth,0),
                new Vector2(PageWidth,PageHeight), new Vector2(0,PageHeight) } };
            foreach (var region in FloorRegions)
            {
                var next = new List<List<Vector2>>();
                foreach (var polygon in remaining)
                {
                    var inside = polygon;
                    for (int edge = 0; edge < region.Length && inside.Count >= 3; edge++)
                    {
                        var outside = Clip(inside,region[edge],region[(edge+1)%region.Length],false);
                        if (outside.Count >= 3) next.Add(outside);
                        inside = Clip(inside,region[edge],region[(edge+1)%region.Length],true);
                    }
                }
                remaining = next;
            }
            foreach (var polygon in remaining) _surround.Add(polygon.ToArray());
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_texture == null || _time < .95f) return;
            float spin = SpinAngle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(spin), sin = Mathf.Sin(spin);
            float seams = Ease((_time-1f)/.7f);
            Color voidColor = new Color(.08f,.08f,.10f,seams * .92f) * color;
            foreach (var region in FloorRegions) Polygon(vh,region,region,voidColor);
            foreach (Tile tile in _tiles)
            {
                float angle = tile.Lift * Mathf.Deg2Rad;
                float liftCos = Mathf.Cos(angle), liftSin = Mathf.Sin(angle);
                float amount = Mathf.InverseLerp(0,85,tile.Lift);
                for (int i = 0; i < tile.Source.Length; i++)
                {
                    Vector2 p = Ground(tile.Source[i]);
                    float radial = Vector2.Dot(p-tile.Hinge,tile.Direction);
                    Vector2 flat = p + tile.Direction * (radial * (liftCos-1) + amount*amount*35);
                    float height = radial * liftSin + amount*amount*50;
                    if (!tile.Anchored) flat = new Vector2(flat.x*cos-flat.y*sin,flat.x*sin+flat.y*cos);
                    tile.Projected[i] = new Vector2(Center.x+flat.x,Center.y-flat.y*GroundForeshortening-height*.95f);
                }
                // 先画薄的背面厚度，再画带原线稿的正面；翻到高角度时仍能看清向上立起的边。
                if (tile.Lift > .1f)
                {
                    for (int i = 0; i < tile.Projected.Length; i++)
                    {
                        int next = (i+1)%tile.Projected.Length;
                        Vector2 a = tile.Projected[i], b = tile.Projected[next];
                        Vector2 depth = new Vector2(2,7) * amount;
                        Quad(vh,a,b,b+depth,a+depth,new Color(.1f,.1f,.12f,1)*color);
                    }
                }
                float shade = Mathf.Lerp(1f,.76f,amount);
                Polygon(vh,tile.Projected,tile.Source,new Color(shade,shade,shade,1)*color);
                for (int i = 0; i < tile.Projected.Length; i++)
                    Line(vh,tile.Projected[i],tile.Projected[(i+1)%tile.Projected.Length],1.45f*seams,new Color(.06f,.06f,.07f,seams)*color);
            }
            foreach (var polygon in _surround) Polygon(vh,polygon,polygon,color);
        }

        private void Polygon(VertexHelper vh,Vector2[] position,Vector2[] source,Color tint)
        {
            int start = vh.currentVertCount;
            for (int i = 0; i < position.Length; i++)
                vh.AddVert(Local(position[i]),tint,new Vector2(source[i].x/PageWidth,1-source[i].y/PageHeight));
            for (int i = 1; i < position.Length-1; i++) vh.AddTriangle(start,start+i,start+i+1);
        }
        private void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
        {
            int n=vh.currentVertCount;
            // 选原画空白地面 UV，背面和切边不引入新的图片依赖。
            Vector2 uv=new Vector2(.55f,.72f);
            vh.AddVert(Local(a),tint,uv);vh.AddVert(Local(b),tint,uv);vh.AddVert(Local(c),tint,uv);vh.AddVert(Local(d),tint,uv);
            vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
        }
        private void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color tint)
        {
            Vector2 edge=b-a;if(edge.sqrMagnitude<.01f||width<=0)return;
            Vector2 normal=new Vector2(-edge.y,edge.x).normalized*width*.5f;
            Quad(vh,a-normal,b-normal,b+normal,a+normal,tint);
        }
        private Vector3 Local(Vector2 source)
        {
            Rect r=rectTransform.rect;
            return new Vector3(r.xMin+source.x/PageWidth*r.width,r.yMax-source.y/PageHeight*r.height,0);
        }
        private static Vector2 Ground(Vector2 point)=>new Vector2(point.x-Center.x,(Center.y-point.y)/GroundForeshortening);
        private static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        private static List<Vector2> Clip(List<Vector2> polygon,Vector2 a,Vector2 b,bool inside)
        {
            var output=new List<Vector2>();if(polygon.Count==0)return output;
            Vector2 last=polygon[polygon.Count-1];float previous=Cross(b-a,last-a)*(inside?1:-1);
            foreach(var point in polygon)
            {
                float current=Cross(b-a,point-a)*(inside?1:-1);
                if ((current>=0)!=(previous>=0)) output.Add(Vector2.LerpUnclamped(last,point,previous/(previous-current)));
                if(current>=0)output.Add(point);
                last=point;previous=current;
            }
            return output;
        }
        private static float Area(List<Vector2> polygon)
        {
            float area=0;for(int i=0;i<polygon.Count;i++)area+=Cross(polygon[i],polygon[(i+1)%polygon.Count]);
            return Mathf.Abs(area)*.5f;
        }
        private static float Ease(float value)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(value));
    }
}
