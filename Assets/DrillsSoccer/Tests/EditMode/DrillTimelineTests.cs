using System;
using DrillsSoccer.Core;
using NUnit.Framework;
using static DrillsSoccer.Tests.TestDrills;

namespace DrillsSoccer.Tests
{
    public class DrillTimelineTests
    {
        const float Eps = 0.001f;

        static void AssertNear(Vec2 expected, Vec2 actual)
        {
            Assert.AreEqual(expected.x, actual.x, Eps, $"x: expected {expected} got {actual}");
            Assert.AreEqual(expected.y, actual.y, Eps, $"y: expected {expected} got {actual}");
        }

        [Test]
        public void PassDuration_IsDistanceOverDefaultSpeed()
        {
            // A (0,0) to B (12,0) is 12 m at 12 m/s.
            var timeline = new DrillTimeline(TwoPlayers(Step(Pass("A", "B"))));
            Assert.AreEqual(12f / DrillTimeline.DefaultPassSpeed, timeline.TotalDuration, Eps);
        }

        [Test]
        public void ShortActions_UseMinimumDuration()
        {
            Drill drill = TwoPlayers(Step(Pass("A", "B")));
            drill.setup.players[1].start = new Vec2(1, 0);
            Assert.AreEqual(DrillTimeline.MinActionDuration, new DrillTimeline(drill).TotalDuration, Eps);
        }

        [Test]
        public void ExplicitDuration_AndDelay_AreRespected()
        {
            var timeline = new DrillTimeline(TwoPlayers(Step(Pass("A", "B", delay: 0.5f, duration: 2f))));
            Assert.AreEqual(2.5f, timeline.TotalDuration, Eps);

            DrillFrame beforeKick = timeline.Evaluate(0.4f);
            Assert.AreEqual("A", beforeKick.ballOwnerId);
            AssertNear(new Vec2(0, 0), beforeKick.ball);

            DrillFrame halfway = timeline.Evaluate(1.5f);
            Assert.IsNull(halfway.ballOwnerId);
            AssertNear(new Vec2(6, 0), halfway.ball);
        }

        [Test]
        public void Steps_RunOneAfterAnother()
        {
            var timeline = new DrillTimeline(TwoPlayers(
                Step(Pass("A", "B")),
                Step(Pass("B", "A")),
                Step(Run("A", 0, 10))));

            Assert.AreEqual(3, timeline.StepCount);
            for (int i = 1; i < timeline.StepCount; i++)
                Assert.AreEqual(timeline.GetStepTiming(i - 1).End, timeline.GetStepTiming(i).start, Eps);
            Assert.AreEqual(timeline.GetStepTiming(2).End, timeline.TotalDuration, Eps);
            Assert.AreEqual(2, timeline.Evaluate(timeline.TotalDuration - 0.01f).stepIndex);
        }

        [Test]
        public void BallOwnership_MovesWithPasses()
        {
            // B waits half a second before passing back, so B visibly holds the ball.
            var timeline = new DrillTimeline(TwoPlayers(Step(Pass("A", "B")), Step(Pass("B", "A", delay: 0.5f))));
            float firstEnd = timeline.GetStepTiming(0).End;

            Assert.AreEqual("A", timeline.Evaluate(0f).ballOwnerId);
            Assert.IsNull(timeline.Evaluate(firstEnd / 2f).ballOwnerId, "ball is in flight");
            Assert.AreEqual(ActionType.Pass, timeline.Evaluate(firstEnd / 2f).ballAction.type);
            Assert.AreEqual("B", timeline.Evaluate(firstEnd + 0.25f).ballOwnerId);
            Assert.AreEqual("A", timeline.Evaluate(timeline.TotalDuration).ballOwnerId);
        }

        [Test]
        public void PassIntoRun_ArrivesWhenTheRunnerArrives()
        {
            // B runs 10 m (2 s at 5 m/s) while A passes to where B is going.
            var timeline = new DrillTimeline(TwoPlayers(Step(Run("B", 12, 10), Pass("A", "B"))));
            float runTime = 10f / DrillTimeline.DefaultRunSpeed;

            Assert.AreEqual(runTime, timeline.TotalDuration, Eps);
            DrillFrame end = timeline.Evaluate(runTime);
            AssertNear(new Vec2(12, 10), end.players["B"]);
            AssertNear(end.players["B"], end.ball);
            Assert.AreEqual("B", end.ballOwnerId);
        }

        [Test]
        public void Run_InterpolatesPosition()
        {
            var timeline = new DrillTimeline(TwoPlayers(Step(Run("B", 12, 10))));
            AssertNear(new Vec2(12, 5), timeline.Evaluate(timeline.TotalDuration / 2f).players["B"]);
            AssertNear(new Vec2(0, 0), timeline.Evaluate(1f).players["A"]);
        }

        [Test]
        public void Dribble_KeepsBallWithPlayer()
        {
            var timeline = new DrillTimeline(TwoPlayers(Step(Dribble("A", 0, 7))));
            DrillFrame mid = timeline.Evaluate(timeline.TotalDuration / 2f);
            Assert.AreEqual("A", mid.ballOwnerId);
            AssertNear(mid.players["A"], mid.ball);
            Assert.AreEqual(7f / DrillTimeline.DefaultDribbleSpeed, timeline.TotalDuration, Eps);
        }

        [Test]
        public void Shot_LeavesBallLooseAtTarget()
        {
            var timeline = new DrillTimeline(TwoPlayers(Step(Shot("A", 0, 20)), Step(Run("B", 12, 5))));
            DrillFrame end = timeline.Evaluate(timeline.TotalDuration);
            Assert.IsNull(end.ballOwnerId);
            AssertNear(new Vec2(0, 20), end.ball);
        }

        [Test]
        public void PassingWithoutTheBall_IsRejected()
        {
            Assert.Throws<DrillFormatException>(() => new DrillTimeline(TwoPlayers(Step(Pass("B", "A")))));
        }

        [Test]
        public void TwoBallActionsInOneStep_AreRejected()
        {
            Drill drill = TwoPlayers(Step(Pass("A", "B"), Dribble("B", 5, 5)));
            Assert.Throws<DrillFormatException>(() => new DrillTimeline(drill));
        }

        [Test]
        public void Evaluate_ClampsOutOfRangeTimes()
        {
            var timeline = new DrillTimeline(TwoPlayers(Step(Run("B", 12, 10))));
            AssertNear(new Vec2(12, 0), timeline.Evaluate(-5f).players["B"]);
            AssertNear(new Vec2(12, 10), timeline.Evaluate(999f).players["B"]);
            AssertNear(new Vec2(12, 0), timeline.Evaluate(float.NaN).players["B"]);
        }

        [Test]
        public void EmptyDrill_HasZeroDurationAndStartPositions()
        {
            var timeline = new DrillTimeline(TwoPlayers());
            Assert.AreEqual(0f, timeline.TotalDuration);
            DrillFrame frame = timeline.Evaluate(0f);
            Assert.AreEqual(-1, frame.stepIndex);
            AssertNear(new Vec2(0, 0), frame.ball);
        }

        [Test]
        public void SampleDrill_HasExpectedTiming()
        {
            var timeline = new DrillTimeline(DrillSerializer.FromJson(SampleJson()));
            Assert.AreEqual(5, timeline.StepCount);

            // Step 1: A (-6,-6) to B (6,-6) = 12 m pass.
            Assert.AreEqual(1f, timeline.GetStepTiming(0).duration, Eps);
            // Step 3: A runs from (-6,-6) to (-2,4); C's pass is stretched to meet the run.
            float run = (float)Math.Sqrt(4 * 4 + 10 * 10) / DrillTimeline.DefaultRunSpeed;
            Assert.AreEqual(run, timeline.GetStepTiming(2).duration, Eps);

            float sum = 0f;
            for (int i = 0; i < timeline.StepCount; i++) sum += timeline.GetStepTiming(i).duration;
            Assert.AreEqual(sum, timeline.TotalDuration, Eps);

            DrillFrame end = timeline.Evaluate(timeline.TotalDuration);
            Assert.IsNull(end.ballOwnerId, "the drill ends with a shot");
            AssertNear(new Vec2(1.2f, 10f), end.ball);
        }
    }
}
