using System;
using System.Collections.Generic;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using UnityEngine;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The Drills tab: the list of drills, choosing an area, the editor and playback.
    /// Drills are saved on the phone for now; the official drills come with the app.</summary>
    public class DrillsHub
    {
        public const string StoreKey = "drills.v1";

        public DrillsListView List { get; }
        public AreaChooserView Areas { get; }
        public CustomAreaView Custom { get; }
        public DrillEditorView Editor { get; }
        public DrillPlayView Player { get; }
        public Sheet Sheet { get; }
        public List<DrillDoc> Store { get; private set; }
        public string LastToast => _toast.Last;

        /// <summary>True on the list (the tab bar shows), false on the full-screen editor, area and playback screens.</summary>
        public event Action<bool> TabBarWanted;

        readonly Toast _toast;
        bool _areaForChange;
        bool _visible;

        public bool Visible => _visible;

        public DrillsHub(RectTransform canvas, float bottomReserved)
        {
            Store = LoadStore();
            List = new DrillsListView(canvas, this, bottomReserved);
            Areas = new AreaChooserView(canvas, this);
            Custom = new CustomAreaView(canvas, this);
            Editor = new DrillEditorView(canvas, this);
            Player = new DrillPlayView(canvas, this);
            Sheet = new Sheet(canvas);
            _toast = DrillsSoccer.Runtime.Views.Toast.Create(canvas);
        }

        // ---------- Saving ----------

        /// <summary>The drills on this phone, with the official samples added when missing.</summary>
        public static List<DrillDoc> LoadStore()
        {
            List<DrillDoc> list = DrillJson.ListFromJson(PlayerPrefs.GetString(StoreKey, ""));
            List<DrillDoc> samples = DrillSamples.All();
            for (int i = samples.Count - 1; i >= 0; i--)
                if (!list.Exists(d => d.id == samples[i].id)) list.Insert(0, samples[i]);
            return list;
        }

        void SaveStore()
        {
            PlayerPrefs.SetString(StoreKey, DrillJson.ListToJson(Store));
            PlayerPrefs.Save();
        }

        /// <summary>Saves (or replaces) a drill and goes back to the list it belongs to.</summary>
        public void Save(DrillDoc d)
        {
            DrillDoc copy = d.Clone();
            int i = Store.FindIndex(x => x.id == d.id);
            if (i >= 0) Store[i] = copy;
            else Store.Insert(0, copy);
            SaveStore();
            List.Tab = d.official ? "official" : "mine";
            ShowList();
            Toast("Saved");
        }

        // ---------- Screens ----------

        void HideAll()
        {
            Sheet.Close(false);
            List.Root.gameObject.SetActive(false);
            Areas.Root.gameObject.SetActive(false);
            Custom.Root.gameObject.SetActive(false);
            Editor.Hide();
            Player.Hide();
        }

        public void Hide()
        {
            HideAll();
            _visible = false;
        }

        public void ShowList()
        {
            HideAll();
            _visible = true;
            List.Show();
            if (TabBarWanted != null) TabBarWanted(true);
        }

        void FullScreen()
        {
            _visible = true;
            if (TabBarWanted != null) TabBarWanted(false);
        }

        /// <summary>Where does the drill happen? For a new drill, or to change the open drill's area.</summary>
        public void ChooseArea(bool change)
        {
            _areaForChange = change && Editor.D != null;
            HideAll();
            FullScreen();
            Areas.Show();
        }

        public void OpenCustom()
        {
            HideAll();
            FullScreen();
            DrillArea a = _areaForChange ? Editor.D.area : null;
            Custom.Show(a);
        }

        public void BackFromAreas()
        {
            if (_areaForChange) EditCurrent();
            else ShowList();
        }

        public void BackFromCustom()
        {
            HideAll();
            FullScreen();
            Areas.Show();
        }

        public void UseArea(DrillArea a)
        {
            if (_areaForChange)
            {
                Editor.Snapshot();
                Editor.D.ChangeArea(a);
                EditCurrent(true);
                return;
            }
            NewDrill(a);
        }

        public void NewDrill(DrillArea a)
        {
            var d = new DrillDoc { id = "d" + DateTime.UtcNow.Ticks, area = a.Copy() };
            Edit(d, -1);
            Toast("Drag players and equipment from the tray onto the pitch.");
        }

        public void Edit(DrillDoc d, int step, bool keepHistory = false)
        {
            HideAll();
            FullScreen();
            Editor.Open(d, step, keepHistory);
        }

        void EditCurrent(bool keepHistory = true) => Edit(Editor.D, Editor.Cur, keepHistory);

        public void Play(DrillDoc d, bool fromEditor)
        {
            HideAll();
            FullScreen();
            Player.Open(d, fromEditor);
        }

        public void BackFromPlay(bool toEditor)
        {
            if (toEditor) EditCurrent();
            else ShowList();
        }

        public void Toast(string message) => _toast.Show(message);

        public void Tick()
        {
            Editor.Tick();
            Player.Tick();
        }
    }

    /// <summary>The Drills tab: Official drills and My drills.</summary>
    public class DrillsListView
    {
        const float Side = 16f;
        public RectTransform Root { get; }
        public string Tab = "official";
        public int CardCount => _list.childCount;

        readonly DrillsHub _hub;
        readonly Segmented _tabs;
        readonly RectTransform _list;
        readonly ScrollRect _scroll;

        public DrillsListView(RectTransform canvas, DrillsHub hub, float bottomReserved)
        {
            _hub = hub;
            Root = Widgets.NewScreen(canvas, "DrillsList");
            float top = AppUI.TopInset + 10f;
            Text title = UiKit.Label(Root, "Drills", 30, UiKit.Ink, true);
            UiKit.PlaceWide(title.rectTransform, Side, 140f, top, 36f);
            Text sub = UiKit.Label(Root, "Draw a drill in 2D, play it back in 2D or 3D", 13, UiKit.Muted);
            UiKit.PlaceWide(sub.rectTransform, Side, Side, top + 38f, 18f);
            Text nl;
            Button create = UiKit.TextButton(Root, "+ New drill", 14, UiKit.Accent, Color.white, 20f, () => _hub.ChooseArea(false), out nl);
            UiKit.PlaceRight((RectTransform)create.transform, Side, top + 2f, 118f, 40f);
            create.gameObject.name = "NewDrill";

            _tabs = Widgets.Segmented(Root, "ListTabs", new[] { new KeyValuePair<string, string>("official", "Official"), new KeyValuePair<string, string>("mine", "My drills") }, Tab, 13, 38f, v =>
            {
                Tab = v;
                Render();
            });
            UiKit.Place((RectTransform)_tabs.transform, Side, top + 66f, _tabs.Width, 38f);

            float listTop = top + 114f, listH = Widgets.ScreenHeight - bottomReserved - listTop - 8f;
            RectTransform view = UiKit.Node(Root, "List");
            UiKit.PlaceWide(view, 0f, 0f, listTop, listH);
            Image hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            _scroll = view.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 30f;
            _list = UiKit.Node(view, "Cards");
            _list.anchorMin = new Vector2(0f, 1f);
            _list.anchorMax = new Vector2(1f, 1f);
            _list.pivot = new Vector2(0.5f, 1f);
            _list.offsetMin = _list.offsetMax = Vector2.zero;
            VerticalLayoutGroup v2 = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            v2.spacing = 10f;
            v2.padding = new RectOffset((int)Side, (int)Side, 0, 10);
            v2.childControlWidth = v2.childControlHeight = true;
            v2.childForceExpandWidth = true;
            v2.childForceExpandHeight = false;
            _list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.content = _list;
            _scroll.viewport = view;
            Root.gameObject.SetActive(false);
        }

        public void Show()
        {
            Root.gameObject.SetActive(true);
            Render();
        }

        public void Render()
        {
            _tabs.Choose(Tab, false);
            Widgets.Clear(_list);
            bool any = false;
            foreach (DrillDoc d in _hub.Store)
            {
                if (d.official != (Tab == "official")) continue;
                any = true;
                Card(d);
            }
            if (!any)
            {
                RectTransform box = UiKit.Node(_list, "Empty");
                box.gameObject.AddComponent<LayoutElement>().preferredHeight = 170f;
                Text t = UiKit.Label(box, Tab == "official"
                    ? "No official drills yet. Save one with Official switched on and every coach sees it here."
                    : "Drills you save without Official show up here, just for you.", 14, UiKit.Muted, false, TextAnchor.UpperCenter);
                UiKit.PlaceWide(t.rectTransform, 20f, 20f, 30f, 60f);
                Button b = UiKit.TextButton(box, "Create a drill", 14, UiKit.Accent, Color.white, 20f, () => _hub.ChooseArea(false), out _);
                RectTransform br = (RectTransform)b.transform;
                br.anchorMin = br.anchorMax = new Vector2(0.5f, 1f);
                br.pivot = new Vector2(0.5f, 1f);
                br.sizeDelta = new Vector2(150f, 40f);
                br.anchoredPosition = new Vector2(0f, -100f);
            }
            _scroll.verticalNormalizedPosition = 1f;
        }

        void Card(DrillDoc d)
        {
            DrillDoc doc = d;
            Button card = UiKit.MakeButton(_list, "Card " + d.id, UiKit.Surface, 18f, () => _hub.Play(doc.Clone(), false));
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 104f;
            RectTransform cr = (RectTransform)card.transform;

            RectTransform thumb = UiKit.Node(cr, "Thumb");
            UiKit.Place(thumb, 10f, 10f, 84f, 84f);
            Thumbnail(thumb, d, 84f);

            Text title = UiKit.Label(cr, string.IsNullOrEmpty(d.title) ? "Untitled drill" : d.title, 16, UiKit.Ink, true);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.PlaceWide(title.rectTransform, 106f, 12f, 14f, 40f);
            string tags = d.cat + "  ·  " + d.area.name + "  ·  " + d.PlayerCount + " players  ·  " + d.steps.Count + " steps";
            float x = 106f;
            if (d.official)
            {
                Image badge = UiKit.Box(cr, "Official", UiKit.Accent, 10f);
                UiKit.Place(badge.rectTransform, x, 62f, 62f, 20f);
                Text bt = UiKit.Label(badge.transform, "Official", 11, Color.white, true, TextAnchor.MiddleCenter);
                UiKit.Fill(bt.rectTransform);
                x += 68f;
            }
            Text tt = UiKit.Label(cr, tags, 11, UiKit.Muted, false, TextAnchor.MiddleLeft);
            UiKit.PlaceWide(tt.rectTransform, x, 10f, 62f, 20f);
        }

        /// <summary>A small picture of a drill's start, with its first step's lines, filling a square.</summary>
        public static void Thumbnail(RectTransform box, DrillDoc d, float size)
        {
            Image bg = UiKit.Box(box, "Grass", AreaTexture.Grass, 12f);
            UiKit.Fill(bg.rectTransform);
            bg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            DrillArea a = d.area;
            float w = a.W + 2f * DrillArea.Margin, l = a.L + 2f * DrillArea.Margin;
            float k = size / Mathf.Min(w, l); // cover the square
            RectTransform content = UiKit.Node(bg.transform, "Content");
            Widgets.Center(content, new Vector2(w, l), Vector2.zero);
            content.localScale = new Vector3(k, k, 1f);
            RawImage pitch = UiKit.Fill(UiKit.Node(content, "Pitch")).gameObject.AddComponent<RawImage>();
            pitch.texture = AreaTexture.Get(a, 256);
            pitch.raycastTarget = false;
            RectTransform origin = UiKit.Node(content, "Origin");
            origin.anchorMin = origin.anchorMax = new Vector2(0.5f, 0.5f);
            origin.pivot = Vector2.zero;
            origin.sizeDelta = Vector2.zero;
            origin.anchoredPosition = new Vector2(-a.W / 2f, -a.L / 2f);
            RectTransform shapes = UiKit.Node(origin, "Shapes");
            shapes.anchorMin = shapes.anchorMax = Vector2.zero;
            shapes.pivot = Vector2.zero;
            shapes.sizeDelta = Vector2.zero;
            VectorGraphic g = shapes.gameObject.AddComponent<VectorGraphic>();
            var c = new DrillCanvas(g, null, a.R);
            var e = new DrillEngine(d);
            DrillState s = e.StartState();
            c.Begin();
            if (d.steps.Count > 0)
            {
                DrillState s1 = e.ApplyStep(d.steps[0], s);
                foreach (DrillAct x in d.steps[0].a)
                {
                    Vec2? from = x.IsBall ? e.BallAt(s) : (s.pos.ContainsKey(x.p) ? s.pos[x.p] : (Vec2?)null);
                    Vec2? to = e.TargetPt(x, s1.pos);
                    if (from.HasValue && to.HasValue) c.Arrow(x, DrillCanvas.V(from.Value), DrillCanvas.V(to.Value), new DrillCanvas.ArrowStyle());
                }
            }
            foreach (DrillItem it in d.items) if (!it.IsPlayer) c.Item(it, s.pos[it.id]);
            foreach (DrillItem it in d.items) if (it.IsPlayer) c.Item(it, s.pos[it.id]);
            Vec2? b = e.BallAt(s);
            if (b.HasValue) c.Ball(DrillCanvas.V(b.Value));
            c.End();
        }
    }

    /// <summary>Where does the drill happen? Full pitch, half pitch, penalty area, or a custom box.</summary>
    public class AreaChooserView
    {
        const float Side = 16f;
        public RectTransform Root { get; }
        readonly DrillsHub _hub;

        public AreaChooserView(RectTransform canvas, DrillsHub hub)
        {
            _hub = hub;
            Root = Widgets.NewScreen(canvas, "ChooseArea");
            float top = AppUI.TopInset + 10f;
            Button back = Widgets.IconButton(Root, "Back", Widgets.Chip, 40f, () => _hub.BackFromAreas(), Widgets.BackIcon);
            UiKit.Place((RectTransform)back.transform, Side, top + 2f, 40f, 40f);
            Text t = UiKit.Label(Root, "Where does the drill happen?", 19, UiKit.Ink, true, TextAnchor.MiddleLeft);
            UiKit.PlaceWide(t.rectTransform, Side + 50f, Side, top, 44f);

            float cw = (UiKit.RefWidth - 2f * Side - 10f) / 2f, ch = 172f, y = top + 58f;
            Card("Full pitch", DrillArea.Full(), Side, y, cw, ch);
            Card("Half pitch", DrillArea.Half(), Side + cw + 10f, y, cw, ch);
            Card("Penalty area", DrillArea.Box(), Side, y + ch + 10f, cw, ch);
            Card("Custom", null, Side + cw + 10f, y + ch + 10f, cw, ch);
            Root.gameObject.SetActive(false);
        }

        void Card(string name, DrillArea a, float x, float y, float w, float h)
        {
            DrillArea area = a;
            Button b = UiKit.MakeButton(Root, "Area " + name, UiKit.Surface, 18f, () =>
            {
                if (area == null) _hub.OpenCustom();
                else _hub.UseArea(area);
            });
            RectTransform rt = (RectTransform)b.transform;
            UiKit.Place(rt, x, y, w, h);
            Outline o = b.gameObject.AddComponent<Outline>();
            o.effectColor = UiKit.Line;
            DrillArea shown = a ?? DrillArea.Full();
            Image grass = UiKit.Box(rt, "Grass", AreaTexture.Grass, 10f);
            UiKit.PlaceWide(grass.rectTransform, 10f, 10f, 10f, 120f);
            float tw = shown.W + 2f * DrillArea.Margin, tl = shown.L + 2f * DrillArea.Margin, k = Mathf.Min((w - 20f) / tw, 120f / tl);
            RawImage pic = UiKit.Node(grass.transform, "Pitch").gameObject.AddComponent<RawImage>();
            pic.raycastTarget = false;
            pic.texture = AreaTexture.Get(shown, 320);
            Widgets.Center(pic.rectTransform, new Vector2(tw * k, tl * k), Vector2.zero);
            if (a == null)
            {
                // A dashed box on the pitch: the custom area.
                RectTransform origin = UiKit.Node(pic.rectTransform, "Box");
                Widgets.Center(origin, Vector2.zero, Vector2.zero);
                VectorGraphic g = origin.gameObject.AddComponent<VectorGraphic>();
                Vector2 c0 = new Vector2(-tw * k / 2f + (DrillArea.Margin + 18f) * k, tl * k / 2f - (DrillArea.Margin + 40f) * k);
                Vector2 c1 = c0 + new Vector2(30f * k, -42f * k);
                g.Polygon(new[] { c0, new Vector2(c1.x, c0.y), c1, new Vector2(c0.x, c1.y) }, new Color(1f, 1f, 1f, 0.12f));
                g.Polyline(new List<Vector2> { c0, new Vector2(c1.x, c0.y), c1, new Vector2(c0.x, c1.y), c0 }, 1.1f, Color.white, 3f, 2f, false);
                g.Commit();
            }
            Text label = UiKit.Label(rt, name, 15, UiKit.Ink, true, TextAnchor.MiddleLeft);
            UiKit.PlaceWide(label.rectTransform, 12f, 10f, 136f, 26f);
        }

        public void Show() => Root.gameObject.SetActive(true);
    }

    /// <summary>Custom area: the whole pitch with a box on it. Drag the box to move it, drag a dot to size it.</summary>
    public class CustomAreaView
    {
        const float Side = 16f, Min = 8f, Snap = 1.8f;
        /// <summary>Extra grass round the pitch, so the box's corner dots never sit under the frame's rounded corners.</summary>
        public const float FrameMargin = DrillArea.Margin + 5f;
        static readonly string[] Handles = { "n", "s", "e", "w", "nw", "ne", "sw", "se" };

        public RectTransform Root { get; }
        public PitchStage Stage { get; }
        /// <summary>The box in pitch metres.</summary>
        public float X0, Y0, X1, Y1;
        public bool IsFull => X0 < 1f && Y0 < 1f && X1 > DrillArea.PitchWidth - 1f && Y1 > DrillArea.PitchLength - 1f;

        readonly DrillsHub _hub;
        readonly Text _sub;
        readonly float _stageTop, _stageH;
        string _grab;
        int _pointer = -1;
        Vector2 _grabAt;
        float _g0, _g1, _g2, _g3;

        public CustomAreaView(RectTransform canvas, DrillsHub hub)
        {
            _hub = hub;
            Root = Widgets.NewScreen(canvas, "CustomArea");
            float top = AppUI.TopInset + 10f;
            Button back = Widgets.IconButton(Root, "Back", Widgets.Chip, 40f, () => _hub.BackFromCustom(), Widgets.BackIcon);
            UiKit.Place((RectTransform)back.transform, Side, top + 2f, 40f, 40f);
            Text t = UiKit.Label(Root, "Custom area", 19, UiKit.Ink, true);
            UiKit.PlaceWide(t.rectTransform, Side + 50f, 150f, top + 2f, 24f);
            _sub = UiKit.Label(Root, "Full pitch", 13, UiKit.Muted);
            UiKit.PlaceWide(_sub.rectTransform, Side + 50f, 150f, top + 26f, 18f);
            Button use = UiKit.TextButton(Root, "Use this area", 14, UiKit.Accent, Color.white, 20f, Use, out _);
            UiKit.PlaceRight((RectTransform)use.transform, Side, top + 2f, 124f, 40f);
            use.gameObject.name = "UseArea";

            float bottom = Widgets.ScreenHeight - AppUI.BottomInset - 10f;
            Button full = UiKit.TextButton(Root, "Whole pitch", 13, Widgets.Chip, UiKit.Ink, 20f, () => { X0 = 0f; Y0 = 0f; X1 = DrillArea.PitchWidth; Y1 = DrillArea.PitchLength; Draw(); }, out _);
            UiKit.PlaceRight((RectTransform)full.transform, Side, bottom - 40f, 112f, 40f);
            Text hint = UiKit.Label(Root, "Drag the box to move it. Drag a dot on a corner or side to make it bigger or smaller.", 13, UiKit.Muted, false, TextAnchor.MiddleLeft);
            UiKit.PlaceWide(hint.rectTransform, Side, Side + 122f, bottom - 46f, 52f);

            _stageTop = top + 56f;
            _stageH = bottom - 56f - _stageTop;
            Stage = new PitchStage(Root, "Stage", FrameMargin);
            UiKit.PlaceWide(Stage.Box, Side, Side, _stageTop, _stageH);
            StageInput input = Stage.Viewport.gameObject.AddComponent<StageInput>();
            input.down = Down;
            input.move = Move;
            input.up = e => { if (e.pointerId == _pointer) { _grab = null; _pointer = -1; } };
            Root.gameObject.SetActive(false);
        }

        public void Show(DrillArea current)
        {
            if (current != null && current.kind != "grid")
            {
                X0 = current.xo;
                Y0 = current.off;
                X1 = current.xo + current.W;
                Y1 = current.off + current.L;
            }
            else
            {
                X0 = 12f;
                Y0 = 62f;
                X1 = 56f;
                Y1 = 100f;
            }
            Root.gameObject.SetActive(true);
            Stage.Show(DrillArea.Full(), new Vector2(UiKit.RefWidth - 2f * Side, _stageH), 1200);
            Draw();
        }

        float HitRadius => Mathf.Max(2.4f, Mathf.Min(5.2f, Mathf.Min(X1 - X0, Y1 - Y0) / 4f));

        Vector2 HandlePos(string k)
        {
            float mx = (X0 + X1) / 2f, my = (Y0 + Y1) / 2f;
            float x = k.Contains("w") ? X0 : k.Contains("e") ? X1 : mx;
            float y = k.Contains("n") ? Y1 : k.Contains("s") ? Y0 : my;
            return new Vector2(x, y);
        }

        public void Draw()
        {
            DrillCanvas c = Stage.Canvas;
            c.Begin();
            VectorGraphic g = c.G;
            float m = FrameMargin, W = DrillArea.PitchWidth, L = DrillArea.PitchLength;
            var dim = new Color(0f, 0f, 0f, 0.45f);
            Rect(g, -m, -m, W + m, Y0, dim);
            Rect(g, -m, Y1, W + m, L + m, dim);
            Rect(g, -m, Y0, X0, Y1, dim);
            Rect(g, X1, Y0, W + m, Y1, dim);
            Rect(g, X0, Y0, X1, Y1, new Color(1f, 1f, 1f, 0.06f));
            var edge = new List<Vector2> { new Vector2(X0, Y0), new Vector2(X1, Y0), new Vector2(X1, Y1), new Vector2(X0, Y1), new Vector2(X0, Y0) };
            g.Polyline(edge, 0.7f, DrillCanvas.GhostColor, 2.2f, 1.4f, false);
            foreach (string k in Handles)
            {
                Vector2 p = HandlePos(k);
                float r = k.Length > 1 ? 2.1f : 1.6f;
                g.Circle(p, r + 0.4f, DrillCanvas.GhostFill);
                g.Circle(p, r - 0.4f, Color.white);
            }
            c.End();
            _sub.text = IsFull ? "Full pitch" : "Part of the pitch";
        }

        static void Rect(VectorGraphic g, float x0, float y0, float x1, float y1, Color c)
        {
            if (x1 <= x0 || y1 <= y0) return;
            g.Polygon(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) }, c);
        }

        void Down(UnityEngine.EventSystems.PointerEventData e)
        {
            if (_grab != null) return;
            Vector2 p = Stage.ScreenToMetres(e.position);
            string best = null;
            float bd = HitRadius;
            foreach (string k in Handles)
            {
                float d = Vector2.Distance(HandlePos(k), p);
                if (d < bd)
                {
                    bd = d;
                    best = k;
                }
            }
            if (best == null && p.x >= X0 && p.x <= X1 && p.y >= Y0 && p.y <= Y1) best = "move";
            if (best == null) return;
            _grab = best;
            _pointer = e.pointerId;
            _grabAt = p;
            _g0 = X0;
            _g1 = Y0;
            _g2 = X1;
            _g3 = Y1;
        }

        static float SnapTo(float v, float lo, float hi) => Mathf.Abs(v - lo) < Snap ? lo : Mathf.Abs(v - hi) < Snap ? hi : v;

        void Move(UnityEngine.EventSystems.PointerEventData e)
        {
            if (_grab == null || e.pointerId != _pointer) return;
            Vector2 p = Stage.ScreenToMetres(e.position);
            float dx = p.x - _grabAt.x, dy = p.y - _grabAt.y, PW = DrillArea.PitchWidth, PL = DrillArea.PitchLength;
            MoveBy(_grab, dx, dy, PW, PL);
            Draw();
        }

        /// <summary>Moves the box (<paramref name="k"/> "move") or one of its dots by metres, from where the drag started.</summary>
        public void MoveBy(string k, float dx, float dy, float PW = DrillArea.PitchWidth, float PL = DrillArea.PitchLength)
        {
            if (k == "move")
            {
                float w = _g2 - _g0, l = _g3 - _g1;
                float x0 = SnapTo(Mathf.Clamp(_g0 + dx, 0f, PW - w), 0f, PW - w), y0 = SnapTo(Mathf.Clamp(_g1 + dy, 0f, PL - l), 0f, PL - l);
                X0 = x0;
                Y0 = y0;
                X1 = x0 + w;
                Y1 = y0 + l;
                return;
            }
            if (k.Contains("w")) X0 = SnapTo(Mathf.Clamp(_g0 + dx, 0f, _g2 - Min), 0f, PW);
            if (k.Contains("e")) X1 = SnapTo(Mathf.Clamp(_g2 + dx, _g0 + Min, PW), 0f, PW);
            if (k.Contains("n")) Y1 = SnapTo(Mathf.Clamp(_g3 + dy, _g1 + Min, PL), 0f, PL);
            if (k.Contains("s")) Y0 = SnapTo(Mathf.Clamp(_g1 + dy, 0f, _g3 - Min), 0f, PL);
        }

        /// <summary>For tests: starts a drag of <paramref name="k"/> as if a finger went down on it.</summary>
        public void Grab(string k)
        {
            _grab = k;
            _g0 = X0;
            _g1 = Y0;
            _g2 = X1;
            _g3 = Y1;
        }

        public void Use() => _hub.UseArea(DrillArea.Custom(X0, Y0, X1, Y1));
    }
}
