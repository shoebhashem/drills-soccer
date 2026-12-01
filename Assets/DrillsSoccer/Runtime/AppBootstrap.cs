using System.Collections.Generic;
using DrillsSoccer.Core;
using DrillsSoccer.Runtime.Views;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>Entry point of the Main scene: sets up cameras, light and the drill player,
    /// loads the official drills and builds the screens. The scene itself only holds this component.</summary>
    public class AppBootstrap : MonoBehaviour
    {
        public const string SampleDrillResource = "Drills/sample-passing-triangle";
        static readonly Color Sky = new Color(0.81f, 0.89f, 0.84f);

        public AppUI UI { get; private set; }
        public List<Drill> Drills { get; private set; }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Camera clear = EnsureCameras(out DrillCameraRig rig);
            EnsureLight();
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.58f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 160f;

            DrillPlayer player = new GameObject("DrillPlayer").AddComponent<DrillPlayer>();
            player.playOnLoad = false;

            Drills = OfficialDrills.LoadAll();
            if (Drills.Count > 0)
            {
                player.Load(Drills[0]);
                rig.Frame(Drills[0].setup.pitch.width, Drills[0].setup.pitch.length);
            }
            else
            {
                Debug.LogError("No official drills could be loaded.");
            }

            UI = AppUI.Create(player, rig, clear, Drills);
        }

        /// <summary>Two cameras: one that only clears the screen to the background colour,
        /// and the main 3D camera that draws the pitch in the space between the top bar and the controls.</summary>
        static Camera EnsureCameras(out DrillCameraRig rig)
        {
            var clearGo = new GameObject("Clear Camera");
            Camera clear = clearGo.AddComponent<Camera>();
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = new Color(0.957f, 0.961f, 0.969f);
            clear.cullingMask = 0;
            clear.depth = -10f;

            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.depth = 0f;
            rig = cam.GetComponent<DrillCameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<DrillCameraRig>();
            return clear;
        }

        static void EnsureLight()
        {
            if (FindAnyObjectByType<Light>() != null) return;
            var go = new GameObject("Sun");
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.0f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.55f;
            go.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        }
    }
}
