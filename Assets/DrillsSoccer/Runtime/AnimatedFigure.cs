using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DrillsSoccer.Runtime
{
    /// <summary>A player using the Mixamo Ch38 body (Resources/Players/Ch38) driven by the Mixamo moves
    /// (Idle, Jog, Pass, Kick, Receive) through Unity's humanoid retargeting. The kit (shirt, shorts and
    /// socks) is tinted in the team colours. It idles when standing, jogs when moving (the app moves it;
    /// the moves play in place), and plays the pass, kick and control moves on its touches of the ball.
    /// Left-footed touches use the mirrored copies of the moves.</summary>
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

        // The clip slots: idle, jog, then each move and its mirrored (left-footed) copy.
        static readonly string[] Slots = { Idle, Jog, Pass, Pass + "L", Kick, Kick + "L", Receive, Receive + "L" };

        static GameObject _body;
        static Texture2D _skin;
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

        /// <summary>True when the body and its moves are in the build.</summary>
        public static bool Available
        {
            get
            {
                Load();
                return _body != null && Clips.ContainsKey(Idle) && Clips.ContainsKey(Jog);
            }
        }

        static string FileOf(string slot)
        {
            string n = slot.EndsWith("L") ? slot.Substring(0, slot.Length - 1) : slot;
            return char.ToUpperInvariant(n[0]) + n.Substring(1);
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _body = Resources.Load<GameObject>("Players/Ch38");
            _skin = Resources.Load<Texture2D>("Players/Ch38Skin");
            if (_body == null) Debug.LogWarning("Player body missing: Players/Ch38");
            foreach (string slot in Slots)
            {
                string file = FileOf(slot), want = slot.EndsWith("L") ? file + "L" : file;
                foreach (AnimationClip c in Resources.LoadAll<AnimationClip>("Players/" + file))
                {
                    if (c != null && c.name == want)
                    {
                        Clips[slot] = c;
                        break;
                    }
                }
                if (!Clips.ContainsKey(slot)) Debug.LogWarning("Player move missing: " + want);
            }
        }

        Transform _root;
        Animator _animator;
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        readonly List<AnimationClipPlayable> _playables = new List<AnimationClipPlayable>();
        readonly List<float> _lengths = new List<float>();
        readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();

        float _face, _speed, _idleT, _jogT, _actT;
        string _act;
        bool _left;
        Vector3 _lastPos;
        bool _hasLast;

        public float Facing => _face;
        public string CurrentMove => _act;
        public bool LeftFooted => _act != null && _left;

        /// <summary>A bone by its Mixamo name without the prefix, e.g. "RightLeg", or null.</summary>
        public Transform Bone(string name)
        {
            Transform t;
            return _bones.TryGetValue(name, out t) ? t : null;
        }

        /// <summary>A new figure in these kit colours, or null when the body is not in the build.</summary>
        public static AnimatedFigure Create(Transform parent, string id, Color shirt, Color shorts, Color socks)
        {
            if (!Available) return null;
            var go = new GameObject("Player " + id);
            go.transform.SetParent(parent, false);
            AnimatedFigure f = go.AddComponent<AnimatedFigure>();
            if (!f.Build(shirt, shorts, socks))
            {
                Destroy(go);
                return null;
            }
            return f;
        }

        bool Build(Color shirt, Color shorts, Color socks)
        {
            _root = new GameObject("Body").transform;
            _root.SetParent(transform, false);
            GameObject model = Instantiate(_body, _root, false);
            model.name = "Ch38";
            _animator = model.GetComponent<Animator>();
            if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman)
            {
                Debug.LogWarning("Player body has no humanoid avatar");
                return false;
            }
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.runtimeAnimatorController = null;

            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                int c = n.LastIndexOf(':');
                if (c >= 0) n = n.Substring(c + 1);
                if (!_bones.ContainsKey(n)) _bones[n] = t;
            }

            Dress(model, shirt, shorts, socks);

            _graph = PlayableGraph.Create("Player");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Pose", _animator);
            _mixer = AnimationMixerPlayable.Create(_graph, Slots.Length);
            output.SetSourcePlayable(_mixer);
            for (int i = 0; i < Slots.Length; i++)
            {
                AnimationClip clip;
                if (!Clips.TryGetValue(Slots[i], out clip)) clip = Clips[Idle];
                AnimationClipPlayable p = AnimationClipPlayable.Create(_graph, clip);
                p.SetApplyFootIK(true);
                _graph.Connect(p, 0, _mixer, i);
                _playables.Add(p);
                _lengths.Add(Mathf.Max(0.01f, clip.length));
            }

            // Stand in the idle pose to measure the body.
            Evaluate(1f, 0f, 0f);
            Transform top = Bone("HeadTop_End");
            if (top == null) top = Bone("Head");
            float h = top != null ? _root.InverseTransformPoint(top.position).y : 0f;
            if (h <= 0.001f) h = 1.75f;
            _root.localScale = Vector3.one * (Height / h);
            return true;
        }

        void Dress(GameObject model, Color shirt, Color shorts, Color socks)
        {
            Color white = Color.white;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                Color tint = white;
                bool show = true;
                if (n.Contains("Shirt")) tint = shirt;
                else if (n.Contains("Shorts")) tint = shorts;
                else if (n.Contains("Socks")) tint = socks;
                else if (n.Contains("Hair") || n.Contains("Eyelash")) show = false; // see-through cards: the scalp is painted
                Material m = Materials.LitTextured(_skin, tint);
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                r.enabled = show;
                var sk = r as SkinnedMeshRenderer;
                if (sk != null) sk.updateWhenOffscreen = true;
            }
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        void Evaluate(float idleW, float jogW, float actW)
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                string s = Slots[i];
                float w = 0f, t = 0f;
                if (s == Idle)
                {
                    w = idleW;
                    t = _idleT % _lengths[i];
                }
                else if (s == Jog)
                {
                    w = jogW;
                    t = _jogT % _lengths[i];
                }
                else if (_act != null && s == (_left ? _act + "L" : _act))
                {
                    w = actW;
                    t = Mathf.Min(_actT, _lengths[i]);
                }
                _mixer.SetInputWeight(i, w);
                _playables[i].SetTime(t);
            }
            _graph.Evaluate(0f);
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
            Evaluate((1f - run) * (1f - actW), run * (1f - actW), actW);
        }
    }
}
