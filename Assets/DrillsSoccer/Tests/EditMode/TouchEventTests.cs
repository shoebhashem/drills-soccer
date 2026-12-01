using System.Linq;
using DrillsSoccer.Core;
using NUnit.Framework;

namespace DrillsSoccer.Tests
{
    public class TouchEventTests
    {
        static DrillTimeline Sample() => new DrillTimeline(DrillSerializer.FromJson(TestDrills.SampleJson()));

        [Test]
        public void Pass_HasAStrikeAndAReceive_WithTheRightFeet()
        {
            DrillTimeline tl = Sample();
            TouchEvent strike = tl.Touches.First(e => e.stepIndex == 0 && e.kind == TouchKind.Strike);
            TouchEvent receive = tl.Touches.First(e => e.stepIndex == 0 && e.kind == TouchKind.Receive);

            Assert.AreEqual("A", strike.playerId);
            Assert.AreEqual(Foot.Right, strike.touch.foot);
            Assert.AreEqual(FootPart.Inside, strike.touch.footPart);
            Assert.AreEqual(0f, strike.time, 0.0001f);

            Assert.AreEqual("B", receive.playerId);
            Assert.AreEqual(Foot.Left, receive.touch.foot);
            DrillTimeline.StepTiming step = tl.GetStepTiming(0);
            Assert.AreEqual(step.End, receive.time, 0.0001f, "the receive happens when the ball arrives");
        }

        [Test]
        public void Touches_AreInTimeOrder_AndCoverEveryBallAction()
        {
            DrillTimeline tl = Sample();
            for (int i = 1; i < tl.Touches.Count; i++) Assert.LessOrEqual(tl.Touches[i - 1].time, tl.Touches[i].time);
            int ballActions = 0;
            for (int s = 0; s < tl.StepCount; s++) if (tl.GetBallAction(s) != null) ballActions++;
            Assert.AreEqual(ballActions, tl.Touches.Count(e => e.kind != TouchKind.Receive));
        }

        [Test]
        public void Dribble_IsHighlightedForItsWholeLength()
        {
            DrillTimeline tl = Sample();
            TouchEvent dribble = tl.Touches.First(e => e.kind == TouchKind.Dribble);
            DrillTimeline.StepTiming step = tl.GetStepTiming(dribble.stepIndex);
            Assert.AreEqual(step.start, dribble.time, 0.0001f);
            Assert.AreEqual(step.duration, dribble.duration, 0.0001f);
            Assert.AreEqual(FootPart.Laces, dribble.touch.footPart);
        }

        [Test]
        public void StepIndexAt_MatchesEvaluate()
        {
            DrillTimeline tl = Sample();
            for (float t = 0f; t <= tl.TotalDuration; t += 0.05f)
                Assert.AreEqual(tl.Evaluate(t).stepIndex, tl.StepIndexAt(t), $"at {t}");
        }
    }
}
