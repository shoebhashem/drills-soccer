using System;
using System.Collections.Generic;
using DrillsSoccer.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The home screen: a list of drill cards with category filter chips.</summary>
    public class LibraryView
    {
        public static readonly string[] Categories = { "All", "Passing", "Finishing", "Possession", "Warm-up" };

        public RectTransform Root { get; }
        public string Filter { get; private set; } = "All";
        public int VisibleCardCount { get; private set; }

        readonly List<Drill> _drills;
        readonly Action<Drill> _open;
        readonly RectTransform _list;
        readonly List<(string name, Image bg, Text text)> _chips = new List<(string, Image, Text)>();

        public LibraryView(RectTransform canvas, List<Drill> drills, Action<Drill> open)
        {
            _drills = drills;
            _open = open;
            Root = UiKit.Fill(UiKit.Node(canvas, "Library"));
            Image bg = Root.gameObject.AddComponent<Image>();
            bg.color = UiKit.Background;

            float top = AppUI.TopInset + 16f;
            Text title = UiKit.Label(Root, "Drills", 34, UiKit.Ink, true);
            UiKit.PlaceWide(title.rectTransform, 16, 16, top, 42);
            Text sub = UiKit.Label(Root, "Official drills", 15, UiKit.Muted);
            UiKit.PlaceWide(sub.rectTransform, 16, 16, top + 44, 20);

            BuildChips(top + 80);

            float listTop = top + 132;
            RectTransform view = UiKit.Node(Root, "List");
            UiKit.Fill(view, 0, listTop, 0, 0);
            Image hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            ScrollRect sr = view.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30f;

            _list = UiKit.Node(view, "Content");
            _list.anchorMin = new Vector2(0f, 1f);
            _list.anchorMax = new Vector2(1f, 1f);
            _list.pivot = new Vector2(0.5f, 1f);
            _list.offsetMin = Vector2.zero;
            _list.offsetMax = Vector2.zero;
            VerticalLayoutGroup vlg = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12;
            vlg.padding = new RectOffset(16, 16, 4, 32 + Mathf.RoundToInt(AppUI.BottomInset));
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            ContentSizeFitter fit = _list.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = _list;
            sr.viewport = view;

            Refresh();
        }

        void BuildChips(float y)
        {
            RectTransform view = UiKit.Node(Root, "Chips");
            UiKit.PlaceWide(view, 0, 0, y, 40);
            Image hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            ScrollRect sr = view.gameObject.AddComponent<ScrollRect>();
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Elastic;

            RectTransform content = UiKit.Node(view, "Content");
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            HorizontalLayoutGroup hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8;
            hlg.padding = new RectOffset(16, 16, 2, 2);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = content;
            sr.viewport = view;

            foreach (string c in Categories)
            {
                string name = c;
                Button b = UiKit.TextButton(content, name, 15, UiKit.Surface, UiKit.Ink, 18, () => SetFilter(name), out Text label);
                LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = label.preferredWidth + 32f;
                le.preferredHeight = 36f;
                _chips.Add((name, (Image)b.targetGraphic, label));
            }
        }

        public void SetFilter(string category)
        {
            Filter = category;
            Refresh();
        }

        void Refresh()
        {
            foreach (var chip in _chips)
            {
                bool on = chip.name == Filter;
                chip.bg.color = on ? UiKit.Accent : UiKit.Surface;
                chip.text.color = on ? Color.white : UiKit.Ink;
            }

            for (int i = _list.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_list.GetChild(i).gameObject);
            VisibleCardCount = 0;
            foreach (Drill d in _drills)
            {
                if (Filter != "All" && !string.Equals(d.category, Filter, StringComparison.OrdinalIgnoreCase)) continue;
                BuildCard(d);
                VisibleCardCount++;
            }
        }

        void BuildCard(Drill d)
        {
            Button card = UiKit.MakeButton(_list, "Card " + d.id, UiKit.Surface, 20, () => _open(d));
            LayoutElement le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 90;
            le.minHeight = 90;
            Transform t = card.transform;

            Thumbnail(t, d);

            Text title = UiKit.Label(t, d.title, 17, UiKit.Ink, true);
            UiKit.PlaceWide(title.rectTransform, 114, 14, 14, 44);
            Text meta = UiKit.Label(t, Meta(d), 14, UiKit.Muted);
            UiKit.PlaceWide(meta.rectTransform, 114, 14, 60, 20);
        }

        public static string Meta(Drill d)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(d.category)) parts.Add(d.category);
            int players = d.setup?.players?.Count ?? 0;
            parts.Add(players == 1 ? "1 player" : players + " players");
            if (d.durationMinutes > 0) parts.Add(d.durationMinutes + " min");
            return string.Join(" · ", parts);
        }

        static void Thumbnail(Transform card, Drill d)
        {
            Image box = UiKit.Box(card, "Thumbnail", UiKit.Pitch, 12);
            UiKit.Place(box.rectTransform, 12, 12, 88, 66);
            PitchDef pitch = d.setup.pitch;
            float scale = Mathf.Min(76f / pitch.width, 54f / pitch.length);
            float fw = pitch.width * scale, fl = pitch.length * scale;
            float ox = (88f - fw) / 2f, oy = (66f - fl) / 2f;

            Image frame = UiKit.Box(box.transform, "Lines", new Color(1f, 1f, 1f, 0.85f), 2);
            UiKit.Place(frame.rectTransform, ox, oy, fw, fl);
            Image grass = UiKit.Box(frame.transform, "Grass", UiKit.Pitch, 1);
            UiKit.Fill(grass.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);

            foreach (PlayerDef p in d.setup.players)
            {
                float x = ox + (p.start.x + pitch.width / 2f) * scale;
                float y = oy + (pitch.length / 2f - p.start.y) * scale;
                Image ring = UiKit.Box(box.transform, "Dot", Color.white, 5);
                UiKit.Place(ring.rectTransform, x - 5, y - 5, 10, 10);
                Image dot = UiKit.Box(ring.transform, "Fill", PlayerFigure.ShirtColor(p), 4);
                UiKit.Fill(dot.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);
            }
        }
    }
}
