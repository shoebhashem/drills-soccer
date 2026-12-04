using System;
using System.Collections.Generic;
using System.Linq;

namespace DrillsSoccer.Core.Drills
{
    /// <summary>Where everything is at the start of a step.</summary>
    public class DrillState
    {
        public Dictionary<string, Vec2> pos = new Dictionary<string, Vec2>();
        /// <summary>The player who has the ball, or null.</summary>
        public string holder;
        /// <summary>The ball on the grass when nobody has it.</summary>
        public Vec2? ball;
        /// <summary>Actions of the last step that could not happen (for example a pass by a player without the ball).</summary>
        public List<DrillAct> bad = new List<DrillAct>();
        /// <summary>The side of the holder the ball is on.</summary>
        public string side;
    }

    /// <summary>A goal the ball can be played into: the big goal at the far end, or a mini goal.</summary>
    public struct DrillGoal
    {
        public Vec2 at;
        /// <summary>The mini goal's item id, or null for the big goal.</summary>
        public string id;
        public bool IsMini => id != null;
    }

    /// <summary>A blinking arrow the editor offers: the most likely next pass or a shot.</summary>
    public class DrillSuggestion
    {
        public DrillAct act;
        public string label;
    }

    /// <summary>Where a dropped ball should go.</summary>
    public struct DrillAim
    {
        public DrillItem mate;
        public Vec2? goal;
        public bool IsNone => mate == null && !goal.HasValue;
    }

    /// <summary>Lining up: the point after snapping, and the items it lined up with (for the guide lines).</summary>
    public struct DrillAlign
    {
        public Vec2 pt;
        public DrillItem column, row;
    }

    /// <summary>The rules of a drill: who has the ball after each step, where the ball sits, where a pass goes,
    /// what to suggest, how things snap, and the words that describe a step. Pure logic, fully tested.</summary>
    public class DrillEngine
    {
        public static readonly string[] Sides = { "up", "right", "down", "left" };

        public DrillDoc D { get; }

        public DrillEngine(DrillDoc doc)
        {
            D = doc;
        }

        public float R => D.area.R;
        public float PickRadius => R * 2.2f;

        // ---------- Ball sides ----------

        public static bool IsSide(string s) => s == "up" || s == "right" || s == "down" || s == "left";

        public static Vec2 SideDir(string sd)
        {
            switch (sd)
            {
                case "right": return new Vec2(1f, 0f);
                case "down": return new Vec2(0f, -1f);
                case "left": return new Vec2(-1f, 0f);
                default: return new Vec2(0f, 1f);
            }
        }

        /// <summary>"above", "on the right of"...</summary>
        public static string SideName(string sd)
        {
            switch (sd)
            {
                case "right": return "on the right of";
                case "down": return "below";
                case "left": return "on the left of";
                default: return "above";
            }
        }

        public static string SideFrom(float dx, float dy) =>
            Math.Abs(dx) > Math.Abs(dy) ? (dx > 0f ? "right" : "left") : (dy > 0f ? "up" : "down");

        /// <summary>The side a player keeps the ball on when they get it.</summary>
        public string SideOf(string id)
        {
            DrillItem it = D.Item(id);
            return it != null && IsSide(it.side) ? it.side : "up";
        }

        public Vec2 SideVec(string sd)
        {
            Vec2 v = SideDir(sd);
            float k = R * 1.7f;
            return new Vec2(v.x * k, v.y * k);
        }

        /// <summary>The side of player position <paramref name="p"/> that <paramref name="pt"/> is on, or null right on top of them.</summary>
        public string DropSide(Vec2 pt, Vec2 p) => Vec2.Distance(pt, p) < R * 0.6f ? null : SideFrom(pt.x - p.x, pt.y - p.y);

        /// <summary>Sets a player's ball side from where the ball was dropped. False when dropped right on them.</summary>
        public bool SetSide(DrillItem it, Vec2 pt, Vec2 p)
        {
            if (Vec2.Distance(pt, p) < R * 0.5f) return false;
            it.side = SideFrom(pt.x - p.x, pt.y - p.y);
            return true;
        }

        // ---------- States ----------

        public DrillState StartState()
        {
            var s = new DrillState();
            foreach (DrillItem it in D.items) s.pos[it.id] = new Vec2(it.x, it.y);
            if (D.ball != null)
            {
                if (D.ball.holder != null && s.pos.ContainsKey(D.ball.holder)) s.holder = D.ball.holder;
                else if (D.ball.x.HasValue && D.ball.y.HasValue) s.ball = new Vec2(D.ball.x.Value, D.ball.y.Value);
            }
            s.side = s.holder != null ? SideOf(s.holder) : null;
            return s;
        }

        /// <summary>Where an action ends: the target point, or the receiver (plus the side the ball arrives at).</summary>
        public Vec2? TargetPt(DrillAct a, Dictionary<string, Vec2> pos)
        {
            if (a.toId == null) return a.to;
            Vec2 p;
            if (!pos.TryGetValue(a.toId, out p)) return null;
            if (!IsSide(a.side)) return p;
            Vec2 o = SideVec(a.side);
            return new Vec2(p.x + o.x, p.y + o.y);
        }

        /// <summary>The state after a step: runners at their targets, the ball with its new holder.</summary>
        public DrillState ApplyStep(DrillStepDoc step, DrillState s)
        {
            var n = new DrillState { pos = new Dictionary<string, Vec2>(s.pos), holder = s.holder, ball = s.ball, side = s.side };
            foreach (DrillAct a in step.a)
            {
                if (a.t != DrillAct.Run && a.t != DrillAct.Dribble) continue;
                if (a.t == DrillAct.Dribble && a.p != n.holder) n.bad.Add(a);
                if (a.to.HasValue && n.pos.ContainsKey(a.p)) n.pos[a.p] = a.to.Value;
            }
            bool shot = false;
            foreach (DrillAct a in step.a)
            {
                if (!a.IsBall) continue;
                if (a.p != n.holder || !n.pos.ContainsKey(a.p))
                {
                    n.bad.Add(a);
                    continue;
                }
                if (a.t == DrillAct.Pass && a.toId != null && n.pos.ContainsKey(a.toId))
                {
                    n.holder = a.toId;
                    n.ball = null;
                    n.side = IsSide(a.side) ? a.side : SideOf(a.toId);
                }
                else
                {
                    n.holder = null;
                    n.ball = TargetPt(a, n.pos);
                    if (a.t == DrillAct.Shot) shot = true;
                }
            }
            // A ball played into space is picked up by whoever is closest to it.
            if (n.holder == null && n.ball.HasValue && !shot)
            {
                string best = null;
                float bd = PickRadius;
                foreach (DrillItem it in D.items)
                {
                    if (!it.IsPlayer) continue;
                    float d = Vec2.Distance(n.pos[it.id], n.ball.Value);
                    if (d < bd)
                    {
                        bd = d;
                        best = it.id;
                    }
                }
                if (best != null)
                {
                    n.holder = best;
                    n.ball = null;
                    n.side = SideOf(best);
                }
            }
            if (n.holder == null) n.side = null;
            return n;
        }

        /// <summary>A step can turn the ball to another side of the player who has it.</summary>
        DrillState Prep(int j, DrillState s)
        {
            if (j >= 0 && j < D.steps.Count && IsSide(D.steps[j].side) && s.holder != null) s.side = D.steps[j].side;
            return s;
        }

        /// <summary>The state at the start of step <paramref name="i"/> (step count gives the end of the drill).</summary>
        public DrillState StateAt(int i)
        {
            DrillState s = StartState();
            for (int j = 0; j < i && j < D.steps.Count; j++) s = ApplyStep(D.steps[j], Prep(j, s));
            return Prep(i, s);
        }

        /// <summary>Where the ball is drawn: on its side of the holder, or on the grass.</summary>
        public Vec2? BallAt(DrillState s)
        {
            Vec2 p;
            if (s.holder != null && s.pos.TryGetValue(s.holder, out p))
            {
                Vec2 o = SideVec(s.side ?? SideOf(s.holder));
                return new Vec2(p.x + o.x, p.y + o.y);
            }
            return s.ball;
        }

        // ---------- Editing a step ----------

        /// <summary>The step's pass, shot or dribble (a step has at most one).</summary>
        public static DrillAct BallAction(DrillStepDoc step)
        {
            foreach (DrillAct a in step.a) if (a.IsBall || a.t == DrillAct.Dribble) return a;
            return null;
        }

        public static void SetBallAction(DrillStepDoc step, DrillAct a)
        {
            step.a.RemoveAll(x => x.IsBall || x.t == DrillAct.Dribble || (a.t == DrillAct.Dribble && x.p == a.p));
            step.a.Add(a);
        }

        public static void SetRun(DrillStepDoc step, DrillAct a)
        {
            step.a.RemoveAll(x => (x.t == DrillAct.Run || x.t == DrillAct.Dribble) && x.p == a.p);
            step.a.Add(a);
        }

        // ---------- Goals and aiming ----------

        public List<DrillGoal> Goals()
        {
            var g = new List<DrillGoal>();
            if (D.area.HasGoal) g.Add(new DrillGoal { at = new Vec2(D.area.GoalX, D.area.L + 0.8f) });
            foreach (DrillItem it in D.items)
                if (it.type == DrillItem.MiniGoal) g.Add(new DrillGoal { at = new Vec2(it.x, it.y), id = it.id });
            return g;
        }

        public DrillGoal? NearestGoal(Vec2 pt, float maxd)
        {
            DrillGoal? best = null;
            float bd = maxd;
            foreach (DrillGoal g in Goals())
            {
                float dx = g.at.x - pt.x, dy = (g.at.y - pt.y) * (g.IsMini ? 1f : 1.6f);
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d < bd)
                {
                    bd = d;
                    best = g;
                }
            }
            return best;
        }

        public DrillGoal? NearestGoalTo(Vec2 p) => NearestGoal(p, float.MaxValue);

        /// <summary>A spot inside a goal mouth, so a shot can aim at a corner. Null when not near a goal.</summary>
        public Vec2? GoalAim(Vec2 pt)
        {
            float r = R;
            foreach (DrillGoal g in Goals())
            {
                float hw = g.IsMini ? r * 1.1f : D.area.GoalW / 2f;
                if (Math.Abs(pt.x - g.at.x) <= hw + r * 0.6f && Math.Abs(pt.y - g.at.y) <= r * 2.2f)
                    return new Vec2(Math.Max(g.at.x - hw * 0.85f, Math.Min(g.at.x + hw * 0.85f, pt.x)), g.at.y);
            }
            return null;
        }

        /// <summary>Where a ball dropped at <paramref name="pt"/> goes: a goal mouth first, then a team-mate, then a nearby goal.</summary>
        public DrillAim AimAt(Vec2 pt, string passer, DrillState st)
        {
            Vec2? aim = GoalAim(pt);
            if (aim.HasValue) return new DrillAim { goal = aim };
            float r = R;
            DrillItem pi = D.Item(passer);
            DrillItem best = null;
            float bd = r * 2.4f;
            foreach (DrillItem it in D.items)
            {
                if (!it.IsPlayer || it.id == passer || (pi != null && it.Team != pi.Team)) continue;
                float d = Vec2.Distance(st.pos[it.id], pt);
                if (d < bd)
                {
                    bd = d;
                    best = it;
                }
            }
            if (best != null) return new DrillAim { mate = best };
            DrillGoal? gl = NearestGoal(pt, r * 3.5f);
            return gl.HasValue ? new DrillAim { goal = gl.Value.at } : new DrillAim();
        }

        public DrillItem NearestPlayer(Vec2 pt, string except, float maxd, DrillState st)
        {
            DrillItem best = null;
            float bd = maxd;
            foreach (DrillItem it in D.items)
            {
                if (!it.IsPlayer || it.id == except) continue;
                float d = Vec2.Distance(st.pos[it.id], pt);
                if (d < bd)
                {
                    bd = d;
                    best = it;
                }
            }
            return best;
        }

        // ---------- Snapping ----------

        /// <summary>A runner dropped near a team-mate's spot lands exactly on it, so players can swap places
        /// and the drill repeats. Returns the player whose spot it is, or null.</summary>
        public DrillItem SpotSnap(Vec2 pt, string except, DrillState st) => NearestPlayer(pt, except, R * 1.8f, st);

        /// <summary>Lines an item up with another item's column and row when close.</summary>
        public DrillAlign AlignSnap(Vec2 pt, string except)
        {
            float tol = R * 0.7f, dx = tol, dy = tol;
            DrillItem bx = null, by = null;
            foreach (DrillItem it in D.items)
            {
                if (it.id == except) continue;
                float ex = Math.Abs(it.x - pt.x), ey = Math.Abs(it.y - pt.y);
                if (ex < dx)
                {
                    dx = ex;
                    bx = it;
                }
                if (ey < dy)
                {
                    dy = ey;
                    by = it;
                }
            }
            return new DrillAlign { pt = new Vec2(bx != null ? bx.x : pt.x, by != null ? by.y : pt.y), column = bx, row = by };
        }

        public Vec2 Clamp(Vec2 p) => new Vec2(Math.Max(-1f, Math.Min(D.area.W + 1f, p.x)), Math.Max(-1f, Math.Min(D.area.L + 1f, p.y)));

        // ---------- Suggestions ----------

        /// <summary>The likely next passes (team-mates the way the ball faces, closest first) and a shot when a goal is near.</summary>
        public List<DrillSuggestion> Suggestions(int cur, DrillState s)
        {
            var output = new List<DrillSuggestion>();
            if (cur < 0 || cur >= D.steps.Count || s.holder == null) return output;
            if (BallAction(D.steps[cur]) != null) return output;
            DrillItem h = D.Item(s.holder);
            Vec2 hp;
            if (h == null || !s.pos.TryGetValue(h.id, out hp)) return output;
            Vec2 v = SideDir(s.side ?? SideOf(h.id));
            var mates = new List<KeyValuePair<DrillItem, float[]>>();
            foreach (DrillItem it in D.items)
            {
                if (!it.IsPlayer || it.id == h.id || it.Team != h.Team) continue;
                float dx = s.pos[it.id].x - hp.x, dy = s.pos[it.id].y - hp.y, d = (float)Math.Sqrt(dx * dx + dy * dy);
                float c = (dx * v.x + dy * v.y) / (d > 0f ? d : 1f);
                if (d < 45f) mates.Add(new KeyValuePair<DrillItem, float[]>(it, new[] { d, c, d * (2.2f - c) }));
            }
            mates = mates.OrderBy(m => m.Value[2]).ToList();
            var ahead = mates.Where(m => m.Value[1] > 0.3f).ToList();
            foreach (var m in (ahead.Count > 0 ? ahead : mates).Take(3))
                output.Add(new DrillSuggestion
                {
                    act = new DrillAct { t = DrillAct.Pass, p = h.id, toId = m.Key.id, foot = "R", part = "inside", recv = "R" },
                    label = "Pass to " + m.Key.label,
                });
            foreach (DrillGoal g in Goals())
            {
                if (Vec2.Distance(g.at, hp) < 38f)
                    output.Add(new DrillSuggestion { act = new DrillAct { t = DrillAct.Shot, p = h.id, to = g.at, foot = "R", part = "laces" }, label = "Shoot" });
            }
            return output;
        }

        // ---------- Words ----------

        /// <summary>Optional role-to-player map for repeating drills, so captions name who is really there.</summary>
        public Dictionary<string, string> NameMap;

        public string Name(string id)
        {
            string real;
            if (NameMap != null && id != null && NameMap.TryGetValue(id, out real)) id = real;
            DrillItem it = D.Item(id);
            return it == null ? "?" : (string.IsNullOrEmpty(it.label) ? "Player" : it.label);
        }

        public static string FootName(string f) => f == "L" ? "left" : "right";

        public string Describe(DrillStepDoc step, DrillState s0)
        {
            if (step.a.Count == 0) return "Nothing happens yet in this step.";
            DrillState s1 = ApplyStep(step, s0);
            string[] order = { DrillAct.Pass, DrillAct.Shot, DrillAct.Dribble, DrillAct.Run };
            var parts = new List<KeyValuePair<int, string>>();
            foreach (DrillAct a in step.a) parts.Add(new KeyValuePair<int, string>(Array.IndexOf(order, a.t), DescribeOne(a, s1)));
            return string.Join(" ", parts.OrderBy(x => x.Key).Select(x => x.Value).ToArray());
        }

        string DescribeOne(DrillAct a, DrillState s1)
        {
            string who = Name(a.p);
            bool bad = s1.bad.Contains(a);
            if (a.t == DrillAct.Run) return who + (a.speed == "sprint" ? " sprints." : " runs.");
            if (a.t == DrillAct.Dribble) return bad ? who + " dribbles, but has no ball here." : who + " dribbles.";
            if (bad) return who + (a.t == DrillAct.Pass ? " passes" : " shoots") + ", but has no ball here.";
            string f = "(" + FootName(a.foot) + " foot, " + (a.part ?? "inside") + ")";
            if (a.t == DrillAct.Shot) return who + " shoots " + f + ".";
            string v = a.IsCross ? "crosses" : "passes";
            if (a.toId != null)
                return who + " " + v + " to " + Name(a.toId) + " " + f + (a.recv != null ? ", " + Name(a.toId) + " controls with the " + FootName(a.recv) : "") + ".";
            return who + " " + v + " into space " + f + ".";
        }
    }
}
