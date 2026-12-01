// The drill format: a drill is stored as instructions (setup + timeline of steps),
// never as a rendered animation. This file has no UnityEngine dependency so the
// format can be reused later by the backend or tools.
using System;
using System.Collections.Generic;

namespace DrillsSoccer.Core
{
    /// <summary>A 2D point on the pitch in metres. Origin is the pitch centre,
    /// x runs across the width, y runs along the length.</summary>
    [Serializable]
    public struct Vec2 : IEquatable<Vec2>
    {
        public float x;
        public float y;

        public Vec2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public static Vec2 Lerp(Vec2 a, Vec2 b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return new Vec2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
        }

        public static float Distance(Vec2 a, Vec2 b)
        {
            float dx = b.x - a.x;
            float dy = b.y - a.y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public bool Equals(Vec2 other) => x.Equals(other.x) && y.Equals(other.y);
        public override bool Equals(object obj) => obj is Vec2 other && Equals(other);
        public override int GetHashCode() => (x.GetHashCode() * 397) ^ y.GetHashCode();
        public override string ToString() => $"({x:0.##}, {y:0.##})";
    }

    public enum Team { Home, Away, Neutral }

    public enum PlayerRole { Player, Goalkeeper, Coach }

    public enum FieldObjectType { Cone, Goal, MiniGoal, Mannequin, Pole }

    public enum ActionType
    {
        /// <summary>Player passes the ball to another player.</summary>
        Pass,
        /// <summary>Player runs to a point without the ball.</summary>
        Run,
        /// <summary>Player moves to a point keeping the ball.</summary>
        Dribble,
        /// <summary>Player shoots the ball to a point (usually a goal).</summary>
        Shot
    }

    public enum Foot { Left, Right }

    public enum FootPart { Inside, Outside, Laces, Sole, Heel, Toe, Thigh, Chest, Head }

    /// <summary>How a ball is touched: which foot and which part of it.</summary>
    [Serializable]
    public class Touch
    {
        public Foot foot = Foot.Right;
        public FootPart footPart = FootPart.Inside;
    }

    [Serializable]
    public class PitchDef
    {
        /// <summary>Metres across (x).</summary>
        public float width = 30f;
        /// <summary>Metres along (y).</summary>
        public float length = 20f;
    }

    [Serializable]
    public class FieldObjectDef
    {
        public string id;
        public FieldObjectType type = FieldObjectType.Cone;
        public Vec2 position;
        /// <summary>Degrees, used by goals. 0 faces +y.</summary>
        public float rotation;
    }

    [Serializable]
    public class PlayerDef
    {
        public string id;
        public Team team = Team.Home;
        public PlayerRole role = PlayerRole.Player;
        /// <summary>Short text drawn on the player, e.g. "A" or "9".</summary>
        public string label;
        public Vec2 start;
    }

    [Serializable]
    public class BallDef
    {
        /// <summary>Player who has the ball at the start. If empty, the ball starts at <see cref="position"/>.</summary>
        public string ownerId;
        public Vec2 position;
    }

    [Serializable]
    public class DrillSetup
    {
        public PitchDef pitch = new PitchDef();
        public List<FieldObjectDef> objects = new List<FieldObjectDef>();
        public List<PlayerDef> players = new List<PlayerDef>();
        public BallDef ball = new BallDef();
    }

    [Serializable]
    public class DrillAction
    {
        public ActionType type;
        /// <summary>The player doing the action.</summary>
        public string playerId;
        /// <summary>Pass only: the receiving player.</summary>
        public string toPlayerId;
        /// <summary>Run, dribble and shot: where the player or ball ends up.</summary>
        public Vec2 target;
        /// <summary>Pass, dribble and shot: how the ball is struck.</summary>
        public Touch touch;
        /// <summary>Pass only: how the receiver controls the ball.</summary>
        public Touch receive;
        /// <summary>Seconds after the step starts before this action begins.</summary>
        public float delaySeconds;
        /// <summary>Optional fixed duration. If 0, it is computed from distance and speed.</summary>
        public float durationSeconds;
        /// <summary>Optional speed in metres per second. If 0, a default for the action type is used.</summary>
        public float speed;
    }

    /// <summary>A step is a group of actions that start together.
    /// The next step starts when every action of this step has finished.</summary>
    [Serializable]
    public class DrillStep
    {
        public string note;
        public List<DrillAction> actions = new List<DrillAction>();
    }

    [Serializable]
    public class Drill
    {
        /// <summary>Version of this format. Bump it on breaking changes and add a migration in <see cref="DrillSerializer"/>.</summary>
        public int formatVersion = DrillSerializer.CurrentFormatVersion;
        public string id;
        public string title;
        public string description;
        /// <summary>Optional library info: e.g. "Passing", "Finishing", "Possession", "Warm-up".</summary>
        public string category;
        /// <summary>Optional, e.g. "3 cones, 1 goal".</summary>
        public string equipment;
        /// <summary>Optional, e.g. "30 x 20 m".</summary>
        public string area;
        /// <summary>Optional suggested length of the exercise in minutes.</summary>
        public int durationMinutes;
        /// <summary>Optional short tips shown in the Details panel.</summary>
        public List<string> coachingPoints = new List<string>();
        public DrillSetup setup = new DrillSetup();
        public List<DrillStep> steps = new List<DrillStep>();
    }
}
