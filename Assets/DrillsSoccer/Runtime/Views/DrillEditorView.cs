using System;
using System.Collections.Generic;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The drill editor. Drag players and equipment from the tray onto the pitch (Start), then in each step
    /// drag the ball to a team-mate to pass, drag players to make them run, tap a line to change it.
    /// All rules live in <see cref="DrillEngine"/>; this class turns touches into edits and draws the result.</summary>
    public class DrillEditorView
    {
        const float Side = 16f;
        const int MaxUndo = 80;

        public static readonly string[][] Tray =
        {
            new[] { DrillItem.Home, "Player" }, new[] { DrillItem.Away, "Opponent" }, new[] { DrillItem.Keeper, "Keeper" },
            new[] { "ball", "Ball" }, new[] { DrillItem.Cone, "Cone" }, new[] { DrillItem.Pole, "Pole" },
            new[] { DrillItem.Mannequin, "Mannequin" }, new[] { DrillItem.MiniGoal, "Mini goal" }, new[] { DrillItem.Hurdle, "Hurdle" },
        };

        public RectTransform Root { get; }
        public DrillDoc D { get; private set; }
        public DrillEngine E { get; private set; }
        /// <summary>-1 is Start (where everything begins); 0.. are the steps.</summary>
        public int Cur { get; private set; } = -1;
        /// <summary>The selected line (its options panel is open), or -1.</summary>
        public int Sel { get; private set; } = -1;
        public PitchStage Stage { get; }
        public bool PanelOpen => _panel.gameObject.activeSelf;
        public string HintText => _hint.text;
        public int UndoCount => _hist.Count;
        public IList<DrillSuggestion> Ghosts => _ghosts;

        readonly DrillsHub _hub;
        readonly List<string> _hist = new List<string>();
        readonly InputField _title;
        readonly Button _undo;
        readonly RectTransform _steps, _tray, _trayView, _panel, _bottom;
        readonly ScrollRect _stepsScroll, _trayScroll;
        readonly Text _hint, _areaLabel;
        readonly Button _zoomOut, _zoomIn, _zoomFit;
        readonly Image _bin;
        readonly PitchStage.Overlay _ghostLayer;
        readonly Image _ballPulse, _handlePulse;
        readonly List<Button> _trayButtons = new List<Button>();
        readonly float _stageTop;

        List<DrillSuggestion> _ghosts = new List<DrillSuggestion>();
        string _stepsKey;
        Vector2? _selTip;
        Vector2? _ballSpot;
        float _panelHeight;

        // ---------- Construction ----------

        public DrillEditorView(RectTransform canvas, DrillsHub hub)
        {
            _hub = hub;
            Root = Widgets.NewScreen(canvas, "DrillEditor");
            float top = AppUI.TopInset + 10f;
            float W = UiKit.RefWidth;

            Button back = Widgets.IconButton(Root, "Back", Widgets.Chip, 40f, () => _hub.ShowList(), Widgets.BackIcon);
            UiKit.Place((RectTransform)back.transform, Side, top + 2f, 40f, 40f);
            Button play = UiKit.MakeButton(Root, "Play", UiKit.Accent, 20f, Play);
            UiKit.PlaceRight((RectTransform)play.transform, Side, top + 2f, 84f, 40f);
            UiKit.Triangle(play.transform, Color.white, 12f, false, -18f);
            Text pl = UiKit.Label(play.transform, "Play", 14, Color.white, true, TextAnchor.MiddleCenter);
            UiKit.Fill(pl.rectTransform, 26, 0, 0, 0);
            _undo = UiKit.TextButton(Root, "Undo", 13, Widgets.Chip, UiKit.Ink, 20f, Undo, out _);
            UiKit.PlaceRight((RectTransform)_undo.transform, Side + 84f + 8f, top + 2f, 58f, 40f);
            _title = Widgets.Field(Root, "", "Name this drill", 17, 40, new Color(0, 0, 0, 0));
            UiKit.Place((RectTransform)_title.transform, Side + 44f, top, W - (Side + 44f) - (Side + 84f + 8f + 58f + 6f), 44f);
            _title.onValueChanged.AddListener(v => { if (D != null) D.title = v; });

            _steps = Widgets.ScrollRow(Root, "Steps", 6f, (int)Side, out _stepsScroll);
            UiKit.PlaceWide((RectTransform)_steps.parent, 0f, 0f, top + 48f, 44f);
            _stageTop = top + 96f;

            Stage = new PitchStage(Root, "Stage");
            StageInput input = Stage.Viewport.gameObject.AddComponent<StageInput>();
            input.down = Down;
            input.move = Move;
            input.up = Up;
            input.scroll = e => Stage.ZoomAround(e.position, Stage.Zoom * (e.scrollDelta.y > 0 ? 1.15f : 1f / 1.15f));
            Stage.ZoomChanged += UpdateZoomButtons;
            _ghostLayer = Stage.AddOverlay("Ghosts");
            _ballPulse = Stage.AddPulse("BallPulse");
            _handlePulse = Stage.AddPulse("HandlePulse");

            _bin = UiKit.Box(Stage.Viewport, "Bin", new Color(0.04f, 0.055f, 0.047f, 0.65f), 27f);
            Widgets.Center(_bin.rectTransform, new Vector2(54f, 54f), Vector2.zero);
            _bin.rectTransform.anchorMin = _bin.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _bin.rectTransform.anchoredPosition = new Vector2(0f, 39f);
            Widgets.BinIcon(_bin.rectTransform, Color.white);
            _bin.gameObject.SetActive(false);

            _hint = UiKit.Label(Root, "", 13, UiKit.Muted, false, TextAnchor.MiddleLeft);

            _trayView = UiKit.Node(Root, "TrayBox");
            Image trayBg = _trayView.gameObject.AddComponent<Image>();
            trayBg.color = UiKit.Surface;
            UiKit.Round(trayBg, 18f);
            _tray = Widgets.ScrollRow(_trayView, "Tray", 6f, 6, out _trayScroll);
            UiKit.Fill((RectTransform)_tray.parent);
            BuildTray();

            Image panelBg = UiKit.Box(Root, "Panel", UiKit.Surface, 18f);
            panelBg.raycastTarget = true;
            _panel = panelBg.rectTransform;
            _panel.gameObject.SetActive(false);

            _bottom = UiKit.Node(Root, "Bottom");
            Button area = UiKit.TextButton(_bottom, "Area", 12, Widgets.Chip, UiKit.Ink, 20f, () => _hub.ChooseArea(true), out _areaLabel);
            UiKit.Place((RectTransform)area.transform, 0f, 2f, 112f, 40f);
            Button save = UiKit.TextButton(_bottom, "Save drill", 14, Widgets.Chip, UiKit.Ink, 20f, OpenSave, out _);
            UiKit.PlaceRight((RectTransform)save.transform, 0f, 2f, 98f, 40f);
            RectTransform zoom = Widgets.HRow(_bottom, "Zoom", 6f, TextAnchor.MiddleCenter);
            zoom.anchorMin = zoom.anchorMax = new Vector2(0.5f, 0.5f);
            zoom.sizeDelta = new Vector2(136f, 40f);
            zoom.anchoredPosition = new Vector2(3f, 0f);
            _zoomOut = ZoomButton(zoom, "ZoomOut", () => Stage.ZoomCentre(1f / 1.4f), r => Widgets.MinusIcon(r, UiKit.Ink));
            _zoomIn = ZoomButton(zoom, "ZoomIn", () => Stage.ZoomCentre(1.4f), r => Widgets.PlusIcon(r, UiKit.Ink));
            _zoomFit = UiKit.TextButton(zoom, "Fit", 12, Widgets.Chip, UiKit.Ink, 20f, () => Stage.Fit(), out _);
            _zoomFit.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;

            Root.gameObject.SetActive(false);
        }

        static Button ZoomButton(RectTransform row, string name, Action click, Action<RectTransform> icon)
        {
            Button b = Widgets.IconButton(row, name, Widgets.Chip, 40f, click, icon);
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;
            return b;
        }

        void BuildTray()
        {
            foreach (string[] t in Tray)
            {
                string type = t[0];
                Button b = UiKit.MakeButton(_tray, "Tray " + type, new Color(1, 1, 1, 0), 12f, null);
                b.gameObject.AddComponent<LayoutElement>().preferredWidth = 62f;
                LayoutElement le = b.GetComponent<LayoutElement>();
                le.preferredHeight = 60f;
                RectTransform icon = UiKit.Node(b.transform, "Icon");
                icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 1f);
                icon.pivot = new Vector2(0.5f, 0.5f);
                icon.sizeDelta = new Vector2(30f, 30f);
                icon.anchoredPosition = new Vector2(0f, -20f);
                DrawIcon(icon, type, 1f);
                Text label = UiKit.Label(b.transform, t[1], 11, UiKit.Ink, true, TextAnchor.MiddleCenter);
                UiKit.PlaceWide(label.rectTransform, 0, 0, 38, 16);
                TrayItem ti = b.gameObject.AddComponent<TrayItem>();
                ti.editor = this;
                ti.type = type;
                ti.scroll = _trayScroll;
                _trayButtons.Add(b);
            }
        }

        /// <summary>Draws a tray icon (an item, or the ball) into a 30 point box.</summary>
        public static VectorGraphic DrawIcon(RectTransform box, string type, float alpha)
        {
            VectorGraphic g = box.gameObject.AddComponent<VectorGraphic>();
            var c = new DrillCanvas(g, null, 9f);
            c.Begin();
            if (type == "ball") c.Ball(Vector2.zero, 7f);
            else c.Item(type, "", type == DrillItem.MiniGoal ? new Vector2(0f, -4f) : Vector2.zero, false, alpha);
            c.End();
            return g;
        }

        // ---------- Opening ----------

        /// <summary>Opens a drill for editing. A new drill starts at Start; <paramref name="step"/> picks another step.</summary>
        public void Open(DrillDoc d, int step = -1, bool keepHistory = false)
        {
            D = d;
            E = new DrillEngine(d);
            if (!keepHistory) _hist.Clear();
            Cur = Mathf.Clamp(step, -1, d.steps.Count - 1);
            ClosePanel();
            _title.text = d.title ?? "";
            _areaLabel.text = d.area.name;
            Stage.ForgetArea();
            Root.gameObject.SetActive(true);
            Layout();
            Draw();
        }

        public void Hide()
        {
            CancelDrag();
            Root.gameObject.SetActive(false);
        }

        /// <summary>Puts the stage, hint and tray (or line options) where they fit.</summary>
        void Layout()
        {
            float H = Widgets.ScreenHeight, W = UiKit.RefWidth;
            float bottomY = H - AppUI.BottomInset - 10f - 44f;
            UiKit.PlaceWide(_bottom, Side, Side, bottomY, 44f);
            float boxH = PanelOpen ? _panelHeight : 72f;
            float boxY = bottomY - 8f - boxH;
            UiKit.PlaceWide(_trayView, Side, Side, boxY, 72f);
            UiKit.PlaceWide(_panel, Side, Side, boxY, boxH);
            float hintY = boxY - 4f - 40f;
            UiKit.PlaceWide(_hint.rectTransform, Side + 2f, Side, hintY, 40f);
            float stageH = Mathf.Max(160f, hintY - 4f - _stageTop);
            UiKit.PlaceWide(Stage.Box, Side, Side, _stageTop, stageH);
            if (D != null) Stage.Show(D.area, new Vector2(W - 2f * Side, stageH));
        }

        void UpdateZoomButtons()
        {
            if (_zoomOut == null) return;
            _zoomOut.interactable = Stage.Zoom > 1.02f;
            _zoomIn.interactable = Stage.Zoom < PitchStage.MaxZoom - 0.02f;
            _zoomFit.gameObject.SetActive(Stage.Zoom > 1.02f);
            _zoomOut.GetComponent<Image>().color = _zoomOut.interactable ? Widgets.Chip : new Color(Widgets.Chip.r, Widgets.Chip.g, Widgets.Chip.b, 0.45f);
            _zoomIn.GetComponent<Image>().color = _zoomIn.interactable ? Widgets.Chip : new Color(Widgets.Chip.r, Widgets.Chip.g, Widgets.Chip.b, 0.45f);
        }

        // ---------- Undo ----------

        public void Snapshot()
        {
            _hist.Add(DrillJson.ToJson(D));
            if (_hist.Count > MaxUndo) _hist.RemoveAt(0);
        }

        void PopSnapshot()
        {
            if (_hist.Count > 0) _hist.RemoveAt(_hist.Count - 1);
        }

        void Restore(string json)
        {
            string title = D.title;
            D = DrillJson.FromJson(json);
            D.title = title;
            E = new DrillEngine(D);
        }

        public void Undo()
        {
            if (_hist.Count == 0)
            {
                _hub.Toast("Nothing to undo");
                return;
            }
            ClosePanel();
            Restore(_hist[_hist.Count - 1]);
            PopSnapshot();
            Cur = Math.Min(Cur, D.steps.Count - 1);
            _areaLabel.text = D.area.name;
            Layout();
            Draw();
        }

        // ---------- Steps ----------

        public void SelectStep(int i)
        {
            Cur = Mathf.Clamp(i, -1, D.steps.Count - 1);
            ClosePanel();
            Draw();
        }

        public void AddStep()
        {
            Snapshot();
            D.steps.Add(new DrillStepDoc());
            Cur = D.steps.Count - 1;
            ClosePanel();
            Draw();
            Canvas.ForceUpdateCanvases();
            _stepsScroll.horizontalNormalizedPosition = 1f;
        }

        public void DeleteStep(int i)
        {
            if (i < 0 || i >= D.steps.Count) return;
            Snapshot();
            D.steps.RemoveAt(i);
            Cur = Math.Min(i, D.steps.Count - 1);
            ClosePanel();
            Draw();
        }

        void RenderSteps()
        {
            string key = Cur + "/" + D.steps.Count;
            if (key == _stepsKey) return;
            _stepsKey = key;
            Widgets.Clear(_steps);
            StepPill("Start", Cur < 0, () => SelectStep(-1), false);
            for (int i = 0; i < D.steps.Count; i++)
            {
                int k = i;
                bool on = Cur == i;
                Button b = StepPill("Step " + (i + 1), on, () => SelectStep(k), on);
                if (on)
                {
                    // A small cross on the chosen step deletes it.
                    Button del = UiKit.TextButton(b.transform, "×", 17, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.75f), 12f, () => DeleteStep(k), out _);
                    RectTransform dr = (RectTransform)del.transform;
                    UiKit.PlaceRight(dr, 4f, 2f, 28f, 28f);
                    dr.gameObject.name = "DeleteStep";
                }
            }
            Text label;
            Button add = Widgets.Pill(_steps, "+ Step", UiKit.Background, UiKit.Ink, 13, AddStep, out label, 13f);
            add.gameObject.name = "AddStep";
            add.GetComponent<LayoutElement>().preferredHeight = 32f;
            Outline o = add.gameObject.AddComponent<Outline>();
            o.effectColor = UiKit.Muted;
        }

        Button StepPill(string text, bool on, Action click, bool withDelete)
        {
            Text label;
            Button b = Widgets.Pill(_steps, text, on ? UiKit.Ink : Widgets.Chip, on ? Color.white : UiKit.Ink, 13, click, out label, 13f);
            LayoutElement le = b.GetComponent<LayoutElement>();
            le.preferredHeight = 32f;
            if (withDelete)
            {
                le.preferredWidth += 22f;
                label.rectTransform.offsetMax = new Vector2(-22f, 0f);
            }
            return b;
        }

        // ---------- Drawing ----------

        float R => D.area.R;

        public void Draw()
        {
            if (D == null) return;
            float r = R;
            DrillState s = E.StateAt(Math.Max(0, Cur));
            DrillStepDoc step = Cur >= 0 && Cur < D.steps.Count ? D.steps[Cur] : null;
            DrillState s1 = step != null ? E.ApplyStep(step, s) : null;
            DrillCanvas c = Stage.Canvas;
            c.Begin();
            _selTip = null;
            if (step != null)
            {
                for (int i = 0; i < step.a.Count; i++)
                {
                    DrillAct x = step.a[i];
                    Vec2 from;
                    if (!s.pos.TryGetValue(x.p, out from)) continue;
                    Vec2? to = E.TargetPt(x, s1.pos);
                    if (!to.HasValue) continue;
                    var st = new DrillCanvas.ArrowStyle { bad = s1.bad.Contains(x), sel = Sel == i, chip = true };
                    Vector2? tip;
                    if (x.IsBall)
                    {
                        Vec2? b = E.BallAt(s);
                        if (!b.HasValue) continue;
                        tip = c.Arrow(x, DrillCanvas.V(b.Value), DrillCanvas.V(to.Value), st);
                    }
                    else tip = c.Arrow(x, DrillCanvas.V(from), DrillCanvas.V(to.Value), st);
                    if (Sel == i) _selTip = tip ?? DrillCanvas.V(to.Value);
                }
                _ghosts = _drag != null ? new List<DrillSuggestion>() : E.Suggestions(Cur, s);
            }
            else _ghosts = new List<DrillSuggestion>();

            string hot = _drag != null ? _drag.hot : null;
            foreach (DrillItem it in D.items) if (!it.IsPlayer) c.Item(it, s.pos[it.id], hot == it.id);
            foreach (DrillItem it in D.items) if (it.IsPlayer) c.Item(it, s.pos[it.id], hot == it.id);
            Vec2? ball = E.BallAt(s);
            _ballSpot = null;
            if (ball.HasValue && !(_drag != null && _drag.kind == DragKind.Ball && Cur >= 0))
            {
                c.Ball(DrillCanvas.V(ball.Value));
                _ballSpot = DrillCanvas.V(ball.Value);
            }
            if (_drag != null && _drag.preview != null) _drag.preview(c);
            if (step != null && Sel >= 0 && Sel < step.a.Count && _selTip.HasValue)
            {
                Color ac = DrillCanvas.ActColor(step.a[Sel].t);
                c.G.Circle(_selTip.Value, r * 0.57f, ac);
                c.G.Circle(_selTip.Value, r * 0.39f, Color.white);
            }
            c.End();

            // Suggestions blink on their own layer.
            DrillCanvas g = _ghostLayer.Canvas;
            g.R = r;
            g.Begin();
            Vec2? from0 = E.BallAt(s);
            if (from0.HasValue)
                foreach (DrillSuggestion gs in _ghosts)
                {
                    Vec2? to = E.TargetPt(gs.act, s.pos);
                    if (to.HasValue) g.Ghost(DrillCanvas.V(from0.Value), DrillCanvas.V(to.Value), gs.act.toId != null, gs.label, 1f);
                }
            g.End();

            Stage.PlacePulse(_ballPulse, Cur >= 0 && _ghosts.Count > 0 && _ballSpot.HasValue ? _ballSpot : null, r * 0.6f * 2.2f, r * 0.6f * 0.35f);
            Stage.PlacePulse(_handlePulse, _selTip, r * 0.75f, r * 0.14f);

            RenderSteps();
            RenderHint(s, s1);
            foreach (Button b in _trayButtons)
            {
                bool off = b.GetComponent<TrayItem>().type == "ball" && D.ball != null;
                CanvasGroup cg = b.GetComponent<CanvasGroup>();
                if (cg == null) cg = b.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = off ? 0.35f : 1f;
            }
            _undo.GetComponentInChildren<Text>().color = _hist.Count > 0 ? UiKit.Ink : UiKit.Line;
        }

        void RenderHint(DrillState s, DrillState s1)
        {
            if (Cur < 0)
            {
                _hint.text = D.PlayerCount > 0
                    ? "<b>Start:</b> where everything begins. Drag things to place them, drag the ball onto a player to give it, on the side you drop it. Then tap <b>+ Step</b>."
                    : "<b>Drag players, cones and goals</b> from the tray onto the pitch.";
                _hint.color = UiKit.Muted;
                return;
            }
            DrillStepDoc step = D.steps[Cur];
            _hint.color = UiKit.Muted;
            if (s1 != null && s1.bad.Count > 0)
            {
                _hint.text = E.Describe(step, s);
                _hint.color = Widgets.Danger;
                return;
            }
            if (Sel >= 0 && Sel < step.a.Count)
            {
                DrillAct sa = step.a[Sel];
                _hint.text = "<b>Drag the white dot</b> to change where " + (sa.IsBall ? "the ball" : E.Name(sa.p)) + " goes. Its options are below.";
                return;
            }
            if (_ghosts.Count > 0)
            {
                string h = E.Name(s.holder);
                _hint.text = "<b>" + h + " has the ball.</b> Tap a blinking arrow, or drag the ball to anyone. Drag it round " + h + " to change its side. Drag players to make them run.";
                return;
            }
            _hint.text = E.Describe(step, s) + " <color=#5F6368>Tap a line to adjust it. Pinch or use + to zoom.</color>";
        }

        /// <summary>Called every frame: pinch zoom, blinking suggestions and pulses.</summary>
        public void Tick()
        {
            if (!Root.gameObject.activeSelf) return;
            float t = Time.unscaledTime;
            _ghostLayer.Group.alpha = 0.625f + 0.375f * Mathf.Cos(t * Mathf.PI * 2f);
            PitchStage.AnimatePulse(_ballPulse, t);
            PitchStage.AnimatePulse(_handlePulse, t);
            HandlePinch();
        }

        // ---------- Pinch ----------

        bool _pinching;
        float _pinchStart, _pinchZoom;
        Vector2 _pinchMid;

        void HandlePinch()
        {
            if (Input.touchCount != 2)
            {
                _pinching = false;
                return;
            }
            UnityEngine.Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
            Vector2 mid = (a.position + b.position) / 2f;
            float d = Mathf.Max(1f, Vector2.Distance(a.position, b.position));
            if (!_pinching)
            {
                if (!Stage.Contains(mid)) return;
                // Two fingers: zoom, and forget whatever the first finger was doing.
                if (_drag != null)
                {
                    CancelDrag();
                    Draw();
                }
                _pinching = true;
                _pinchStart = d;
                _pinchZoom = Stage.Zoom;
                _pinchMid = mid;
                return;
            }
            Stage.ZoomAround(mid, _pinchZoom * d / _pinchStart);
            Stage.Pan(mid - _pinchMid);
            _pinchMid = mid;
        }

        // ---------- Touch ----------

        enum DragKind { Pan, Handle, Act, Item, Ball }

        class Drag
        {
            public DragKind kind;
            public int pointer;
            public Vector2 start, last;
            public DrillState state;
            public bool moved, snap;
            public string id;
            public int index = -1;
            public Vec2 off;
            public string hot;
            public Action<DrillCanvas> preview;
        }

        Drag _drag;
        string _lastTapId;
        float _lastTapTime;

        float Threshold => 7f * AppUI.Scale;

        bool Touching => Input.touchCount >= 2 || _pinching;

        void Down(PointerEventData e)
        {
            if (D == null || _drag != null || Touching) return;
            Vec2 pt = Stage.ScreenToVec(e.position);
            float r = R;
            DrillState st = E.StateAt(Math.Max(0, Cur));

            if (Sel >= 0 && _selTip.HasValue && Vector2.Distance(_selTip.Value, DrillCanvas.V(pt)) < r * 1.5f)
            {
                _drag = new Drag { kind = DragKind.Handle, pointer = e.pointerId, start = e.position, last = e.position, state = st, index = Sel };
                return;
            }
            int ghost = GhostAt(pt, st);
            if (ghost >= 0)
            {
                TakeSuggestion(ghost);
                return;
            }
            string id = ItemAt(pt, st);
            if (id != null)
            {
                _drag = new Drag { kind = id == "ball" ? DragKind.Ball : DragKind.Item, pointer = e.pointerId, start = e.position, last = e.position, state = st, id = id };
                return;
            }
            int act = LineAt(pt, st);
            if (act >= 0)
            {
                _drag = new Drag { kind = DragKind.Act, pointer = e.pointerId, start = e.position, last = e.position, state = st, index = act };
                return;
            }
            _drag = new Drag { kind = DragKind.Pan, pointer = e.pointerId, start = e.position, last = e.position, state = st };
        }

        /// <summary>The item (or "ball") under a point: the ball first, then players, then equipment.</summary>
        public string ItemAt(Vec2 pt, DrillState st)
        {
            float r = R;
            if (_ballSpot.HasValue && Vector2.Distance(_ballSpot.Value, DrillCanvas.V(pt)) < r * 1.05f) return "ball";
            string best = null;
            float bd = r * 1.45f;
            foreach (DrillItem it in D.items)
            {
                if (!it.IsPlayer) continue;
                float d = Vec2.Distance(st.pos[it.id], pt);
                if (d < bd)
                {
                    bd = d;
                    best = it.id;
                }
            }
            if (best != null) return best;
            bd = r * 1.3f;
            foreach (DrillItem it in D.items)
            {
                if (it.IsPlayer) continue;
                Vec2 p = st.pos[it.id];
                if (it.type == DrillItem.MiniGoal) p = new Vec2(p.x, p.y + r * 0.45f);
                float d = Vec2.Distance(p, pt);
                if (d < bd)
                {
                    bd = d;
                    best = it.id;
                }
            }
            return best;
        }

        int GhostAt(Vec2 pt, DrillState st)
        {
            Vec2? from = E.BallAt(st);
            if (!from.HasValue) return -1;
            float r = R;
            for (int k = 0; k < _ghosts.Count; k++)
            {
                Vec2? to = E.TargetPt(_ghosts[k].act, st.pos);
                if (!to.HasValue) continue;
                Vector2 p = DrillCanvas.V(from.Value), q = DrillCanvas.V(to.Value);
                Vector2 chip = p + (q - p) * 0.55f;
                if (Vector2.Distance(chip, DrillCanvas.V(pt)) < r * 1.4f) return k;
                float t;
                if (SegDist(DrillCanvas.V(pt), p + (q - p).normalized * r * 1.2f, q - (q - p).normalized * r * 1.3f, out t) < r * 0.9f) return k;
            }
            return -1;
        }

        /// <summary>The line of the current step under a point, or -1.</summary>
        int LineAt(Vec2 pt, DrillState s)
        {
            if (Cur < 0) return -1;
            DrillStepDoc step = D.steps[Cur];
            DrillState s1 = E.ApplyStep(step, s);
            float r = R, best = r * 0.85f;
            int hit = -1;
            Vector2 p = DrillCanvas.V(pt);
            for (int i = 0; i < step.a.Count; i++)
            {
                DrillAct x = step.a[i];
                Vec2 from0;
                if (!s.pos.TryGetValue(x.p, out from0)) continue;
                Vec2? to = E.TargetPt(x, s1.pos);
                Vec2? from = x.IsBall ? E.BallAt(s) : from0;
                if (!to.HasValue || !from.HasValue) continue;
                Vector2 a = DrillCanvas.V(from.Value), b = DrillCanvas.V(to.Value);
                float d;
                if (x.IsCross)
                {
                    Vec2 n = DrillPlayback.Bow(from.Value, to.Value);
                    Vector2 ctrl = (a + b) / 2f + new Vector2(n.x, n.y), prev = a;
                    d = float.MaxValue;
                    for (int k = 1; k <= 16; k++)
                    {
                        float t = k / 16f, u;
                        Vector2 q = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * ctrl + t * t * b;
                        d = Mathf.Min(d, SegDist(p, prev, q, out u));
                        prev = q;
                    }
                }
                else
                {
                    float u;
                    d = SegDist(p, a, b, out u);
                }
                if (d < best)
                {
                    best = d;
                    hit = i;
                }
            }
            return hit;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            t = l2 < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Takes suggestion <paramref name="k"/> (a blinking arrow).</summary>
        public void TakeSuggestion(int k)
        {
            if (k < 0 || k >= _ghosts.Count || Cur < 0) return;
            DrillSuggestion s = _ghosts[k];
            Snapshot();
            DrillEngine.SetBallAction(D.steps[Cur], s.act.Copy());
            Draw();
            _hub.Toast(s.act.t == DrillAct.Pass ? "Pass to " + E.Name(s.act.toId) + " added. Tap the line to pick the foot." : "Shot added.");
        }

        void Move(PointerEventData e)
        {
            Drag drag = _drag;
            if (drag == null || e.pointerId != drag.pointer) return;
            if (Touching) return;
            if (!drag.moved && Vector2.Distance(e.position, drag.start) < Threshold) return;
            float r = R;

            if (drag.kind == DragKind.Pan)
            {
                drag.moved = true;
                Stage.Pan(e.position - drag.last);
                drag.last = e.position;
                return;
            }
            if (drag.kind == DragKind.Act)
            {
                drag.kind = DragKind.Handle;
                Sel = drag.index;
            }
            if (drag.kind == DragKind.Handle)
            {
                Vec2 pe = Stage.ScreenToVec(e.position);
                if (!drag.moved)
                {
                    drag.moved = true;
                    Snapshot();
                    DrillAct a0 = Cur >= 0 && drag.index < D.steps[Cur].a.Count ? D.steps[Cur].a[drag.index] : null;
                    DrillState s1 = a0 != null ? E.ApplyStep(D.steps[Cur], drag.state) : null;
                    Vec2? t0 = a0 != null ? E.TargetPt(a0, s1.pos) : null;
                    Vec2 p0 = Stage.ScreenToVec(drag.start);
                    drag.off = t0.HasValue ? new Vec2(t0.Value.x - p0.x, t0.Value.y - p0.y) : new Vec2(0f, 0f);
                }
                drag.hot = MoveTarget(drag.index, E.Clamp(new Vec2(pe.x + drag.off.x, pe.y + drag.off.y)), drag.state);
                Sel = drag.index;
                Draw();
                return;
            }

            Vec2 pt = E.Clamp(Stage.ScreenToVec(e.position));
            DrillItem it = D.Item(drag.id);
            bool isBall = drag.kind == DragKind.Ball;
            bool placing = Cur < 0 || (it != null && !it.IsPlayer);
            if (!drag.moved)
            {
                drag.moved = true;
                if (placing)
                {
                    Snapshot();
                    drag.snap = true;
                    _bin.gameObject.SetActive(true);
                }
            }
            drag.preview = null;
            drag.hot = null;
            if (placing)
            {
                bool hot = OverBin(e.position);
                _bin.color = hot ? Widgets.Danger : new Color(0.04f, 0.055f, 0.047f, 0.65f);
                _bin.rectTransform.localScale = Vector3.one * (hot ? 1.18f : 1f);
                if (isBall)
                {
                    D.ball = new DrillBall { x = pt.x, y = pt.y };
                    DrillItem near = E.NearestPlayer(pt, null, r * 2.2f, drag.state);
                    drag.hot = near != null ? near.id : null;
                }
                else
                {
                    DrillAlign g = E.AlignSnap(pt, it.id);
                    it.x = g.pt.x;
                    it.y = g.pt.y;
                    drag.preview = c => c.Guides(g);
                }
            }
            else if (isBall)
            {
                Vec2? from = E.BallAt(drag.state);
                if (drag.state.holder == null || !from.HasValue)
                {
                    _hub.Toast("Nobody has the ball in this step. Give it to a player in Start or an earlier step.");
                    _drag = null;
                    Draw();
                    return;
                }
                Vec2 hp = drag.state.pos[drag.state.holder];
                if (Vec2.Distance(pt, hp) < r * 2.4f)
                {
                    Vec2 v = DrillEngine.SideDir(DrillEngine.SideFrom(pt.x - hp.x, pt.y - hp.y));
                    float k = r * 1.7f;
                    drag.hot = drag.state.holder;
                    var spot = new Vector2(hp.x + v.x * k, hp.y + v.y * k);
                    drag.preview = c => c.Ball(spot);
                    Draw();
                    return;
                }
                DrillAim am = E.AimAt(pt, drag.state.holder, drag.state);
                DrillItem mate = am.mate;
                drag.hot = mate != null ? mate.id : null;
                string sd = mate != null ? E.DropSide(pt, drag.state.pos[mate.id]) : null;
                var tmp = new DrillAct
                {
                    t = am.goal.HasValue ? DrillAct.Shot : DrillAct.Pass, toId = mate != null ? mate.id : null,
                    to = mate != null ? (Vec2?)null : pt, foot = "R", part = "inside", side = sd,
                };
                Vec2 tp = mate != null ? E.TargetPt(tmp, drag.state.pos).Value : am.goal ?? pt;
                Vec2 ballAt = mate != null && sd != null ? tp : pt;
                Vec2 fromV = from.Value;
                drag.preview = c =>
                {
                    c.Arrow(tmp, DrillCanvas.V(fromV), DrillCanvas.V(tp), new DrillCanvas.ArrowStyle());
                    c.Ball(DrillCanvas.V(ballAt));
                };
            }
            else
            {
                Vec2 from = drag.state.pos[drag.id];
                DrillItem sn = E.SpotSnap(pt, drag.id, drag.state);
                if (sn != null)
                {
                    pt = drag.state.pos[sn.id];
                    drag.hot = sn.id;
                }
                DrillAct ba0 = DrillEngine.BallAction(D.steps[Cur]);
                bool dribble = drag.state.holder == drag.id && !(ba0 != null && ba0.t != DrillAct.Dribble && ba0.p == drag.id);
                var tmp = new DrillAct { t = dribble ? DrillAct.Dribble : DrillAct.Run, p = drag.id, to = pt };
                Vec2 at = pt;
                drag.preview = c =>
                {
                    c.Arrow(tmp, DrillCanvas.V(from), DrillCanvas.V(at), new DrillCanvas.ArrowStyle());
                    c.Item(it, at, false, true);
                };
            }
            Draw();
        }

        bool OverBin(Vector2 screen)
        {
            if (!_bin.gameObject.activeSelf) return false;
            Vector3[] c = new Vector3[4];
            _bin.rectTransform.GetWorldCorners(c);
            float pad = 14f * AppUI.Scale;
            return screen.x > c[0].x - pad && screen.x < c[2].x + pad && screen.y > c[0].y - pad && screen.y < c[2].y + pad;
        }

        /// <summary>Moves the end of line <paramref name="i"/>: the ball snaps to a team-mate or a goal, a runner to a team-mate's spot.
        /// Returns the id to highlight.</summary>
        string MoveTarget(int i, Vec2 pt, DrillState st)
        {
            if (Cur < 0 || i >= D.steps[Cur].a.Count) return null;
            DrillAct a = D.steps[Cur].a[i];
            if (a.IsBall)
            {
                DrillAim am = E.AimAt(pt, a.p, st);
                if (am.mate != null)
                {
                    a.t = DrillAct.Pass;
                    a.toId = am.mate.id;
                    a.to = null;
                    a.recv = a.recv ?? "R";
                    a.side = E.DropSide(pt, st.pos[am.mate.id]);
                    return am.mate.id;
                }
                if (am.goal.HasValue)
                {
                    a.t = DrillAct.Shot;
                    a.toId = null;
                    a.to = am.goal;
                    a.recv = null;
                    a.side = null;
                    a.lift = null;
                    return null;
                }
                a.toId = null;
                a.to = pt;
                a.recv = null;
                a.side = null;
                return null;
            }
            DrillItem sn = E.SpotSnap(pt, a.p, st);
            a.to = sn != null ? st.pos[sn.id] : pt;
            return sn != null ? sn.id : null;
        }

        void Up(PointerEventData e)
        {
            Drag d = _drag;
            if (d == null || e.pointerId != d.pointer) return;
            bool overBin = OverBin(e.position);
            _drag = null;
            HideBin();
            float r = R;
            if (Touching)
            {
                Draw();
                return;
            }
            if (d.kind == DragKind.Pan)
            {
                if (!d.moved && Sel >= 0)
                {
                    ClosePanel();
                    Draw();
                }
                return;
            }
            if (d.kind == DragKind.Handle)
            {
                if (d.moved && PanelOpen && Cur >= 0 && d.index < D.steps[Cur].a.Count) OpenLine(d.index);
                else Draw();
                return;
            }
            if (d.kind == DragKind.Act)
            {
                OpenLine(d.index);
                return;
            }
            DrillItem it = D.Item(d.id);
            bool isBall = d.kind == DragKind.Ball;
            if (!d.moved)
            {
                if (it != null && it.IsPlayer) TapPlayer(it);
                else Draw();
                return;
            }
            Vec2 pt = E.Clamp(Stage.ScreenToVec(e.position));
            if (d.snap)
            {
                if (overBin)
                {
                    if (isBall) D.ball = null;
                    else D.RemoveItem(it.id);
                    _hub.Toast("Removed");
                    Draw();
                    return;
                }
                if (isBall) GiveBall(pt, d.state);
                Draw();
                return;
            }
            DrillStepDoc step = D.steps[Cur];
            Snapshot();
            if (isBall)
            {
                string h = d.state.holder;
                if (h == null)
                {
                    PopSnapshot();
                    Draw();
                    return;
                }
                Vec2 hp = d.state.pos[h];
                float dh = Vec2.Distance(pt, hp);
                if (dh < r * 2.4f)
                {
                    if (dh < r * 0.5f)
                    {
                        PopSnapshot();
                        Draw();
                        return;
                    }
                    step.side = DrillEngine.SideFrom(pt.x - hp.x, pt.y - hp.y);
                    _hub.Toast("Ball " + DrillEngine.SideName(step.side) + " " + E.Name(h) + ". Passes that way come first.");
                    Draw();
                    return;
                }
                DrillAim am = E.AimAt(pt, h, d.state);
                if (am.mate != null)
                {
                    string sd = E.DropSide(pt, d.state.pos[am.mate.id]);
                    DrillEngine.SetBallAction(step, new DrillAct { t = DrillAct.Pass, p = h, toId = am.mate.id, foot = "R", part = "inside", recv = "R", side = sd });
                    _hub.Toast("Pass to " + am.mate.label + (sd != null ? ", arriving " + DrillEngine.SideName(sd).Replace(" of", "") : "") + ". Tap the line for the foot.");
                }
                else if (am.goal.HasValue)
                {
                    DrillEngine.SetBallAction(step, new DrillAct { t = DrillAct.Shot, p = h, to = am.goal, foot = "R", part = "laces" });
                    _hub.Toast("Shot added.");
                }
                else
                {
                    Draw();
                    ChooseSpace(h, pt);
                    return;
                }
            }
            else
            {
                Vec2 from = d.state.pos[d.id];
                DrillItem sn = E.SpotSnap(pt, d.id, d.state);
                if (sn != null) pt = d.state.pos[sn.id];
                if (Vec2.Distance(pt, from) < r * 0.8f)
                {
                    PopSnapshot();
                    Draw();
                    return;
                }
                DrillAct ba = DrillEngine.BallAction(step);
                if (d.state.holder == d.id && !(ba != null && ba.t != DrillAct.Dribble && ba.p == d.id))
                    DrillEngine.SetBallAction(step, new DrillAct { t = DrillAct.Dribble, p = d.id, to = pt });
                else DrillEngine.SetRun(step, new DrillAct { t = DrillAct.Run, p = d.id, to = pt, speed = "jog" });
            }
            Draw();
        }

        void HideBin()
        {
            _bin.gameObject.SetActive(false);
            _bin.color = new Color(0.04f, 0.055f, 0.047f, 0.65f);
            _bin.rectTransform.localScale = Vector3.one;
        }

        /// <summary>Start: the ball dropped near a player goes to them, on the side it was dropped.</summary>
        void GiveBall(Vec2 pt, DrillState st)
        {
            DrillItem near = E.NearestPlayer(pt, null, R * 2.2f, st);
            if (near != null)
            {
                D.ball = new DrillBall { holder = near.id };
                E.SetSide(near, pt, st.pos[near.id]);
                _hub.Toast(near.label + " has the ball, " + DrillEngine.SideName(E.SideOf(near.id)).Replace(" of", "") + ". Passes that way come first.");
            }
            else D.ball = new DrillBall { x = pt.x, y = pt.y };
        }

        void CancelDrag()
        {
            if (_drag != null && _drag.moved && (_drag.snap || _drag.kind == DragKind.Handle) && _hist.Count > 0)
            {
                Restore(_hist[_hist.Count - 1]);
                PopSnapshot();
            }
            _drag = null;
            if (_bin != null) HideBin();
        }

        void TapPlayer(DrillItem it)
        {
            float now = Time.unscaledTime;
            if (_lastTapId == it.id && now - _lastTapTime < 0.4f)
            {
                _lastTapId = null;
                Rename(it);
                return;
            }
            _lastTapId = it.id;
            _lastTapTime = now;
            if (Cur >= 0)
            {
                int i = D.steps[Cur].a.FindIndex(x => x.p == it.id && (x.t == DrillAct.Run || x.t == DrillAct.Dribble));
                if (i >= 0)
                {
                    OpenLine(i);
                    return;
                }
                _hub.Toast("Drag " + it.label + " to make them run in this step.");
            }
            else _hub.Toast("Double tap to rename. Drag to move.");
            Draw();
        }

        // ---------- Tray ----------

        RectTransform _float;

        internal void TrayBegin(string type, Vector2 screen)
        {
            if (type == "ball" && D.ball != null) return;
            _float = UiKit.Node(Root, "Floating");
            Widgets.Center(_float, new Vector2(30f, 30f), Vector2.zero);
            _float.anchorMin = _float.anchorMax = Vector2.zero;
            _float.localScale = Vector3.one * 1.25f;
            DrawIcon(_float, type, 1f);
            TrayMove(screen);
        }

        internal void TrayMove(Vector2 screen)
        {
            if (_float == null) return;
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out lp);
            _float.anchoredPosition = lp + Root.rect.size / 2f + new Vector2(0f, 26f);
        }

        internal void TrayEnd(string type, Vector2 screen)
        {
            if (_float == null) return;
            UnityEngine.Object.Destroy(_float.gameObject);
            _float = null;
            Vector2 drop = screen + new Vector2(0f, 26f * AppUI.Scale);
            if (!Stage.Contains(drop)) return;
            DropNew(type, E.Clamp(Stage.ScreenToVec(drop)));
        }

        internal void TrayTap(string type)
        {
            if (type == "ball" && D.ball != null) return;
            DropNew(type, FreeSpot());
        }

        /// <summary>Adds an item from the tray at <paramref name="pt"/> (the ball goes to a player close by).</summary>
        public void DropNew(string type, Vec2 pt)
        {
            Snapshot();
            if (type == "ball")
            {
                DrillItem near = null;
                float bd = R * 2.2f;
                foreach (DrillItem it in D.items)
                {
                    if (!it.IsPlayer) continue;
                    float d = Vec2.Distance(new Vec2(it.x, it.y), pt);
                    if (d < bd)
                    {
                        bd = d;
                        near = it;
                    }
                }
                if (near != null)
                {
                    D.ball = new DrillBall { holder = near.id };
                    E.SetSide(near, pt, new Vec2(near.x, near.y));
                    _hub.Toast(near.label + " has the ball.");
                }
                else D.ball = new DrillBall { x = pt.x, y = pt.y };
            }
            else
            {
                DrillAlign g = E.AlignSnap(pt, null);
                D.AddItem(type, g.pt.x, g.pt.y);
                if (Cur >= 0) _hub.Toast("Added to the start of the drill, so it is there in every step.");
            }
            Draw();
        }

        /// <summary>A free spot near the middle, for a tray item that was tapped instead of dragged.</summary>
        Vec2 FreeSpot()
        {
            DrillArea a = D.area;
            float r = R;
            var c = new Vec2(a.W / 2f, a.L * 0.45f);
            for (int i = 0; i < 200; i++)
            {
                float ang = i * 2.4f, rad = r * 1.6f * Mathf.Sqrt(i);
                var p = new Vec2(c.x + Mathf.Cos(ang) * rad, c.y + Mathf.Sin(ang) * rad);
                if (p.x <= r || p.x >= a.W - r || p.y <= r || p.y >= a.L - r) continue;
                bool taken = false;
                foreach (DrillItem it in D.items) if (Vec2.Distance(new Vec2(it.x, it.y), p) < r * 2.6f) taken = true;
                if (D.ball != null && D.ball.x.HasValue && Vec2.Distance(new Vec2(D.ball.x.Value, D.ball.y.Value), p) < r * 2f) taken = true;
                if (!taken) return p;
            }
            return c;
        }

        // ---------- Line options ----------

        static KeyValuePair<string, string> O(string v, string l) => new KeyValuePair<string, string>(v, l);

        /// <summary>Selects line <paramref name="i"/>: shows its end handle and its options (replacing the tray).</summary>
        public void OpenLine(int i)
        {
            if (Cur < 0 || i < 0 || i >= D.steps[Cur].a.Count) return;
            DrillStepDoc step = D.steps[Cur];
            DrillAct a = step.a[i];
            Sel = i;
            string before = DrillJson.ToJson(D);
            bool[] changed = { false };
            Action<Action> change = fn =>
            {
                if (!changed[0])
                {
                    _hist.Add(before);
                    changed[0] = true;
                }
                fn();
                Draw();
            };

            Widgets.Clear(_panel);
            float y = 10f;
            string title;
            if (a.t == DrillAct.Run) title = E.Name(a.p) + " runs";
            else if (a.t == DrillAct.Dribble) title = E.Name(a.p) + " dribbles";
            else if (a.t == DrillAct.Shot) title = E.Name(a.p) + " shoots";
            else title = E.Name(a.p) + (a.IsCross ? " crosses" : " passes") + (a.toId != null ? " to " + E.Name(a.toId) : " into space");

            Text head = UiKit.Label(_panel, title, 16, UiKit.Ink, true, TextAnchor.MiddleLeft);
            UiKit.PlaceWide(head.rectTransform, 12f, 150f, y, 34f);
            Button done = UiKit.TextButton(_panel, "Done", 13, UiKit.Accent, Color.white, 17f, () => { ClosePanel(); Draw(); }, out _);
            UiKit.PlaceRight((RectTransform)done.transform, 12f, y, 64f, 34f);
            done.gameObject.name = "Done";
            Button del = UiKit.TextButton(_panel, "Delete", 13, Widgets.Chip, Widgets.Danger, 17f, () =>
            {
                _hist.Add(before);
                step.a.RemoveAt(i);
                ClosePanel();
                Draw();
            }, out _);
            UiKit.PlaceRight((RectTransform)del.transform, 82f, y, 68f, 34f);
            del.gameObject.name = "Delete";
            y += 40f;

            if (a.t == DrillAct.Run)
                y = OptionRow(y, "Speed", new[] { O("jog", "Jog"), O("sprint", "Sprint") }, a.speed ?? "jog", v => change(() => a.speed = v));
            else if (a.t == DrillAct.Dribble)
            {
                Text sub = UiKit.Label(_panel, "Runs with the ball to the end of the line.", 13, UiKit.Muted, false, TextAnchor.MiddleLeft);
                UiKit.PlaceWide(sub.rectTransform, 12f, 12f, y, 30f);
                y += 34f;
            }
            else
            {
                var types = new List<KeyValuePair<string, string>> { O("pass", "Pass"), O("cross", "Cross") };
                if (E.Goals().Count > 0 || a.toId == null) types.Add(O("shot", "Shot"));
                string tv = a.t == DrillAct.Shot ? "shot" : a.IsCross ? "cross" : "pass";
                y = OptionRow(y, "Type", types, tv, v => change(() =>
                {
                    if (v == "shot")
                    {
                        if (a.toId != null)
                        {
                            DrillGoal? g = E.NearestGoalTo(E.StateAt(Math.Max(0, Cur)).pos[a.p]);
                            if (!g.HasValue)
                            {
                                _hub.Toast("There is no goal to shoot at here.");
                                return;
                            }
                            a.toId = null;
                            a.to = g.Value.at;
                            a.recv = null;
                            a.side = null;
                            a.part = "laces";
                        }
                        a.t = DrillAct.Shot;
                        a.lift = null;
                    }
                    else
                    {
                        a.t = DrillAct.Pass;
                        a.lift = v == "cross" ? "cross" : null;
                    }
                    OpenLine(i);
                }));
                y = OptionRow(y, "Foot", new[] { O("L", "Left"), O("R", "Right") }, a.foot ?? "R", v => change(() => a.foot = v));
                y = OptionRow(y, "Part of the foot", new[] { O("inside", "Inside"), O("laces", "Laces"), O("outside", "Outside") }, a.part ?? "inside", v => change(() => a.part = v));
                if (a.t == DrillAct.Pass && a.toId != null)
                {
                    string to = E.Name(a.toId);
                    y = OptionRow(y, "Ball arrives at " + to + "'s", new[] { O("up", "Top"), O("right", "Right"), O("down", "Bottom"), O("left", "Left") },
                        DrillEngine.IsSide(a.side) ? a.side : E.SideOf(a.toId), v => change(() => a.side = v));
                    y = OptionRow(y, to + " controls with", new[] { O("L", "Left"), O("R", "Right") }, a.recv ?? "R", v => change(() => a.recv = v));
                }
            }
            _panelHeight = y + 6f;
            _panel.gameObject.SetActive(true);
            _trayView.gameObject.SetActive(false);
            Layout();
            Draw();
        }

        float OptionRow(float y, string label, IList<KeyValuePair<string, string>> options, string value, Action<string> pick)
        {
            Text l = UiKit.Label(_panel, label, 12, UiKit.Muted, true, TextAnchor.MiddleLeft);
            UiKit.PlaceWide(l.rectTransform, 12f, 12f, y, 34f);
            Segmented seg = Widgets.Segmented(_panel, "Option " + label, options, value, 12, 32f, pick);
            RectTransform rt = (RectTransform)seg.transform;
            UiKit.PlaceRight(rt, 10f, y + 1f, seg.Width, 32f);
            return y + 38f;
        }

        public void ClosePanel()
        {
            Sel = -1;
            if (_panel == null) return;
            bool was = _panel.gameObject.activeSelf;
            _panel.gameObject.SetActive(false);
            _trayView.gameObject.SetActive(true);
            if (was && D != null) Layout();
        }

        /// <summary>For tests: the option row named <paramref name="label"/> in the open panel.</summary>
        public Segmented PanelOption(string label)
        {
            Transform t = _panel.Find("Option " + label);
            return t != null ? t.GetComponent<Segmented>() : null;
        }

        // ---------- Sheets ----------

        void ChooseSpace(string h, Vec2 pt)
        {
            Sheet sh = _hub.Sheet;
            sh.Open(() => { PopSnapshot(); Draw(); });
            sh.Title("Ball into space", "Nobody is there. What should " + E.Name(h) + " do?");
            sh.Buttons(
                new KeyValuePair<string, Action>("Dribble there", () =>
                {
                    DrillEngine.SetBallAction(D.steps[Cur], new DrillAct { t = DrillAct.Dribble, p = h, to = pt });
                    sh.Close(false);
                    Draw();
                }),
                new KeyValuePair<string, Action>("Pass into space", () =>
                {
                    DrillEngine.SetBallAction(D.steps[Cur], new DrillAct { t = DrillAct.Pass, p = h, to = pt, foot = "R", part = "inside" });
                    sh.Close(false);
                    Draw();
                    _hub.Toast("Tip: drag a player onto that spot so they run onto it.");
                }));
            sh.Buttons(new KeyValuePair<string, Action>("Cancel", () => sh.Close(true)));
            sh.Fit();
        }

        static readonly string[] Categories = { "Passing", "Finishing", "Possession", "Warm-up", "Dribbling", "Defending" };

        public void OpenSave()
        {
            Sheet sh = _hub.Sheet;
            sh.Open();
            sh.Title("Save drill");
            sh.Caption("Name");
            InputField name = Widgets.Field(sh.Next(44f, 6f), D.title, "For example Pass and follow", 16, 40, UiKit.Background);
            UiKit.Fill((RectTransform)name.transform);
            sh.Caption("Category");
            string cat = D.cat;
            var pills = new List<KeyValuePair<string, Button>>();
            for (int row = 0; row < 2; row++)
            {
                RectTransform r = Widgets.HRow(sh.Next(34f, 6f), "Cats", 6f);
                UiKit.Fill(r);
                for (int k = row * 3; k < row * 3 + 3; k++)
                {
                    string c = Categories[k];
                    Text label;
                    Button b = Widgets.Pill(r, c, Widgets.Chip, UiKit.Ink, 13, null, out label, 13f);
                    pills.Add(new KeyValuePair<string, Button>(c, b));
                }
            }
            Action paint = () =>
            {
                foreach (var kv in pills)
                {
                    ((Image)kv.Value.targetGraphic).color = kv.Key == cat ? UiKit.Ink : Widgets.Chip;
                    kv.Value.GetComponentInChildren<Text>().color = kv.Key == cat ? Color.white : UiKit.Ink;
                }
            };
            foreach (var kv in pills)
            {
                string c = kv.Key;
                kv.Value.onClick.AddListener(() =>
                {
                    cat = c;
                    paint();
                });
            }
            paint();

            bool official = D.official;
            RectTransform offRow = sh.Next(52f, 16f);
            Button box = UiKit.MakeButton(offRow, "Official", Widgets.Chip, 6f, null);
            UiKit.Place((RectTransform)box.transform, 0f, 2f, 24f, 24f);
            Image tick = UiKit.Box(box.transform, "Tick", Color.white, 3f);
            Widgets.Center(tick.rectTransform, new Vector2(10f, 10f), Vector2.zero);
            Action paintOff = () =>
            {
                ((Image)box.targetGraphic).color = official ? UiKit.Accent : Widgets.Chip;
                tick.gameObject.SetActive(official);
            };
            box.onClick.AddListener(() =>
            {
                official = !official;
                paintOff();
            });
            paintOff();
            Text ot = UiKit.Label(offRow, "<b>Official</b>\n<size=12><color=#5F6368>Every coach using the app sees it. Only you, the app owner, have this switch.</color></size>", 14, UiKit.Ink);
            UiKit.PlaceWide(ot.rectTransform, 34f, 0f, 0f, 52f);

            sh.Buttons(
                new KeyValuePair<string, Action>("Cancel", () => sh.Close(false)),
                new KeyValuePair<string, Action>("Save", () =>
                {
                    string n = name.text.Trim();
                    if (n.Length == 0)
                    {
                        Widgets.Focus(name);
                        _hub.Toast("Give the drill a name");
                        return;
                    }
                    D.title = n;
                    D.cat = cat;
                    D.official = official;
                    _title.text = n;
                    sh.Close(false);
                    _hub.Save(D);
                }));
            sh.Fit();
        }

        // ---------- Renaming ----------

        RectTransform _rename;

        public bool IsRenaming => _rename != null;

        public void Rename(DrillItem it)
        {
            CloseRename(false);
            Vector2 screen = Stage.MetresToScreen(E.StateAt(Math.Max(0, Cur)).pos[it.id]);
            Image blocker = UiKit.Box(Root, "RenameBlocker", new Color(0, 0, 0, 0.001f));
            blocker.raycastTarget = true;
            UiKit.Fill(blocker.rectTransform);
            Button close = blocker.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            _rename = blocker.rectTransform;
            InputField f = Widgets.Field(_rename, it.label, "", 15, 3, Color.white, TextAnchor.MiddleCenter);
            RectTransform rt = (RectTransform)f.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(64f, 40f);
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out lp);
            rt.anchoredPosition = lp + Root.rect.size / 2f;
            Outline o = f.gameObject.AddComponent<Outline>();
            o.effectColor = UiKit.Accent;
            o.effectDistance = new Vector2(2f, -2f);
            string id = it.id;
            Action commit = () =>
            {
                string v = f.text.Trim().ToUpperInvariant();
                DrillItem target = D.Item(id);
                if (target != null && v.Length > 0 && v != target.label)
                {
                    Snapshot();
                    target.label = v;
                }
            };
            close.onClick.AddListener(() => CloseRename(true, commit));
            f.onEndEdit.AddListener(_ => CloseRename(true, commit));
            _renameCommit = commit;
            Widgets.Focus(f);
        }

        Action _renameCommit;

        public void CloseRename(bool save, Action commit = null)
        {
            if (_rename == null) return;
            RectTransform r = _rename;
            _rename = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            r.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(r.gameObject);
            if (save && (commit ?? _renameCommit) != null) (commit ?? _renameCommit)();
            _renameCommit = null;
            Draw();
        }

        /// <summary>For tests: types a new label into the open rename box.</summary>
        public void TypeRename(string text)
        {
            if (_rename == null) return;
            _rename.GetComponentInChildren<InputField>().text = text;
            CloseRename(true);
        }

        // ---------- Play ----------

        void Play()
        {
            bool any = false;
            foreach (DrillStepDoc s in D.steps) if (s.a.Count > 0) any = true;
            if (!any)
            {
                _hub.Toast("Add a step with a pass or a run first.");
                return;
            }
            _hub.Play(D, true);
        }

        // ---------- For tests: drive the editor with pitch points instead of fingers ----------

        /// <summary>Simulates a finger: down at <paramref name="from"/>, moving to <paramref name="to"/>, up there (metres).</summary>
        public void DragFromTo(Vec2 from, Vec2 to, int moves = 6)
        {
            Vector2 a = Stage.MetresToScreen(from), b = Stage.MetresToScreen(to);
            var ev = new PointerEventData(EventSystem.current) { pointerId = 77, position = a };
            Down(ev);
            for (int i = 1; i <= moves; i++)
            {
                ev.position = Vector2.Lerp(a, b, i / (float)moves);
                Move(ev);
            }
            Up(ev);
        }

        /// <summary>Simulates a tap at a pitch point.</summary>
        public void TapAt(Vec2 p)
        {
            var ev = new PointerEventData(EventSystem.current) { pointerId = 78, position = Stage.MetresToScreen(p) };
            Down(ev);
            Up(ev);
        }
    }

    /// <summary>An item in the tray: tap to add it, drag it up onto the pitch to place it, swipe sideways to scroll.</summary>
    public class TrayItem : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public DrillEditorView editor;
        public string type;
        public ScrollRect scroll;
        bool _scrolling, _dragging;

        public void OnInitializePotentialDrag(PointerEventData e) => scroll.OnInitializePotentialDrag(e);

        public void OnBeginDrag(PointerEventData e)
        {
            Vector2 d = e.position - e.pressPosition;
            _scrolling = Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.3f && d.y > -20f * AppUI.Scale;
            _dragging = !_scrolling;
            if (_scrolling) scroll.OnBeginDrag(e);
            else editor.TrayBegin(type, e.position);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_scrolling) scroll.OnDrag(e);
            else editor.TrayMove(e.position);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_scrolling) scroll.OnEndDrag(e);
            else editor.TrayEnd(type, e.position);
            _scrolling = _dragging = false;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.dragging) return;
            editor.TrayTap(type);
        }
    }
}
