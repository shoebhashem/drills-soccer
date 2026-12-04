using DrillsSoccer.Core;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>A simple human-like player built from basic shapes: body, head, arms, legs and boots.
    /// It turns to face where it is going, swings its legs when it moves, kicks with the right foot
    /// and lights up the boot that touches the ball.</summary>
    public class PlayerFigure : MonoBehaviour
    {
        public const float Scale = 1.15f;
        /// <summary>Height of the top of the head, in metres, after scaling.</summary>
        public const float HeadTop = 1.9f * Scale;

        static readonly Color BootColor = Materials.Hex("#111418");
        static readonly Color BootHighlight = Materials.Hex("#FACC15");
        static readonly Color Skin = Materials.Hex("#C99A72");

        Transform _armL, _armR, _legL, _legR;
        Renderer _bootL, _bootR;
        float _phase;
        float _face;
        Vector3 _lastPos;
        bool _hasLast;

        public float Facing => _face;

        public static PlayerFigure Create(Transform parent, PlayerDef def) => Create(parent, def, null, null);

        /// <summary>A figure with its own kit colours (the drill editor's white, red and yellow teams).</summary>
        public static PlayerFigure Create(Transform parent, PlayerDef def, Color? shirt, Color? shorts)
        {
            var go = new GameObject("Player " + def.id);
            go.transform.SetParent(parent, false);
            PlayerFigure f = go.AddComponent<PlayerFigure>();
            f.Build(def, shirt, shorts);
            return f;
        }

        public static Color ShirtColor(PlayerDef p)
        {
            if (p.role == PlayerRole.Goalkeeper) return Materials.Hex("#FACC15");
            switch (p.team)
            {
                case Team.Home: return Materials.Hex("#2563EB");
                case Team.Away: return Materials.Hex("#DC2626");
                default: return Materials.Hex("#6B7280");
            }
        }

        void Build(PlayerDef def, Color? shirtOverride, Color? shortsOverride)
        {
            Color shirt = shirtOverride ?? ShirtColor(def);
            Color shorts = shortsOverride ?? (def.role == PlayerRole.Goalkeeper || def.team == Team.Away ? Materials.Hex("#111418") : Materials.Hex("#F3F4F6"));

            var body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            body.localScale = Vector3.one * Scale;

            Part(PrimitiveType.Cylinder, body, shirt, new Vector3(0f, 1.27f, 0f), new Vector3(0.4f, 0.29f, 0.3f));
            Part(PrimitiveType.Cylinder, body, shorts, new Vector3(0f, 0.96f, 0f), new Vector3(0.38f, 0.12f, 0.3f));
            Part(PrimitiveType.Sphere, body, Skin, new Vector3(0f, 1.74f, 0f), Vector3.one * 0.29f);

            _armL = Limb(body, -1f, true, shirt, out _);
            _armR = Limb(body, 1f, true, shirt, out _);
            _legL = Limb(body, -1f, false, shirt, out _bootL);
            _legR = Limb(body, 1f, false, shirt, out _bootR);
        }

        Transform Limb(Transform body, float side, bool arm, Color shirt, out Renderer boot)
        {
            var pivot = new GameObject(arm ? "Arm" : "Leg").transform;
            pivot.SetParent(body, false);
            boot = null;
            if (arm)
            {
                pivot.localPosition = new Vector3(side * 0.27f, 1.5f, 0f);
                pivot.localRotation = Quaternion.Euler(0f, 0f, side * 7f);
                Part(PrimitiveType.Cylinder, pivot, shirt, new Vector3(0f, -0.1f, 0f), new Vector3(0.14f, 0.11f, 0.14f));
                Part(PrimitiveType.Cylinder, pivot, Skin, new Vector3(0f, -0.38f, 0f), new Vector3(0.1f, 0.19f, 0.1f));
            }
            else
            {
                pivot.localPosition = new Vector3(side * 0.1f, 0.9f, 0f);
                Part(PrimitiveType.Cylinder, pivot, Skin, new Vector3(0f, -0.24f, 0f), new Vector3(0.15f, 0.225f, 0.15f));
                Part(PrimitiveType.Cylinder, pivot, shirt, new Vector3(0f, -0.62f, 0f), new Vector3(0.12f, 0.19f, 0.12f));
                boot = Part(PrimitiveType.Cube, pivot, BootColor, new Vector3(0f, -0.84f, 0.06f), new Vector3(0.13f, 0.09f, 0.28f));
            }
            return pivot;
        }

        static Renderer Part(PrimitiveType type, Transform parent, Color color, Vector3 pos, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = Materials.Lit(color);
            return r;
        }

        /// <summary>Places and animates the figure for this frame.</summary>
        /// <param name="position">Ground position in world space.</param>
        /// <param name="lookAt">A world point to face when standing still (usually the ball), or null.</param>
        /// <param name="touch">The touch this player is doing right now, or null.</param>
        /// <param name="time">Drill time in seconds.</param>
        public void Pose(Vector3 position, Vector3? lookAt, TouchEvent touch, float time, float deltaTime)
        {
            Vector3 delta = _hasLast ? position - _lastPos : Vector3.zero;
            float moved = new Vector2(delta.x, delta.z).magnitude;
            bool teleport = moved > 1.5f; // seeking or switching drills
            if (teleport) moved = 0f;
            _lastPos = position;
            _hasLast = true;
            transform.localPosition = position;

            // Facing.
            Vector3? dir = null;
            if (touch != null) dir = new Vector3(touch.direction.x, 0f, touch.direction.y);
            else if (moved > 0.002f) dir = delta;
            else if (lookAt.HasValue) dir = lookAt.Value - position;
            if (dir.HasValue && new Vector2(dir.Value.x, dir.Value.z).sqrMagnitude > 0.0001f)
            {
                float target = Mathf.Atan2(dir.Value.x, dir.Value.z) * Mathf.Rad2Deg;
                _face = teleport || deltaTime <= 0f ? target : Mathf.LerpAngle(_face, target, Mathf.Clamp01(deltaTime * 9f));
            }
            transform.localRotation = Quaternion.Euler(0f, _face, 0f);

            // Running: legs and arms swing with the distance covered.
            float speed = deltaTime > 0f ? moved / deltaTime : 0f;
            _phase += moved * 2.4f;
            float amp = Mathf.Min(0.75f, speed * 0.16f);
            float swingL = Mathf.Sin(_phase) * amp;   // positive = forward, radians
            float swingR = -swingL;
            float twistL = 0f, twistR = 0f;

            _bootL.sharedMaterial = Materials.Lit(BootColor);
            _bootR.sharedMaterial = Materials.Lit(BootColor);

            if (touch != null)
            {
                bool left = touch.touch.foot == Foot.Left;
                // Turn the toe out to show the inside of the foot, in for the outside.
                float twist = touch.touch.footPart == FootPart.Inside ? 0.75f : touch.touch.footPart == FootPart.Outside ? -0.55f : 0f;
                twist *= left ? -1f : 1f;
                if (time >= touch.time - 0.1f) (left ? _bootL : _bootR).sharedMaterial = Materials.Lit(BootHighlight);

                float swing = float.NaN;
                if (touch.kind == TouchKind.Strike)
                {
                    float u = (time - (touch.time - 0.35f)) / 0.6f;
                    if (u >= 0f && u <= 1f) swing = u < 0.55f ? -0.9f * (u / 0.55f) : -0.9f + 2.1f * ((u - 0.55f) / 0.45f);
                }
                else if (touch.kind == TouchKind.Receive)
                {
                    float u = time - (touch.time - 0.35f);
                    if (u >= 0f && u < 0.9f) swing = touch.touch.footPart == FootPart.Sole ? 0.6f : 0.35f;
                }
                else
                {
                    twist *= 0.6f;
                }

                if (left) { if (!float.IsNaN(swing)) swingL = swing; twistL = twist; }
                else { if (!float.IsNaN(swing)) swingR = swing; twistR = twist; }
            }

            // Unity: a negative X rotation swings a hanging leg forward; positive Y turns the toe to the right.
            _legL.localRotation = Quaternion.Euler(-swingL * Mathf.Rad2Deg, twistL * Mathf.Rad2Deg, 0f);
            _legR.localRotation = Quaternion.Euler(-swingR * Mathf.Rad2Deg, twistR * Mathf.Rad2Deg, 0f);
            _armL.localRotation = Quaternion.Euler(-swingR * 0.9f * Mathf.Rad2Deg, 0f, -7f);
            _armR.localRotation = Quaternion.Euler(-swingL * 0.9f * Mathf.Rad2Deg, 0f, 7f);
        }

        /// <summary>A point just in front of the feet, where a held ball sits.</summary>
        public Vector3 BallSpot(float radius)
        {
            float rad = _face * Mathf.Deg2Rad;
            return transform.localPosition + new Vector3(Mathf.Sin(rad) * 0.45f, radius, Mathf.Cos(rad) * 0.45f);
        }
    }
}
