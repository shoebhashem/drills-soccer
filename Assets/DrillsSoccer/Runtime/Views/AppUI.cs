using System.Collections.Generic;
using DrillsSoccer.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>The app's screens: the drill library and the drill viewer. Built in code on one canvas
    /// that is 390 points wide on every phone.</summary>
    public class AppUI : MonoBehaviour
    {
        public LibraryView Library { get; private set; }
        public ViewerView Viewer { get; private set; }

        DrillPlayer _player;
        DrillCameraRig _rig;
        Camera _clearCamera;
        RectTransform _canvasRect;

        /// <summary>Screen pixels per reference point.</summary>
        public static float Scale => Mathf.Max(1f, Screen.width) / UiKit.RefWidth;
        public static float TopInset => (Screen.height - Screen.safeArea.yMax) / Scale;
        public static float BottomInset => Screen.safeArea.yMin / Scale;

        public static AppUI Create(DrillPlayer player, DrillCameraRig rig, Camera clearCamera, List<Drill> drills)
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

            AppUI ui = go.AddComponent<AppUI>();
            ui._player = player;
            ui._rig = rig;
            ui._clearCamera = clearCamera;
            ui._canvasRect = (RectTransform)go.transform;
            ui.Library = new LibraryView(ui._canvasRect, drills, ui.OpenDrill);
            ui.Viewer = new ViewerView(ui._canvasRect, player, rig, ui.ShowLibrary);
            ui.ShowLibrary();
            return ui;
        }

        public void OpenDrill(Drill drill)
        {
            _player.loop = true;
            _player.Load(drill);
            _player.Play();
            _rig.Frame(drill.setup.pitch.width, drill.setup.pitch.length);
            Library.Root.gameObject.SetActive(false);
            Viewer.Show(drill);
            _rig.Camera.cullingMask = ~0;
        }

        public void ShowLibrary()
        {
            Viewer.Hide();
            Library.Root.gameObject.SetActive(true);
            _player.Pause();
            // Keep the camera on (other code relies on Camera.main) but draw nothing behind the library.
            _rig.Camera.cullingMask = 0;
        }

        void LateUpdate()
        {
            if (Viewer.IsVisible)
            {
                Viewer.Tick();
                // Draw the 3D scene only between the top bar and the controls sheet
                // (a little under the sheet so its round corners show the pitch).
                float h = Mathf.Max(1f, Screen.height);
                float bottom = Mathf.Clamp01((Viewer.SheetHeight - 28f) * Scale / h);
                float top = Mathf.Clamp01(Viewer.TopBarHeight * Scale / h);
                _rig.Camera.rect = new Rect(0f, bottom, 1f, Mathf.Max(0.05f, 1f - bottom - top));
            }
        }
    }

    /// <summary>Lets the user turn the camera by dragging on the pitch.</summary>
    public class CameraDragArea : MonoBehaviour, IDragHandler
    {
        public DrillCameraRig rig;

        public void OnDrag(PointerEventData e)
        {
            if (Input.touchCount >= 2) return; // pinch zoom is handled by the rig
            rig.Drag(e.delta / AppUI.Scale);
        }
    }
}
