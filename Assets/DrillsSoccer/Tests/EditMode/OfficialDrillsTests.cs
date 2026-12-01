using System.IO;
using DrillsSoccer.Core;
using DrillsSoccer.Editor;
using DrillsSoccer.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace DrillsSoccer.Tests
{
    /// <summary>Every official drill must load, play and carry the info the library shows.</summary>
    public class OfficialDrillsTests
    {
        static string[] Paths => OfficialDrills.ResourcePaths;

        static Drill Load(string resourcePath) =>
            DrillSerializer.FromJson(File.ReadAllText("Assets/Resources/" + resourcePath + ".json"));

        [Test]
        public void ThereAreSixOfficialDrills_WithUniqueIds()
        {
            Assert.AreEqual(6, Paths.Length);
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (string p in Paths) Assert.IsTrue(ids.Add(Load(p).id), $"duplicate id in {p}");
        }

        [TestCaseSource(nameof(Paths))]
        public void OfficialDrill_LoadsAndPlays(string path)
        {
            Drill d = Load(path);
            var timeline = new DrillTimeline(d);
            Assert.Greater(timeline.StepCount, 0, "no steps");
            Assert.Greater(timeline.TotalDuration, 1f);
            Assert.Less(timeline.TotalDuration, 60f);
            // Evaluating every tenth of a second must never throw.
            for (float t = 0f; t <= timeline.TotalDuration; t += 0.1f) timeline.Evaluate(t);
        }

        [TestCaseSource(nameof(Paths))]
        public void OfficialDrill_HasLibraryInfo(string path)
        {
            Drill d = Load(path);
            Assert.IsFalse(string.IsNullOrWhiteSpace(d.description), "description");
            CollectionAssert.Contains(new[] { "Passing", "Finishing", "Possession", "Warm-up" }, d.category);
            Assert.IsFalse(string.IsNullOrWhiteSpace(d.equipment), "equipment");
            Assert.IsFalse(string.IsNullOrWhiteSpace(d.area), "area");
            Assert.Greater(d.durationMinutes, 0, "durationMinutes");
            Assert.GreaterOrEqual(d.coachingPoints.Count, 2, "coaching points");
        }

        [TestCaseSource(nameof(Paths))]
        public void EveryBallTouch_SaysWhichFoot(string path)
        {
            Drill d = Load(path);
            for (int s = 0; s < d.steps.Count; s++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.steps[s].note), $"step {s + 1} has no text");
                foreach (DrillAction a in d.steps[s].actions)
                {
                    if (a.type == ActionType.Run) continue;
                    Assert.IsNotNull(a.touch, $"step {s + 1}: {a.type} by {a.playerId} has no foot/foot part");
                }
            }
        }

        [Test]
        public void Build_AlwaysIncludesTheShadersTheAppUses()
        {
            BuildScript.EnsureShadersIncluded();
            var included = BuildScript.AlwaysIncludedShaders();
            foreach (string name in Materials.RequiredShaders)
            {
                Shader shader = Shader.Find(name);
                Assert.IsNotNull(shader, name);
                CollectionAssert.Contains(included, shader, $"'{name}' is not always included: the build would draw it pink");
            }
        }
    }
}
