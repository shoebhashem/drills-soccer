using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>Building blocks shared by the drill screens: pill buttons, segmented choices, icons,
    /// a bottom sheet and a toast. Same clean look as the formation board.</summary>
    public static class Widgets
    {
        public static readonly Color Chip = UiKit.Hex("#E8EEEB");
        public static readonly Color Danger = UiKit.Hex("#B42318");
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.35f);

        /// <summary>Usable screen height in reference points.</summary>
        public static float ScreenHeight => Mathf.Max(1f, UnityEngine.Screen.height) / AppUI.Scale;

        public static RectTransform NewScreen(RectTransform canvas, string name)
        {
            RectTransform root = UiKit.Fill(UiKit.Node(canvas, name));
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = UiKit.Background;
            return root;
        }

        /// <summary>A pill button sized to its text.</summary>
        public static Button Pill(Transform parent, string text, Color bg, Color ink, int size, Action click, out Text label, float padX = 16f)
        {
            Button b = UiKit.TextButton(parent, text, size, bg, ink, 20f, click, out label);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = Mathf.Ceil(label.preferredWidth) + padX * 2f;
            return b;
        }

        public static float PillWidth(Button b) => b.GetComponent<LayoutElement>().preferredWidth;

        /// <summary>A round button with an icon drawn by <paramref name="icon"/>.</summary>
        public static Button IconButton(Transform parent, string name, Color bg, float size, Action click, Action<RectTransform> icon)
        {
            Button b = UiKit.MakeButton(parent, name, bg, size / 2f, click);
            RectTransform rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2(size, size);
            if (icon != null) icon(rt);
            return b;
        }

        public static void BackIcon(RectTransform rt) => UiKit.Chevron(rt, UiKit.Ink, true);

        public static void PlusIcon(RectTransform rt, Color c, float s = 14f)
        {
            UiKit.Bar(rt, c, s, 2.6f, 0f);
            UiKit.Bar(rt, c, 2.6f, s, 0f);
        }

        public static void MinusIcon(RectTransform rt, Color c, float s = 14f) => UiKit.Bar(rt, c, s, 2.6f, 0f);

        public static void PlayIcon(RectTransform rt, Color c, float s = 16f) => UiKit.Triangle(rt, c, s, false, s * 0.08f);

        public static void PauseIcon(RectTransform rt, Color c, float s = 16f)
        {
            UiKit.Bar(rt, c, s * 0.28f, s, -s * 0.24f);
            UiKit.Bar(rt, c, s * 0.28f, s, s * 0.24f);
        }

        public static void SkipIcon(RectTransform rt, Color c, bool back, float s = 12f)
        {
            float k = back ? -1f : 1f;
            UiKit.Triangle(rt, c, s, back, -s * 0.38f * k);
            UiKit.Triangle(rt, c, s, back, s * 0.38f * k);
        }

        /// <summary>A rubbish bin: lid and body.</summary>
        public static void BinIcon(RectTransform rt, Color c)
        {
            Image lid = UiKit.Box(rt, "Lid", c, 1.5f);
            Center(lid.rectTransform, new Vector2(20f, 3f), new Vector2(0f, 8f));
            Image handle = UiKit.Box(rt, "Handle", c, 1.5f);
            Center(handle.rectTransform, new Vector2(8f, 3f), new Vector2(0f, 10.5f));
            Image body = UiKit.Box(rt, "Body", c, 3f);
            Center(body.rectTransform, new Vector2(15f, 17f), new Vector2(0f, -3f));
        }

        public static RectTransform Center(RectTransform rt, Vector2 size, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        /// <summary>A horizontal row that lays out its children left to right.</summary>
        public static RectTransform HRow(Transform parent, string name, float spacing, TextAnchor align = TextAnchor.MiddleLeft)
        {
            RectTransform row = UiKit.Node(parent, name);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return row;
        }

        /// <summary>A horizontally scrolling row (steps, tray). Returns the content to add children to.</summary>
        public static RectTransform ScrollRow(RectTransform parent, string name, float spacing, int padding, out ScrollRect scroll)
        {
            RectTransform view = UiKit.Node(parent, name);
            Image hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;
            RectTransform content = UiKit.Node(view, "Content");
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            HorizontalLayoutGroup h = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padding, padding, 0, 0);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = view;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                GameObject child = t.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(child);
            }
        }

        /// <summary>A segmented choice: one button per option, the chosen one in the accent colour.</summary>
        public static Segmented Segmented(Transform parent, string name, IList<KeyValuePair<string, string>> options, string value, int size, float height, Action<string> pick)
        {
            Image bg = UiKit.Box(parent, name, Chip, height / 2f);
            bg.raycastTarget = true;
            var seg = bg.gameObject.AddComponent<Segmented>();
            seg.Build(options, value, size, height, pick);
            return seg;
        }

        /// <summary>Text field with a placeholder.</summary>
        public static InputField Field(Transform parent, string value, string placeholder, int size, int limit, Color bg, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Image img = UiKit.Box(parent, "Field", bg, 12f);
            img.raycastTarget = true;
            GameObject go = img.gameObject;
            go.SetActive(false);
            Text t = UiKit.Label(img.transform, "", size, UiKit.Ink, true, align);
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Fill(t.rectTransform, 12, 0, 12, 0);
            Text ph = UiKit.Label(img.transform, placeholder, size, UiKit.Muted, false, align);
            ph.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Fill(ph.rectTransform, 12, 0, 12, 0);
            InputField f = go.AddComponent<InputField>();
            f.targetGraphic = img;
            f.textComponent = t;
            f.placeholder = ph;
            f.lineType = InputField.LineType.SingleLine;
            f.characterLimit = limit;
            f.caretColor = UiKit.Accent;
            f.customCaretColor = true;
            f.selectionColor = new Color(0.13f, 0.77f, 0.51f, 0.35f);
            f.text = value ?? "";
            go.SetActive(true);
            return f;
        }

        public static void Focus(InputField f)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(f.gameObject);
            f.ActivateInputField();
            f.MoveTextEnd(false);
        }
    }

    /// <summary>A row of options; tap one to choose it.</summary>
    public class Segmented : MonoBehaviour
    {
        readonly List<KeyValuePair<string, Button>> _buttons = new List<KeyValuePair<string, Button>>();
        public string Value { get; private set; }
        public float Width { get; private set; }
        Action<string> _pick;

        public void Build(IList<KeyValuePair<string, string>> options, string value, int size, float height, Action<string> pick)
        {
            _pick = pick;
            HorizontalLayoutGroup h = gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(3, 3, 3, 3);
            h.spacing = 0;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            Width = 6f;
            foreach (var o in options)
            {
                string v = o.Key;
                Text label;
                Button b = Widgets.Pill(transform, o.Value, Widgets.Chip, UiKit.Ink, size, () => Choose(v, true), out label, 12f);
                UiKit.Round((Image)b.targetGraphic, (height - 6f) / 2f);
                Width += Widgets.PillWidth(b);
                _buttons.Add(new KeyValuePair<string, Button>(v, b));
            }
            Choose(value, false);
            ((RectTransform)transform).sizeDelta = new Vector2(Width, height);
            LayoutElement le = gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = Width;
            le.preferredHeight = height;
        }

        public void Choose(string v, bool notify)
        {
            Value = v;
            foreach (var kv in _buttons)
            {
                bool on = kv.Key == v;
                ((Image)kv.Value.targetGraphic).color = on ? UiKit.Accent : Widgets.Chip;
                kv.Value.GetComponentInChildren<Text>().color = on ? Color.white : UiKit.Ink;
            }
            if (notify && _pick != null) _pick(v);
        }

        /// <summary>For tests: tap option <paramref name="v"/>.</summary>
        public void Tap(string v) => Choose(v, true);
    }

    /// <summary>A modal card that slides up from the bottom, over a dim layer. Tap outside to close.</summary>
    public class Sheet
    {
        public RectTransform Card { get; }
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        readonly RectTransform _root;
        Action _onClose;
        float _y;

        public Sheet(RectTransform parent)
        {
            Image dim = UiKit.Box(parent, "SheetDim", Widgets.Dim);
            dim.raycastTarget = true;
            _root = UiKit.Fill(dim.rectTransform);
            Button close = dim.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.onClick.AddListener(() => Close(true));
            Image card = UiKit.Box(_root, "Sheet", UiKit.Surface, 22f);
            card.raycastTarget = true;
            Card = card.rectTransform;
            Card.anchorMin = new Vector2(0f, 0f);
            Card.anchorMax = new Vector2(1f, 0f);
            Card.pivot = new Vector2(0.5f, 0f);
            _root.gameObject.SetActive(false);
        }

        /// <summary>Clears the card and opens it; add content from the top with <see cref="Next"/>.</summary>
        public void Open(Action onClose = null)
        {
            Widgets.Clear(Card);
            _onClose = onClose;
            _y = 18f;
            _root.SetAsLastSibling();
            _root.gameObject.SetActive(true);
        }

        /// <summary>Reserves a full-width row <paramref name="h"/> tall below what is there.</summary>
        public RectTransform Next(float h, float gapAbove = 10f)
        {
            if (_y > 18f) _y += gapAbove;
            RectTransform rt = UiKit.Node(Card, "Row");
            UiKit.PlaceWide(rt, 18f, 18f, _y, h);
            _y += h;
            return rt;
        }

        /// <summary>Sets the card height to fit what was added.</summary>
        public void Fit()
        {
            float bottom = 18f + AppUI.BottomInset;
            Card.sizeDelta = new Vector2(0f, _y + bottom + 22f);
            Card.anchoredPosition = new Vector2(0f, -22f); // hide the bottom rounded corners
        }

        public Text Title(string text, string sub = null)
        {
            Text t = UiKit.Label(Next(26f), text, 19, UiKit.Ink, true);
            UiKit.Fill(t.rectTransform);
            if (sub != null)
            {
                Text s = UiKit.Label(Next(36f, 2f), sub, 13, UiKit.Muted);
                UiKit.Fill(s.rectTransform);
            }
            return t;
        }

        public Text Caption(string text)
        {
            Text t = UiKit.Label(Next(16f, 14f), text, 12, UiKit.Muted, true);
            UiKit.Fill(t.rectTransform);
            return t;
        }

        /// <summary>A row of equal buttons.</summary>
        public List<Button> Buttons(params KeyValuePair<string, Action>[] buttons)
        {
            RectTransform row = Next(44f, 16f);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            var list = new List<Button>();
            for (int i = 0; i < buttons.Length; i++)
            {
                var kv = buttons[i];
                bool primary = i == buttons.Length - 1 && buttons.Length > 1 || kv.Key.StartsWith("!");
                string text = kv.Key.TrimStart('!');
                Text label;
                list.Add(UiKit.TextButton(row, text, 14, primary ? UiKit.Accent : Widgets.Chip, primary ? Color.white : UiKit.Ink, 22f, kv.Value, out label));
            }
            return list;
        }

        public void Close(bool notify)
        {
            if (!IsOpen) return;
            _root.gameObject.SetActive(false);
            Action c = _onClose;
            _onClose = null;
            if (notify && c != null) c();
        }
    }

    /// <summary>A short message near the bottom that fades away by itself.</summary>
    public class Toast : MonoBehaviour
    {
        Text _text;
        Image _bg;
        float _until;
        public string Last { get; private set; }

        public static Toast Create(RectTransform parent)
        {
            Image bg = UiKit.Box(parent, "Toast", UiKit.Ink, 20f);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 110f + AppUI.BottomInset);
            Toast t = bg.gameObject.AddComponent<Toast>();
            t._bg = bg;
            t._text = UiKit.Label(rt, "", 13, Color.white, true, TextAnchor.MiddleCenter);
            UiKit.Fill(t._text.rectTransform, 16, 8, 16, 8);
            bg.gameObject.SetActive(false);
            return t;
        }

        public void Show(string message)
        {
            Last = message;
            _text.text = message;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            float w = Mathf.Min(UiKit.RefWidth - 40f, _text.preferredWidth + 34f);
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            RectTransform rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(w, 38f);
            rt.sizeDelta = new Vector2(w, Mathf.Max(38f, _text.preferredHeight + 16f));
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _until = Time.unscaledTime + 2.4f;
            _bg.color = UiKit.Ink;
        }

        void Update()
        {
            if (Time.unscaledTime > _until) gameObject.SetActive(false);
        }
    }
}
