using System.Collections;
using DrillsSoccer.Core;
using DrillsSoccer.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DrillsSoccer.Tests
{
    public class DrillPlayerPlayModeTests
    {
        static string SampleJson() => System.IO.File.ReadAllText("Assets/DrillsSoccer/Tests/Data/sample-passing-triangle.json");

        static DrillPlayer NewPlayer()
        {
            var player = new GameObject("TestDrillPlayer").AddComponent<DrillPlayer>();
            player.LoadJson(SampleJson());
            return player;
        }

        [UnityTearDown]
        public IEnumerator CleanScene()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("Code-based tests runner")) continue; // the test runner's own object
                Object.Destroy(root);
            }
            yield return null; // let Destroy finish before the next test
        }

        [UnityTest]
        public IEnumerator SampleDrill_PlaysThroughToTheEnd()
        {
            DrillPlayer player = NewPlayer();
            player.playbackSpeed = 4f;
            bool finished = false;
            player.Finished += () => finished = true;

            Assert.IsTrue(player.IsPlaying, "plays on load");
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!finished && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.IsTrue(finished, "drill did not finish in time");
            Assert.IsFalse(player.IsPlaying);
            Assert.AreEqual(player.Timeline.TotalDuration, player.CurrentTime, 0.0001f);

            // The sample ends with A's shot at (1.2, 10).
            Vector3 expected = DrillPlayer.ToWorld(new Vec2(1.2f, 10f), DrillPlayer.BallRadius);
            Assert.Less(Vector3.Distance(expected, player.BallTransform.position), 0.01f);
        }

        [UnityTest]
        public IEnumerator Pause_StopsTime_AndPlay_ResumesIt()
        {
            DrillPlayer player = NewPlayer();
            yield return null;
            yield return null;

            player.Pause();
            float paused = player.CurrentTime;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(paused, player.CurrentTime, "time moved while paused");

            player.Play();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (player.CurrentTime <= paused && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.Greater(player.CurrentTime, paused, "time did not move after Play");
        }

        [UnityTest]
        public IEnumerator Visuals_FollowTheTimeline()
        {
            DrillPlayer player = NewPlayer();
            player.Pause();
            yield return null;

            foreach (PlayerDef p in player.Timeline.Drill.setup.players)
                Assert.IsNotNull(player.GetPlayerTransform(p.id), $"no shape for player {p.id}");
            Assert.IsNotNull(player.BallTransform);

            // Jump to the middle of step 3 and check player A is where the timeline says.
            DrillTimeline.StepTiming step = player.Timeline.GetStepTiming(2);
            float t = step.start + step.duration / 2f;
            player.Seek(t);
            yield return null;

            Vec2 expected = player.Timeline.Evaluate(t).players["A"];
            Vector3 actual = player.GetPlayerTransform("A").position;
            Assert.AreEqual(expected.x, actual.x, 0.001f);
            Assert.AreEqual(expected.y, actual.z, 0.001f);
        }

        [UnityTest]
        public IEnumerator Replay_AfterFinish_StartsFromTheBeginning()
        {
            DrillPlayer player = NewPlayer();
            player.Advance(player.Timeline.TotalDuration + 1f);
            Assert.IsTrue(player.IsFinished);

            player.Play();
            Assert.AreEqual(0f, player.CurrentTime);
            yield return null;
            Assert.IsTrue(player.IsPlaying);
        }

        [UnityTest]
        public IEnumerator AppBootstrap_StartsOnTheBoardWithoutErrors()
        {
            // The app no longer opens a drill (the drill player returns with the drill editor);
            // it starts on the formation board. Any logged error fails this test.
            AppBootstrap app = new GameObject("App").AddComponent<AppBootstrap>();
            yield return null;
            yield return null;

            Assert.IsNotNull(app.UI, "bootstrap did not build the screens");
            Assert.IsNotNull(app.Board, "no formation board");
            Assert.IsNotNull(Camera.main, "no camera");
        }
    }
}
