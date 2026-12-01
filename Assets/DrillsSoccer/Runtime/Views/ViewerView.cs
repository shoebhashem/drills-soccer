using System;
using System.Collections.Generic;
using DrillsSoccer.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The drill viewer: a top bar, the 3D pitch in the middle, and a sheet of controls at the bottom.</summary>
    public class ViewerView
    {
        public static readonly float[] Speeds = { 0.5f, 1f, 1.5f, 2f };
        const float SheetContentHeight = 308f;

        public RectTransform Root { get; }
        public bool IsVisible => Root.gameObject.activeSelf;
        public float TopBarHeight { get; }
        public float SheetHeight { get; }
        public float Speed => Speeds[_speedIndex];

        readonly DrillPlayer _player;
        readonly DrillCameraRig _rig;
        readonly Text _title, _stepLabel, _note, _speedText, _loopText;
        readonly Image _seg3d, _segTop, _loopBg;
        readonly Text _seg3dText, _segTopText;
        readonly Slider _timeline;
        readonly GameObject _playIcon, _pauseIcon;
        readonly RectTransform _chipRow, _badgeLayer;
        readonly DetailsPanel _details;
        readonly List<(Image bg, Text text)> _badges = new List<(Image, Text)>();
        int _speedIndex = 1;
        int _chipStep = -2;
        Drill _drill;

        public ViewerView(RectTransform canvas, DrillPlayer player, DrillCameraRig rig, Action back)
        {
            _player = player;
            _rig = rig;
            Root = UiKit.Fill(UiKit.Node(canvas, "Viewer"));

            float inset = AppUI.TopInset;
            TopBarHeight = inset + 64f;
            SheetHeight = SheetContentHeight + AppUI.BottomInset;

            // 3D area: dragging turns the camera; badges float above the players.
            RectTransform area = UiKit.Fill(UiKit.Node(Root, "Pitch area"), 0, TopBarHeight, 0, SheetHeight - 28f);
            Image hit = area.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            area.gameObject.AddComponent<CameraDragArea>().rig = rig;
            _badgeLayer = UiKit.Fill(UiKit.Node(Root, "Badges"));

            // Top bar.
            Image bar = UiKit.Box(Root, "Top bar", UiKit.Background);
            UiKit.PlaceWide(bar.rectTransform, 0, 0, 0, TopBarHeight);
            Button backButton = UiKit.MakeButton(bar.transform, "Back", UiKit.Surface, 22, back);
            UiKit.Place((RectTransform)backButton.transform, 16, inset + 10, 44, 44);
            UiKit.Chevron(backButton.transform, UiKit.Ink, true);

            _title = UiKit.Label(bar.transform, "", 17, UiKit.Ink, true, TextAnchor.MiddleLeft);
            UiKit.PlaceWide(_title.rectTransform, 72, 120, inset + 8, 48);

            Image seg = UiKit.Box(bar.transform, "Camera", UiKit.Segment, 18);
            UiKit.PlaceRight(seg.rectTransform, 16, inset + 14, 104, 36);
            Button b3d = UiKit.TextButton(seg.transform, "3D", 14, UiKit.Surface, UiKit.Ink, 15, () => SetTop(false), out _seg3dText);
            UiKit.Place((RectTransform)b3d.transform, 3, 3, 48, 30);
            _seg3d = (Image)b3d.targetGraphic;
            Button bTop = UiKit.TextButton(seg.transform, "Top", 14, UiKit.Surface, UiKit.Ink, 15, () => SetTop(true), out _segTopText);
            UiKit.Place((RectTransform)bTop.transform, 53, 3, 48, 30);
            _segTop = (Image)bTop.targetGraphic;

            // Bottom sheet (taller than needed and pushed below the screen so only its top corners are round).
            Image sheet = UiKit.Box(Root, "Sheet", UiKit.Surface, 28);
            RectTransform s = sheet.rectTransform;
            s.anchorMin = new Vector2(0f, 0f);
            s.anchorMax = new Vector2(1f, 0f);
            s.pivot = new Vector2(0.5f, 0f);
            s.offsetMin = new Vector2(0f, -40f);
            s.offsetMax = new Vector2(0f, SheetHeight);
            sheet.raycastTarget = true;
            RectTransform c = UiKit.Node(sheet.transform, "Content");
            c.anchorMin = new Vector2(0f, 1f);
            c.anchorMax = new Vector2(1f, 1f);
            c.pivot = new Vector2(0.5f, 1f);
            c.offsetMin = new Vector2(0f, -SheetContentHeight);
            c.offsetMax = Vector2.zero;

            _stepLabel = UiKit.Label(c, "", 13, UiKit.Muted, true);
            UiKit.PlaceWide(_stepLabel.rectTransform, 20, 20, 18, 18);
            _note = UiKit.Label(c, "", 16, UiKit.Ink);
            UiKit.PlaceWide(_note.rectTransform, 20, 20, 38, 44);
            _chipRow = UiKit.Node(c, "Touch chips");
            UiKit.PlaceWide(_chipRow, 20, 20, 86, 26);

            _timeline = BuildSlider(c, 122);

            // Controls row: previous step, play/pause, next step, speed.
            RectTransform row = UiKit.Node(c, "Controls");
            UiKit.PlaceWide(row, 16, 16, 156, 72);
            float[] xs = { 0f, 0f, 0f, 0f };
            float[] ws = { 52f, 72f, 52f, 60f };
            float gap = (UiKit.RefWidth - 32f - (ws[0] + ws[1] + ws[2] + ws[3])) / 3f;
            for (int i = 1; i < 4; i++) xs[i] = xs[i - 1] + ws[i - 1] + gap;

            Button prev = UiKit.MakeButton(row, "Previous step", UiKit.Background, 26, () => Step(-1));
            UiKit.Place((RectTransform)prev.transform, xs[0], 10, 52, 52);
            UiKit.Bar(prev.transform, UiKit.Ink, 3, 16, -8);
            UiKit.Triangle(prev.transform, UiKit.Ink, 16, true, 2);

            Button play = UiKit.MakeButton(row, "Play", UiKit.Accent, 36, TogglePlay);
            UiKit.Place((RectTransform)play.transform, xs[1], 0, 72, 72);
            _playIcon = UiKit.Triangle(play.transform, Color.white, 26, false, 3).gameObject;
            RectTransform pause = UiKit.Node(play.transform, "Pause icon");
            UiKit.Fill(pause);
            UiKit.Bar(pause, Color.white, 6, 24, -6);
            UiKit.Bar(pause, Color.white, 6, 24, 6);
            _pauseIcon = pause.gameObject;

            Button next = UiKit.MakeButton(row, "Next step", UiKit.Background, 26, () => Step(1));
            UiKit.Place((RectTransform)next.transform, xs[2], 10, 52, 52);
            UiKit.Triangle(next.transform, UiKit.Ink, 16, false, -2);
            UiKit.Bar(next.transform, UiKit.Ink, 3, 16, 8);

            Button speed = UiKit.TextButton(row, "1x", 16, UiKit.Background, UiKit.Ink, 26, CycleSpeed, out _speedText);
            UiKit.Place((RectTransform)speed.transform, xs[3], 10, 60, 52);

            // Bottom row: restart, loop, details.
            RectTransform bottom = UiKit.Node(c, "Actions");
            UiKit.PlaceWide(bottom, 16, 16, 244, 48);
            float bw = (UiKit.RefWidth - 32f - 16f) / 3f;
            Button restart = UiKit.TextButton(bottom, "Restart", 15, UiKit.Background, UiKit.Ink, 24, () => _player.Restart(), out _);
            UiKit.Place((RectTransform)restart.transform, 0, 0, bw, 48);
            Button loop = UiKit.TextButton(bottom, "Loop on", 15, UiKit.Background, UiKit.Accent, 24, ToggleLoop, out _loopText);
            UiKit.Place((RectTransform)loop.transform, bw + 8, 0, bw, 48);
            _loopBg = (Image)loop.targetGraphic;
            Button details = UiKit.TextButton(bottom, "Details", 15, UiKit.Ink, Color.white, 24, () => _details.Open(_drill), out _);
            UiKit.Place((RectTransform)details.transform, (bw + 8) * 2, 0, bw, 48);

            _details = new DetailsPanel(Root);
            Root.gameObject.SetActive(false);
        }

        Slider BuildSlider(RectTransform parent, float y)
        {
            RectTransform root = UiKit.Node(parent, "Timeline");
            UiKit.PlaceWide(root, 20, 20, y, 28);
            Slider slider = root.gameObject.AddComponent<Slider>();

            Image track = UiKit.Box(root, "Track", UiKit.Line, 3);
            RectTransform tr = track.rectTransform;
            tr.anchorMin = new Vector2(0f, 0.5f);
            tr.anchorMax = new Vector2(1f, 0.5f);
            tr.offsetMin = new Vector2(0f, -3f);
            tr.offsetMax = new Vector2(0f, 3f);

            RectTransform fillArea = UiKit.Node(root, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.offsetMin = new Vector2(0f, -3f);
            fillArea.offsetMax = new Vector2(0f, 3f);
            Image fill = UiKit.Box(fillArea, "Fill", UiKit.Accent, 3);
            UiKit.Fill(fill.rectTransform);

            RectTransform handleArea = UiKit.Node(root, "Handle Slide Area");
            UiKit.Fill(handleArea, 12, 0, 12, 0);
            Image handle = UiKit.Box(handleArea, "Handle", Color.white, 12);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(24f, -4f);
            Shadow shadow = handle.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.25f);
            shadow.effectDistance = new Vector2(0f, -1.5f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.onValueChanged.AddListener(v =>
            {
                _player.Pause();
                _player.Seek(v);
            });
            return slider;
        }

        public void Show(Drill drill)
        {
            _drill = drill;
            _title.text = drill.title;
            _timeline.maxValue = Mathf.Max(0.01f, _player.Timeline.TotalDuration);
            _timeline.SetValueWithoutNotify(0f);
            _player.playbackSpeed = Speed;
            _chipStep = -2;
            _details.Close();
            SetTop(_rig.TopView);
            UpdateLoop();
            Root.gameObject.SetActive(true);
            Tick();
        }

        public void Hide()
        {
            _details.Close();
            Root.gameObject.SetActive(false);
            foreach (var b in _badges) b.bg.gameObject.SetActive(false);
        }

        void SetTop(bool top)
        {
            _rig.SetTopView(top);
            _seg3d.color = top ? UiKit.Segment : UiKit.Surface;
            _segTop.color = top ? UiKit.Surface : UiKit.Segment;
            _seg3dText.color = top ? UiKit.Muted : UiKit.Ink;
            _segTopText.color = top ? UiKit.Ink : UiKit.Muted;
        }

        void TogglePlay() => _player.TogglePlay();

        void Step(int direction)
        {
            DrillTimeline tl = _player.Timeline;
            if (tl == null || tl.StepCount == 0) return;
            int i = tl.StepIndexAt(_player.CurrentTime);
            if (direction < 0)
            {
                float into = _player.CurrentTime - tl.GetStepTiming(i).start;
                _player.SeekStep(into > 0.3f || i == 0 ? i : i - 1);
            }
            else if (i + 1 < tl.StepCount)
            {
                _player.SeekStep(i + 1);
            }
            else
            {
                _player.Pause();
                _player.Seek(tl.TotalDuration);
            }
        }

        void CycleSpeed()
        {
            _speedIndex = (_speedIndex + 1) % Speeds.Length;
            _player.playbackSpeed = Speed;
            _speedText.text = FormatSpeed(Speed);
        }

        public static string FormatSpeed(float s) => s.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "x";

        void ToggleLoop()
        {
            _player.loop = !_player.loop;
            UpdateLoop();
        }

        void UpdateLoop()
        {
            _loopText.text = _player.loop ? "Loop on" : "Loop off";
            _loopText.color = _player.loop ? UiKit.Accent : UiKit.Muted;
            _loopBg.color = UiKit.Background;
        }

        /// <summary>Called every frame while visible.</summary>
        public void Tick()
        {
            DrillTimeline tl = _player.Timeline;
            if (tl == null) return;
            _playIcon.SetActive(!_player.IsPlaying);
            _pauseIcon.SetActive(_player.IsPlaying);
            _timeline.SetValueWithoutNotify(_player.CurrentTime);

            int i = tl.StepIndexAt(_player.CurrentTime);
            if (i < 0)
            {
                _stepLabel.text = "";
                _note.text = "";
            }
            else
            {
                bool done = _player.IsFinished;
                _stepLabel.text = done ? "FINISHED" : $"STEP {i + 1} OF {tl.StepCount}";
                _note.text = tl.Drill.steps[i].note ?? "";
                if (i != _chipStep) BuildChips(tl, i);
            }
            UpdateBadges();
        }

        void BuildChips(DrillTimeline tl, int step)
        {
            _chipStep = step;
            for (int k = _chipRow.childCount - 1; k >= 0; k--) UnityEngine.Object.Destroy(_chipRow.GetChild(k).gameObject);
            DrillAction a = tl.GetBallAction(step);
            if (a == null) return;
            string verb = a.type == ActionType.Dribble ? "dribbles" : a.type == ActionType.Shot ? "shoots" : "passes";
            float x = 0f;
            x = Chip(a.playerId + " " + verb + " · " + TouchText(a.touch, true), false, x);
            if (a.type == ActionType.Pass)
                Chip(a.toPlayerId + " receives · " + (a.receive != null ? TouchText(a.receive, true) : "first time"), true, x + 6f);
        }

        float Chip(string text, bool dark, float x)
        {
            Image bg = UiKit.Box(_chipRow, "Chip", dark ? UiKit.Ink : UiKit.Background, 13);
            Text t = UiKit.Label(bg.transform, text, 13, dark ? Color.white : UiKit.Ink, true, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            float w = t.preferredWidth + 20f;
            UiKit.Place(bg.rectTransform, x, 0, w, 26);
            UiKit.Fill(t.rectTransform);
            return x + w;
        }

        /// <summary>"Right inside" (lower case part) or "Right · Inside" for badges.</summary>
        public static string TouchText(DrillsSoccer.Core.Touch touch, bool lowerPart)
        {
            if (touch == null) touch = new DrillsSoccer.Core.Touch();
            string foot = touch.foot == Foot.Left ? "Left" : "Right";
            string part = touch.footPart.ToString();
            return lowerPart ? foot + " " + part.ToLowerInvariant() : foot + " · " + part;
        }

        void UpdateBadges()
        {
            Camera cam = _rig.Camera;
            int used = 0;
            float t = _player.CurrentTime;
            foreach (KeyValuePair<string, TouchEvent> kv in _player.ActiveTouches)
            {
                TouchEvent e = kv.Value;
                if (t < e.time) continue; // wind-up only: no badge yet
                PlayerFigure f = _player.GetFigure(kv.Key);
                if (f == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(f.transform.position + Vector3.up * (PlayerFigure.HeadTop + 0.25f));
                if (sp.z <= 0f) continue;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_badgeLayer, sp, null, out Vector2 local)) continue;

                if (used == _badges.Count)
                {
                    Image bg = UiKit.Box(_badgeLayer, "Badge", Color.white, 12);
                    RectTransform r = bg.rectTransform;
                    r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                    r.pivot = new Vector2(0.5f, 0f);
                    Shadow sh = bg.gameObject.AddComponent<Shadow>();
                    sh.effectColor = new Color(0f, 0f, 0f, 0.2f);
                    sh.effectDistance = new Vector2(0f, -2f);
                    Text text = UiKit.Label(bg.transform, "", 12, UiKit.Ink, true, TextAnchor.MiddleCenter);
                    text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    UiKit.Fill(text.rectTransform);
                    _badges.Add((bg, text));
                }

                var badge = _badges[used++];
                bool receive = e.kind == TouchKind.Receive;
                badge.text.text = TouchText(e.touch, false);
                badge.text.color = receive ? Color.white : UiKit.Ink;
                badge.bg.color = receive ? UiKit.Ink : Color.white;
                badge.bg.rectTransform.sizeDelta = new Vector2(badge.text.preferredWidth + 18f, 24f);
                badge.bg.rectTransform.anchoredPosition = local;
                badge.bg.gameObject.SetActive(true);
            }
            for (int k = used; k < _badges.Count; k++) _badges[k].bg.gameObject.SetActive(false);
        }
    }

    /// <summary>Slides over the viewer with the drill's description, players, equipment and coaching points.</summary>
    public class DetailsPanel
    {
        readonly RectTransform _root;
        readonly RectTransform _content;

        public bool IsOpen => _root.gameObject.activeSelf;

        public DetailsPanel(RectTransform parent)
        {
            _root = UiKit.Fill(UiKit.Node(parent, "Details"));
            Button dim = UiKit.MakeButton(_root, "Dim", new Color(0.07f, 0.08f, 0.09f, 0.45f), 0, Close);
            UiKit.Fill((RectTransform)dim.transform);
            ColorBlock cb = dim.colors;
            cb.pressedColor = Color.white;
            dim.colors = cb;

            Image panel = UiKit.Box(_root, "Panel", Color.white, 28);
            panel.raycastTarget = true;
            RectTransform p = panel.rectTransform;
            p.anchorMin = new Vector2(0f, 0f);
            p.anchorMax = new Vector2(1f, 0f);
            p.pivot = new Vector2(0.5f, 0f);
            p.offsetMin = new Vector2(0f, -40f);
            p.offsetMax = new Vector2(0f, 560f + AppUI.BottomInset);
            _content = UiKit.Node(panel.transform, "Content");
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = new Vector2(0f, -600f);
            _content.offsetMax = Vector2.zero;
            _root.gameObject.SetActive(false);
        }

        public void Open(Drill d)
        {
            if (d == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);

            Image handle = UiKit.Box(_content, "Grabber", UiKit.Line, 3);
            UiKit.Place(handle.rectTransform, (UiKit.RefWidth - 40f) / 2f, 10, 40, 5);

            Text title = UiKit.Label(_content, d.title, 24, UiKit.Ink, true);
            UiKit.PlaceWide(title.rectTransform, 24, 70, 28, 64);
            Button close = UiKit.TextButton(_content, "Close", 14, UiKit.Background, UiKit.Ink, 18, Close, out _);
            UiKit.PlaceRight((RectTransform)close.transform, 20, 30, 64, 36);

            float y = 28f + Mathf.Max(32f, title.preferredHeight) + 12f;
            Text desc = UiKit.Label(_content, d.description ?? "", 16, Hex3C());
            UiKit.PlaceWide(desc.rectTransform, 24, 24, y, 72);
            y += Mathf.Min(72f, Mathf.Max(24f, desc.preferredHeight)) + 16f;

            int players = d.setup?.players?.Count ?? 0;
            string[,] info =
            {
                { "Players", players.ToString() },
                { "Area", string.IsNullOrEmpty(d.area) ? "-" : d.area },
                { "Duration", d.durationMinutes > 0 ? d.durationMinutes + " min" : "-" },
                { "Category", string.IsNullOrEmpty(d.category) ? "-" : d.category }
            };
            float cw = (UiKit.RefWidth - 48f - 10f) / 2f;
            for (int i = 0; i < 4; i++)
            {
                Image cell = UiKit.Box(_content, "Info", UiKit.Background, 16);
                UiKit.Place(cell.rectTransform, 24 + (i % 2) * (cw + 10f), y + (i / 2) * 70f, cw, 60);
                Text k = UiKit.Label(cell.transform, info[i, 0], 13, UiKit.Muted);
                UiKit.PlaceWide(k.rectTransform, 14, 10, 10, 18);
                Text v = UiKit.Label(cell.transform, info[i, 1], 16, UiKit.Ink, true);
                UiKit.PlaceWide(v.rectTransform, 14, 10, 30, 22);
            }
            y += 140f + 8f;

            if (!string.IsNullOrEmpty(d.equipment))
            {
                Text h = UiKit.Label(_content, "EQUIPMENT", 13, UiKit.Muted, true);
                UiKit.PlaceWide(h.rectTransform, 24, 24, y, 18);
                Text e = UiKit.Label(_content, d.equipment, 16, UiKit.Ink);
                UiKit.PlaceWide(e.rectTransform, 24, 24, y + 22, 22);
                y += 56f;
            }

            if (d.coachingPoints != null && d.coachingPoints.Count > 0)
            {
                Text h = UiKit.Label(_content, "COACHING POINTS", 13, UiKit.Muted, true);
                UiKit.PlaceWide(h.rectTransform, 24, 24, y, 18);
                y += 26f;
                foreach (string point in d.coachingPoints)
                {
                    Image dot = UiKit.Box(_content, "Dot", UiKit.Accent, 4);
                    UiKit.Place(dot.rectTransform, 24, y + 8, 8, 8);
                    Text t = UiKit.Label(_content, point, 16, UiKit.Ink);
                    UiKit.PlaceWide(t.rectTransform, 42, 24, y, 44);
                    y += Mathf.Max(26f, Mathf.Min(44f, t.preferredHeight)) + 6f;
                }
            }

            _root.gameObject.SetActive(true);
        }

        static Color Hex3C() => UiKit.Hex("#3C4043");

        public void Close() => _root.gameObject.SetActive(false);
    }
}
