using System;
using System.Collections.Generic;
using System.Text;
using DrillsSoccer.Core.Boards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The landing screen: a 2D formation board. Pick a team size and formation, drag players
    /// (ours and the opponent's), double tap a number or name to change it in place, pinch to zoom,
    /// and drag a sub from the bench onto a player to swap them.
    /// Built in code with uGUI; all rules live in <see cref="Core.Boards.Board"/>.</summary>
    public class BoardView
    {
        /// <summary>Grass shown around the lines, in metres.</summary>
        public const float Margin = 3f;
        public const float MaxZoom = 4f;
        const float Side = 16f;

        static readonly Color AwayColor = UiKit.Hex("#E5484D");
        static readonly Color KeeperColor = UiKit.Hex("#F5C518");
        static readonly Color Hot = UiKit.Hex("#22C483");
        static readonly Color Pill = UiKit.Hex("#E8EEEB");

        public RectTransform Root { get; }
        public Board Board { get; }
        public float Zoom => _zoom;
        public bool IsEditing => _editor != null;
        public bool FitVisible => _fit.gameObject.activeSelf;
        /// <summary>Points per metre at zoom 1.</summary>
        public float PointsPerMetre => _ppm;

        readonly RectTransform _area, _viewport, _content, _layer;
        readonly RawImage _pitch;
        readonly Text _subtitle, _oppLabel;
        readonly Button _undo, _fit;
        readonly RectTransform _formatRow, _formationRow, _benchRow;
        readonly ScrollRect _benchScroll;
        readonly Image _ringInner, _ringOuter;
        readonly Dictionary<string, PlayerMarker> _markers = new Dictionary<string, PlayerMarker>();
        PlayerMarker _ball;
        Texture2D _pitchTex;

        int _builtFormat = -1;
        string _pillsKey, _benchKey;
        float _ppm = 1f, _zoom = 1f, _markerRadius;
        readonly Vector2 _areaSize;
        Vector2 _pan;
        bool _pinching;
        float _pinchStart, _pinchZoomStart;

        // Formation change animation.
        readonly Dictionary<string, Vector2> _animFrom = new Dictionary<string, Vector2>();
        float _animStart = -10f;
        const float AnimSeconds = 0.35f;
        string _lastFormation;

        // Dragging.
        string _dragId;
        int _subDrag = -1;
        RectTransform _ghost;
        Text _ghostText;

        RectTransform _editor;
        Action _commitEditor;

        public BoardView(RectTransform canvas, Board board, float bottomReserved)
        {
            Board = board;
            Root = UiKit.Fill(UiKit.Node(canvas, "Board"));
            Image bg = Root.gameObject.AddComponent<Image>();
            bg.color = UiKit.Background;

            // The canvas is always RefWidth points wide; compute the height the same way rather than
            // reading canvas.rect, which is not settled until the first canvas update.
            float screenH = Mathf.Max(1f, Screen.height) / AppUI.Scale;
            float top = AppUI.TopInset + 10f;

            Text title = UiKit.Label(Root, "Formation board", 30, UiKit.Ink, true);
            UiKit.PlaceWide(title.rectTransform, Side, Side, top, 36);
            _subtitle = UiKit.Label(Root, "", 14, UiKit.Muted);
            UiKit.PlaceWide(_subtitle.rectTransform, Side, Side, top + 38, 18);

            _formatRow = Row(Root, "Formats", top + 64, out _);
            _formationRow = Row(Root, "Formations", top + 104, out _);

            // Bottom stack, from the tab bar up: tools, hint, bench.
            float y = screenH - bottomReserved - 8f - 52f;
            RectTransform tools = UiKit.Node(Root, "Tools");
            UiKit.PlaceWide(tools, Side, Side, y, 52);
            Image toolsBg = tools.gameObject.AddComponent<Image>();
            toolsBg.color = UiKit.Surface;
            UiKit.Round(toolsBg, 16);
            toolsBg.raycastTarget = false;
            HorizontalLayoutGroup tl = tools.gameObject.AddComponent<HorizontalLayoutGroup>();
            tl.padding = new RectOffset(6, 6, 6, 6);
            tl.spacing = 6;
            tl.childControlWidth = tl.childControlHeight = true;
            tl.childForceExpandWidth = tl.childForceExpandHeight = true;
            UiKit.TextButton(tools, "Show opponent", 13, UiKit.Surface, UiKit.Ink, 12, () => Board.SetShowOpponent(!Board.State.showOpponent), out _oppLabel);
            UiKit.TextButton(tools, "Reset shape", 13, UiKit.Surface, UiKit.Ink, 12, () => Board.ResetShape(), out _);
            _undo = UiKit.TextButton(tools, "Undo", 13, UiKit.Surface, UiKit.Ink, 12, () => Board.Undo(), out _);

            y -= 40f;
            Text hint = UiKit.Label(Root, "Drag any player to move them. Double tap a number or name to change it. Pinch to zoom.", 12, UiKit.Muted);
            UiKit.PlaceWide(hint.rectTransform, Side, Side, y, 36);

            y -= 46f;
            _benchRow = Row(Root, "Bench", y, out _benchScroll);
            Text benchLabel = UiKit.Label(Root, "BENCH  ·  DRAG A SUB ONTO A PLAYER  ·  DOUBLE TAP TO EDIT", 10, UiKit.Muted, true);
            UiKit.PlaceWide(benchLabel.rectTransform, Side, Side, y - 16f, 14);

            // The pitch fills what is left between the formation pills and the bench.
            float areaTop = top + 146f, areaBottom = y - 24f;
            _area = UiKit.Node(Root, "PitchArea");
            _areaSize = new Vector2(UiKit.RefWidth - 2f * Side, Mathf.Max(200f, areaBottom - areaTop));
            UiKit.PlaceWide(_area, Side, Side, areaTop, _areaSize.y);

            Image vp = UiKit.Box(_area, "Viewport", PitchTexture.Grass, 22f);
            vp.raycastTarget = true;
            _viewport = vp.rectTransform;
            _viewport.anchorMin = _viewport.anchorMax = new Vector2(0.5f, 0.5f);
            _viewport.pivot = new Vector2(0.5f, 0.5f);
            Mask mask = vp.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            PitchSurface surface = vp.gameObject.AddComponent<PitchSurface>();
            surface.view = this;

            _content = UiKit.Node(_viewport, "Content");
            _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 0.5f);
            _content.pivot = new Vector2(0.5f, 0.5f);
            RectTransform pitchRt = UiKit.Fill(UiKit.Node(_content, "Pitch"));
            _pitch = pitchRt.gameObject.AddComponent<RawImage>();
            _pitch.raycastTarget = false;
            _layer = UiKit.Fill(UiKit.Node(_content, "Players"));

            _ringOuter = UiKit.Box(_layer, "DropRingOuter", new Color(Hot.r, Hot.g, Hot.b, 0.8f));
            _ringOuter.sprite = UiKit.RingSprite;
            _ringInner = UiKit.Box(_layer, "DropRingInner", new Color(Hot.r, Hot.g, Hot.b, 0.45f));
            _ringInner.sprite = UiKit.RoundedSprite;
            foreach (Image ring in new[] { _ringOuter, _ringInner })
            {
                ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                ring.gameObject.SetActive(false);
            }

            _fit = UiKit.TextButton(_area, "Fit", 13, new Color(0.03f, 0.06f, 0.04f, 0.62f), Color.white, 12, FitToPitch, out _);
            _fit.gameObject.SetActive(false);

            Board.Changed += Refresh;
            Refresh();
        }

        static RectTransform Row(RectTransform parent, string name, float y, out ScrollRect scroll)
        {
            RectTransform view = UiKit.Node(parent, name);
            UiKit.PlaceWide(view, 0, 0, y, 36);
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
            h.spacing = 6;
            h.padding = new RectOffset((int)Side, (int)Side, 0, 0);
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = view;
            return content;
        }

        static Button RowPill(RectTransform row, string text, bool on, Action click)
        {
            Button b = UiKit.TextButton(row, text, 14, on ? UiKit.Ink : Pill, on ? Color.white : UiKit.Ink, 18, click, out Text label);
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = Mathf.Ceil(label.preferredWidth) + 30f;
            return b;
        }

        // ---------- Refresh from the board ----------

        void Refresh()
        {
            BoardState s = Board.State;
            if (_builtFormat != s.format) RebuildPitch();

            string pills = s.format + "|" + s.formation;
            if (pills != _pillsKey)
            {
                _pillsKey = pills;
                RebuildPills();
            }

            if (_lastFormation != null && _lastFormation != s.formation && _dragId == null)
            {
                _animFrom.Clear();
                foreach (var kv in _markers) _animFrom[kv.Key] = kv.Value.Rect.anchoredPosition;
                _animStart = Time.unscaledTime;
            }
            _lastFormation = s.formation;

            foreach (BoardPlayer p in s.home) SyncMarker(p, true);
            foreach (BoardPlayer p in s.away) SyncMarker(p, s.showOpponent);
            if (_ball != null) _ball.Rect.anchoredPosition = ToLocal(s.ballX, s.ballY);
            PlaceMarkers(Time.unscaledTime);

            string bench = BenchKey();
            if (bench != _benchKey)
            {
                _benchKey = bench;
                RebuildBench();
            }

            _subtitle.text = $"{s.format}-a-side · {s.formation}";
            _oppLabel.text = s.showOpponent ? "Hide opponent" : "Show opponent";
            _undo.interactable = Board.CanUndo;
            _undo.GetComponentInChildren<Text>().color = Board.CanUndo ? UiKit.Ink : UiKit.Line;
        }

        string BenchKey()
        {
            var sb = new StringBuilder();
            foreach (BenchPlayer b in Board.State.bench) sb.Append(b.number).Append(':').Append(b.name).Append('|');
            return sb.ToString();
        }

        void RebuildPills()
        {
            Clear(_formatRow);
            foreach (int n in Formations.Formats)
            {
                int format = n;
                RowPill(_formatRow, n + "-a-side", n == Board.State.format, () => Board.SetFormat(format));
            }
            Clear(_formationRow);
            foreach (string name in Formations.Names(Board.State.format))
            {
                string f = name;
                RowPill(_formationRow, name, name == Board.State.formation, () => Board.SetFormation(f));
            }
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                GameObject child = t.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false); // so GetChild(i) only sees the new children this frame
                UnityEngine.Object.Destroy(child);
            }
        }

        void RebuildPitch()
        {
            _builtFormat = Board.State.format;
            float w = Board.Width + 2f * Margin, l = Board.Length + 2f * Margin;
            float aw = _areaSize.x, ah = _areaSize.y;
            _ppm = Mathf.Min(aw / w, ah / l);
            _viewport.sizeDelta = new Vector2(w * _ppm, l * _ppm);
            _viewport.anchoredPosition = Vector2.zero;
            _content.sizeDelta = _viewport.sizeDelta;
            UiKit.PlaceRight((RectTransform)_fit.transform, (aw - w * _ppm) / 2f + 10f, (ah - l * _ppm) / 2f + 10f, 48, 32);

            if (_pitchTex != null) UnityEngine.Object.Destroy(_pitchTex);
            _pitchTex = PitchTexture.Build(Board.Width, Board.Length, Margin);
            _pitch.texture = _pitchTex;

            foreach (PlayerMarker m in _markers.Values) UnityEngine.Object.Destroy(m.gameObject);
            _markers.Clear();
            if (_ball != null) UnityEngine.Object.Destroy(_ball.gameObject);
            float s = Mathf.Max(0.55f, Board.Width / 68f);
            _markerRadius = 2.8f * s * _ppm;
            _ball = CreateBall(1.1f * 0.65f * s * _ppm * 1.4f);
            _lastFormation = null;
            SetZoom(1f);
        }

        // ---------- Markers ----------

        void SyncMarker(BoardPlayer p, bool visible)
        {
            if (!_markers.TryGetValue(p.id, out PlayerMarker m))
            {
                m = CreateMarker(p);
                _markers[p.id] = m;
            }
            if (m.gameObject.activeSelf != visible) m.gameObject.SetActive(visible);
            m.number.text = p.number.ToString();
            if (m.nameText != null) m.nameText.text = p.name;
            m.target = ToLocal(p.x, p.y);
        }

        PlayerMarker CreateMarker(BoardPlayer p)
        {
            bool home = p.side == BoardSide.Home;
            float r = home ? _markerRadius : _markerRadius * 0.9f;
            RectTransform rt = UiKit.Node(_layer, home ? "Home " + p.id : "Away " + p.id);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(2f * r, 2f * r);

            Image shadow = UiKit.Box(rt, "Shadow", new Color(0f, 0f, 0f, 0.25f));
            shadow.sprite = UiKit.RoundedSprite;
            UiKit.Fill(shadow.rectTransform, 0, r * 0.18f, 0, -r * 0.18f);

            Color fill = p.keeper ? KeeperColor : home ? Color.white : AwayColor;
            Image dot = UiKit.Box(rt, "Dot", fill);
            dot.sprite = UiKit.RoundedSprite;
            dot.raycastTarget = true;
            UiKit.Fill(dot.rectTransform);

            Color ink = !home && !p.keeper ? Color.white : UiKit.Ink;
            Text number = SharpLabel(rt, p.number.ToString(), r * 1.05f, ink, true, new Vector2(2f * r, 2f * r), Vector2.zero);

            Text name = null;
            if (home)
            {
                name = SharpLabel(rt, p.name, r * 0.78f, Color.white, true, new Vector2(r * 5.4f, r * 1.3f), new Vector2(0f, -r * 1.75f));
                name.raycastTarget = true;
                Outline o = name.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.45f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }

            PlayerMarker m = rt.gameObject.AddComponent<PlayerMarker>();
            m.view = this;
            m.id = p.id;
            m.number = number;
            m.nameText = name;
            m.target = ToLocal(p.x, p.y);
            rt.anchoredPosition = m.target;
            return m;
        }

        PlayerMarker CreateBall(float r)
        {
            RectTransform rt = UiKit.Node(_layer, "Ball");
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            // A bigger invisible touch area around a small ball.
            rt.sizeDelta = new Vector2(4f * r, 4f * r);
            Image touch = rt.gameObject.AddComponent<Image>();
            touch.color = new Color(0, 0, 0, 0);
            Image outer = UiKit.Box(rt, "Ball", UiKit.Ink);
            outer.sprite = UiKit.RoundedSprite;
            outer.rectTransform.anchorMin = outer.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            outer.rectTransform.sizeDelta = new Vector2(2f * r, 2f * r);
            Image inner = UiKit.Box(outer.rectTransform, "White", Color.white);
            inner.sprite = UiKit.RoundedSprite;
            UiKit.Fill(inner.rectTransform, r * 0.16f, r * 0.16f, r * 0.16f, r * 0.16f);
            Image pent = UiKit.Box(outer.rectTransform, "Patch", UiKit.Ink);
            pent.sprite = UiKit.RoundedSprite;
            UiKit.Fill(pent.rectTransform, r * 0.65f, r * 0.65f, r * 0.65f, r * 0.65f);
            PlayerMarker m = rt.gameObject.AddComponent<PlayerMarker>();
            m.view = this;
            m.id = PlayerMarker.BallId;
            return m;
        }

        /// <summary>Text drawn at twice the size and scaled down, so it stays sharp when zoomed in.</summary>
        static Text SharpLabel(RectTransform parent, string text, float size, Color color, bool bold, Vector2 box, Vector2 pos)
        {
            Text t = UiKit.Label(parent, text, Mathf.Max(1, Mathf.RoundToInt(size * 2f)), color, bold, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = box * 2f;
            rt.localScale = Vector3.one * 0.5f;
            rt.anchoredPosition = pos;
            return t;
        }

        void PlaceMarkers(float now)
        {
            float k = Mathf.Clamp01((now - _animStart) / AnimSeconds);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            foreach (var kv in _markers)
            {
                PlayerMarker m = kv.Value;
                if (kv.Key == _dragId || k >= 1f || !_animFrom.TryGetValue(kv.Key, out Vector2 from))
                    m.Rect.anchoredPosition = m.target;
                else
                    m.Rect.anchoredPosition = Vector2.LerpUnclamped(from, m.target, e);
            }
        }

        /// <summary>Called every frame by the app.</summary>
        public void Tick()
        {
            PlaceMarkers(Time.unscaledTime);
            HandlePinch();
        }

        // ---------- Coordinates ----------

        Vector2 ToLocal(float x, float y) => new Vector2((x - Board.Width / 2f) * _ppm, (y - Board.Length / 2f) * _ppm);

        /// <summary>A screen point in pitch metres (x from the left touchline, y from our goal line).</summary>
        public Vector2 ScreenToMetres(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_content, screen, null, out Vector2 lp);
            return new Vector2(lp.x / _ppm + Board.Width / 2f, lp.y / _ppm + Board.Length / 2f);
        }

        public Vector2 MarkerScreenPosition(string id)
        {
            PlayerMarker m = _markers[id];
            return RectTransformUtility.WorldToScreenPoint(null, m.Rect.position);
        }

        public bool IsMarkerVisible(string id) => _markers.TryGetValue(id, out PlayerMarker m) && m.gameObject.activeInHierarchy;

        public int VisibleMarkerCount
        {
            get
            {
                int n = 0;
                foreach (PlayerMarker m in _markers.Values) if (m.gameObject.activeSelf) n++;
                return n;
            }
        }

        public string MarkerNumberText(string id) => _markers[id].number.text;

        // ---------- Zoom and pan ----------

        public void SetZoom(float zoom)
        {
            _zoom = Mathf.Clamp(zoom, 1f, MaxZoom);
            ApplyZoom();
        }

        public void FitToPitch()
        {
            _zoom = 1f;
            _pan = Vector2.zero;
            ApplyZoom();
        }

        /// <summary>Zooms while keeping the pitch point under <paramref name="screen"/> where it is.</summary>
        public void ZoomAround(Vector2 screen, float zoom)
        {
            zoom = Mathf.Clamp(zoom, 1f, MaxZoom);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_content, screen, null, out Vector2 lp);
            _pan += lp * (_zoom - zoom);
            _zoom = zoom;
            ApplyZoom();
        }

        internal void Pan(Vector2 screenDelta)
        {
            if (_zoom <= 1.001f) return;
            _pan += screenDelta / AppUI.Scale;
            ApplyZoom();
        }

        void ApplyZoom()
        {
            Vector2 view = _viewport.sizeDelta;
            float mx = Mathf.Max(0f, (view.x * _zoom - view.x) / 2f);
            float my = Mathf.Max(0f, (view.y * _zoom - view.y) / 2f);
            _pan = new Vector2(Mathf.Clamp(_pan.x, -mx, mx), Mathf.Clamp(_pan.y, -my, my));
            if (_zoom <= 1.001f) _pan = Vector2.zero;
            _content.localScale = new Vector3(_zoom, _zoom, 1f);
            _content.anchoredPosition = _pan;
            _fit.gameObject.SetActive(_zoom > 1.01f);
        }

        void HandlePinch()
        {
            if (Input.touchCount != 2 || _editor != null)
            {
                _pinching = false;
                return;
            }
            Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
            Vector2 mid = (a.position + b.position) / 2f;
            float d = Mathf.Max(1f, Vector2.Distance(a.position, b.position));
            if (!_pinching)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(_viewport, mid, null)) return;
                _pinching = true;
                _pinchStart = d;
                _pinchZoomStart = _zoom;
                return;
            }
            ZoomAround(mid, _pinchZoomStart * d / _pinchStart);
        }

        internal bool Pinching => _pinching || Input.touchCount >= 2;

        // ---------- Dragging players ----------

        internal void BeginMarkerDrag(string id)
        {
            if (_editor != null) return;
            _dragId = id;
            Board.BeginChange();
        }

        internal void MarkerDrag(string id, Vector2 screen)
        {
            if (_dragId != id || Pinching) return;
            Vector2 m = ScreenToMetres(screen);
            if (id == PlayerMarker.BallId) Board.MoveBall(m.x, m.y);
            else Board.MovePlayer(id, m.x, m.y);
        }

        internal void EndMarkerDrag(string id)
        {
            if (_dragId == id) _dragId = null;
        }

        // ---------- Subs ----------

        /// <summary>The player a sub dropped at <paramref name="screen"/> would replace: our nearest player
        /// within a generous radius, so it works at Fit without zooming in. Null when none is close.</summary>
        public BoardPlayer TargetAt(Vector2 screen)
        {
            Vector3[] c = new Vector3[4];
            _viewport.GetWorldCorners(c);
            float pad = 20f * AppUI.Scale;
            if (screen.x < c[0].x - pad || screen.x > c[2].x + pad || screen.y < c[0].y - pad || screen.y > c[2].y + pad) return null;
            Vector2 m = ScreenToMetres(screen);
            return Board.NearestHome(m.x, m.y, Board.SnapRadius / Mathf.Sqrt(_zoom));
        }

        /// <summary>Drops sub <paramref name="benchIndex"/> at a screen point. Returns true when a swap happened.</summary>
        public bool DropSubAt(int benchIndex, Vector2 screen)
        {
            BoardPlayer t = TargetAt(screen);
            return t != null && Board.SwapSub(benchIndex, t.id);
        }

        internal void BeginSubDrag(int index)
        {
            if (_editor != null || index >= Board.State.bench.Count) return;
            _subDrag = index;
            BenchPlayer b = Board.State.bench[index];
            Image g = UiKit.Box(Root, "Ghost", UiKit.Surface, 18f);
            _ghost = g.rectTransform;
            _ghost.anchorMin = _ghost.anchorMax = new Vector2(0.5f, 0.5f);
            _ghost.sizeDelta = new Vector2(200f, 36f);
            Outline o = g.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.18f);
            o.effectDistance = new Vector2(0, -3);
            _ghostText = UiKit.Label(_ghost, "", 14, UiKit.Ink, true, TextAnchor.MiddleCenter);
            UiKit.Fill(_ghostText.rectTransform, 10, 0, 10, 0);
            _ghostText.text = $"{b.number}  {b.name}";
        }

        internal void SubDrag(Vector2 screen)
        {
            if (_subDrag < 0 || _ghost == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out Vector2 lp);
            _ghost.anchoredPosition = lp + new Vector2(0f, 74f); // above the finger, so it never hides the player
            BoardPlayer t = TargetAt(screen);
            BenchPlayer b = Board.State.bench[_subDrag];
            _ghostText.text = t != null ? $"{b.number}  {b.name}  <color=#15803D>for {t.name}</color>" : $"{b.number}  {b.name}";
            ShowRing(t);
        }

        internal void EndSubDrag(Vector2 screen)
        {
            if (_subDrag < 0) return;
            int index = _subDrag;
            _subDrag = -1;
            if (_ghost != null) UnityEngine.Object.Destroy(_ghost.gameObject);
            _ghost = null;
            ShowRing(null);
            DropSubAt(index, screen);
        }

        void ShowRing(BoardPlayer t)
        {
            bool on = t != null;
            _ringInner.gameObject.SetActive(on);
            _ringOuter.gameObject.SetActive(on);
            if (!on) return;
            Vector2 pos = ToLocal(t.x, t.y);
            _ringInner.rectTransform.sizeDelta = Vector2.one * _markerRadius * 4.8f;
            _ringOuter.rectTransform.sizeDelta = Vector2.one * _markerRadius * 6.8f;
            _ringInner.rectTransform.anchoredPosition = pos;
            _ringOuter.rectTransform.anchoredPosition = pos;
            _ringOuter.transform.SetAsFirstSibling();
            _ringInner.transform.SetSiblingIndex(1);
        }

        void RebuildBench()
        {
            Clear(_benchRow);
            for (int i = 0; i < Board.State.bench.Count; i++)
            {
                BenchPlayer b = Board.State.bench[i];
                Image chip = UiKit.Box(_benchRow, "Sub " + i, UiKit.Surface, 18f);
                chip.raycastTarget = true;
                HorizontalLayoutGroup h = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(4, 14, 4, 4);
                h.spacing = 8;
                h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = h.childForceExpandHeight = false;

                Image num = UiKit.Box(chip.transform, "Number", UiKit.Ink, 14f);
                var nle = num.gameObject.AddComponent<LayoutElement>();
                nle.preferredWidth = nle.preferredHeight = 28f;
                Text nt = UiKit.Label(num.transform, b.number.ToString(), 12, Color.white, true, TextAnchor.MiddleCenter);
                UiKit.Fill(nt.rectTransform);

                Text name = UiKit.Label(chip.transform, b.name, 14, UiKit.Ink, true, TextAnchor.MiddleLeft);
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                name.gameObject.AddComponent<LayoutElement>().preferredWidth = Mathf.Ceil(name.preferredWidth);

                BenchChip bc = chip.gameObject.AddComponent<BenchChip>();
                bc.view = this;
                bc.index = i;
                bc.scroll = _benchScroll;
            }
            Button add = UiKit.TextButton(_benchRow, "+ Add sub", 13, UiKit.Background, UiKit.Muted, 18, AddSub, out Text addLabel);
            add.gameObject.AddComponent<LayoutElement>().preferredWidth = Mathf.Ceil(addLabel.preferredWidth) + 28f;
            Outline border = add.gameObject.AddComponent<Outline>();
            border.effectColor = UiKit.Line;
        }

        void AddSub()
        {
            int i = Board.AddSub();
            Canvas.ForceUpdateCanvases();
            _benchScroll.horizontalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();
            EditBench(i);
        }

        // ---------- Editing in place ----------

        /// <summary>Opens a small box right on the marker: the number, or the name when <paramref name="name"/> is true.</summary>
        public void EditInline(string id, bool name)
        {
            BoardPlayer p = Board.Find(id);
            if (p == null || _dragId != null || _subDrag >= 0) return;
            if (p.side != BoardSide.Home) name = false;
            PlayerMarker m = _markers[id];
            Vector3 world = name && m.nameText != null ? m.nameText.rectTransform.position : m.Rect.position;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, world);
            RectTransform card = OpenEditor(screen, name ? 132f : 50f, name ? 36f : 50f);
            InputField field = Field(card, name ? p.name : p.number.ToString(), !name, name ? 18 : 2, 15);
            UiKit.Fill((RectTransform)field.transform);
            if (!name) Round((Image)field.targetGraphic, 25f);
            _commitEditor = () =>
            {
                string v = field.text;
                if (name) Board.SetName(id, v);
                else if (int.TryParse(v, out int n)) Board.SetNumber(id, n);
            };
            field.onEndEdit.AddListener(_ => CloseEditor(true));
            Focus(field);
        }

        public void EditBench(int index)
        {
            if (index < 0 || index >= Board.State.bench.Count || _subDrag >= 0) return;
            BenchPlayer b = Board.State.bench[index];
            Transform chip = _benchRow.GetChild(index);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, chip.position);
            RectTransform card = OpenEditor(screen + new Vector2(0f, 48f * AppUI.Scale), 252f, 44f);
            Image cardBg = card.GetComponent<Image>();
            cardBg.color = UiKit.Surface;
            HorizontalLayoutGroup h = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(5, 5, 5, 5);
            h.spacing = 6;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            InputField num = Field(card, b.number.ToString(), true, 2, 14);
            num.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;
            InputField nm = Field(card, b.name, false, 18, 14);
            nm.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button remove = UiKit.TextButton(card, "Remove", 12, UiKit.Background, UiKit.Hex("#B42318"), 14, () =>
            {
                _commitEditor = null;
                CloseEditor(false);
                Board.RemoveSub(index);
            }, out _);
            remove.gameObject.AddComponent<LayoutElement>().preferredWidth = 64f;
            _commitEditor = () =>
            {
                if (!int.TryParse(num.text, out int n)) n = -1;
                Board.SetBench(index, n, nm.text);
            };
            nm.onEndEdit.AddListener(_ => { if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || nm.wasCanceled) CloseEditor(!nm.wasCanceled); });
            Focus(nm);
        }

        RectTransform OpenEditor(Vector2 screen, float w, float h)
        {
            CloseEditor(true);
            // A see-through layer over everything: tapping outside the box saves and closes it.
            Image blocker = UiKit.Box(Root, "EditBlocker", new Color(0, 0, 0, 0.001f));
            blocker.raycastTarget = true;
            UiKit.Fill(blocker.rectTransform);
            Button close = blocker.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.onClick.AddListener(() => CloseEditor(true));

            Image card = UiKit.Box(blocker.rectTransform, "Editor", UiKit.Accent, h / 2f);
            card.raycastTarget = true;
            RectTransform rt = card.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out Vector2 lp);
            float half = Root.rect.width / 2f - w / 2f - 8f;
            rt.anchoredPosition = new Vector2(Mathf.Clamp(lp.x, -half, half), lp.y);
            _editor = blocker.rectTransform;
            return rt;
        }

        static InputField Field(RectTransform parent, string value, bool numeric, int limit, int fontSize)
        {
            Image bg = UiKit.Box(parent, "Field", Color.white, 14f);
            bg.raycastTarget = true;
            GameObject go = bg.gameObject;
            go.SetActive(false);
            Text t = UiKit.Label(bg.transform, "", fontSize, UiKit.Ink, true, TextAnchor.MiddleCenter);
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Fill(t.rectTransform, 6, 0, 6, 0);
            InputField f = go.AddComponent<InputField>();
            f.targetGraphic = bg;
            f.textComponent = t;
            f.lineType = InputField.LineType.SingleLine;
            f.contentType = numeric ? InputField.ContentType.IntegerNumber : InputField.ContentType.Standard;
            f.characterLimit = limit;
            f.caretColor = UiKit.Accent;
            f.customCaretColor = true;
            f.selectionColor = new Color(0.13f, 0.77f, 0.51f, 0.35f);
            f.text = value;
            go.SetActive(true);
            return f;
        }

        static void Round(Image img, float radius) => UiKit.Round(img, radius);

        static void Focus(InputField f)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(f.gameObject);
            f.ActivateInputField();
            f.MoveTextEnd(false);
        }

        /// <summary>Closes the edit box; <paramref name="save"/> keeps what was typed.</summary>
        public void CloseEditor(bool save)
        {
            if (_editor == null) return;
            RectTransform editor = _editor;
            Action commit = _commitEditor;
            _editor = null;
            _commitEditor = null;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(editor))
                EventSystem.current.SetSelectedGameObject(null);
            editor.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(editor.gameObject);
            if (save) commit?.Invoke();
        }

        /// <summary>For tests: types into the open edit box and saves it.</summary>
        public void TypeInEditor(string text)
        {
            if (_editor == null) return;
            InputField[] fields = _editor.GetComponentsInChildren<InputField>(true);
            fields[fields.Length - 1].text = text;
            CloseEditor(true);
        }
    }

    /// <summary>A player (or the ball) on the board. Drag to move, double tap to edit.</summary>
    public class PlayerMarker : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public const string BallId = "ball";
        public BoardView view;
        public string id;
        public Text number;
        public Text nameText;
        public Vector2 target;
        float _lastTap = -1f;
        bool _lastOnName;

        public RectTransform Rect => (RectTransform)transform;

        public void OnBeginDrag(PointerEventData e) => view.BeginMarkerDrag(id);
        public void OnDrag(PointerEventData e) => view.MarkerDrag(id, e.position);
        public void OnEndDrag(PointerEventData e) => view.EndMarkerDrag(id);

        public void OnPointerClick(PointerEventData e)
        {
            if (id == BallId) return;
            bool onName = nameText != null && e.pointerPressRaycast.gameObject == nameText.gameObject;
            float now = Time.unscaledTime;
            if (now - _lastTap < 0.4f)
            {
                _lastTap = -1f;
                view.EditInline(id, onName || _lastOnName);
            }
            else
            {
                _lastTap = now;
                _lastOnName = onName;
            }
        }
    }

    /// <summary>The grass: drag to move around when zoomed in, mouse wheel to zoom.</summary>
    public class PitchSurface : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public BoardView view;

        public void OnDrag(PointerEventData e)
        {
            if (view.Pinching) return;
            view.Pan(e.delta);
        }

        public void OnScroll(PointerEventData e)
        {
            view.ZoomAround(e.position, view.Zoom * (e.scrollDelta.y > 0 ? 1.15f : 1f / 1.15f));
        }
    }

    /// <summary>A sub on the bench. Swipe sideways to scroll the bench, drag up onto a player to swap,
    /// double tap to edit.</summary>
    public class BenchChip : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public BoardView view;
        public int index;
        public ScrollRect scroll;
        bool _scrolling;
        float _lastTap = -1f;

        public void OnInitializePotentialDrag(PointerEventData e) => scroll.OnInitializePotentialDrag(e);

        public void OnBeginDrag(PointerEventData e)
        {
            Vector2 d = e.position - e.pressPosition;
            _scrolling = Mathf.Abs(d.x) > Mathf.Abs(d.y);
            if (_scrolling) scroll.OnBeginDrag(e);
            else
            {
                view.BeginSubDrag(index);
                view.SubDrag(e.position);
            }
        }

        public void OnDrag(PointerEventData e)
        {
            if (_scrolling) scroll.OnDrag(e);
            else view.SubDrag(e.position);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_scrolling) scroll.OnEndDrag(e);
            else view.EndSubDrag(e.position);
        }

        public void OnPointerClick(PointerEventData e)
        {
            float now = Time.unscaledTime;
            if (now - _lastTap < 0.4f)
            {
                _lastTap = -1f;
                view.EditBench(index);
            }
            else _lastTap = now;
        }
    }
}
