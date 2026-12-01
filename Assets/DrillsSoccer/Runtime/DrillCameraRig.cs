using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>Orbit camera around the pitch centre. "3D" is an angled view the user can turn by dragging;
    /// "Top" looks straight down like a tactics board. Pinch with two fingers to zoom.</summary>
    [RequireComponent(typeof(Camera))]
    public class DrillCameraRig : MonoBehaviour
    {
        public const float DefaultYaw = 20f;   // degrees around the pitch
        public const float DefaultPitch = 42f; // degrees above the ground

        public bool TopView { get; private set; }
        public Camera Camera { get; private set; }

        float _yaw = DefaultYaw, _pitch = DefaultPitch;
        float _curYaw = DefaultYaw, _curPitch = DefaultPitch, _curDistance = -1f;
        float _zoom = 1f;
        float _size = 30f;
        float _lastPinch = -1f;

        void Awake()
        {
            Camera = GetComponent<Camera>();
            Camera.fieldOfView = 40f;
            Camera.nearClipPlane = 0.3f;
            Camera.farClipPlane = 400f;
        }

        /// <summary>Frames a pitch of the given size (metres) and resets the angle.</summary>
        public void Frame(float width, float length)
        {
            _size = Mathf.Max(width, length);
            _yaw = DefaultYaw;
            _pitch = DefaultPitch;
            _zoom = 1f;
            _curDistance = -1f; // snap
        }

        public void SetTopView(bool top)
        {
            TopView = top;
            if (!top && _pitch > 80f) _pitch = DefaultPitch;
        }

        /// <summary>Turns the camera. Delta in screen points.</summary>
        public void Drag(Vector2 delta)
        {
            if (TopView) TopView = false;
            _yaw += delta.x * 0.35f;
            _pitch = Mathf.Clamp(_pitch - delta.y * 0.25f, 15f, 88f);
        }

        float TargetDistance()
        {
            float d = _size * (TopView ? 1.75f : 1.45f) + 4f;
            return d / _zoom;
        }

        void LateUpdate()
        {
            if (Input.touchCount == 2)
            {
                float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (_lastPinch > 0f) _zoom = Mathf.Clamp(_zoom * d / _lastPinch, 0.6f, 2.5f);
                _lastPinch = d;
            }
            else
            {
                _lastPinch = -1f;
            }

            float yaw = TopView ? 0f : _yaw;
            float pitch = TopView ? 89f : _pitch;
            float dist = TargetDistance();
            if (_curDistance < 0f)
            {
                _curYaw = yaw; _curPitch = pitch; _curDistance = dist;
            }
            else
            {
                float k = Mathf.Clamp01(Time.unscaledDeltaTime * 6f);
                _curYaw = Mathf.LerpAngle(_curYaw, yaw, k);
                _curPitch = Mathf.Lerp(_curPitch, pitch, k);
                _curDistance = Mathf.Lerp(_curDistance, dist, k);
            }

            // Yaw 0 looks from the -z end (drill y negative) towards +z, so goals at +y are at the far end.
            Quaternion rot = Quaternion.Euler(_curPitch, _curYaw, 0f);
            transform.position = rot * new Vector3(0f, 0f, -_curDistance);
            transform.rotation = rot;
        }
    }
}
