using System;
using UnityEngine;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>Small helpers to build a clean UI in code: rounded shapes, text, buttons and placement.
    /// Sizes are in reference points: the canvas is 390 points wide on every phone.</summary>
    public static class UiKit
    {
        public const float RefWidth = 390f;

        public static readonly Color Background = Hex("#F4F5F7");
        public static readonly Color Surface = Color.white;
        public static readonly Color Ink = Hex("#111418");
        public static readonly Color Muted = Hex("#5F6368");
        public static readonly Color Line = Hex("#DDE0E4");
        public static readonly Color Accent = Hex("#15803D");
        public static readonly Color Segment = Hex("#E6E8EB");
        public static readonly Color Pitch = Hex("#3E9B57");

        static Font _font;
        static Sprite _rounded, _triangle;

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        /// <summary>A 64x64 white circle sliced 9 ways: any rectangle with round corners.</summary>
        public static Sprite RoundedSprite
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int size = 64;
                const float r = 32f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Rounded" };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - r) - 0f);
                        float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - r) - 0f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(r - d + 0.5f);
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                _rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
                return _rounded;
            }
        }

        static Sprite _ring;

        /// <summary>A white ring (circle outline, about 6% of the diameter thick).</summary>
        public static Sprite RingSprite
        {
            get
            {
                if (_ring != null) return _ring;
                const int size = 128;
                const float r = 64f, w = 4f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Ring" };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                        float a = Mathf.Clamp01(w / 2f - Mathf.Abs(d - (r - w)) + 0.5f);
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                _ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                return _ring;
            }
        }

        /// <summary>A white triangle pointing right.</summary>
        public static Sprite TriangleSprite
        {
            get
            {
                if (_triangle != null) return _triangle;
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Triangle" };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float half = (1f - Mathf.Abs((y + 0.5f) / size * 2f - 1f)) * size; // width of the triangle at this row
                    for (int x = 0; x < size; x++)
                    {
                        float a = Mathf.Clamp01(half - (x + 0.5f) + 0.5f);
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                _triangle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                return _triangle;
            }
        }

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Stretches to fill the parent, with optional insets.</summary>
        public static RectTransform Fill(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Places at x, y from the parent's top-left corner.</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Places at x, y from the parent's top-right corner (x is the gap to the right edge).</summary>
        public static RectTransform PlaceRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Full width minus side insets, at y from the top.</summary>
        public static RectTransform PlaceWide(RectTransform rt, float left, float right, float y, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -y - h);
            rt.offsetMax = new Vector2(-right, -y);
            return rt;
        }

        public static Image Box(Transform parent, string name, Color color, float radius = 0f)
        {
            RectTransform rt = Node(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (radius > 0f) Round(img, radius);
            return img;
        }

        public static void Round(Image img, float radius)
        {
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 32f / Mathf.Max(1f, radius);
        }

        public static Text Label(Transform parent, string text, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.UpperLeft)
        {
            RectTransform rt = Node(parent, "Text");
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.lineSpacing = 1.1f;
            return t;
        }

        /// <summary>A rounded button. The returned image is the button background.</summary>
        public static Button MakeButton(Transform parent, string name, Color background, float radius, Action onClick)
        {
            Image bg = Box(parent, name, background, radius);
            bg.raycastTarget = true;
            Button b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            ColorBlock cb = b.colors;
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            cb.highlightedColor = Color.white;
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.transition = Selectable.Transition.ColorTint;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static Button TextButton(Transform parent, string text, int size, Color background, Color textColor, float radius, Action onClick, out Text label)
        {
            Button b = MakeButton(parent, text, background, radius, onClick);
            label = Label(b.transform, text, size, textColor, true, TextAnchor.MiddleCenter);
            Fill(label.rectTransform);
            return b;
        }

        /// <summary>A "back" chevron drawn with two short bars.</summary>
        public static void Chevron(Transform parent, Color color, bool pointsLeft)
        {
            for (int i = 0; i < 2; i++)
            {
                Image bar = Box(parent, "Chevron", color, 1.5f);
                RectTransform rt = bar.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(3f, 12f);
                float sx = pointsLeft ? 1f : -1f;
                rt.anchoredPosition = new Vector2(-1f * sx, i == 0 ? 4f : -4f);
                rt.localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? -45f : 45f) * sx);
            }
        }

        public static Image Triangle(Transform parent, Color color, float size, bool pointsLeft, float offsetX = 0f)
        {
            RectTransform rt = Node(parent, "Triangle");
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = TriangleSprite;
            img.color = color;
            img.raycastTarget = false;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(offsetX, 0f);
            if (pointsLeft) rt.localScale = new Vector3(-1f, 1f, 1f);
            return img;
        }

        public static Image Bar(Transform parent, Color color, float w, float h, float offsetX)
        {
            Image img = Box(parent, "Bar", color, Mathf.Min(w, h) / 2f);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(offsetX, 0f);
            return img;
        }
    }
}
