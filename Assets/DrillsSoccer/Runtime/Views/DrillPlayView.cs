using System.Collections.Generic;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>Plays a drill in 2D (the board) or 3D (players on the pitch), step by step, and loops.
    /// When a drill ends with the players swapped round, the next loop carries on from their new spots.</summary>
    public class DrillPlayView
    {
        const float Side = 16f;

        public RectTransform Root { get; }
        public DrillDoc D { get; private set; }
        public DrillPlayback Playback { get; private set; }
        public float T { get; set; }
        public bool Playing { get; set; }
        public float Speed { get; private set; } = 1f;
        public bool Is3D { get; private set; }
        public string Caption => _caption.text;
        public Drill3D Scene => _3d;

        readonly DrillsHub _hub;
        readonly Text _title, _sub, _caption, _speed;
        readonly Segmented _view;
        readonly PitchStage _stage;
        readonly RawImage _image;
        readonly Text _hint3d;
        readonly RectTransform _progress, _labels3d;
        readonly Button _toggle;
        readonly RectTransform _toggleIcon;
        readonly List<Image> _bars = new List<Image>();
        readonly List<RectTransform> _label3dPool = new List<RectTransform>();
        readonly Vector2 _stageSize;
        Drill3D _3d;
        bool _fromEditor;
        int _lastStep = -1, _iconPlaying = -1;
        Vector2 _lastDrag;
        int _dragPointer = -1;
        bool _pinching;
        float _pinchD;

        public DrillPlayView(RectTransform canvas, DrillsHub hub)
        {
            _hub = hub;
            Root = Widgets.NewScreen(canvas, "DrillPlay");
            float top = AppUI.TopInset + 10f, H = Widgets.ScreenHeight, W = UiKit.RefWidth;

            Button back = Widgets.IconButton(Root, "Back", Widgets.Chip, 40f, () => _hub.BackFromPlay(_fromEditor), Widgets.BackIcon);
            UiKit.Place((RectTransform)back.transform, Side, top + 2f, 40f, 40f);
            _view = Widgets.Segmented(Root, "View", new[] { new KeyValuePair<string, string>("2d", "2D"), new KeyValuePair<string, string>("3d", "3D") }, "2d", 13, 38f, v => SetView(v == "3d"));
            UiKit.PlaceRight((RectTransform)_view.transform, Side, top + 3f, _view.Width, 38f);
            _title = UiKit.Label(Root, "", 19, UiKit.Ink, true);
            _title.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.PlaceWide(_title.rectTransform, Side + 50f, Side + _view.Width + 8f, top + 1f, 24f);
            _sub = UiKit.Label(Root, "", 13, UiKit.Muted);
            UiKit.PlaceWide(_sub.rectTransform, Side + 50f, Side + _view.Width + 8f, top + 25f, 18f);

            float controlsY = H - AppUI.BottomInset - 10f - 56f;
            float captionY = controlsY - 6f - 46f;
            float progressY = captionY - 8f - 5f;
            float stageTop = top + 54f;
            _stageSize = new Vector2(W - 2f * Side, Mathf.Max(160f, progressY - 8f - stageTop));

            _stage = new PitchStage(Root, "Stage");
            UiKit.PlaceWide(_stage.Box, Side, Side, stageTop, _stageSize.y);
            _image = UiKit.Node(_stage.Box, "3D").gameObject.AddComponent<RawImage>();
            _image.raycastTarget = true;
            Widgets.Center(_image.rectTransform, Vector2.zero, Vector2.zero);
            _labels3d = UiKit.Node(_image.rectTransform, "Labels");
            _labels3d.anchorMin = Vector2.zero;
            _labels3d.anchorMax = Vector2.zero;
            _labels3d.pivot = Vector2.zero;
            _labels3d.sizeDelta = Vector2.zero;
            StageInput input = _image.gameObject.AddComponent<StageInput>();
            input.down = e =>
            {
                if (_dragPointer < 0)
                {
                    _dragPointer = e.pointerId;
                    _lastDrag = e.position;
                }
            };
            input.move = e =>
            {
                if (e.pointerId != _dragPointer || Input.touchCount >= 2 || _3d == null) return;
                _3d.Orbit((e.position - _lastDrag) / AppUI.Scale);
                _lastDrag = e.position;
            };
            input.up = e => { if (e.pointerId == _dragPointer) _dragPointer = -1; };
            input.scroll = e => { if (_3d != null) _3d.ZoomBy(e.scrollDelta.y > 0 ? 1.1f : 1f / 1.1f); };
            _hint3d = UiKit.Label(_stage.Box, "Drag to turn  ·  pinch to zoom", 12, Color.white, true, TextAnchor.MiddleCenter);
            RectTransform hr = _hint3d.rectTransform;
            hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0f);
            hr.pivot = new Vector2(0.5f, 0f);
            hr.sizeDelta = new Vector2(220f, 28f);
            hr.anchoredPosition = new Vector2(0f, 10f);
            Image hbg = UiKit.Box(hr, "Bg", new Color(0f, 0f, 0f, 0.55f), 14f);
            UiKit.Fill(hbg.rectTransform);
            hbg.transform.SetAsFirstSibling();
            Text ht = UiKit.Label(hbg.transform, _hint3d.text, 12, Color.white, true, TextAnchor.MiddleCenter);
            UiKit.Fill(ht.rectTransform);
            _hint3d.text = "";

            _progress = Widgets.HRow(Root, "Progress", 4f);
            UiKit.PlaceWide(_progress, Side, Side, progressY, 5f);
            _progress.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;

            _caption = UiKit.Label(Root, "", 14, UiKit.Ink, false, TextAnchor.MiddleCenter);
            UiKit.PlaceWide(_caption.rectTransform, Side, Side, captionY, 46f);

            RectTransform controls = Widgets.HRow(Root, "Controls", 6f, TextAnchor.MiddleCenter);
            UiKit.PlaceWide(controls, Side, Side, controlsY, 56f);
            controls.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            Text tl;
            Button restart = Widgets.Pill(controls, "Restart", Widgets.Chip, UiKit.Ink, 13, Restart, out tl, 10f);
            restart.GetComponent<LayoutElement>().preferredHeight = 40f;
            Button prev = Widgets.IconButton(controls, "Previous", Widgets.Chip, 40f, Prev, r => Widgets.SkipIcon(r, UiKit.Ink, true));
            prev.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;
            prev.GetComponent<LayoutElement>().preferredHeight = 40f;
            _toggle = Widgets.IconButton(controls, "PlayPause", UiKit.Accent, 56f, Toggle, null);
            LayoutElement tle = _toggle.gameObject.AddComponent<LayoutElement>();
            tle.preferredWidth = tle.preferredHeight = 56f;
            _toggleIcon = UiKit.Node(_toggle.transform, "Icon");
            Widgets.Center(_toggleIcon, new Vector2(24f, 24f), Vector2.zero);
            Button next = Widgets.IconButton(controls, "Next", Widgets.Chip, 40f, Next, r => Widgets.SkipIcon(r, UiKit.Ink, false));
            next.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;
            next.GetComponent<LayoutElement>().preferredHeight = 40f;
            Button speed = Widgets.Pill(controls, "1×", Widgets.Chip, UiKit.Ink, 13, CycleSpeed, out _speed, 12f);
            speed.GetComponent<LayoutElement>().preferredWidth = 52f;
            speed.GetComponent<LayoutElement>().preferredHeight = 40f;
            Button edit = Widgets.Pill(controls, "Edit", Widgets.Chip, UiKit.Ink, 13, EditHere, out tl, 10f);
            edit.GetComponent<LayoutElement>().preferredHeight = 40f;

            Root.gameObject.SetActive(false);
        }

        public void Open(DrillDoc d, bool fromEditor)
        {
            D = d;
            _fromEditor = fromEditor;
            d.steps.RemoveAll(s => s.a.Count == 0);
            Playback = new DrillPlayback(d);
            T = 0f;
            Playback.Perm = null;
            _lastStep = -1;
            _title.text = string.IsNullOrEmpty(d.title) ? "Untitled drill" : d.title;
            _sub.text = d.area.name + "  ·  " + d.steps.Count + " steps";
            Widgets.Clear(_progress);
            _bars.Clear();
            for (int i = 0; i < d.steps.Count; i++)
            {
                Image track = UiKit.Box(_progress, "Step " + i, Widgets.Chip, 2.5f);
                Image fill = UiKit.Box(track.transform, "Fill", UiKit.Accent, 2.5f);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = new Vector2(0f, 1f);
                fill.rectTransform.pivot = new Vector2(0f, 0.5f);
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
                _bars.Add(fill);
            }
            Root.gameObject.SetActive(true);
            _stage.ForgetArea();
            _stage.Show(d.area, _stageSize);
            Widgets.Center(_image.rectTransform, _stage.Viewport.sizeDelta, Vector2.zero);
            SetView(Is3D);
            Playing = true;
            Render(0f);
        }

        public void Hide()
        {
            Playing = false;
            if (_3d != null) _3d.Hide();
            Root.gameObject.SetActive(false);
        }

        public void SetView(bool is3d)
        {
            Is3D = is3d;
            _view.Choose(is3d ? "3d" : "2d", false);
            _image.gameObject.SetActive(is3d);
            _stage.Origin.gameObject.SetActive(!is3d);
            _hint3d.gameObject.SetActive(is3d);
            if (is3d)
            {
                if (_3d == null) _3d = new Drill3D();
                Vector2 size = _stage.Viewport.sizeDelta * AppUI.Scale;
                _3d.Show(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
                _3d.Build(D);
                _image.texture = _3d.Texture;
                _lastStep = -1;
            }
            else if (_3d != null) _3d.Hide();
            Render(0f);
        }

        // ---------- Controls ----------

        public void Toggle() => Playing = !Playing;

        public void Restart()
        {
            T = 0f;
            _lastStep = -1;
            Playback.Perm = null;
        }

        public void Prev()
        {
            int i = Playback.StepAt(T);
            if (T - Playback.Steps[i].t0 <= 0.4f) i = Mathf.Max(0, i - 1);
            T = Playback.Steps[i].t0;
            _lastStep = -1;
        }

        public void Next()
        {
            int i = Mathf.Min(Playback.Steps.Count - 1, Playback.StepAt(T) + 1);
            T = Playback.Steps[i].t0;
            _lastStep = -1;
        }

        public void CycleSpeed()
        {
            Speed = Speed == 1f ? 0.5f : Speed == 0.5f ? 1.5f : 1f;
            _speed.text = Speed + "×";
        }

        void EditHere()
        {
            int i = Mathf.Clamp(Playback.StepAt(T), 0, D.steps.Count - 1);
            Hide();
            _hub.Edit(D, i);
        }

        // ---------- Running ----------

        public void Tick()
        {
            if (!Root.gameObject.activeSelf || Playback == null || Playback.Steps.Count == 0) return;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            if (Playing) Advance(dt * Speed);
            Render(Playing ? dt * Speed : 0f);
            if (Is3D) HandlePinch();
        }

        /// <summary>Moves time on; at the end the drill starts again, with players swapped round when it repeats that way.</summary>
        public void Advance(float seconds)
        {
            T += seconds;
            if (T > Playback.Total)
            {
                T = 0f;
                _lastStep = -1;
                Playback.Perm = Playback.NextPerm();
            }
        }

        void HandlePinch()
        {
            if (Input.touchCount != 2 || _3d == null)
            {
                _pinching = false;
                return;
            }
            float d = Mathf.Max(1f, Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position));
            if (_pinching) _3d.ZoomBy(d / _pinchD);
            _pinching = true;
            _pinchD = d;
        }

        public PlayFrame Render(float dt)
        {
            if (Playback == null || Playback.Steps.Count == 0) return null;
            PlayFrame f = Playback.Frame(T);
            if (Is3D && _3d != null)
            {
                _3d.Update(f, dt, Playing, Playback.Frame(T + AnimatedFigure.Lead));
                if (f.i != _lastStep) _3d.Arrows(f, Playback.E);
                Labels3D(f);
            }
            else Draw2D(f);
            if (f.i != _lastStep)
            {
                _lastStep = f.i;
                _caption.text = "<size=12><color=#5F6368>Step " + (f.i + 1) + " of " + D.steps.Count + "</color></size>\n" + Playback.Caption(f.i);
            }
            for (int j = 0; j < _bars.Count && j < Playback.Steps.Count; j++)
            {
                DrillPlayback.StepTime tl = Playback.Steps[j];
                float k = T >= tl.End ? 1f : T <= tl.t0 ? 0f : (T - tl.t0) / tl.d;
                _bars[j].rectTransform.anchorMax = new Vector2(k, 1f);
            }
            if (_iconPlaying != (Playing ? 1 : 0))
            {
                _iconPlaying = Playing ? 1 : 0;
                Widgets.Clear(_toggleIcon);
                if (Playing) Widgets.PauseIcon(_toggleIcon, Color.white, 18f);
                else Widgets.PlayIcon(_toggleIcon, Color.white, 18f);
            }
            return f;
        }

        void Draw2D(PlayFrame f)
        {
            DrillCanvas c = _stage.Canvas;
            DrillEngine e = Playback.E;
            float r = D.area.R;
            c.Begin();
            foreach (DrillAct x in f.step.a)
            {
                if (f.s1.bad.Contains(x)) continue;
                Vec2? from = x.IsBall ? e.BallAt(f.s0) : (f.s0.pos.ContainsKey(x.p) ? f.s0.pos[x.p] : (Vec2?)null);
                Vec2? to = e.TargetPt(x, f.s1.pos);
                if (from.HasValue && to.HasValue) c.Arrow(x, DrillCanvas.V(from.Value), DrillCanvas.V(to.Value), new DrillCanvas.ArrowStyle { faint = true });
            }
            foreach (DrillItem it in D.items) if (!it.IsPlayer && f.pos.ContainsKey(it.id)) c.Item(it, f.pos[it.id]);
            foreach (DrillItem it in D.items) if (it.IsPlayer && f.pos.ContainsKey(it.id)) c.Item(it, f.pos[it.id]);
            if (f.ball.HasValue)
            {
                Vector2 b = DrillCanvas.V(f.ball.Value) + new Vector2(f.bow.x, f.bow.y);
                c.Ball(b, r * 0.6f * (1f + f.hop * 0.12f));
            }
            if (f.touchId != null && f.pos.ContainsKey(f.touchId))
            {
                Vector2 p = DrillCanvas.V(f.pos[f.touchId]);
                c.Chip(p + new Vector2(0f, r * 2.25f), f.touchText, r * 0.7f, DrillCanvas.GhostFill, Color.white, r * 1.3f);
            }
            c.End();
        }

        /// <summary>Name labels over the 3D players, and the touch badge, drawn as UI so they stay sharp.</summary>
        void Labels3D(PlayFrame f)
        {
            int used = 0;
            Vector2 size = _image.rectTransform.sizeDelta;
            foreach (DrillItem it in D.items)
            {
                if (!it.IsPlayer) continue;
                bool touching = f.touchId == it.id && f.touchText != null;
                Vector2? spot = _3d.LabelSpot(it.id, touching ? 2.9f : 2.35f);
                if (!spot.HasValue) continue;
                RectTransform l = Label3D(used++);
                Text t = l.GetComponentInChildren<Text>();
                string text = touching ? it.label + "  " + f.touchText : it.label;
                t.text = text;
                float w = Mathf.Max(26f, t.preferredWidth + 16f);
                l.sizeDelta = new Vector2(w, 22f);
                l.GetComponent<Image>().color = touching ? DrillCanvas.GhostFill : new Color(0.03f, 0.055f, 0.043f, 0.8f);
                l.anchoredPosition = new Vector2(spot.Value.x * size.x, spot.Value.y * size.y);
            }
            for (int i = used; i < _label3dPool.Count; i++) _label3dPool[i].gameObject.SetActive(false);
        }

        RectTransform Label3D(int i)
        {
            while (_label3dPool.Count <= i)
            {
                Image bg = UiKit.Box(_labels3d, "Label", Color.black, 11f);
                bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = Vector2.zero;
                bg.rectTransform.pivot = new Vector2(0.5f, 0f);
                Text t = UiKit.Label(bg.transform, "", 12, Color.white, true, TextAnchor.MiddleCenter);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiKit.Fill(t.rectTransform);
                _label3dPool.Add(bg.rectTransform);
            }
            RectTransform l = _label3dPool[i];
            if (!l.gameObject.activeSelf) l.gameObject.SetActive(true);
            return l;
        }
    }
}
