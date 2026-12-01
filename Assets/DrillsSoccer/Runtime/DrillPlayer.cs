using System;
using System.Collections.Generic;
using DrillsSoccer.Core;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>Plays a drill: builds the pitch, equipment, human-like players and the ball,
    /// then moves them along the drill's timeline. All timing logic lives in <see cref="DrillTimeline"/>.
    /// World space: x = drill x, z = drill y, y = up.</summary>
    public class DrillPlayer : MonoBehaviour
    {
        /// <summary>Drawn ball radius. A little bigger than a real ball (0.11 m) so it reads on a phone.</summary>
        public const float BallRadius = 0.18f;
        const float LoopPauseSeconds = 0.9f;

        [Tooltip("Optional drill JSON to load on Start.")]
        public TextAsset drillJson;
        public bool playOnLoad = true;
        [Range(0.1f, 4f)] public float playbackSpeed = 1f;
        [Tooltip("Start again after a short pause when the drill ends.")]
        public bool loop;

        public DrillTimeline Timeline { get; private set; }
        public float CurrentTime { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool IsFinished => Timeline != null && CurrentTime >= Timeline.TotalDuration;
        public DrillFrame CurrentFrame { get; private set; }

        /// <summary>Touches happening right now, by player id (strike, receive or dribble).</summary>
        public IReadOnlyDictionary<string, TouchEvent> ActiveTouches => _active;

        /// <summary>Raised once when playback reaches the end.</summary>
        public event Action Finished;

        readonly Dictionary<string, PlayerFigure> _players = new Dictionary<string, PlayerFigure>();
        readonly Dictionary<string, TouchEvent> _active = new Dictionary<string, TouchEvent>();
        Transform _ball;
        Transform _root;
        Transform _trails;
        int _trailStep = -2;
        float _loopWait = -1f;

        public Transform BallTransform => _ball;
        public Transform GetPlayerTransform(string id) => _players.TryGetValue(id, out PlayerFigure f) ? f.transform : null;
        public PlayerFigure GetFigure(string id) => _players.TryGetValue(id, out PlayerFigure f) ? f : null;
        public Transform VisualsRoot => _root;

        void Start()
        {
            if (Timeline == null && drillJson != null) LoadJson(drillJson.text);
        }

        public void LoadJson(string json) => Load(DrillSerializer.FromJson(json));

        public void Load(Drill drill)
        {
            Timeline = new DrillTimeline(drill);
            BuildScene(drill);
            CurrentTime = 0f;
            _loopWait = -1f;
            _trailStep = -2;
            Apply(0f);
            IsPlaying = playOnLoad;
        }

        public void Play()
        {
            if (Timeline == null) return;
            if (IsFinished) CurrentTime = 0f;
            _loopWait = -1f;
            IsPlaying = true;
        }

        public void Pause()
        {
            IsPlaying = false;
            _loopWait = -1f;
        }

        public void TogglePlay()
        {
            if (IsPlaying) Pause();
            else Play();
        }

        public void Restart()
        {
            Seek(0f);
            Play();
        }

        public void Seek(float time)
        {
            if (Timeline == null) return;
            CurrentTime = Mathf.Clamp(time, 0f, Timeline.TotalDuration);
            _loopWait = -1f;
            Apply(0f);
        }

        /// <summary>Jumps to the start of a step and pauses there.</summary>
        public void SeekStep(int index)
        {
            if (Timeline == null || Timeline.StepCount == 0) return;
            index = Mathf.Clamp(index, 0, Timeline.StepCount - 1);
            Pause();
            Seek(Timeline.GetStepTiming(index).start);
        }

        void Update()
        {
            if (Timeline == null) return;
            if (_loopWait >= 0f)
            {
                _loopWait += Time.deltaTime;
                if (_loopWait >= LoopPauseSeconds) Restart();
                return;
            }
            if (!IsPlaying) return;
            Advance(Time.deltaTime * playbackSpeed);
        }

        /// <summary>Moves playback forward by <paramref name="seconds"/>. Public so tests can step deterministically.</summary>
        public void Advance(float seconds)
        {
            if (Timeline == null) return;
            CurrentTime = Mathf.Min(CurrentTime + seconds, Timeline.TotalDuration);
            Apply(seconds);
            if (IsPlaying && IsFinished)
            {
                IsPlaying = false;
                Finished?.Invoke();
                if (loop) _loopWait = 0f;
            }
        }

        void Apply(float deltaTime)
        {
            CurrentFrame = Timeline.Evaluate(CurrentTime);
            float t = CurrentTime;

            _active.Clear();
            foreach (TouchEvent e in Timeline.Touches)
            {
                if (t >= e.time - 0.35f && t < e.time + e.duration) _active[e.playerId] = e;
            }

            Vector3 ballGround = ToWorld(CurrentFrame.ball);
            foreach (KeyValuePair<string, Vec2> kv in CurrentFrame.players)
            {
                if (!_players.TryGetValue(kv.Key, out PlayerFigure f)) continue;
                bool holdsBall = CurrentFrame.ballOwnerId == kv.Key;
                _active.TryGetValue(kv.Key, out TouchEvent touch);
                f.Pose(ToWorld(kv.Value), holdsBall ? (Vector3?)null : ballGround, touch, t, deltaTime);
            }

            if (_ball != null)
            {
                Vector3 before = _ball.localPosition;
                Vector3 ballPos = ToWorld(CurrentFrame.ball, BallRadius);
                // Keep a held ball just in front of the player's feet instead of inside the body.
                if (CurrentFrame.ballOwnerId != null && _players.TryGetValue(CurrentFrame.ballOwnerId, out PlayerFigure owner))
                    ballPos = owner.BallSpot(BallRadius);
                else if (CurrentFrame.ballAction != null && CurrentFrame.ballAction.type == ActionType.Shot)
                    ballPos.y += ShotHeight();
                _ball.localPosition = ballPos;
                float rolled = Vector3.Distance(before, ballPos);
                if (rolled < 2f) _ball.Rotate(Vector3.right, rolled / BallRadius * Mathf.Rad2Deg, Space.Self);
            }

            int step = CurrentFrame.stepIndex;
            if (step != _trailStep) BuildTrails(step);
        }

        float ShotHeight()
        {
            int i = CurrentFrame.stepIndex;
            if (i < 0) return 0f;
            DrillTimeline.StepTiming st = Timeline.GetStepTiming(i);
            DrillAction a = Timeline.GetBallAction(i);
            if (a == null) return 0f;
            float u = Mathf.InverseLerp(st.start + a.delaySeconds, st.End, CurrentTime);
            return Mathf.Sin(Mathf.PI * u) * 1.1f;
        }

        public static Vector3 ToWorld(Vec2 p, float height = 0f) => new Vector3(p.x, height, p.y);

        // ---------- Scene ----------

        void BuildScene(Drill drill)
        {
            if (_root != null) Destroy(_root.gameObject);
            _players.Clear();
            _active.Clear();

            _root = new GameObject("DrillVisuals").transform;
            _root.SetParent(transform, false);

            PitchDef pitch = drill.setup.pitch;
            const float margin = 4f;
            Transform surround = Shape(PrimitiveType.Plane, "Surround", _root, Materials.Lit(Materials.Hex("#2F7E46")));
            surround.localScale = new Vector3(40f, 1f, 40f);
            surround.localPosition = new Vector3(0f, -0.02f, 0f);

            Transform grass = Shape(PrimitiveType.Plane, "Pitch", _root, Materials.LitTextured(PitchTexture(pitch, margin)));
            grass.localScale = new Vector3((pitch.width + margin * 2f) / 10f, 1f, (pitch.length + margin * 2f) / 10f);

            if (drill.setup.objects != null)
            {
                foreach (FieldObjectDef o in drill.setup.objects) BuildObject(o);
            }

            foreach (PlayerDef p in drill.setup.players)
            {
                PlayerFigure f = PlayerFigure.Create(_root, p);
                _players[p.id] = f;
            }

            _ball = Shape(PrimitiveType.Sphere, "Ball", _root, Materials.Lit(Color.white));
            _ball.localScale = Vector3.one * BallRadius * 2f;

            _trails = new GameObject("Trails").transform;
            _trails.SetParent(_root, false);
        }

        static Texture2D PitchTexture(PitchDef pitch, float margin)
        {
            const int px = 16; // pixels per metre
            float w = pitch.width + margin * 2f, l = pitch.length + margin * 2f;
            int tw = Mathf.Clamp(Mathf.RoundToInt(w * px), 16, 2048);
            int th = Mathf.Clamp(Mathf.RoundToInt(l * px), 16, 2048);
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, name = "Pitch" };
            Color a = Materials.Hex("#3E9B57"), b = Materials.Hex("#3A9452"), line = Color.white;
            const float lineHalf = 0.07f;
            var pixels = new Color[tw * th];
            for (int y = 0; y < th; y++)
            {
                float my = (y + 0.5f) / th * l - margin; // metres from the pitch's bottom edge
                bool stripe = Mathf.FloorToInt((y + 0.5f) / th * l / 2.5f) % 2 == 0;
                for (int x = 0; x < tw; x++)
                {
                    float mx = (x + 0.5f) / tw * w - margin;
                    bool inside = mx >= -lineHalf && mx <= pitch.width + lineHalf && my >= -lineHalf && my <= pitch.length + lineHalf;
                    bool onLine = inside && (Mathf.Abs(mx) <= lineHalf || Mathf.Abs(mx - pitch.width) <= lineHalf ||
                                             Mathf.Abs(my) <= lineHalf || Mathf.Abs(my - pitch.length) <= lineHalf);
                    pixels[y * tw + x] = onLine ? line : (stripe ? a : b);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        void BuildObject(FieldObjectDef o)
        {
            switch (o.type)
            {
                case FieldObjectType.Goal:
                    BuildGoal(o, 7.32f, 2.44f);
                    break;
                case FieldObjectType.MiniGoal:
                    BuildGoal(o, 2f, 1f);
                    break;
                case FieldObjectType.Pole:
                {
                    Transform t = Shape(PrimitiveType.Cylinder, "Pole", _root, Materials.Lit(Materials.Hex("#FACC15")));
                    t.localScale = new Vector3(0.06f, 0.8f, 0.06f);
                    t.localPosition = ToWorld(o.position, 0.8f);
                    break;
                }
                case FieldObjectType.Mannequin:
                {
                    Material dark = Materials.Lit(Materials.Hex("#374151"));
                    Transform body = Shape(PrimitiveType.Cylinder, "Mannequin", _root, dark);
                    body.localScale = new Vector3(0.45f, 0.75f, 0.3f);
                    body.localPosition = ToWorld(o.position, 0.75f);
                    Transform head = Shape(PrimitiveType.Sphere, "Mannequin head", _root, dark);
                    head.localScale = Vector3.one * 0.3f;
                    head.localPosition = ToWorld(o.position, 1.68f);
                    break;
                }
                default:
                {
                    Material orange = Materials.Lit(Materials.Hex("#F97316"));
                    Transform b = Shape(PrimitiveType.Cylinder, "Cone base", _root, orange);
                    b.localScale = new Vector3(0.38f, 0.03f, 0.38f);
                    b.localPosition = ToWorld(o.position, 0.03f);
                    Transform t = Shape(PrimitiveType.Cylinder, "Cone", _root, orange);
                    t.localScale = new Vector3(0.18f, 0.16f, 0.18f);
                    t.localPosition = ToWorld(o.position, 0.2f);
                    break;
                }
            }
        }

        void BuildGoal(FieldObjectDef o, float width, float height)
        {
            var goal = new GameObject("Goal").transform;
            goal.SetParent(_root, false);
            goal.localPosition = ToWorld(o.position);
            goal.localRotation = Quaternion.Euler(0f, o.rotation, 0f);
            const float bar = 0.12f;
            Material white = Materials.Lit(Color.white);
            Bar(goal, white, new Vector3(-width / 2f, height / 2f, 0f), new Vector3(bar, height, bar));
            Bar(goal, white, new Vector3(width / 2f, height / 2f, 0f), new Vector3(bar, height, bar));
            Bar(goal, white, new Vector3(0f, height, 0f), new Vector3(width + bar, bar, bar));
            // Net: see-through panels behind the goal line. Rotation 0 faces +z (0 faces +y in drill space), so the net is at -z.
            float depth = Mathf.Min(1.5f, height * 0.6f);
            Material net = Materials.Transparent(new Color(1f, 1f, 1f, 0.22f));
            Panel(goal, net, new Vector3(0f, height / 2f, -depth), new Vector3(width, height, 1f), Quaternion.identity);
            Panel(goal, net, new Vector3(0f, height, -depth / 2f), new Vector3(width, depth, 1f), Quaternion.Euler(90f, 0f, 0f));
            Panel(goal, net, new Vector3(-width / 2f, height / 2f, -depth / 2f), new Vector3(depth, height, 1f), Quaternion.Euler(0f, 90f, 0f));
            Panel(goal, net, new Vector3(width / 2f, height / 2f, -depth / 2f), new Vector3(depth, height, 1f), Quaternion.Euler(0f, 90f, 0f));
        }

        static void Bar(Transform parent, Material m, Vector3 pos, Vector3 scale)
        {
            Transform t = Shape(PrimitiveType.Cube, "Post", parent, m);
            t.localPosition = pos;
            t.localScale = scale;
        }

        static void Panel(Transform parent, Material m, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            Transform t = Shape(PrimitiveType.Quad, "Net", parent, m);
            t.localPosition = pos;
            t.localRotation = rot;
            t.localScale = scale;
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- Movement lines ----------

        void BuildTrails(int step)
        {
            _trailStep = step;
            if (_trails == null) return;
            for (int i = _trails.childCount - 1; i >= 0; i--) Destroy(_trails.GetChild(i).gameObject);
            if (step < 0) return;
            if (step > 0) DrawStepTrails(step - 1, 0.25f);
            DrawStepTrails(step, 0.85f);
        }

        void DrawStepTrails(int step, float opacity)
        {
            DrillTimeline.StepTiming timing = Timeline.GetStepTiming(step);
            DrillFrame start = Timeline.Evaluate(timing.start);
            DrillFrame end = Timeline.Evaluate(Mathf.Max(timing.start, timing.End - 0.0001f));
            Material m = Materials.Transparent(new Color(1f, 1f, 1f, opacity));

            foreach (DrillAction a in Timeline.Drill.steps[step].actions)
            {
                if (!start.players.TryGetValue(a.playerId, out Vec2 from)) continue;
                switch (a.type)
                {
                    case ActionType.Run:
                        Dashes(from, a.target, 0.6f, 1.1f, 0.12f, m);
                        break;
                    case ActionType.Dribble:
                        Dashes(from, a.target, 0.22f, 0.55f, 0.16f, m);
                        break;
                    case ActionType.Pass:
                        if (end.players.TryGetValue(a.toPlayerId, out Vec2 to)) Arrow(from, to, m);
                        break;
                    case ActionType.Shot:
                        Arrow(from, a.target, m);
                        break;
                }
            }
        }

        void Dashes(Vec2 a, Vec2 b, float dash, float every, float width, Material m)
        {
            float len = Vec2.Distance(a, b);
            if (len < 0.3f) return;
            for (float s = 0f; s < len; s += every) Segment(ToWorld(a), ToWorld(b), s, Mathf.Min(len, s + dash), width, m);
        }

        void Arrow(Vec2 a, Vec2 b, Material m)
        {
            float len = Vec2.Distance(a, b);
            if (len < 0.3f) return;
            Vector3 wa = ToWorld(a), wb = ToWorld(b);
            Segment(wa, wb, 0f, Mathf.Max(0.1f, len - 0.1f), 0.12f, m);
            // Arrow head: two short segments angled back from the end point.
            Vector3 dir = (wb - wa).normalized;
            foreach (float angle in new[] { 150f, -150f })
            {
                Vector3 back = Quaternion.Euler(0f, angle, 0f) * dir;
                Segment(wb, wb + back, 0f, 0.7f, 0.12f, m);
            }
        }

        void Segment(Vector3 wa, Vector3 wb, float from, float to, float width, Material m)
        {
            Vector3 dir = wb - wa;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.000001f) return;
            dir.Normalize();
            Vector3 mid = wa + dir * ((from + to) / 2f);
            mid.y = 0.03f;
            Transform t = Shape(PrimitiveType.Quad, "Line", _trails, m);
            t.localPosition = mid;
            // A quad lies in its x/y plane; tilted flat (x 90) its height runs along the direction of travel.
            t.localRotation = Quaternion.Euler(90f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            t.localScale = new Vector3(width, to - from, 1f);
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Transform Shape(PrimitiveType type, string name, Transform parent, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c); // visuals only, no physics
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
