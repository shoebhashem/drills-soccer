using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>A UI graphic that draws simple shapes (circles, rings, polygons, lines, rounded boxes)
    /// into one mesh, in its own local units. The drill views draw in metres and scale the parent,
    /// so one redraw is one mesh no matter how much is on the pitch.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class VectorGraphic : MaskableGraphic
    {
        /// <summary>Adds a VectorGraphic with the CanvasRenderer every graphic needs.</summary>
        public static VectorGraphic Add(GameObject go)
        {
            if (go.GetComponent<CanvasRenderer>() == null) go.AddComponent<CanvasRenderer>();
            return go.AddComponent<VectorGraphic>();
        }

        readonly List<UIVertex> _verts = new List<UIVertex>();
        readonly List<int> _tris = new List<int>();

        public int VertexCount => _verts.Count;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void Clear()
        {
            _verts.Clear();
            _tris.Clear();
            SetVerticesDirty();
        }

        public void Commit() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int i = 0; i < _verts.Count; i++) vh.AddVert(_verts[i]);
            for (int i = 0; i + 2 < _tris.Count; i += 3) vh.AddTriangle(_tris[i], _tris[i + 1], _tris[i + 2]);
        }

        int V(Vector2 p, Color32 c)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = p;
            v.color = c;
            _verts.Add(v);
            return _verts.Count - 1;
        }

        void T(int a, int b, int c)
        {
            _tris.Add(a);
            _tris.Add(b);
            _tris.Add(c);
        }

        static int Segments(float r) => Mathf.Clamp(Mathf.RoundToInt(10f + r * 6f), 14, 40);

        public void Circle(Vector2 c, float r, Color color, int seg = 0)
        {
            if (r <= 0f || color.a <= 0f) return;
            if (seg <= 0) seg = Segments(r);
            Color32 col = color;
            int center = V(c, col), first = _verts.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                V(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, col);
            }
            for (int i = 0; i < seg; i++) T(center, first + i, first + (i + 1) % seg);
        }

        /// <summary>A ring centred on radius <paramref name="r"/>, <paramref name="width"/> thick.</summary>
        public void Ring(Vector2 c, float r, float width, Color color, int seg = 0)
        {
            if (r <= 0f || width <= 0f || color.a <= 0f) return;
            if (seg <= 0) seg = Segments(r);
            Color32 col = color;
            float r0 = Mathf.Max(0f, r - width / 2f), r1 = r + width / 2f;
            int first = _verts.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                V(c + d * r0, col);
                V(c + d * r1, col);
            }
            for (int i = 0; i < seg; i++)
            {
                int a0 = first + i * 2, a1 = a0 + 1, b0 = first + ((i + 1) % seg) * 2, b1 = b0 + 1;
                T(a0, a1, b1);
                T(a0, b1, b0);
            }
        }

        /// <summary>A filled convex polygon.</summary>
        public void Polygon(IList<Vector2> pts, Color color)
        {
            if (pts == null || pts.Count < 3 || color.a <= 0f) return;
            Color32 col = color;
            int first = _verts.Count;
            for (int i = 0; i < pts.Count; i++) V(pts[i], col);
            for (int i = 1; i + 1 < pts.Count; i++) T(first, first + i, first + i + 1);
        }

        public void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1e-5f || width <= 0f || color.a <= 0f) return;
            Vector2 n = new Vector2(-d.y, d.x) / len * (width / 2f);
            Color32 col = color;
            int i0 = V(a - n, col), i1 = V(a + n, col), i2 = V(b + n, col), i3 = V(b - n, col);
            T(i0, i1, i2);
            T(i0, i2, i3);
        }

        /// <summary>A line through points, with round joins and ends. With <paramref name="dash"/> above 0 it is dashed.</summary>
        public void Polyline(IList<Vector2> pts, float width, Color color, float dash = 0f, float gap = 0f, bool roundEnds = true)
        {
            if (pts == null || pts.Count < 2 || color.a <= 0f) return;
            float r = width / 2f;
            int seg = 10;
            if (dash <= 0f)
            {
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Line(pts[i], pts[i + 1], width, color);
                    if (i > 0 || roundEnds) Circle(pts[i], r, color, seg);
                }
                if (roundEnds) Circle(pts[pts.Count - 1], r, color, seg);
                return;
            }
            // Dashes run along the whole path, carrying across corners. Each piece (a dash or a
            // gap) has a length left; no modulo, so float error can't stall the walk.
            if (gap <= 0f) gap = dash;
            bool on = true;
            float left = dash;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                float len = Vector2.Distance(a, b);
                if (len < 1e-5f) continue;
                float u = 0f;
                int guard = 0;
                while (u < len && guard++ < 4000)
                {
                    float take = Mathf.Min(left, len - u);
                    if (on)
                    {
                        Vector2 p = Vector2.Lerp(a, b, u / len), q = Vector2.Lerp(a, b, (u + take) / len);
                        Line(p, q, width, color);
                        if (roundEnds)
                        {
                            Circle(p, r, color, seg);
                            Circle(q, r, color, seg);
                        }
                    }
                    u += take;
                    left -= take;
                    if (left <= 1e-4f)
                    {
                        on = !on;
                        left = on ? dash : gap;
                    }
                }
            }
        }

        /// <summary>A closed outline around a polygon.</summary>
        public void Outline(IList<Vector2> pts, float width, Color color)
        {
            if (pts == null || pts.Count < 2) return;
            var loop = new List<Vector2>(pts) { pts[0] };
            Polyline(loop, width, color);
        }

        public void RoundRect(Vector2 c, Vector2 size, float radius, Color color)
        {
            if (color.a <= 0f) return;
            Polygon(RoundRectPoints(c, size, radius), color);
        }

        public static List<Vector2> RoundRectPoints(Vector2 c, Vector2 size, float radius)
        {
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(size.x, size.y) / 2f);
            var pts = new List<Vector2>();
            float hx = size.x / 2f - radius, hy = size.y / 2f - radius;
            Vector2[] corners = { new Vector2(hx, hy), new Vector2(-hx, hy), new Vector2(-hx, -hy), new Vector2(hx, -hy) };
            const int per = 6;
            for (int k = 0; k < 4; k++)
            {
                for (int i = 0; i <= per; i++)
                {
                    float a = (k * 90f + i * 90f / per) * Mathf.Deg2Rad;
                    pts.Add(c + corners[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            }
            return pts;
        }

        /// <summary>An arrow head whose tip is at <paramref name="tip"/>, pointing along <paramref name="dir"/>.</summary>
        public void Arrowhead(Vector2 tip, Vector2 dir, float length, float halfWidth, Color color)
        {
            if (dir.sqrMagnitude < 1e-8f) return;
            dir.Normalize();
            Vector2 n = new Vector2(-dir.y, dir.x);
            Vector2 back = tip - dir * length;
            Polygon(new[] { tip, back + n * halfWidth, back - n * halfWidth }, color);
        }

        /// <summary>Clips a convex polygon to a circle (approximated), for the patches cut by a ball's edge.</summary>
        public static List<Vector2> ClipToCircle(IList<Vector2> poly, Vector2 c, float r, int seg = 32)
        {
            var output = new List<Vector2>(poly);
            for (int k = 0; k < seg && output.Count > 0; k++)
            {
                float a0 = k * Mathf.PI * 2f / seg, a1 = (k + 1) * Mathf.PI * 2f / seg;
                Vector2 e0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, e1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                var input = output;
                output = new List<Vector2>();
                for (int i = 0; i < input.Count; i++)
                {
                    Vector2 p = input[i], q = input[(i + 1) % input.Count];
                    bool pin = Inside(p, e0, e1), qin = Inside(q, e0, e1);
                    if (pin) output.Add(p);
                    if (pin != qin) output.Add(Intersect(p, q, e0, e1));
                }
            }
            return output;
        }

        static bool Inside(Vector2 p, Vector2 a, Vector2 b) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) >= 0f;

        static Vector2 Intersect(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
        {
            Vector2 r = q - p, s = b - a;
            float den = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(den) < 1e-9f) return p;
            float t = ((a.x - p.x) * s.y - (a.y - p.y) * s.x) / den;
            return p + r * t;
        }
    }
}
