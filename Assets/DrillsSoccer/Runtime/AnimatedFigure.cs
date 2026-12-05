using System.Collections.Generic;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>A player on the Mixamo X Bot skeleton (Resources/Players), with a slim body built on its
    /// bones in shirt, shorts, socks and boots. It idles when standing, jogs when moving (the app moves
    /// it; the jog is in place), and plays the pass, kick and control moves on its touches of the ball.
    /// Kicks are right-footed in the files, so a left-footed touch mirrors the figure.</summary>
    public class AnimatedFigure : MonoBehaviour
    {
        /// <summary>Height of the top of the head, in the figure's own units (metres before scaling).</summary>
        public const float Height = 1.9f;
        /// <summary>How long before the ball leaves a pass or kick starts (the wind-up).</summary>
        public const float Lead = 0.35f;

        public const string Idle = "idle", Jog = "jog", Pass = "pass", Kick = "kick", Receive = "receive";

        /// <summary>A part of a clip used as a move: where it starts, the moment of the touch, where it ends.</summary>
        struct Move
        {
            public float start, contact, end;
            public Move(float s, float c, float e) { start = s; contact = c; end = e; }
        }

        static readonly Dictionary<string, Move> Moves = new Dictionary<string, Move>
        {
            { Pass, new Move(0.2f, 0.55f, 1.3f) },
            // The penalty kick has a run-up; start just before the plant foot lands.
            { Kick, new Move(0.45f, 0.8f, 1.5f) },
            { Receive, new Move(0f, 0.25f, 0.75f) },
        };

        static readonly string[] ClipNames = { Idle, Jog, Pass, Kick, Receive };
        static readonly Color BootColor = Materials.Hex("#111418");
        static readonly Color BootHighlight = Materials.Hex("#FACC15");
        static readonly Color Skin = Materials.Hex("#C99A72");

        static GameObject _rig;
        static readonly Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();
        static bool _loaded;

        /// <summary>What a figure is doing with the ball right now.</summary>
        public class Cue
        {
            /// <summary><see cref="Pass"/>, <see cref="Kick"/> or <see cref="Receive"/>.</summary>
            public string move;
            /// <summary>Seconds since the touch (negative before it), or null to just start the move.</summary>
            public float? sinceTouch;
            public bool left;
            /// <summary>Where to face, in world space (flat), or null.</summary>
            public Vector3? facing;
        }

        /// <summary>True when the skeleton and its clips are in the build.</summary>
        public static bool Available
        {
            get
            {
                Load();
                return _rig != null && Clips.ContainsKey(Idle) && Clips.ContainsKey(Jog);
            }
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _rig = Resources.Load<GameObject>("Players/Idle");
            foreach (string n in ClipNames)
            {
                string path = "Players/" + char.ToUpperInvariant(n[0]) + n.Substring(1);
                AnimationClip clip = null;
                foreach (AnimationClip c in Resources.LoadAll<AnimationClip>(path))
                {
                    if (c != null && !c.name.StartsWith("__preview__"))
                    {
                        clip = c;
                        break;
                    }
                }
                if (clip == null)
                {
                    GameObject g = Resources.Load<GameObject>(path);
                    Animation a = g != null ? g.GetComponent<Animation>() : null;
                    if (a != null) clip = a.clip;
                }
                if (clip != null) Clips[n] = clip;
                else Debug.LogWarning("Player animation missing: " + path);
            }
        }

        Transform _mirror, _hips;
        Animation _anim;
        Vector3 _hipsRest;
        float _k = 1f;
        readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        readonly List<Renderer> _bootL = new List<Renderer>(), _bootR = new List<Renderer>();

        float _face, _speed, _idleT, _jogT, _actT;
        string _act;
        bool _left;
        Vector3 _lastPos;
        bool _hasLast;

        public float Facing => _face;
        public string CurrentMove => _act;
        public bool Mirrored => _mirror != null && _mirror.localScale.x < 0f;

        /// <summary>A bone by its Mixamo name without the prefix, e.g. "RightLeg", or null.</summary>
        public Transform Bone(string name)
        {
            Transform t;
            return _bones.TryGetValue(name, out t) ? t : null;
        }

        /// <summary>A new figure in these kit colours, or null when the skeleton is not in the build.</summary>
        public static AnimatedFigure Create(Transform parent, string id, Color shirt, Color shorts, Color socks)
        {
            if (!Available) return null;
            var go = new GameObject("Player " + id);
            go.transform.SetParent(parent, false);
            AnimatedFigure f = go.AddComponent<AnimatedFigure>();
            f.Build(shirt, shorts, socks);
            return f;
        }

        void Build(Color shirt, Color shorts, Color socks)
        {
            _mirror = new GameObject("Body").transform;
            _mirror.SetParent(transform, false);
            GameObject model = Instantiate(_rig, _mirror, false);
            model.name = "Rig";
            _anim = model.GetComponent<Animation>();
            if (_anim == null) _anim = model.AddComponent<Animation>();
            _anim.playAutomatically = false;
            _anim.cullingType = AnimationCullingType.AlwaysAnimate;
            _anim.Stop();
            foreach (var kv in Clips)
            {
                if (_anim.GetClip(kv.Key) == null) _anim.AddClip(kv.Value, kv.Key);
                AnimationState s = _anim[kv.Key];
                s.wrapMode = kv.Key == Idle || kv.Key == Jog ? WrapMode.Loop : WrapMode.ClampForever;
                s.enabled = false;
            }
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                int c = n.LastIndexOf(':');
                if (c >= 0) n = n.Substring(c + 1);
                if (!_bones.ContainsKey(n)) _bones[n] = t;
            }
            _hips = Bone("Hips");

            // Stand in the idle pose to measure the skeleton.
            Sample(1f, 0f, 0f);
            if (_hips != null) _hipsRest = _hips.localPosition;
            Transform top = Bone("HeadTop_End");
            if (top == null) top = Bone("Head");
            float h = top != null ? _mirror.InverseTransformPoint(top.position).y : 0f;
            if (h <= 0.001f) h = 1.8f;
            _k = Height / h;
            _mirror.localScale = Vector3.one * _k;

            BuildBody(shirt, shorts, socks, h / 1.8f);
            Sample(1f, 0f, 0f);
        }

        // ---------- Body ----------

        void BuildBody(Color shirt, Color shorts, Color socks, float u)
        {
            // Sizes are in metres for a 1.8 m player; u turns them into the skeleton's units.
            Transform hips = Bone("Hips"), spine = Bone("Spine"), spine2 = Bone("Spine2"), neck = Bone("Neck"),
                head = Bone("Head"), headTop = Bone("HeadTop_End");
            if (hips != null)
            {
                Blob(hips, new Vector3(0f, 0.02f, 0f) * u, new Vector3(0.33f, 0.2f, 0.22f) * u, shorts);
            }
            if (spine != null && spine2 != null) Segment(spine, spine2, 0f, 1.1f, 0.3f * u, 0.2f * u, shirt);
            if (spine2 != null && neck != null) Segment(spine2, neck, -0.1f, 0.95f, 0.38f * u, 0.22f * u, shirt);
            if (neck != null && head != null) Segment(neck, head, 0f, 1f, 0.1f * u, 0.1f * u, Skin);
            if (head != null && headTop != null)
            {
                Vector3 mid = head.InverseTransformPoint(headTop.position) * 0.5f;
                Blob(head, mid + new Vector3(0f, 0f, 0.01f) * u, new Vector3(0.19f, 0.24f, 0.22f) * u, Skin);
            }

            foreach (string side in new[] { "Left", "Right" })
            {
                bool left = side == "Left";
                Transform sh = Bone(side + "Shoulder"), arm = Bone(side + "Arm"), fore = Bone(side + "ForeArm"),
                    hand = Bone(side + "Hand"), finger = Bone(side + "HandMiddle1");
                if (sh != null && arm != null) Segment(sh, arm, 0.2f, 1.1f, 0.12f * u, 0.12f * u, shirt);
                if (arm != null && fore != null)
                {
                    Segment(arm, fore, 0f, 0.55f, 0.12f * u, 0.12f * u, shirt);
                    Segment(arm, fore, 0.5f, 1f, 0.085f * u, 0.085f * u, Skin);
                }
                if (fore != null && hand != null) Segment(fore, hand, 0f, 1f, 0.075f * u, 0.075f * u, Skin);
                if (hand != null)
                {
                    if (finger != null) Segment(hand, finger, 0f, 1.4f, 0.09f * u, 0.05f * u, Skin);
                    else Blob(hand, Vector3.zero, Vector3.one * 0.09f * u, Skin);
                }

                Transform up = Bone(side + "UpLeg"), leg = Bone(side + "Leg"), foot = Bone(side + "Foot"),
                    toe = Bone(side + "ToeBase"), toeEnd = Bone(side + "Toe_End");
                if (up != null && leg != null)
                {
                    Segment(up, leg, -0.05f, 0.55f, 0.18f * u, 0.18f * u, shorts);
                    Segment(up, leg, 0.5f, 1f, 0.13f * u, 0.13f * u, Skin);
                }
                if (leg != null && foot != null)
                {
                    Segment(leg, foot, 0f, 0.2f, 0.11f * u, 0.11f * u, Skin);
                    Segment(leg, foot, 0.15f, 1f, 0.11f * u, 0.11f * u, socks);
                }
                List<Renderer> boots = left ? _bootL : _bootR;
                if (foot != null && toe != null) boots.Add(Segment(foot, toe, -0.1f, 1.05f, 0.11f * u, 0.1f * u, BootColor));
                if (toe != null && toeEnd != null) boots.Add(Segment(toe, toeEnd, 0f, 1f, 0.1f * u, 0.08f * u, BootColor));
            }
        }

        /// <summary>A capsule along the bone from <paramref name="a"/> to <paramref name="b"/>, between fractions
        /// <paramref name="from"/> and <paramref name="to"/> of its length, <paramref name="w"/> wide and <paramref name="d"/> deep.</summary>
        static Renderer Segment(Transform a, Transform b, float from, float to, float w, float d, Color color)
        {
            Vector3 v = a.InverseTransformPoint(b.position);
            float len = v.magnitude * (to - from);
            if (len < 1e-5f) return null;
            Renderer r = Part(PrimitiveType.Capsule, a, color);
            Transform t = r.transform;
            t.localPosition = v * ((from + to) * 0.5f);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, v);
            t.localScale = new Vector3(w, Mathf.Max(len, Mathf.Max(w, d)) * 0.5f, d);
            return r;
        }

        static Renderer Blob(Transform parent, Vector3 pos, Vector3 size, Color color)
        {
            Renderer r = Part(PrimitiveType.Sphere, parent, color);
            r.transform.localPosition = pos;
            r.transform.localScale = size;
            return r;
        }

        static Renderer Part(PrimitiveType type, Transform parent, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.name = type.ToString();
            go.transform.SetParent(parent, false);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = Materials.Lit(color);
            return r;
        }

        // ---------- Animation ----------

        void Sample(float idleW, float jogW, float actW)
        {
            Set(Idle, idleW, _idleT);
            Set(Jog, jogW, _jogT);
            foreach (string m in new[] { Pass, Kick, Receive })
                Set(m, m == _act ? actW : 0f, _actT);
            _anim.Sample();
            if (_hips != null)
            {
                // The moves are played in place: the app moves the player.
                Vector3 p = _hips.localPosition;
                _hips.localPosition = new Vector3(_hipsRest.x, p.y, _hipsRest.z);
            }
        }

        void Set(string name, float w, float time)
        {
            AnimationState s = _anim[name];
            if (s == null) return;
            if (w <= 0.0001f)
            {
                s.enabled = false;
                return;
            }
            s.enabled = true;
            s.weight = w;
            s.time = time;
        }

        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        /// <summary>Places and animates the figure for this frame.</summary>
        /// <param name="position">Ground position, in the parent's space.</param>
        /// <param name="lookAt">A point to face when standing still (usually the ball), or null.</param>
        /// <param name="cue">The move with the ball right now, or null.</param>
        /// <param name="dt">Seconds since the last frame; 0 when paused.</param>
        public void Pose(Vector3 position, Vector3? lookAt, Cue cue, float dt)
        {
            Vector3 delta = _hasLast ? position - _lastPos : Vector3.zero;
            delta.y = 0f;
            float moved = delta.magnitude;
            bool teleport = moved > 1.5f * transform.localScale.x;
            if (teleport)
            {
                moved = 0f;
                _act = null;
            }
            _lastPos = position;
            _hasLast = true;
            transform.localPosition = position;

            // How fast, in the figure's own metres per second.
            float scale = Mathf.Max(0.01f, transform.localScale.x);
            if (dt > 0f) _speed = Mathf.Lerp(_speed, moved / dt / scale, Clamp01(dt * 10f));
            else if (teleport) _speed = 0f;

            // The move with the ball.
            Move mv;
            if (cue != null && Moves.TryGetValue(cue.move, out mv))
            {
                if (cue.sinceTouch.HasValue)
                {
                    _act = cue.move;
                    _actT = Mathf.Max(mv.start, mv.contact + cue.sinceTouch.Value);
                }
                else if (_act != cue.move)
                {
                    _act = cue.move;
                    _actT = mv.start;
                }
                _left = cue.left;
            }
            else if (_act != null)
            {
                _actT += dt;
                if (Moves.TryGetValue(_act, out mv) && _actT >= mv.end) _act = null;
            }

            float actW = 0f;
            if (_act != null && Moves.TryGetValue(_act, out mv))
                actW = Clamp01(Mathf.Min((_actT - mv.start) / 0.12f + 0.15f, (mv.end - _actT) / 0.25f));

            // Facing.
            Vector3? dir = null;
            if (cue != null && cue.facing.HasValue) dir = cue.facing.Value - position;
            else if (moved > 0.002f) dir = delta;
            else if (lookAt.HasValue) dir = lookAt.Value - position;
            if (dir.HasValue && new Vector2(dir.Value.x, dir.Value.z).sqrMagnitude > 0.0001f)
            {
                float target = Mathf.Atan2(dir.Value.x, dir.Value.z) * Mathf.Rad2Deg;
                _face = teleport || dt <= 0f ? target : Mathf.LerpAngle(_face, target, Clamp01(dt * 9f));
            }
            transform.localRotation = Quaternion.Euler(0f, _face, 0f);

            // Standing or jogging, blended by speed. The jog is played faster or slower to match.
            float run = Clamp01((_speed - 0.3f) / 1.2f);
            _idleT += dt;
            _jogT += dt * Mathf.Clamp(_speed / 2.6f, 0.7f, 2.2f);
            Sample((1f - run) * (1f - actW), run * (1f - actW), actW);

            bool mirror = _act != null && _left;
            _mirror.localScale = new Vector3(mirror ? -_k : _k, _k, _k);

            // The boot that touches the ball lights up. The moves are right-footed, so a mirrored
            // figure touches with what shows as its left boot.
            bool lit = _act != null && Moves.TryGetValue(_act, out mv) && _actT >= mv.contact - 0.12f && _actT <= mv.contact + 0.35f;
            Material off = Materials.Lit(BootColor), on = Materials.Lit(BootHighlight);
            foreach (Renderer r in _bootR) if (r != null) r.sharedMaterial = lit ? on : off;
            foreach (Renderer r in _bootL) if (r != null) r.sharedMaterial = off;
        }
    }
}
