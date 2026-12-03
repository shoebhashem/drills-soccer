using System.Collections.Generic;
using System.IO;
using DrillsSoccer.Core;

namespace DrillsSoccer.Tests
{
    /// <summary>Small helpers to build drills in code for tests.</summary>
    public static class TestDrills
    {
        public const string SamplePath = "Assets/DrillsSoccer/Tests/Data/sample-passing-triangle.json";

        public static string SampleJson() => File.ReadAllText(SamplePath);

        public static PlayerDef Player(string id, float x, float y, Team team = Team.Home) =>
            new PlayerDef { id = id, label = id, team = team, start = new Vec2(x, y) };

        public static DrillAction Pass(string from, string to, float delay = 0f, float duration = 0f) =>
            new DrillAction { type = ActionType.Pass, playerId = from, toPlayerId = to, delaySeconds = delay, durationSeconds = duration };

        public static DrillAction Run(string who, float x, float y, float delay = 0f) =>
            new DrillAction { type = ActionType.Run, playerId = who, target = new Vec2(x, y), delaySeconds = delay };

        public static DrillAction Dribble(string who, float x, float y) =>
            new DrillAction { type = ActionType.Dribble, playerId = who, target = new Vec2(x, y) };

        public static DrillAction Shot(string who, float x, float y) =>
            new DrillAction { type = ActionType.Shot, playerId = who, target = new Vec2(x, y) };

        public static DrillStep Step(params DrillAction[] actions) =>
            new DrillStep { actions = new List<DrillAction>(actions) };

        /// <summary>Two players A (0,0) with the ball and B (12,0), plus the given steps.</summary>
        public static Drill TwoPlayers(params DrillStep[] steps) => new Drill
        {
            id = "test",
            title = "Test drill",
            setup = new DrillSetup
            {
                players = new List<PlayerDef> { Player("A", 0, 0), Player("B", 12, 0) },
                ball = new BallDef { ownerId = "A" }
            },
            steps = new List<DrillStep>(steps)
        };
    }
}
