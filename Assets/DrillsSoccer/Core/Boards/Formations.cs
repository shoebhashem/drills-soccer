using System;
using System.Collections.Generic;

namespace DrillsSoccer.Core.Boards
{
    /// <summary>Team sizes, pitch sizes and the formations the board offers.
    /// Shapes are fractions of the pitch: x from the left touchline (0) to the right (1),
    /// y from our own goal line (0) to the opponent's (1). The keeper is not listed; every shape gets one.</summary>
    public static class Formations
    {
        /// <summary>Team sizes, largest first (players on the pitch, keeper included).</summary>
        public static readonly int[] Formats = { 11, 9, 7, 5 };

        public const float KeeperY = 0.045f;

        struct Format
        {
            public float width, length;
            public List<KeyValuePair<string, float[]>> shapes;
        }

        static readonly Dictionary<int, Format> All = new Dictionary<int, Format>
        {
            [11] = Make(68, 105,
                ("4-3-3", new[] { .15f, .22f, .38f, .2f, .62f, .2f, .85f, .22f, .3f, .45f, .5f, .4f, .7f, .45f, .2f, .7f, .5f, .74f, .8f, .7f }),
                ("4-4-2", new[] { .15f, .22f, .38f, .2f, .62f, .2f, .85f, .22f, .15f, .46f, .38f, .44f, .62f, .44f, .85f, .46f, .38f, .7f, .62f, .7f }),
                ("4-2-3-1", new[] { .15f, .22f, .38f, .2f, .62f, .2f, .85f, .22f, .38f, .37f, .62f, .37f, .18f, .56f, .5f, .55f, .82f, .56f, .5f, .74f }),
                ("3-5-2", new[] { .28f, .21f, .5f, .19f, .72f, .21f, .08f, .48f, .3f, .43f, .5f, .38f, .7f, .43f, .92f, .48f, .38f, .7f, .62f, .7f }),
                ("3-4-3", new[] { .28f, .21f, .5f, .19f, .72f, .21f, .15f, .45f, .38f, .43f, .62f, .43f, .85f, .45f, .2f, .7f, .5f, .73f, .8f, .7f }),
                ("5-3-2", new[] { .08f, .27f, .28f, .21f, .5f, .19f, .72f, .21f, .92f, .27f, .3f, .45f, .5f, .41f, .7f, .45f, .38f, .7f, .62f, .7f })),
            [9] = Make(50, 70,
                ("3-3-2", new[] { .2f, .25f, .5f, .23f, .8f, .25f, .2f, .48f, .5f, .46f, .8f, .48f, .35f, .72f, .65f, .72f }),
                ("3-2-3", new[] { .2f, .25f, .5f, .23f, .8f, .25f, .35f, .45f, .65f, .45f, .18f, .7f, .5f, .73f, .82f, .7f }),
                ("3-4-1", new[] { .2f, .25f, .5f, .23f, .8f, .25f, .12f, .48f, .38f, .46f, .62f, .46f, .88f, .48f, .5f, .73f })),
            [7] = Make(40, 55,
                ("2-3-1", new[] { .33f, .25f, .67f, .25f, .18f, .48f, .5f, .47f, .82f, .48f, .5f, .73f }),
                ("3-2-1", new[] { .2f, .26f, .5f, .24f, .8f, .26f, .35f, .48f, .65f, .48f, .5f, .73f }),
                ("2-1-2-1", new[] { .33f, .25f, .67f, .25f, .5f, .42f, .2f, .57f, .8f, .57f, .5f, .75f })),
            [5] = Make(25, 40,
                ("2-2", new[] { .3f, .3f, .7f, .3f, .3f, .65f, .7f, .65f }),
                ("1-2-1", new[] { .5f, .27f, .2f, .48f, .8f, .48f, .5f, .7f }),
                ("2-1-1", new[] { .3f, .28f, .7f, .28f, .5f, .5f, .5f, .72f })),
        };

        static Format Make(float w, float l, params (string name, float[] xy)[] shapes)
        {
            var f = new Format { width = w, length = l, shapes = new List<KeyValuePair<string, float[]>>() };
            foreach (var s in shapes) f.shapes.Add(new KeyValuePair<string, float[]>(s.name, s.xy));
            return f;
        }

        static Format Get(int format)
        {
            if (!All.TryGetValue(format, out Format f)) throw new ArgumentException("Unknown team size: " + format);
            return f;
        }

        public static bool IsFormat(int format) => All.ContainsKey(format);

        /// <summary>Pitch width (touchline to touchline) in metres.</summary>
        public static float Width(int format) => Get(format).width;

        /// <summary>Pitch length (goal line to goal line) in metres.</summary>
        public static float Length(int format) => Get(format).length;

        public static IReadOnlyList<string> Names(int format)
        {
            var names = new List<string>();
            foreach (var s in Get(format).shapes) names.Add(s.Key);
            return names;
        }

        public static bool Has(int format, string name)
        {
            if (!IsFormat(format)) return false;
            foreach (var s in Get(format).shapes) if (s.Key == name) return true;
            return false;
        }

        public static string Default(int format) => Names(format)[0];

        /// <summary>Positions as pitch fractions, keeper first, then the outfield players in shape order.</summary>
        public static List<Vec2> Shape(int format, string name)
        {
            foreach (var s in Get(format).shapes)
            {
                if (s.Key != name) continue;
                var result = new List<Vec2> { new Vec2(0.5f, KeeperY) };
                for (int i = 0; i + 1 < s.Value.Length; i += 2) result.Add(new Vec2(s.Value[i], s.Value[i + 1]));
                return result;
            }
            throw new ArgumentException($"Unknown formation {name} for {format}-a-side");
        }

        /// <summary>A short position label for a spot on the pitch (pitch fractions), used as the default name.</summary>
        public static string PositionLabel(Vec2 p, bool keeper)
        {
            if (keeper) return "GK";
            if (p.y < 0.3f) return p.x < 0.2f ? "LB" : p.x > 0.8f ? "RB" : "CB";
            if (p.y < 0.62f)
            {
                if (p.x < 0.2f) return "LM";
                if (p.x > 0.8f) return "RM";
                if (p.y < 0.4f) return "DM";
                if (p.y > 0.52f) return "AM";
                return "CM";
            }
            return p.x < 0.3f ? "LW" : p.x > 0.7f ? "RW" : "ST";
        }
    }
}
