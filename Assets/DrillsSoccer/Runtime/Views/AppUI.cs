using DrillsSoccer.Core.Boards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The app's screens: the formation board (landing screen) and the drills tab, with a tab bar.
    /// The drills tab opens full-screen editor and playback screens, which hide the tab bar.
    /// Built in code on one canvas that is 390 points wide on every phone.</summary>
    public class AppUI : MonoBehaviour
    {
        public const string SaveKey = "board.v1";
        public const float TabBarHeight = 58f;

        public BoardView BoardView { get; private set; }
        public DrillsHub Drills { get; private set; }
        public Board Board { get; private set; }
        public bool DrillsVisible => Drills.Visible;
        public bool TabBarVisible => _tabBar.gameObject.activeSelf;

        RectTransform _canvasRect, _tabBar;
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
            ui.Drills = new DrillsHub(ui._canvasRect, bottom);
            ui.BuildTabBar();
            ui.Drills.TabBarWanted += show => ui._tabBar.gameObject.SetActive(show);
            board.Changed += ui.MarkDirty;
            ui.ShowBoard();
            return ui;
        }

        void BuildTabBar()
        {
            RectTransform bar = UiKit.Node(_canvasRect, "TabBar");
            _tabBar = bar;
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
            UiKit.TextButton(row, "Formation board", 15, UiKit.Surface, UiKit.Ink, 0, ShowBoard, out _boardTab);
            UiKit.TextButton(row, "Drills", 15, UiKit.Surface, UiKit.Muted, 0, ShowDrills, out _drillsTab);
        }

        public void ShowBoard()
        {
            Drills.Hide();
            _tabBar.gameObject.SetActive(true);
            BoardView.Root.gameObject.SetActive(true);
            _boardTab.color = UiKit.Accent;
            _drillsTab.color = UiKit.Muted;
        }

        public void ShowDrills()
        {
            BoardView.CloseEditor(true);
            BoardView.Root.gameObject.SetActive(false);
            Drills.ShowList();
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
            if (Drills.Visible) Drills.Tick();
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
