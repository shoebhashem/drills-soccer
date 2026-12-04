using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace DrillsSoccer.Core.Drills
{
    /// <summary>Saving drills as JSON. Unknown fields are ignored and missing ones get defaults,
    /// so older and newer versions of the app can read each other's drills.</summary>
    public static class DrillJson
    {
        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        public static string ToJson(DrillDoc d) => JsonConvert.SerializeObject(d, Settings);

        public static DrillDoc FromJson(string json)
        {
            DrillDoc d = JsonConvert.DeserializeObject<DrillDoc>(json, Settings);
            return Fix(d);
        }

        public static string ListToJson(List<DrillDoc> list) => JsonConvert.SerializeObject(list, Settings);

        /// <summary>Reads a saved list. Bad or empty text gives an empty list, never an error.</summary>
        public static List<DrillDoc> ListFromJson(string json)
        {
            var output = new List<DrillDoc>();
            if (string.IsNullOrEmpty(json)) return output;
            try
            {
                List<DrillDoc> list = JsonConvert.DeserializeObject<List<DrillDoc>>(json, Settings);
                if (list != null)
                    foreach (DrillDoc d in list)
                        if (d != null) output.Add(Fix(d));
            }
            catch (Exception)
            {
                // A broken save should never stop the app from opening.
            }
            return output;
        }

        static DrillDoc Fix(DrillDoc d)
        {
            if (d == null) return null;
            if (d.area == null || d.area.W <= 0f || d.area.L <= 0f) d.area = DrillArea.Full();
            if (d.items == null) d.items = new List<DrillItem>();
            if (d.steps == null) d.steps = new List<DrillStepDoc>();
            d.items.RemoveAll(x => x == null || x.id == null);
            d.steps.RemoveAll(x => x == null);
            foreach (DrillStepDoc st in d.steps)
            {
                if (st.a == null) st.a = new List<DrillAct>();
                st.a.RemoveAll(x => x == null || x.p == null);
            }
            if (d.title == null) d.title = "";
            if (d.cat == null) d.cat = "Passing";
            return d;
        }
    }

    /// <summary>The drills that come with the app.</summary>
    public static class DrillSamples
    {
        public const string SquareId = "sample-square", OneTwoId = "sample-one-two";

        public static List<DrillDoc> All() => new List<DrillDoc> { OneTwo(), Square() };

        static DrillAct Run(DrillItem p, Vec2 q, string speed = "jog") => new DrillAct { t = DrillAct.Run, p = p.id, to = q, speed = speed };

        static DrillAct Pass(DrillItem p, DrillItem q, string foot = "R", string recv = "L") =>
            new DrillAct { t = DrillAct.Pass, p = p.id, toId = q.id, foot = foot, part = "inside", recv = recv };

        /// <summary>Pass and follow round a 20 m square: the passer follows the ball, the next player steps up.</summary>
        public static DrillDoc Square()
        {
            const float pw = DrillArea.PitchWidth, pl = DrillArea.PitchLength;
            var a = new DrillArea { kind = "custom", name = "Custom area", W = pw / 3f, L = pl / 3f, off = 17f, xo = pw / 2f - pw / 6f };
            var d = new DrillDoc { id = SquareId, title = "Square: pass and follow", cat = "Passing", official = true, area = a };
            float dx = (a.W - 20f) / 2f, dy = (a.L - 20f) / 2f;
            var c = new[] { new Vec2(dx, dy), new Vec2(20f + dx, dy), new Vec2(20f + dx, 20f + dy), new Vec2(dx, 20f + dy) };
            foreach (Vec2 p in c) d.AddItem(DrillItem.Cone, p.x, p.y);
            int[,] outv = { { -1, -1 }, { 1, -1 }, { 1, 1 }, { -1, 1 } };
            var front = new Vec2[4];
            var back = new Vec2[4];
            for (int i = 0; i < 4; i++)
            {
                front[i] = new Vec2(c[i].x + outv[i, 0] * 1.2f, c[i].y + outv[i, 1] * 1.2f);
                back[i] = new Vec2(c[i].x + outv[i, 0] * 3.4f, c[i].y + outv[i, 1] * 3.4f);
            }
            DrillItem A = d.AddItem(DrillItem.Home, front[0].x, front[0].y);
            DrillItem B = d.AddItem(DrillItem.Home, front[1].x, front[1].y);
            DrillItem C = d.AddItem(DrillItem.Home, front[2].x, front[2].y);
            DrillItem D = d.AddItem(DrillItem.Home, front[3].x, front[3].y);
            DrillItem E = d.AddItem(DrillItem.Home, back[0].x, back[0].y);
            d.ball = new DrillBall { holder = A.id };
            d.steps.Add(new DrillStepDoc { a = { Pass(A, B), Run(A, back[1]), Run(E, front[0]) } });
            d.steps.Add(new DrillStepDoc { a = { Pass(B, C), Run(B, back[2]), Run(A, front[1]) } });
            d.steps.Add(new DrillStepDoc { a = { Pass(C, D), Run(C, back[3]), Run(B, front[2]) } });
            d.steps.Add(new DrillStepDoc { a = { Pass(D, E), Run(D, back[0]), Run(C, front[3]) } });
            return d;
        }

        /// <summary>A one-two past the mannequins and a shot at the far corner.</summary>
        public static DrillDoc OneTwo()
        {
            var d = new DrillDoc { id = OneTwoId, title = "One-two and finish", cat = "Finishing", official = true, area = DrillArea.Box() };
            DrillItem G = d.AddItem(DrillItem.Keeper, 22f, 28.4f);
            DrillItem A = d.AddItem(DrillItem.Home, 22f, 2.5f);
            DrillItem B = d.AddItem(DrillItem.Home, 9f, 11f);
            d.AddItem(DrillItem.Mannequin, 19f, 12.5f);
            d.AddItem(DrillItem.Mannequin, 22f, 13f);
            d.AddItem(DrillItem.Mannequin, 25f, 12.5f);
            DrillItem X = d.AddItem(DrillItem.Away, 29f, 18f);
            d.ball = new DrillBall { holder = A.id };
            d.steps.Add(new DrillStepDoc { a = { Pass(A, B), Run(A, new Vec2(28f, 15f), "sprint") } });
            d.steps.Add(new DrillStepDoc { a = { Pass(B, A, "L", "R"), Run(X, new Vec2(30.5f, 15.5f)) } });
            d.steps.Add(new DrillStepDoc
            {
                a =
                {
                    new DrillAct { t = DrillAct.Shot, p = A.id, to = new Vec2(19.6f, 30.8f), foot = "R", part = "laces" },
                    Run(G, new Vec2(23.5f, 28.6f), "sprint"),
                },
            });
            return d;
        }
    }
}
