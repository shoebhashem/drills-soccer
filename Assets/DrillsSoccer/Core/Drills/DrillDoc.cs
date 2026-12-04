// The drill editor's format. A drill is stored as instructions (where things start and what
// happens in each step), never as an animation. Plain C#, no Unity, so every rule is tested fast.
//
// Coordinates are metres inside the drill's area: x from the area's left edge, y from its bottom
// edge (our end). The real pitch is 68 x 105 m; an area is a part of it (or all of it).
using System;
using System.Collections.Generic;

namespace DrillsSoccer.Core.Drills
{
    /// <summary>The part of the pitch a drill uses.</summary>
    public class DrillArea
    {
        public const float PitchWidth = 68f;
        public const float PitchLength = 105f;
        /// <summary>Grass shown around the area, in metres.</summary>
        public const float Margin = 3f;

        /// <summary>"full", "half", "box" or "custom".</summary>
        public string kind = "full";
        public string name = "Full pitch";
        /// <summary>Width (across) and length (along), in metres.</summary>
        public float W = PitchWidth, L = PitchLength;
        /// <summary>Where the area's bottom edge is on the real pitch, in metres from our goal line.</summary>
        public float off;
        /// <summary>Where the area's left edge is on the real pitch, in metres from the left touchline.</summary>
        public float xo;

        public static DrillArea Full() => new DrillArea { kind = "full", name = "Full pitch", W = 68f, L = 105f, off = 0f };
        public static DrillArea Half() => new DrillArea { kind = "half", name = "Half pitch", W = 68f, L = 52.5f, off = 52.5f };
        public static DrillArea Box() => new DrillArea { kind = "box", name = "Penalty area", W = 44f, L = 30f, off = 75f, xo = 12f };

        /// <summary>A box drawn on the pitch, in pitch metres. The whole pitch gives <see cref="Full"/>.</summary>
        public static DrillArea Custom(float x0, float y0, float x1, float y1)
        {
            if (x0 < 1f && y0 < 1f && x1 > PitchWidth - 1f && y1 > PitchLength - 1f) return Full();
            return new DrillArea { kind = "custom", name = "Custom area", W = x1 - x0, L = y1 - y0, off = y0, xo = x0 };
        }

        public DrillArea Copy() => (DrillArea)MemberwiseClone();

        /// <summary>The far goal line is inside the area, so the big goal is there.</summary>
        public bool HasGoal => off + L >= PitchLength - 0.5f;
        /// <summary>Our own goal line is inside the area.</summary>
        public bool HasBottomGoal => off <= 0.5f;
        /// <summary>The middle of the goals, in area metres.</summary>
        public float GoalX => PitchWidth / 2f - xo;

        /// <summary>Radius of a player marker, in metres. Everything else (ball, goals, hit areas) scales with it,
        /// so markers look the same size on any area.</summary>
        public float R => 0.042f * Math.Max(W + 2f * Margin, (L + 2f * Margin) / 1.45f);

        /// <summary>Goals are drawn bigger than real life, in step with the markers, so they are easy to see and aim at.</summary>
        public float GoalW => Math.Min(16f, Math.Max(7.32f, R * 5.5f));
        public float GoalD => Math.Max(2f, R * 1.2f);
    }

    /// <summary>Something on the pitch: a player or a piece of equipment.</summary>
    public class DrillItem
    {
        public const string Home = "home", Away = "away", Keeper = "gk";
        public const string Cone = "cone", Pole = "pole", Mannequin = "man", MiniGoal = "goal", Hurdle = "hurdle";

        public string id;
        public string type;
        /// <summary>Where it is at the start, in area metres.</summary>
        public float x, y;
        /// <summary>Players only: "A", "1", "GK"...</summary>
        public string label = "";
        /// <summary>Players only: which side of the player the ball sits on when they get it ("up", "right", "down", "left").</summary>
        public string side;

        public bool IsPlayer => type == Home || type == Away || type == Keeper;
        /// <summary>Keepers play with the opponent.</summary>
        public string Team => type == Home ? Home : Away;
    }

    /// <summary>Where the ball is at the start: with a player, or on the grass.</summary>
    public class DrillBall
    {
        public string holder;
        public float? x, y;
    }

    /// <summary>One thing a player does in a step.</summary>
    public class DrillAct
    {
        public const string Run = "run", Dribble = "dribble", Pass = "pass", Shot = "shot";

        /// <summary>"run", "dribble", "pass" or "shot".</summary>
        public string t;
        /// <summary>The player doing it.</summary>
        public string p;
        /// <summary>Pass to a player: who receives it.</summary>
        public string toId;
        /// <summary>Otherwise: where the player or the ball goes, in area metres.</summary>
        public Vec2? to;
        /// <summary>Runs: "jog" or "sprint".</summary>
        public string speed;
        /// <summary>Passes and shots: "L" or "R", and "inside", "laces" or "outside".</summary>
        public string foot, part;
        /// <summary>Pass to a player: the foot they control it with.</summary>
        public string recv;
        /// <summary>Pass to a player: the side of them the ball arrives at.</summary>
        public string side;
        /// <summary>"cross" for a ball in the air.</summary>
        public string lift;

        public bool IsBall => t == Pass || t == Shot;
        public bool IsCross => t == Pass && lift == "cross";
        public bool ToPlayer => toId != null;

        public DrillAct Copy() => (DrillAct)MemberwiseClone();
    }

    /// <summary>A step: everything in it starts together.</summary>
    public class DrillStepDoc
    {
        /// <summary>Optional: turns the ball to this side of the player who has it, before the step starts.</summary>
        public string side;
        public List<DrillAct> a = new List<DrillAct>();
    }

    public class DrillDoc
    {
        public int version = 1;
        public string id;
        public string title = "";
        public string cat = "Passing";
        /// <summary>Official drills are the app owner's, shown to every coach.</summary>
        public bool official;
        public DrillArea area = DrillArea.Full();
        public List<DrillItem> items = new List<DrillItem>();
        /// <summary>Null when there is no ball.</summary>
        public DrillBall ball;
        public List<DrillStepDoc> steps = new List<DrillStepDoc>();

        public DrillItem Item(string id)
        {
            if (id == null) return null;
            foreach (DrillItem it in items) if (it.id == id) return it;
            return null;
        }

        public int PlayerCount
        {
            get
            {
                int n = 0;
                foreach (DrillItem it in items) if (it.IsPlayer) n++;
                return n;
            }
        }

        public DrillDoc Clone() => DrillJson.FromJson(DrillJson.ToJson(this));

        int _nextId;

        public string NewId()
        {
            for (;;)
            {
                string id = "i" + (++_nextId);
                if (Item(id) == null) return id;
            }
        }

        /// <summary>The next free label: A, B, C... for players, 1, 2, 3... for opponents, GK for keepers.</summary>
        public string NextLabel(string type)
        {
            var used = new HashSet<string>();
            foreach (DrillItem it in items) used.Add(it.label);
            if (type == DrillItem.Home)
            {
                foreach (char c in "ABCDEFGHJKLMNPQRSTUVWXYZ")
                    if (!used.Contains(c.ToString())) return c.ToString();
            }
            if (type == DrillItem.Away)
            {
                for (int n = 1; n < 40; n++)
                    if (!used.Contains(n.ToString())) return n.ToString();
            }
            if (type == DrillItem.Keeper) return used.Contains("GK") ? "GK2" : "GK";
            return "";
        }

        public DrillItem AddItem(string type, float x, float y)
        {
            var it = new DrillItem { id = NewId(), type = type, x = x, y = y };
            it.label = NextLabel(type);
            items.Add(it);
            return it;
        }

        /// <summary>Removes an item and everything that refers to it.</summary>
        public void RemoveItem(string id)
        {
            items.RemoveAll(x => x.id == id);
            foreach (DrillStepDoc st in steps) st.a.RemoveAll(x => x.p == id || x.toId == id);
            if (ball != null && ball.holder == id) ball = null;
        }

        /// <summary>Moves everything when the area changes size, so the drill keeps its shape.</summary>
        public void ChangeArea(DrillArea a)
        {
            float sx = a.W / area.W, sy = a.L / area.L;
            foreach (DrillItem it in items)
            {
                it.x *= sx;
                it.y *= sy;
            }
            foreach (DrillStepDoc st in steps)
                foreach (DrillAct x in st.a)
                    if (x.to.HasValue) x.to = new Vec2(x.to.Value.x * sx, x.to.Value.y * sy);
            if (ball != null && ball.x.HasValue)
            {
                ball.x *= sx;
                ball.y *= sy;
            }
            area = a.Copy();
        }
    }
}
