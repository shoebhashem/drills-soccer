using DrillsSoccer.Core;
using NUnit.Framework;
using static DrillsSoccer.Tests.TestDrills;

namespace DrillsSoccer.Tests
{
    public class DrillSerializerTests
    {
        [Test]
        public void SampleDrill_LoadsAndIsValid()
        {
            Drill drill = DrillSerializer.FromJson(SampleJson());

            Assert.AreEqual(DrillSerializer.CurrentFormatVersion, drill.formatVersion);
            Assert.AreEqual("official-passing-triangle", drill.id);
            Assert.AreEqual(4, drill.setup.players.Count);
            Assert.AreEqual(5, drill.steps.Count);
            Assert.AreEqual("A", drill.setup.ball.ownerId);
            Assert.IsEmpty(DrillSerializer.Validate(drill));
        }

        [Test]
        public void SampleDrill_ReadsFootAndFootPart()
        {
            Drill drill = DrillSerializer.FromJson(SampleJson());
            DrillAction pass = drill.steps[2].actions[1];

            Assert.AreEqual(ActionType.Pass, pass.type);
            Assert.AreEqual(Foot.Left, pass.touch.foot);
            Assert.AreEqual(FootPart.Outside, pass.touch.footPart);
            Assert.AreEqual(Foot.Right, pass.receive.foot);
            Assert.AreEqual(FootPart.Inside, pass.receive.footPart);
            Assert.AreEqual(FieldObjectType.Goal, drill.setup.objects[3].type);
        }

        [Test]
        public void RoundTrip_IsStable()
        {
            string once = DrillSerializer.ToJson(DrillSerializer.FromJson(SampleJson()));
            string twice = DrillSerializer.ToJson(DrillSerializer.FromJson(once));
            Assert.AreEqual(once, twice);
        }

        [Test]
        public void ToJson_WritesReadableEnumsAndVersion()
        {
            Drill drill = TwoPlayers(Step(Pass("A", "B")));
            drill.steps[0].actions[0].touch = new Touch { foot = Foot.Left, footPart = FootPart.Laces };
            string json = DrillSerializer.ToJson(drill);

            StringAssert.Contains("\"formatVersion\": 1", json);
            StringAssert.Contains("\"type\": \"pass\"", json);
            StringAssert.Contains("\"foot\": \"left\"", json);
            StringAssert.Contains("\"footPart\": \"laces\"", json);
            StringAssert.Contains("\"team\": \"home\"", json);
        }

        [Test]
        public void MissingFormatVersion_IsRejected()
        {
            var e = Assert.Throws<DrillFormatException>(() => DrillSerializer.FromJson("{\"id\":\"x\",\"title\":\"x\"}"));
            StringAssert.Contains("formatVersion", e.Message);
        }

        [Test]
        public void NewerFormatVersion_IsRejectedWithUpdateHint()
        {
            string json = SampleJson().Replace("\"formatVersion\": 1", "\"formatVersion\": 99");
            var e = Assert.Throws<DrillFormatException>(() => DrillSerializer.FromJson(json));
            StringAssert.Contains("update", e.Message);
        }

        [Test]
        public void UnknownFields_AreIgnored()
        {
            string json = SampleJson().Replace("\"formatVersion\": 1,", "\"formatVersion\": 1, \"somethingNew\": {\"a\": 1},");
            Assert.DoesNotThrow(() => DrillSerializer.FromJson(json));
        }

        [Test]
        public void MalformedJson_IsRejected()
        {
            Assert.Throws<DrillFormatException>(() => DrillSerializer.FromJson("{ not json"));
            Assert.Throws<DrillFormatException>(() => DrillSerializer.FromJson(""));
        }

        [Test]
        public void UnknownEnumValue_IsRejected()
        {
            string json = SampleJson().Replace("\"footPart\": \"inside\"", "\"footPart\": \"elbow\"");
            Assert.Throws<DrillFormatException>(() => DrillSerializer.FromJson(json));
        }

        [Test]
        public void Validate_FindsDuplicatePlayerIds()
        {
            Drill drill = TwoPlayers();
            drill.setup.players[1].id = "A";
            CollectionAssert.IsNotEmpty(DrillSerializer.Validate(drill));
        }

        [Test]
        public void Validate_FindsUnknownReceiverAndSelfPass()
        {
            Assert.IsNotEmpty(DrillSerializer.Validate(TwoPlayers(Step(Pass("A", "Z")))));
            Assert.IsNotEmpty(DrillSerializer.Validate(TwoPlayers(Step(Pass("A", "A")))));
        }

        [Test]
        public void Validate_FindsTwoActionsForOnePlayerInAStep()
        {
            Assert.IsNotEmpty(DrillSerializer.Validate(TwoPlayers(Step(Pass("A", "B"), Run("A", 1, 1)))));
        }

        [Test]
        public void Validate_FindsEmptyStepAndBadBallOwner()
        {
            Assert.IsNotEmpty(DrillSerializer.Validate(TwoPlayers(Step())));
            Drill drill = TwoPlayers();
            drill.setup.ball.ownerId = "nobody";
            Assert.IsNotEmpty(DrillSerializer.Validate(drill));
        }

        [Test]
        public void Validate_AcceptsDrillWithNoSteps()
        {
            Assert.IsEmpty(DrillSerializer.Validate(TwoPlayers()));
        }
    }
}
