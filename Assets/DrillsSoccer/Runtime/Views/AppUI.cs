using DrillsSoccer.Core.Boards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The app's screens: the formation board (landing screen) and the drills tab, with a tab bar.
    /// Built in code on one canvas that is 390 points wide on every phone.</summary>
    public class AppUI : MonoBehaviour
    {
        public const string SaveKey = "board.v1";
        public const float TabBarHeight = 58f;

        public BoardView BoardView { get; private set; }
        public RectTransform DrillsScreen { get; private set; }
        public Board Board { get; private set; }
        public bool DrillsVisible => DrillsScreen.gameObject.activeSelf;

        RectTransform _canvasRect;
        Text _boardTab, _drillsTab;
        bool _dirty;
        float _saveAt;

        /// <summary>Screen pixels per reference point.</summary>
        public static float Scale => Mathf.Max(1f, Screen.width) / UiKit.RefWidth;
        public static float TopInset => (Screen.height - Screen.safeArea.yMax) / Scale;
        public static float BottomInset => Screen.safeArea.yMin / Scale;

        public static AppUI Create(Board board)
        {
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var go = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UiKit.RefWidth, 844f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            Canvas.ForceUpdateCanvases();

            AppUI ui = go.AddComponent<AppUI>();
            ui._canvasRect = (RectTransform)go.transform;
            ui.Board = board;
            float bottom = TabBarHeight + BottomInset;
            ui.BoardView = new BoardView(ui._canvasRect, board, bottom);
            ui.DrillsScreen = BuildDrillsScreen(ui._canvasRect);
            ui.BuildTabBar();
            board.Changed += ui.MarkDirty;
            ui.ShowBoard();
            return ui;
        }

        /// <summary>Until the drill editor arrives, the Drills tab says what is coming.</summary>
        static RectTransform BuildDrillsScreen(RectTransform canvas)
        {
            RectTransform root = UiKit.Fill(UiKit.Node(canvas, "Drills"));
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = UiKit.Background;
            float top = TopInset + 10f;
            Text title = UiKit.Label(root, "Drills", 30, UiKit.Ink, true);
            UiKit.PlaceWide(title.rectTransform, 16, 16, top, 36);

            Image card = UiKit.Box(root, "Coming", UiKit.Surface, 20f);
            UiKit.PlaceWide(card.rectTransform, 16, 16, top + 60, 150);
            Text head = UiKit.Label(card.transform, "Drill editor is coming next", 18, UiKit.Ink, true);
            UiKit.PlaceWide(head.rectTransform, 20, 20, 22, 26);
            Text body = UiKit.Label(card.transform,
                "You will be able to draw your own drills here: place players, cones and mannequins, " +
                "add passes and runs, and watch them play back in 3D.", 14, UiKit.Muted);
            UiKit.PlaceWide(body.rectTransform, 20, 20, 56, 80);
            return root;
        }

        void BuildTabBar()
        {
            RectTransform bar = UiKit.Node(_canvasRect, "TabBar");
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.offsetMin = Vector2.zero;
            bar.offsetMax = new Vector2(0f, TabBarHeight + BottomInset);
            Image bg = bar.gameObject.AddComponent<Image>();
            bg.color = UiKit.Surface;
            Image line = UiKit.Box(bar, "Line", UiKit.Line);
            line.rectTransform.anchorMin = new Vector2(0f, 1f);
            line.rectTransform.anchorMax = new Vector2(1f, 1f);
            line.rectTransform.pivot = new Vector2(0.5f, 1f);
            line.rectTransform.sizeDelta = new Vector2(0f, 1f);
            line.rectTransform.anchoredPosition = Vector2.zero;

            RectTransform row = UiKit.Node(bar, "Tabs");
            row.anchorMin = new Vector2(0f, 0f);
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.offsetMin = new Vector2(0f, BottomInset);
            row.offsetMax = new Vector2(0f, BottomInset + TabBarHeight);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            UiKit.TextButton(row, "Board", 15, UiKit.Surface, UiKit.Ink, 0, ShowBoard, out _boardTab);
            UiKit.TextButton(row, "Drills", 15, UiKit.Surface, UiKit.Muted, 0, ShowDrills, out _drillsTab);
        }

        public void ShowBoard()
        {
            DrillsScreen.gameObject.SetActive(false);
            BoardView.Root.gameObject.SetActive(true);
            _boardTab.color = UiKit.Accent;
            _drillsTab.color = UiKit.Muted;
        }

        public void ShowDrills()
        {
            BoardView.CloseEditor(true);
            BoardView.Root.gameObject.SetActive(false);
            DrillsScreen.gameObject.SetActive(true);
            _boardTab.color = UiKit.Muted;
            _drillsTab.color = UiKit.Accent;
        }

        // ---------- Saving ----------

        /// <summary>Loads the last board from this phone, or a fresh 11-a-side board.</summary>
        public static Board LoadBoard() => Board.FromJson(PlayerPrefs.GetString(SaveKey, ""));

        void MarkDirty()
        {
            if (!_dirty) _saveAt = Time.unscaledTime + 0.8f;
            _dirty = true;
        }

        public void SaveNow()
        {
            _dirty = false;
            PlayerPrefs.SetString(SaveKey, Board.ToJson());
            PlayerPrefs.Save();
        }

        void LateUpdate()
        {
            if (BoardView.Root.gameObject.activeSelf) BoardView.Tick();
            if (_dirty && Time.unscaledTime >= _saveAt) SaveNow();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && _dirty) SaveNow();
        }

        void OnApplicationQuit()
        {
            if (_dirty) SaveNow();
        }

        void OnDestroy()
        {
            if (Board != null) Board.Changed -= MarkDirty;
        }
    }
}
