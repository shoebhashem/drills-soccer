using System;
using System.Collections.Generic;

namespace DrillsSoccer.Core.Drills
{
    /// <summary>Everything needed to draw one moment of a drill, in 2D or 3D.</summary>
    public class PlayFrame
    {
        public int i;
        /// <summary>Seconds into the step, and the step's length.</summary>
        public float t, duration;
        public Dictionary<string, Vec2> pos = new Dictionary<string, Vec2>();
        public Dictionary<string, bool> moving = new Dictionary<string, bool>();
        public Vec2? ball;
        /// <summary>Height of the ball above the grass, in metres.</summary>
        public float hop;
        /// <summary>A cross bends sideways in 2D (the usual sign for a ball in the air).</summary>
        public Vec2 bow;
        /// <summary>The player touching the ball right now, or null; "strike" or "receive"; the foot ("L"/"R") and part.</summary>
        public string touchId, touchKind, touchFoot, touchPart;
        /// <summary>The badge shown over the player who touches the ball, e.g. "R · inside".</summary>
        public string touchText;
        public DrillState s0, s1;
        public DrillStepDoc step;
        /// <summary>The step's pass or shot (null when there is none), and how far the ball has got (0 to 1).</summary>
        public DrillAct ballAct;
        public float ballK;
    }

    /// <summary>Turns a drill into timings and answers "where is everything at time t".
    /// Every action has its own speed; the ball is always faster than any runner.</summary>
    public class DrillPlayback
    {
        public const float Jog = 5.5f, Sprint = 7f, DribbleSpeed = 4f, PassSpeed = 14f, CrossSpeed = 17f, ShotSpeed = 28f;
        public const float Gap = 0.15f, MinStep = 0.8f;

        public struct StepTime
        {
            public float t0, d;
            public float End => t0 + d;
        }

        public DrillEngine E { get; }
        public DrillDoc D => E.D;
        public List<StepTime> Steps { get; } = new List<StepTime>();
        public float Total { get; private set; }
        /// <summary>When the drill repeats with players swapped round: role id to the player who plays it now.</summary>
        public Dictionary<string, string> Perm;

        readonly List<DrillState> _s0 = new List<DrillState>(), _s1 = new List<DrillState>();

        public DrillPlayback(DrillDoc doc)
        {
            E = new DrillEngine(doc);
            float t = 0f;
            for (int i = 0; i < doc.steps.Count; i++)
            {
                DrillState s0 = E.StateAt(i), s1 = E.ApplyStep(doc.steps[i], s0);
                _s0.Add(s0);
                _s1.Add(s1);
                float d = MinStep;
                foreach (DrillAct a in doc.steps[i].a) d = Math.Max(d, ActDur(a, s0, s1));
                Steps.Add(new StepTime { t0 = t, d = d });
                t += d + Gap;
            }
            Total = t;
        }

        public float ActDur(DrillAct a, DrillState s0, DrillState s1)
        {
            Vec2 p;
            if (a.t == DrillAct.Run || a.t == DrillAct.Dribble)
            {
                if (!a.to.HasValue || !s0.pos.TryGetValue(a.p, out p)) return 0f;
                float v = a.t == DrillAct.Dribble ? DribbleSpeed : (a.speed == "sprint" ? Sprint : Jog);
                return Vec2.Distance(a.to.Value, p) / v;
            }
            if (s1.bad.Contains(a)) return 0f;
            Vec2? b = E.BallAt(s0), t = E.TargetPt(a, s1.pos);
            if (!b.HasValue || !t.HasValue) return 0f;
            float speed = a.t == DrillAct.Shot ? ShotSpeed : a.IsCross ? CrossSpeed : PassSpeed;
            return Math.Max(a.IsCross ? 0.8f : 0.45f, Vec2.Distance(t.Value, b.Value) / speed);
        }

        public int StepAt(float T)
        {
            for (int j = 0; j < Steps.Count; j++) if (T < Steps[j].End + Gap) return j;
            return Steps.Count - 1;
        }

        static float Ease(float k) => k < 0.5f ? 2f * k * k : 1f - (float)Math.Pow(-2f * k + 2f, 2) / 2f;
        static float EaseOut(float k) => 1f - (1f - k) * (1f - k);

        public static Vec2 Bow(Vec2 p, Vec2 q) => new Vec2(-(q.y - p.y) * 0.18f, (q.x - p.x) * 0.18f);

        public PlayFrame Frame(float T)
        {
            var f = new PlayFrame();
            if (Steps.Count == 0) return f;
            int i = StepAt(T);
            StepTime tl = Steps[i];
            float tt = Math.Max(0f, Math.Min(tl.d, T - tl.t0));
            DrillState s0 = _s0[i], s1 = _s1[i];
            DrillStepDoc st = D.steps[i];
            f.i = i;
            f.t = tt;
            f.duration = tl.d;
            f.s0 = s0;
            f.s1 = s1;
            f.step = st;

            var durs = new Dictionary<string, float>();
            foreach (DrillAct a in st.a)
                if (a.t == DrillAct.Run || a.t == DrillAct.Dribble) durs[a.p] = Math.Max(0.3f, ActDur(a, s0, s1));

            Func<string, float, Vec2> posAt = (id, time) =>
            {
                Vec2 a = s0.pos[id], b = s1.pos[id];
                float d;
                if (!durs.TryGetValue(id, out d) || (a.x == b.x && a.y == b.y)) return a;
                float e = Ease(Math.Min(1f, time / d));
                return new Vec2(a.x + (b.x - a.x) * e, a.y + (b.y - a.y) * e);
            };
            foreach (string id in s0.pos.Keys)
            {
                f.pos[id] = posAt(id, tt);
                float d;
                f.moving[id] = durs.TryGetValue(id, out d) && tt > 0f && tt < d;
            }

            DrillAct ba = null;
            foreach (DrillAct a in st.a) if (a.IsBall && !s1.bad.Contains(a)) { ba = a; break; }
            if (ba != null)
            {
                Vec2 from = E.BallAt(s0) ?? s0.pos[ba.p];
                float db = ActDur(ba, s0, s1), kb = db > 0f ? Math.Min(1f, tt / db) : 1f;
                f.ballAct = ba;
                f.ballK = kb;
                if (ba.toId != null && s1.pos.ContainsKey(ba.toId))
                {
                    Vec2 land = posAt(ba.toId, db), o = E.SideVec(s1.side);
                    if (kb < 1f)
                    {
                        float e = EaseOut(kb);
                        Vec2 to = new Vec2(land.x + o.x, land.y + o.y);
                        f.ball = new Vec2(from.x + (to.x - from.x) * e, from.y + (to.y - from.y) * e);
                    }
                    else
                    {
                        Vec2 q = f.pos[ba.toId];
                        f.ball = new Vec2(q.x + o.x, q.y + o.y);
                    }
                }
                else
                {
                    Vec2 to = ba.to ?? from;
                    float e = EaseOut(kb);
                    f.ball = new Vec2(from.x + (to.x - from.x) * e, from.y + (to.y - from.y) * e);
                }
                Vec2 t1 = E.TargetPt(ba, s1.pos) ?? from;
                float dist = Vec2.Distance(t1, from);
                if (ba.IsCross && kb < 1f)
                {
                    Vec2 n = Bow(from, t1);
                    float k2 = 2f * kb * (1f - kb);
                    f.bow = new Vec2(n.x * k2, n.y * k2);
                }
                float lift = ba.t == DrillAct.Shot ? 0.35f : ba.IsCross ? Math.Min(6f, 1f + dist * 0.15f) : 0f;
                f.hop = kb >= 1f ? 0f : (float)Math.Sin(Math.PI * kb) * lift;
                if (tt < 0.35f)
                {
                    f.touchId = ba.p;
                    f.touchKind = "strike";
                    f.touchFoot = ba.foot ?? "R";
                    f.touchPart = ba.part ?? "inside";
                    f.touchText = f.touchFoot + " · " + f.touchPart;
                }
                else if (ba.toId != null && kb >= 1f && tt < db + 0.5f && ba.recv != null)
                {
                    f.touchId = ba.toId;
                    f.touchKind = "receive";
                    f.touchFoot = ba.recv;
                    f.touchPart = "inside";
                    f.touchText = ba.recv + " · control";
                }
            }
            else
            {
                string h = s0.holder;
                Vec2 hp;
                if (h != null && f.pos.TryGetValue(h, out hp))
                {
                    Vec2 o = E.SideVec(s0.side ?? E.SideOf(h));
                    f.ball = new Vec2(hp.x + o.x, hp.y + o.y);
                }
                else f.ball = s0.ball;
            }

            // Repeating drills: after a full rotation the players carry on from where they are.
            if (Perm != null)
            {
                var pm = new Dictionary<string, Vec2>();
                var mm = new Dictionary<string, bool>();
                foreach (var kv in f.pos)
                {
                    string real;
                    if (!Perm.TryGetValue(kv.Key, out real)) real = kv.Key;
                    pm[real] = kv.Value;
                    mm[real] = f.moving[kv.Key];
                }
                f.pos = pm;
                f.moving = mm;
                string rt;
                if (f.touchId != null && Perm.TryGetValue(f.touchId, out rt)) f.touchId = rt;
            }
            return f;
        }

        /// <summary>If the drill ends with the players swapped round onto each other's starting spots,
        /// the next loop carries on with them there. Returns the new role map, or null to start fresh.</summary>
        public Dictionary<string, string> NextPerm()
        {
            DrillState s0 = E.StartState(), e = E.StateAt(D.steps.Count);
            var np = new Dictionary<string, string>();
            Dictionary<string, string> cur = Perm ?? new Dictionary<string, string>();
            foreach (DrillItem it in D.items)
            {
                if (!it.IsPlayer) continue;
                Vec2 sp = s0.pos[it.id];
                string q = null;
                foreach (DrillItem o in D.items)
                {
                    if (!o.IsPlayer || o.type != it.type) continue;
                    if (Vec2.Distance(e.pos[o.id], sp) < 0.6f)
                    {
                        q = o.id;
                        break;
                    }
                }
                if (q == null) return null;
                string mapped;
                np[it.id] = cur.TryGetValue(q, out mapped) ? mapped : q;
            }
            if (s0.holder != null && (e.holder == null || Vec2.Distance(e.pos[e.holder], s0.pos[s0.holder]) > 0.6f)) return null;
            if (new HashSet<string>(np.Values).Count != np.Count) return null;
            return np;
        }

        /// <summary>Caption for step <paramref name="i"/>, naming the players who are really there.</summary>
        public string Caption(int i)
        {
            E.NameMap = Perm;
            string s = E.Describe(D.steps[i], _s0[i]);
            E.NameMap = null;
            return s;
        }
    }
}
