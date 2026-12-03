using DrillsSoccer.Core.Boards;
using DrillsSoccer.Runtime.Views;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>Entry point of the Main scene: sets up a camera, loads the saved formation board
    /// and builds the screens. The scene itself only holds this component.</summary>
    public class AppBootstrap : MonoBehaviour
    {
        public AppUI UI { get; private set; }
        public Board Board => UI != null ? UI.Board : null;

        void Awake()
        {
            Application.targetFrameRate = 60;
            EnsureCamera();
            UI = AppUI.Create(AppUI.LoadBoard());
        }

        /// <summary>The screens are all UI, so one camera that only clears to the background colour is enough.
        /// The 3D drill player gets its own camera when drill playback comes back with the editor.</summary>
        static void EnsureCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiKit.Background;
            cam.cullingMask = 0;
        }
    }
}
