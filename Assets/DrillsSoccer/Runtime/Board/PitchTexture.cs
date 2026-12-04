using UnityEngine;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>Draws a top-down pitch (grass stripes and white lines) into a texture.
    /// Pixel (0,0) is metre (-margin, -margin); our own goal is at the bottom.</summary>
    public static class PitchTexture
    {
        public static readonly Color32 Grass = new Color32(0x1d, 0x74, 0x43, 0xff);
        public static readonly Color32 GrassLight = new Color32(0x23, 0x82, 0x4d, 0xff);
        const int MaxPixels = 1400;

        public static Texture2D Build(float width, float length, float margin)
        {
            float totalW = width + 2f * margin, totalL = length + 2f * margin;
            float ppm = MaxPixels / Mathf.Max(totalW, totalL);
            int pw = Mathf.CeilToInt(totalW * ppm), ph = Mathf.CeilToInt(totalL * ppm);
            var tex = new Texture2D(pw, ph, TextureFormat.RGBA32, false)
            {
                name = $"Pitch {width}x{length}", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4
            };

            float s = length / 105f;
            float line = Mathf.Max(0.25f, width * 0.005f);
            float half = line / 2f;
            float circle = 9.15f * s;
            float boxW = Mathf.Min(40.32f * s, width * 0.6f), boxD = 16.5f * s;
            float sixW = Mathf.Min(18.32f * s, width * 0.3f), sixD = 5.5f * s;
            float spot = 11f * s, goalW = 7.32f * s, goalD = Mathf.Min(2f, margin * 0.8f);
            const int bands = 12;
            var px = new Color32[pw * ph];
            var white = new Color(1f, 1f, 1f);

            for (int j = 0; j < ph; j++)
            {
                float y = (j + 0.5f) / ppm - margin;
                for (int i = 0; i < pw; i++)
                {
                    float x = (i + 0.5f) / ppm - margin;
                    bool inside = x >= 0 && x <= width && y >= 0 && y <= length;
                    Color c = inside && ((int)(y / (length / bands)) % 2 == 1) ? (Color)GrassLight : (Color)Grass;

                    // Distance to the nearest line, in metres.
                    float d = RectEdge(x, y, 0, 0, width, length);
                    if (y > -line && y < length + line && x >= -line && x <= width + line) d = Mathf.Min(d, Mathf.Abs(y - length / 2f));
                    d = Mathf.Min(d, Mathf.Abs(Dist(x, y, width / 2f, length / 2f) - circle));
                    d = Mathf.Min(d, RectEdge(x, y, (width - boxW) / 2f, 0, (width + boxW) / 2f, boxD));
                    d = Mathf.Min(d, RectEdge(x, y, (width - boxW) / 2f, length - boxD, (width + boxW) / 2f, length));
                    d = Mathf.Min(d, RectEdge(x, y, (width - sixW) / 2f, 0, (width + sixW) / 2f, sixD));
                    d = Mathf.Min(d, RectEdge(x, y, (width - sixW) / 2f, length - sixD, (width + sixW) / 2f, length));
                    float a = Mathf.Clamp01((half - d) * ppm + 0.5f) * 0.88f;

                    // Spots: centre and both penalty spots.
                    float sd = Mathf.Min(Dist(x, y, width / 2f, length / 2f), Mathf.Min(Dist(x, y, width / 2f, spot), Dist(x, y, width / 2f, length - spot)));
                    a = Mathf.Max(a, Mathf.Clamp01((line * 1.2f - sd) * ppm + 0.5f));

                    // Goals: a pale net behind each goal line, with a white frame.
                    bool inGoal = Mathf.Abs(x - width / 2f) <= goalW / 2f && ((y < 0 && y > -goalD) || (y > length && y < length + goalD));
                    if (inGoal) c = Color.Lerp(c, white, 0.25f);
                    float gd = Mathf.Min(RectEdge(x, y, (width - goalW) / 2f, -goalD, (width + goalW) / 2f, 0),
                                         RectEdge(x, y, (width - goalW) / 2f, length, (width + goalW) / 2f, length + goalD));
                    a = Mathf.Max(a, Mathf.Clamp01((half * 0.8f - gd) * ppm + 0.5f));

                    px[j * pw + i] = Color.Lerp(c, white, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

        /// <summary>Distance from a point to the outline of an axis-aligned rectangle.</summary>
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
