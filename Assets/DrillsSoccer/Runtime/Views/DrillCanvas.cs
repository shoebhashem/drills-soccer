using System.Collections.Generic;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using UnityEngine;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>Draws a drill in 2D: players, equipment, the ball, and the lines for runs, dribbles, passes,
    /// crosses and shots. Units are area metres (y up). The editor, 2D playback, list thumbnails and the
    /// tray icons all draw through here, so they always look the same.</summary>
    public class DrillCanvas
    {
        public static readonly Color HomeColor = Color.white;
        public static readonly Color AwayColor = UiKit.Hex("#E5484D");
        public static readonly Color KeeperColor = UiKit.Hex("#F5C518");
        public static readonly Color ConeColor = UiKit.Hex("#FF8A1F");
        public static readonly Color PoleColor = UiKit.Hex("#FFD21F");
        public static readonly Color ManColor = UiKit.Hex("#2B6CFF");
        public static readonly Color MarkerInk = UiKit.Hex("#0D1512");
        public static readonly Color RunColor = Color.white;
        public static readonly Color PassColor = UiKit.Hex("#FFD84D");
        public static readonly Color ShotColor = UiKit.Hex("#FF6B3D");
        public static readonly Color BadColor = UiKit.Hex("#FF9C9C");
        public static readonly Color GhostColor = UiKit.Hex("#9DFFCF");
        public static readonly Color GhostFill = UiKit.Hex("#0B8A5A");
        public static readonly Color ChipColor = new Color(0.03f, 0.055f, 0.043f, 0.78f);

        public VectorGraphic G { get; }
        public float R { get; set; }
        readonly LabelPool _labels;

        public DrillCanvas(VectorGraphic g, RectTransform labelLayer, float r)
        {
            G = g;
            R = r;
            _labels = labelLayer != null ? new LabelPool(labelLayer) : null;
        }

        public void Begin()
        {
            G.Clear();
            if (_labels != null) _labels.Begin();
        }

        public void End()
        {
            G.Commit();
            if (_labels != null) _labels.End();
        }

        public static Vector2 V(Vec2 p) => new Vector2(p.x, p.y);

        public static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        public static Color PlayerColor(string type) =>
            type == DrillItem.Away ? AwayColor : type == DrillItem.Keeper ? KeeperColor : HomeColor;

        // ---------- Items ----------

        public void Item(DrillItem it, Vec2 at, bool hot = false, bool ghost = false) => Item(it.type, it.label, V(at), hot, ghost ? 0.5f : 1f);

        public void Item(string type, string label, Vector2 p, bool hot, float alpha)
        {
            float r = R;
            if (type == DrillItem.Home || type == DrillItem.Away || type == DrillItem.Keeper)
            {
                Color fill = PlayerColor(type);
                G.Circle(p + new Vector2(0f, -r * 0.16f), r, new Color(0f, 0f, 0f, 0.28f * alpha));
                G.Circle(p, r, Fade(fill, alpha));
                G.Ring(p, r - r * 0.05f, r * 0.1f, Fade(type == DrillItem.Home ? MarkerInk : Color.white, 0.35f * alpha));
                if (hot) G.Ring(p, r * 1.55f, r * 0.22f, GhostColor);
                if (_labels != null && !string.IsNullOrEmpty(label))
                    _labels.Add(label, p, (label.Length > 2 ? 0.75f : 1.02f) * r, Fade(type == DrillItem.Away ? Color.white : MarkerInk, alpha), true);
                return;
            }
            switch (type)
            {
                case DrillItem.Cone:
                {
                    float k = r * 0.75f;
                    var tri = new[] { p + new Vector2(0f, k), p + new Vector2(k * 0.85f, -k * 0.65f), p + new Vector2(-k * 0.85f, -k * 0.65f) };
                    G.Polygon(tri, Fade(ConeColor, alpha));
                    G.Outline(tri, r * 0.08f, Fade(UiKit.Hex("#A84D00"), alpha));
                    break;
                }
                case DrillItem.Pole:
                    G.Circle(p, r * 0.44f, Fade(UiKit.Hex("#5C4A00"), alpha));
                    G.Circle(p, r * 0.32f, Fade(PoleColor, alpha));
                    break;
                case DrillItem.Mannequin:
                    G.RoundRect(p, new Vector2(r, r * 2f), r * 0.47f, Fade(Color.white, alpha));
                    G.RoundRect(p, new Vector2(r * 0.8f, r * 1.8f), r * 0.4f, Fade(ManColor, alpha));
                    break;
                case DrillItem.MiniGoal:
                {
                    float w = r * 2.2f, h = r * 0.9f;
                    G.Polygon(new[] { p + new Vector2(-w / 2f, 0f), p + new Vector2(-w / 2f, h), p + new Vector2(w / 2f, h), p + new Vector2(w / 2f, 0f) }, Fade(Color.white, 0.2f * alpha));
                    G.Polyline(new List<Vector2> { p + new Vector2(-w / 2f, 0f), p + new Vector2(-w / 2f, h), p + new Vector2(w / 2f, h), p + new Vector2(w / 2f, 0f) }, r * 0.16f, Fade(Color.white, alpha));
                    break;
                }
                case DrillItem.Hurdle:
                {
                    float w = r * 1.6f;
                    G.RoundRect(p, new Vector2(w + r * 0.12f, r * 0.4f), r * 0.16f, Fade(UiKit.Hex("#5C4A00"), alpha));
                    G.RoundRect(p, new Vector2(w, r * 0.28f), r * 0.1f, Fade(PoleColor, alpha));
                    break;
                }
            }
        }

        // ---------- Ball ----------

        static List<List<Vector2>> _ballPatches;
        static List<Vector2[]> _ballSeams;

        /// <summary>A classic football in a unit circle: one black patch in the middle, five cut by the edge, seams between them.</summary>
        static void BuildBallArt()
        {
            _ballPatches = new List<List<Vector2>>();
            _ballSeams = new List<Vector2[]>();
            float up = Mathf.PI / 2f;
            _ballPatches.Add(Pent(Vector2.zero, 0.36f, up));
            for (int i = 0; i < 5; i++)
            {
                float a = up + i * 2f * Mathf.PI / 5f;
                Vector2 c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.06f;
                _ballPatches.Add(VectorGraphic.ClipToCircle(Pent(c, 0.34f, a + Mathf.PI), Vector2.zero, 0.99f));
                Vector2 inner = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.36f;
                _ballSeams.Add(new[] { inner, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.7f });
                float b = a + Mathf.PI / 5f;
                _ballSeams.Add(new[] { new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.62f, new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.97f });
            }
        }

        static List<Vector2> Pent(Vector2 c, float r, float rot)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < 5; i++)
            {
                float a = rot + i * 2f * Mathf.PI / 5f;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return pts;
        }

        /// <summary>The ball at <paramref name="p"/> with radius <paramref name="br"/> (default 0.6 of a marker).</summary>
        public void Ball(Vector2 p, float br = -1f)
        {
            if (br <= 0f) br = R * 0.6f;
            if (_ballPatches == null) BuildBallArt();
            Color patch = UiKit.Hex("#151515"), seam = UiKit.Hex("#555555");
            G.Circle(p + new Vector2(0f, -br * 0.18f), br * 1.02f, new Color(0f, 0f, 0f, 0.22f));
            G.Circle(p, br * 1.06f, UiKit.Hex("#111111"));
            G.Circle(p, br * 1f, Color.white, 28);
            var tmp = new List<Vector2>();
            foreach (List<Vector2> poly in _ballPatches)
            {
                tmp.Clear();
                foreach (Vector2 v in poly) tmp.Add(p + v * br);
                G.Polygon(tmp, patch);
            }
            foreach (Vector2[] s in _ballSeams) G.Line(p + s[0] * br, p + s[1] * br, br * 0.06f, seam);
            G.Circle(p + new Vector2(-0.3f, 0.35f) * br, 0.45f * br, new Color(1f, 1f, 1f, 0.22f));
        }

        // ---------- Lines ----------

        public static Color ActColor(string t) => t == DrillAct.Pass ? PassColor : t == DrillAct.Shot ? ShotColor : RunColor;

        public struct ArrowStyle
        {
            public bool faint, bad, sel, chip;
        }

        static Vector2 Trim(Vector2 p, Vector2 q, float a, float b, out Vector2 q2, out float len)
        {
            Vector2 d = q - p;
            len = d.magnitude;
            Vector2 n = len > 1e-6f ? d / len : Vector2.up;
            q2 = q - n * b;
            return p + n * a;
        }

        /// <summary>Draws an action's line from <paramref name="from"/> to <paramref name="to"/>.
        /// Returns the line's end (where the editor puts the handle), or null when too short to draw.</summary>
        public Vector2? Arrow(DrillAct a, Vector2 from, Vector2 to, ArrowStyle st)
        {
            float r = R;
            bool ball = a.IsBall;
            Vector2 q;
            float l;
            Vector2 p = Trim(from, to, ball ? r * 0.6f : r * 1.05f, a.toId != null ? (DrillEngine.IsSide(a.side) ? r * 0.7f : r * 1.25f) : r * 0.3f, out q, out l);
            if (l < r * 1.2f) return null;
            Color c = st.bad ? BadColor : ActColor(a.t);
            float alpha = st.faint ? 0.45f : 1f;
            float w = r * (a.t == DrillAct.Shot ? 0.3f : 0.22f) * (st.sel ? 1.5f : 1f);

            List<Vector2> path;
            Vector2 mid = (p + q) / 2f, endDir = q - p;
            if (a.t == DrillAct.Dribble) path = Wavy(p, q, r * 0.35f);
            else if (a.IsCross)
            {
                Vec2 n = DrillPlayback.Bow(new Vec2(p.x, p.y), new Vec2(q.x, q.y));
                Vector2 ctrl = mid + new Vector2(n.x, n.y);
                path = new List<Vector2>();
                const int steps = 24;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    path.Add((1 - t) * (1 - t) * p + 2 * (1 - t) * t * ctrl + t * t * q);
                }
                mid = 0.25f * p + 0.5f * ctrl + 0.25f * q;
                endDir = q - ctrl;
            }
            else path = new List<Vector2> { p, q };

            // Shadow, then the line, then the head.
            Vector2 sh = new Vector2(0f, -r * 0.12f);
            var shadow = new List<Vector2>(path.Count);
            foreach (Vector2 v in path) shadow.Add(v + sh);
            G.Polyline(shadow, w * 1.8f, new Color(0f, 0f, 0f, 0.25f * alpha));
            float dash = 0f, gap = 0f;
            if (a.t == DrillAct.Run)
            {
                dash = w * 2.5f;
                gap = w * 2f;
            }
            if (st.bad)
            {
                dash = w * 1.5f;
                gap = w * 1.5f;
            }
            Color lc = Fade(c, alpha);
            G.Polyline(path, w, lc, dash, gap);
            Vector2 dir = endDir.sqrMagnitude > 1e-8f ? endDir.normalized : Vector2.up;
            G.Arrowhead(q + dir * w * 1.2f, dir, w * 4f, w * 2f, lc);

            if (ball && !st.bad && st.chip && _labels != null)
            {
                string text = (a.IsCross ? "Cross · " : "") + (a.foot ?? "R") + " · " + (a.part ?? "inside");
                Chip(mid, text, r * 0.62f, ChipColor, Color.white, r * 1.1f);
            }
            return q;
        }

        /// <summary>A blinking suggestion arrow with its label.</summary>
        public void Ghost(Vector2 from, Vector2 to, bool toPlayer, string label, float alpha)
        {
            float r = R, l;
            Vector2 q, p = Trim(from, to, r * 0.7f, toPlayer ? r * 1.3f : r * 0.3f, out q, out l);
            float w = r * 0.2f;
            Color c = Fade(GhostColor, alpha);
            G.Polyline(new List<Vector2> { p, q }, w, c, w * 2f, w * 1.6f);
            Vector2 dir = (q - p).sqrMagnitude > 1e-8f ? (q - p).normalized : Vector2.up;
            G.Arrowhead(q + dir * w * 1.2f, dir, w * 4f, w * 2f, c);
            Vector2 m = p + (q - p) * 0.55f;
            Chip(m, label, r * 0.8f, GhostFill, Color.white, r * 1.44f, GhostColor);
        }

        /// <summary>A rounded label box with text.</summary>
        public void Chip(Vector2 c, string text, float size, Color bg, Color ink, float height, Color? border = null)
        {
            float width = size * text.Length * 0.56f + height * 0.7f;
            if (_labels != null) width = _labels.Add(text, c, size, ink, true) + height * 0.75f;
            if (border.HasValue) G.RoundRect(c, new Vector2(width + R * 0.16f, height + R * 0.16f), (height + R * 0.16f) / 2f, border.Value);
            G.RoundRect(c, new Vector2(width, height), height / 2f, bg);
        }

        /// <summary>A text label (no box).</summary>
        public void Text(string text, Vector2 c, float size, Color ink, bool bold = true)
        {
            if (_labels != null) _labels.Add(text, c, size, ink, bold);
        }

        public static List<Vector2> Wavy(Vector2 a, Vector2 b, float amp)
        {
            Vector2 d = b - a;
            float len = Mathf.Max(1e-4f, d.magnitude);
            Vector2 n = new Vector2(-d.y, d.x) / len;
            int count = Mathf.Max(8, Mathf.RoundToInt(len * 1.4f));
            int waves = Mathf.Max(2, Mathf.RoundToInt(len / (amp * 5f)));
            var pts = new List<Vector2> { a };
            for (int i = 1; i <= count; i++)
            {
                float t = i / (float)count;
                float w = Mathf.Sin(t * Mathf.PI * waves) * amp * (t < 0.9f ? 1f : (1f - t) * 10f);
                pts.Add(a + d * t + n * w);
            }
            return pts;
        }

        /// <summary>Green dashed guide lines showing what an item lined up with.</summary>
        public void Guides(DrillAlign g)
        {
            float r = R, w = r * 0.14f;
            if (g.column != null)
            {
                float y1 = Mathf.Min(g.pt.y, g.column.y), y2 = Mathf.Max(g.pt.y, g.column.y);
                G.Polyline(new List<Vector2> { new Vector2(g.pt.x, y1 - r * 1.5f), new Vector2(g.pt.x, y2 + r * 1.5f) }, w, GhostColor, r * 0.4f, r * 0.3f, false);
            }
            if (g.row != null)
            {
                float x1 = Mathf.Min(g.pt.x, g.row.x), x2 = Mathf.Max(g.pt.x, g.row.x);
                G.Polyline(new List<Vector2> { new Vector2(x1 - r * 1.5f, g.pt.y), new Vector2(x2 + r * 1.5f, g.pt.y) }, w, GhostColor, r * 0.4f, r * 0.3f, false);
            }
        }
    }

    /// <summary>Reusable text labels laid over a <see cref="VectorGraphic"/>, sized in the same units.</summary>
    public class LabelPool
    {
        const int FontSize = 48;
        readonly RectTransform _layer;
        readonly List<Text> _pool = new List<Text>();
        int _used;

        public LabelPool(RectTransform layer)
        {
            _layer = layer;
        }

        public void Begin() => _used = 0;

        public void End()
        {
            for (int i = _used; i < _pool.Count; i++)
                if (_pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false);
        }

        /// <summary>Adds a centred label <paramref name="size"/> units tall. Returns its width in the same units.</summary>
        public float Add(string text, Vector2 c, float size, Color color, bool bold)
        {
            Text t;
            if (_used < _pool.Count) t = _pool[_used];
            else
            {
                t = UiKit.Label(_layer, "", FontSize, color, bold, TextAnchor.MiddleCenter);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                RectTransform rt0 = t.rectTransform;
                rt0.anchorMin = rt0.anchorMax = new Vector2(0f, 0f);
                rt0.pivot = new Vector2(0.5f, 0.5f);
                rt0.sizeDelta = new Vector2(FontSize * 8f, FontSize * 1.4f);
                _pool.Add(t);
            }
            _used++;
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            if (t.text != text) t.text = text;
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            float k = size / FontSize;
            RectTransform rt = t.rectTransform;
            rt.localScale = new Vector3(k, k, 1f);
            rt.anchoredPosition = c;
            return t.preferredWidth * k;
        }
    }
}
