using DrillsSoccer.Core;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>Entry point of the Main scene: sets up camera and light, loads the sample drill
    /// and draws simple play/pause controls. The scene itself only holds this component.</summary>
    public class AppBootstrap : MonoBehaviour
    {
        public const string SampleDrillResource = "Drills/sample-passing-triangle";

        DrillPlayer _player;
        string _error;

        void Awake()
        {
            Application.targetFrameRate = 60;
            EnsureCamera();
            EnsureLight();

            _player = new GameObject("DrillPlayer").AddComponent<DrillPlayer>();
            var json = Resources.Load<TextAsset>(SampleDrillResource);
            if (json == null)
            {
                _error = "Sample drill not found.";
                return;
            }

            try
            {
                _player.LoadJson(json.text);
            }
            catch (DrillFormatException e)
            {
                _error = e.Message;
            }
        }

        static void EnsureCamera()
        {
            if (Camera.main != null) return;
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.12f, 0.15f);
            cam.fieldOfView = 50f;
            go.transform.position = new Vector3(0f, 24f, -18f);
            go.transform.LookAt(new Vector3(0f, 0f, 1f));
        }

        static void EnsureLight()
        {
            if (FindAnyObjectByType<Light>() != null) return;
            var go = new GameObject("Sun");
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        void OnGUI()
        {
            // Scale the simple UI so it is usable on phones.
            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            GUIStyle text = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            GUIStyle button = new GUIStyle(GUI.skin.button) { fontSize = 22 };

            if (_error != null)
            {
                GUI.Label(new Rect(16, 16, w - 32, 200), _error, text);
                return;
            }

            DrillTimeline timeline = _player.Timeline;
            if (timeline == null) return;

            GUI.Label(new Rect(16, 12, w - 32, 32), timeline.Drill.title, text);
            DrillFrame frame = _player.CurrentFrame;
            if (frame != null && frame.stepIndex >= 0)
            {
                string note = timeline.Drill.steps[frame.stepIndex].note;
                GUI.Label(new Rect(16, 44, w - 32, 60), $"Step {frame.stepIndex + 1}/{timeline.StepCount}: {note}", text);
            }

            float y = h - 76;
            string playLabel = _player.IsPlaying ? "Pause" : (_player.IsFinished ? "Replay" : "Play");
            if (GUI.Button(new Rect(16, y, 140, 60), playLabel, button)) _player.TogglePlay();
            if (GUI.Button(new Rect(168, y, 140, 60), "Restart", button)) _player.Restart();
            GUI.Label(new Rect(324, y + 16, 200, 32),
                $"{_player.CurrentTime:0.0}s / {timeline.TotalDuration:0.0}s", text);
        }
    }
}
