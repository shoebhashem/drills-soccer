using System.Collections.Generic;
using DrillsSoccer.Core.Drills;
using UnityEngine;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>Draws the grass and lines of a drill area into a texture: the real pitch markings,
    /// cut to the part of the pitch the drill uses, with <see cref="DrillArea.Margin"/> of grass around it.
    /// Pixel (0,0) is area metre (-margin, -margin). The 2D views and the 3D grass use the same picture.</summary>
    public static class AreaTexture
    {
        public static readonly Color32 Grass = new Color32(0x1d, 0x74, 0x43, 0xff);
        public static readonly Color32 GrassLight = new Color32(0x23, 0x82, 0x4d, 0xff);

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        static string Key(DrillArea a, float margin, int maxPixels) => a.kind + a.W + "x" + a.L + "@" + a.off + "," + a.xo + "m" + margin + "p" + maxPixels;

        /// <summary>A shared texture for this area (do not destroy it).</summary>
        public static Texture2D Get(DrillArea a, int maxPixels = 1400, float margin = DrillArea.Margin)
        {
            string k = Key(a, margin, maxPixels);
            Texture2D t;
            if (Cache.TryGetValue(k, out t) && t != null) return t;
            t = Build(a, margin, maxPixels);
            Cache[k] = t;
            return t;
        }

        public static Texture2D Build(DrillArea a, float margin, int maxPixels)
        {
            const float PW = DrillArea.PitchWidth, PL = DrillArea.PitchLength;
            float totalW = a.W + 2f * margin, totalL = a.L + 2f * margin;
            float ppm = maxPixels / Mathf.Max(totalW, totalL);
            int pw = Mathf.Max(8, Mathf.CeilToInt(totalW * ppm)), ph = Mathf.Max(8, Mathf.CeilToInt(totalL * ppm));
            var tex = new Texture2D(pw, ph, TextureFormat.RGBA32, true)
            {
                name = "Area " + a.kind, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };

            float lw = Mathf.Max(0.12f, Mathf.Max(a.W, a.L) * 0.0045f), half = lw / 2f;
            float gw = a.GoalW, gd = a.GoalD;
            // Half pitch and penalty area: below the area's bottom edge there is only grass.
            bool clipBottom = a.kind == "half" || a.kind == "box";
            var px = new Color32[pw * ph];
            Color white = Color.white;
            float soft = 1f / ppm;

            for (int j = 0; j < ph; j++)
            {
                float y = (j + 0.5f) / ppm - margin; // area metres
                float fy = y + a.off;                // pitch metres
                for (int i = 0; i < pw; i++)
                {
                    float x = (i + 0.5f) / ppm - margin;
                    float fx = x + a.xo;
                    Color c = Grass;
                    if (clipBottom && y < -lw)
                    {
                        px[j * pw + i] = Grass;
                        continue;
                    }
                    bool onPitch = fx >= -margin * 4f && fx <= PW + margin * 4f;
                    if (onPitch && fy >= 0f && fy <= PL && Mathf.FloorToInt(fy / (PL / 12f)) % 2 == 1) c = GrassLight;

                    float d = RectEdge(fx, fy, 0, 0, PW, PL);
                    if (fx > -lw && fx < PW + lw) d = Mathf.Min(d, Mathf.Abs(fy - PL / 2f));
                    d = Mathf.Min(d, Mathf.Abs(Dist(fx, fy, PW / 2f, PL / 2f) - 9.15f));
                    float alpha = 0f, spot = 1e9f;
                    for (int e = 0; e < 2; e++)
                    {
                        float end = e == 0 ? 0f : PL, dir = e == 0 ? 1f : -1f;
                        float bx = (PW - 40.32f) / 2f, sx = (PW - 18.32f) / 2f;
                        d = Mathf.Min(d, RectEdge(fx, fy, bx, Mathf.Min(end, end + dir * 16.5f), bx + 40.32f, Mathf.Max(end, end + dir * 16.5f)));
                        d = Mathf.Min(d, RectEdge(fx, fy, sx, Mathf.Min(end, end + dir * 5.5f), sx + 18.32f, Mathf.Max(end, end + dir * 5.5f)));
                        spot = Mathf.Min(spot, Dist(fx, fy, PW / 2f, end + dir * 11f));
                        // The arc on the edge of the penalty area: the part of the circle round the spot outside the box.
                        float ay = end + dir * 16.5f;
                        if ((fy - ay) * dir >= 0f) d = Mathf.Min(d, Mathf.Abs(Dist(fx, fy, PW / 2f, end + dir * 11f) - 9.15f));

                        // Goal: a pale net behind the line with a white frame.
                        float g0 = PW / 2f - gw / 2f, g1 = PW / 2f + gw / 2f;
                        float n0 = Mathf.Min(end, end - dir * gd), n1 = Mathf.Max(end, end - dir * gd);
                        if (fx >= g0 && fx <= g1 && fy >= n0 && fy <= n1) c = Color.Lerp(c, white, 0.3f);
                        float gdist = RectEdge(fx, fy, g0, n0, g1, n1);
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((lw * 0.9f - gdist) / soft + 0.5f));
                    }
                    spot = Mathf.Min(spot, Dist(fx, fy, PW / 2f, PL / 2f));
                    alpha = Mathf.Max(alpha, Mathf.Clamp01((half - d) / soft + 0.5f) * 0.92f);
                    alpha = Mathf.Max(alpha, Mathf.Clamp01((lw * 1.8f - spot) / soft + 0.5f));
                    px[j * pw + i] = Color.Lerp(c, white, alpha);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

        static float RectEdge(float x, float y, float x0, float y0, float x1, float y1)
        {
            if (x >= x0 && x <= x1 && y >= y0 && y <= y1)
                return Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(y - y0, y1 - y));
            float dx = Mathf.Max(Mathf.Max(x0 - x, 0f), x - x1);
            float dy = Mathf.Max(Mathf.Max(y0 - y, 0f), y - y1);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
