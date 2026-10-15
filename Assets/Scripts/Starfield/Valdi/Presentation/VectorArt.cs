using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.Starfield.Valdi.Presentation
{
    public enum Glyph
    {
        TileWhite, TileGreen, TileOrange, TileRed, Player, Shadow, Crystal,
        Portal, Sound, Muted, Pause, Reset, Grid, Help, Close, FullScreen,
        Up, Down, Left, Right, Lock, Check, Diamond, DiamondOutline
    }

    /// <summary>Resolution independent UI artwork. Its RectTransform supplies the drawing area.</summary>
    [AddComponentMenu("Valdi Shadows/Vector Graphic")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VectorGraphic : MaskableGraphic
    {
        public override Texture mainTexture => Texture2D.whiteTexture;
        public Glyph glyph;
        public int hits;
        public bool active = true;
        public float phase;
        public Color accent = new Color(0.624f, 0.882f, 0.776f, 1f);

        public void Set(Glyph value, int damage = 0, bool isActive = true,
            float animationPhase = 0f, Color? tint = null)
        {
            glyph = value;
            hits = damage;
            active = isActive;
            phase = animationPhase;
            if (tint.HasValue) accent = tint.Value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var p = new Painter(vh, GetPixelAdjustedRect(), color);
            switch (glyph)
            {
                case Glyph.TileWhite: Tile(p, White); break;
                case Glyph.TileGreen: Tile(p, Green); break;
                case Glyph.TileOrange: Tile(p, Orange); break;
                case Glyph.TileRed: Tile(p, Red); break;
                case Glyph.Player: Character(p, false); break;
                case Glyph.Shadow: Character(p, true); break;
                case Glyph.Crystal: Crystal(p); break;
                case Glyph.Portal: Portal(p); break;
                default: Icon(p); break;
            }
        }

        private static readonly Color White = Hex(0xD3DDD9);
        private static readonly Color Green = Hex(0x6BA88A);
        private static readonly Color Orange = Hex(0xD8A75D);
        private static readonly Color Red = Hex(0xCF5B62);
        private static readonly Color Ink = Hex(0xDBECE6);
        private static readonly Color Night = Hex(0x0B1C26);
        private static readonly Color Muted = Hex(0x83999E);
        private static Color Hex(uint rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f,
                (rgb & 255) / 255f, a);
        }

        private static Color Alpha(Color c, float a) { c.a *= a; return c; }

        private void Tile(Painter p, Color top)
        {
            // The small vertical extrusion keeps the platforms weightless but tangible.
            p.Ellipse(50, 9, 42, 7, Alpha(Night, 0.45f));
            p.RoundRect(6, 8, 94, 79, 10, Color.Lerp(top, Night, 0.55f));
            p.RoundRect(6, 22, 94, 93, 10, top);
            p.Line(new Vector2(17, 86), new Vector2(83, 86), 0.8f,
                Alpha(Color.Lerp(top, Color.white, 0.65f), 0.48f));
            if (glyph == Glyph.TileGreen)
            {
                var dot = Hex(0xC8E7D8);
                p.Ellipse(43, 38, 2.2f, 2.2f, hits >= 2 ? Alpha(dot, 0.18f) : dot, 16);
                p.Ellipse(57, 38, 2.2f, 2.2f, hits >= 1 ? Alpha(dot, 0.18f) : dot, 16);
                if (hits >= 2)
                {
                    var crack = Alpha(Night, 0.38f);
                    p.Stroke(new[] { V(51, 91), V(46, 72), V(57, 59), V(48, 43), V(52, 25) }, 1.6f, crack);
                    p.Stroke(new[] { V(57, 59), V(72, 64), V(79, 58) }, 1.1f, crack);
                }
            }
            else if (glyph == Glyph.TileOrange)
            {
                p.Stroke(new[] { V(50, 70), V(61, 57), V(50, 44), V(39, 57), V(50, 70) },
                    1.6f, Hex(0x8D642F));
            }
            else if (glyph == Glyph.TileRed)
            {
                var chain = Hex(0xF7B2AE);
                p.Arc(44, 57, 10, 9, -45, 290, 1.6f, chain, 30);
                p.Arc(56, 57, 10, 9, 135, 470, 1.6f, chain, 30);
                p.Line(V(45, 57), V(55, 57), 1.5f, chain);
            }
        }

        private void Character(Painter p, bool shadow)
        {
            float hover = Mathf.Sin(phase * 2.2f) * 1.2f;
            Color hood = shadow ? Hex(0x8697A0) : Hex(0x88DCE1);
            Color left = shadow ? Hex(0x70808B) : Hex(0x86D7D9);
            Color right = shadow ? Hex(0x536672) : Hex(0x5CAFB9);
            Color face = shadow ? Hex(0xA0AEB4) : Hex(0xAAEDF0);
            p.Ellipse(50, 10, 24, 6, Alpha(Night, shadow ? 0.24f : 0.35f));
            p.Ellipse(50, 73 + hover, 31, 28, Alpha(hood, 0.035f));
            p.Ellipse(50, 73 + hover, 23, 22, Alpha(hood, 0.06f));
            p.Fill(left, V(45, 66 + hover), V(23, 18), V(50, 11), V(53, 65 + hover));
            p.Fill(right, V(50, 65 + hover), V(50, 11), V(76, 19), V(56, 65 + hover));
            p.Fill(Alpha(Ink, 0.18f), V(45, 64 + hover), V(30, 20), V(37, 18), V(49, 62 + hover));
            p.Ellipse(50, 76 + hover, 17, 17, hood, 44);
            p.Ellipse(50, 76 + hover, 14, 14, face, 40);
            p.Fill(Alpha(hood, 0.75f), V(37, 86 + hover), V(42, 92 + hover),
                V(50, 95 + hover), V(58, 91 + hover), V(63, 86 + hover));
            Color eye = shadow ? Hex(0x31434F) : Hex(0x24505C);
            p.Ellipse(44, 77 + hover, 1.5f, 2, eye, 12);
            p.Ellipse(56, 77 + hover, 1.5f, 2, eye, 12);
            p.Line(V(49, 69 + hover), V(51, 69 + hover), 1, Alpha(eye, 0.4f));
            if (shadow)
            {
                p.Ellipse(50, 74 + hover, 5, 2, Alpha(Hex(0xD2DBDE), 0.22f));
            }
        }

        private void Crystal(Painter p)
        {
            float bob = Mathf.Sin(phase * 2f) * 2.3f;
            float pulse = 0.9f + Mathf.Sin(phase * 1.7f) * 0.1f;
            Color mint = accent;
            p.Ellipse(50, 48 + bob, 48, 47, Alpha(mint, 0.018f * pulse), 64);
            p.Ellipse(50, 48 + bob, 36, 36, Alpha(mint, 0.025f * pulse), 64);
            p.Ellipse(50, 48 + bob, 24, 25, Alpha(mint, 0.035f * pulse), 48);
            p.Ellipse(50, 9, 16, 3, Alpha(Night, 0.2f));
            p.Fill(Color.Lerp(mint, Color.white, 0.45f), V(50, 82 + bob), V(27, 51 + bob), V(50, 51 + bob));
            p.Fill(Color.Lerp(mint, Color.white, 0.18f), V(50, 82 + bob), V(50, 51 + bob), V(73, 51 + bob));
            p.Fill(Color.Lerp(mint, Night, 0.12f), V(27, 51 + bob), V(50, 18 + bob), V(50, 51 + bob));
            p.Fill(Color.Lerp(mint, Night, 0.32f), V(50, 51 + bob), V(50, 18 + bob), V(73, 51 + bob));
            p.Line(V(50, 79 + bob), V(30, 52 + bob), 0.65f, Alpha(Ink, 0.8f));
        }

        private void Portal(Painter p)
        {
            Color c = active ? accent : Hex(0x557886);
            if (active)
            {
                p.Ellipse(50, 47, 48, 38, Alpha(c, 0.025f), 64);
                p.Ellipse(50, 47, 35, 28, Alpha(c, 0.04f), 64);
            }
            float turn = phase * (active ? 9 : 3);
            for (int i = 0; i < 14; i++)
            {
                float a = i * (360f / 14f) + turn;
                p.Arc(50, 44, 42, 28, a, a + 11, 1.1f, Alpha(c, 0.85f), 4);
            }
            p.Arc(50, 44, 30, 20, -30 - turn, 83 - turn, 0.65f, Alpha(c, 0.35f), 22);
            p.Arc(50, 44, 30, 20, 150 - turn, 263 - turn, 0.65f, Alpha(c, 0.35f), 22);
            var star = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (90 + i * 36) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? 21 : 8.7f;
                star[i] = V(50 + Mathf.Cos(a) * r, 45 + Mathf.Sin(a) * r);
            }
            p.Fill(c, star);
            if (active) p.Ellipse(50, 46, 3, 3, Alpha(Ink, 0.8f), 16);
        }

        private void Icon(Painter p)
        {
            Color c = accent;
            const float w = 4;
            switch (glyph)
            {
                case Glyph.Pause:
                    p.RoundRect(28, 20, 38, 80, 1.5f, c);
                    p.RoundRect(62, 20, 72, 80, 1.5f, c);
                    break;
                case Glyph.Grid:
                    foreach (int x in new[] { 20, 58 })
                        foreach (int y in new[] { 20, 58 }) p.RoundRect(x, y, x + 22, y + 22, 1, c);
                    break;
                case Glyph.Reset:
                    p.Arc(50, 47, 30, 30, 62, 368, 3.2f, c, 48);
                    p.Fill(c, V(47, 86), V(47, 64), V(68, 75));
                    break;
                case Glyph.Close:
                    p.Line(V(26, 26), V(74, 74), w, c);
                    p.Line(V(26, 74), V(74, 26), w, c);
                    break;
                case Glyph.Check:
                    p.Stroke(new[] { V(18, 48), V(40, 26), V(81, 74) }, 5, c);
                    break;
                case Glyph.Up: p.Fill(c, V(50, 73), V(29, 32), V(71, 32)); break;
                case Glyph.Down: p.Fill(c, V(50, 27), V(29, 68), V(71, 68)); break;
                case Glyph.Left: p.Fill(c, V(27, 50), V(68, 71), V(68, 29)); break;
                case Glyph.Right: p.Fill(c, V(73, 50), V(32, 71), V(32, 29)); break;
                case Glyph.Diamond:
                    p.Fill(c, V(50, 85), V(83, 50), V(50, 15), V(17, 50));
                    break;
                case Glyph.DiamondOutline:
                    p.Stroke(new[] { V(50, 85), V(83, 50), V(50, 15), V(17, 50), V(50, 85) }, 2.7f, c);
                    break;
                case Glyph.Lock:
                    p.Arc(50, 62, 18, 23, 0, 180, 5, c, 30);
                    p.Line(V(32, 62), V(32, 48), 5, c);
                    p.Line(V(68, 62), V(68, 48), 5, c);
                    p.RoundRect(22, 18, 78, 58, 5, c);
                    p.Ellipse(50, 40, 4, 4, Alpha(Night, 0.8f), 16);
                    p.Line(V(50, 39), V(50, 30), 4, Alpha(Night, 0.8f));
                    break;
                case Glyph.Help:
                    p.Arc(50, 50, 36, 36, 0, 360, 2.5f, c, 64);
                    p.Cubic(V(38, 62), V(39, 78), V(69, 78), V(66, 60), 3.3f, c);
                    p.Cubic(V(66, 60), V(65, 52), V(50, 52), V(50, 42), 3.3f, c);
                    p.Line(V(50, 42), V(50, 38), 3.3f, c);
                    p.Ellipse(50, 27, 2.4f, 2.4f, c, 16);
                    break;
                case Glyph.FullScreen:
                    p.Stroke(new[] { V(18, 62), V(18, 82), V(38, 82) }, 3.3f, c);
                    p.Stroke(new[] { V(62, 82), V(82, 82), V(82, 62) }, 3.3f, c);
                    p.Stroke(new[] { V(82, 38), V(82, 18), V(62, 18) }, 3.3f, c);
                    p.Stroke(new[] { V(38, 18), V(18, 18), V(18, 38) }, 3.3f, c);
                    break;
                case Glyph.Sound:
                case Glyph.Muted:
                    p.Fill(c, V(17, 37), V(31, 37), V(52, 19), V(52, 81), V(31, 63), V(17, 63));
                    if (glyph == Glyph.Sound)
                    {
                        p.Arc(51, 50, 19, 22, -52, 52, 3, c, 22);
                        p.Arc(51, 50, 32, 36, -52, 52, 3, c, 26);
                    }
                    else
                    {
                        p.Line(V(66, 35), V(84, 65), 3.5f, c);
                        p.Line(V(66, 65), V(84, 35), 3.5f, c);
                    }
                    break;
            }
        }

        private static Vector2 V(float x, float y) { return new Vector2(x, y); }

        /// <summary>Small mesh painter with a transparent fringe for smooth, texture-free edges.</summary>
        private sealed class Painter
        {
            private readonly VertexHelper mesh;
            private readonly Rect bounds;
            private readonly Color tint;
            private readonly float unit;

            public Painter(VertexHelper mesh, Rect bounds, Color tint)
            {
                this.mesh = mesh; this.bounds = bounds; this.tint = tint;
                unit = Mathf.Min(bounds.width, bounds.height) / 100f;
            }

            private Vector2 P(Vector2 p)
            {
                return new Vector2(bounds.x + bounds.width * p.x * 0.01f,
                    bounds.y + bounds.height * p.y * 0.01f);
            }

            private void Vertex(Vector2 p, Color c)
            {
                var v = UIVertex.simpleVert;
                v.position = p; v.color = c * tint; v.uv0 = Vector2.zero;
                mesh.AddVert(v);
            }

            public void Fill(Color c, params Vector2[] path)
            {
                int count = path.Length;
                if (count < 3) return;
                int first = mesh.currentVertCount;
                Vector2 center = Vector2.zero;
                var points = new Vector2[count];
                float signedArea = 0;
                for (int i = 0; i < count; i++)
                {
                    points[i] = P(path[i]); center += points[i];
                    var next = path[(i + 1) % count];
                    signedArea += path[i].x * next.y - next.x * path[i].y;
                }
                center /= count;
                Vertex(center, c);
                for (int i = 0; i < count; i++) Vertex(points[i], c);
                for (int i = 0; i < count; i++)
                    mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % count);

                // Half a screen unit fringe removes stair stepping on circles and diagonal edges.
                float aa = Mathf.Max(0.42f, unit * 0.6f);
                Color clear = c; clear.a = 0;
                for (int i = 0; i < count; i++)
                {
                    Vector2 before = (points[i] - points[(i + count - 1) % count]).normalized;
                    Vector2 after = (points[(i + 1) % count] - points[i]).normalized;
                    Vector2 n1 = signedArea >= 0 ? new Vector2(before.y, -before.x) : new Vector2(-before.y, before.x);
                    Vector2 n2 = signedArea >= 0 ? new Vector2(after.y, -after.x) : new Vector2(-after.y, after.x);
                    Vector2 normal = (n1 + n2).normalized;
                    float corner = Mathf.Max(0.4f, Vector2.Dot(normal, n2));
                    Vertex(points[i] + normal * (aa / corner), clear);
                }
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % count;
                    mesh.AddTriangle(first + 1 + i, first + 1 + count + i, first + 1 + j);
                    mesh.AddTriangle(first + 1 + j, first + 1 + count + i, first + 1 + count + j);
                }
            }

            public void Ellipse(float x, float y, float rx, float ry, Color c, int segments = 40)
            {
                var pts = new Vector2[segments];
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2 / segments;
                    pts[i] = V(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry);
                }
                Fill(c, pts);
            }

            public void RoundRect(float x1, float y1, float x2, float y2, float radius, Color c)
            {
                radius = Mathf.Min(radius, Mathf.Min(x2 - x1, y2 - y1) * 0.5f);
                var pts = new Vector2[28];
                for (int corner = 0; corner < 4; corner++)
                {
                    float cx = corner == 0 || corner == 3 ? x2 - radius : x1 + radius;
                    float cy = corner < 2 ? y2 - radius : y1 + radius;
                    for (int i = 0; i < 7; i++)
                    {
                        float a = (corner * 90 + i * 15) * Mathf.Deg2Rad;
                        pts[corner * 7 + i] = V(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius);
                    }
                }
                Fill(c, pts);
            }

            public void Line(Vector2 a, Vector2 b, float width, Color c)
            {
                Vector2 d = (b - a).normalized;
                Vector2 n = V(-d.y, d.x) * width * 0.5f;
                Fill(c, a - n, b - n, b + n, a + n);
            }

            public void Stroke(IList<Vector2> points, float width, Color c)
            {
                for (int i = 1; i < points.Count; i++) Line(points[i - 1], points[i], width, c);
                for (int i = 1; i < points.Count - 1; i++)
                    Ellipse(points[i].x, points[i].y, width * 0.5f, width * 0.5f, c, 12);
            }

            public void Arc(float x, float y, float rx, float ry, float start, float end,
                float width, Color c, int segments = 32)
            {
                Vector2 last = V(x + Mathf.Cos(start * Mathf.Deg2Rad) * rx,
                    y + Mathf.Sin(start * Mathf.Deg2Rad) * ry);
                for (int i = 1; i <= segments; i++)
                {
                    float a = Mathf.Lerp(start, end, i / (float)segments) * Mathf.Deg2Rad;
                    Vector2 next = V(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry);
                    Line(last, next, width, c);
                    last = next;
                }
            }

            public void Cubic(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float width, Color color)
            {
                Vector2 last = a;
                for (int i = 1; i <= 20; i++)
                {
                    float t = i / 20f, u = 1 - t;
                    Vector2 next = u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d;
                    Line(last, next, width, color); last = next;
                }
            }
        }
    }
}
