using System.Collections.Generic;
using System.Linq;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Boards;
using NUnit.Framework;

namespace DrillsSoccer.Tests
{
    public class BoardTests
    {
        static IEnumerable<TestCaseData> AllFormations()
        {
            foreach (int f in Formations.Formats)
                foreach (string n in Formations.Names(f))
                    yield return new TestCaseData(f, n).SetName($"Formation_{f}_{n}");
        }

        [TestCaseSource(nameof(AllFormations))]
        public void EveryFormation_HasTheRightNumberOfPlayers_AllOnThePitch(int format, string name)
        {
            List<Vec2> shape = Formations.Shape(format, name);
            Assert.AreEqual(format, shape.Count);
            int outfield = name.Split('-').Sum(s => int.Parse(s));
            Assert.AreEqual(format - 1, outfield, "the name's lines add up to the outfield players");
            foreach (Vec2 p in shape)
            {
                Assert.That(p.x, Is.InRange(0.03f, 0.97f));
                Assert.That(p.y, Is.InRange(0.03f, 0.8f), "everyone starts in our part of the pitch");
            }
            var board = new Board(format, name);
            Assert.AreEqual(format, board.Home.Count);
            Assert.AreEqual(format, board.Away.Count);
            Assert.IsTrue(board.Home[0].keeper);
            Assert.AreEqual("GK", board.Home[0].name);
        }

        [Test]
        public void NewBoard_Is11ASide433_WithFiveSubs_AndTheBallOnTheCentreSpot()
        {
            var b = new Board();
            Assert.AreEqual(11, b.State.format);
            Assert.AreEqual("4-3-3", b.State.formation);
            Assert.AreEqual(Board.DefaultBenchSize, b.Bench.Count);
            Assert.AreEqual(12, b.Bench[0].number);
            CollectionAssert.AreEqual(Enumerable.Range(1, 11), b.Home.Select(p => p.number));
            Assert.AreEqual(34f, b.State.ballX, 0.01f);
            Assert.AreEqual(52.5f, b.State.ballY, 0.01f);
            Assert.IsFalse(b.State.showOpponent);
            Assert.IsFalse(b.CanUndo);
        }

        [Test]
        public void Opponents_MirrorOurShape()
        {
            var b = new Board();
            for (int i = 0; i < b.Home.Count; i++)
            {
                Assert.AreEqual(b.Width - b.Home[i].x, b.Away[i].x, 0.01f);
                Assert.AreEqual(b.Length - b.Home[i].y, b.Away[i].y, 0.01f);
            }
        }

        [Test]
        public void ChangingFormation_KeepsNamesAndNumbers_AndMovesPlayers()
        {
            var b = new Board();
            b.SetName("h5", "Sara");
            b.SetNumber("h5", 8);
            float x = b.Find("h9").x, y = b.Find("h9").y;
            b.SetFormation("4-4-2");
            Assert.AreEqual("4-4-2", b.State.formation);
            Assert.AreEqual("Sara", b.Find("h5").name);
            Assert.AreEqual(8, b.Find("h5").number);
            Assert.IsFalse(b.Find("h9").x == x && b.Find("h9").y == y, "player 10 should move to the new shape");
        }

        [Test]
        public void ChangingFormat_GivesTheNewSizeAndPitch()
        {
            var b = new Board();
            b.SetShowOpponent(true);
            b.SetFormat(7);
            Assert.AreEqual(7, b.Home.Count);
            Assert.AreEqual(7, b.Away.Count);
            Assert.AreEqual(40f, b.Width);
            Assert.AreEqual(55f, b.Length);
            Assert.AreEqual(Formations.Default(7), b.State.formation);
            Assert.AreEqual(8, b.Bench[0].number);
            Assert.IsTrue(b.State.showOpponent, "show opponent stays as the coach set it");
            Assert.Throws<System.ArgumentException>(() => b.SetFormat(6));
            Assert.Throws<System.ArgumentException>(() => b.SetFormation("4-3-3"));
        }

        [Test]
        public void MovePlayer_StaysOnOrJustOffThePitch()
        {
            var b = new Board();
            b.MovePlayer("h3", 30f, 40f);
            Assert.AreEqual(30f, b.Find("h3").x);
            Assert.AreEqual(40f, b.Find("h3").y);
            b.MovePlayer("a3", -50f, 500f);
            Assert.AreEqual(-Board.RunOff, b.Find("a3").x);
            Assert.AreEqual(b.Length + Board.RunOff, b.Find("a3").y);
            b.MoveBall(1000f, -1000f);
            Assert.AreEqual(b.Width + Board.RunOff, b.State.ballX);
            Assert.AreEqual(-Board.RunOff, b.State.ballY);
        }

        [Test]
        public void ResetShape_PutsEveryoneBack_AndKeepsNames()
        {
            var b = new Board();
            Vec2 spot = new Vec2(b.Find("h2").x, b.Find("h2").y);
            b.SetName("h2", "Ali");
            b.BeginChange();
            b.MovePlayer("h2", 5f, 90f);
            b.MoveBall(3f, 3f);
            b.ResetShape();
            Assert.AreEqual(spot.x, b.Find("h2").x, 0.001f);
            Assert.AreEqual(spot.y, b.Find("h2").y, 0.001f);
            Assert.AreEqual("Ali", b.Find("h2").name);
            Assert.AreEqual(b.Width / 2f, b.State.ballX, 0.001f);
        }

        [Test]
        public void Undo_StepsBackOneChangeAtATime()
        {
            var b = new Board();
            float x = b.Find("h4").x;
            b.BeginChange();
            b.MovePlayer("h4", 1f, 1f);
            b.MovePlayer("h4", 2f, 2f); // one drag = one undo step
            b.SetFormation("3-5-2");
            Assert.IsTrue(b.Undo());
            Assert.AreEqual("4-3-3", b.State.formation);
            Assert.AreEqual(2f, b.Find("h4").x);
            Assert.IsTrue(b.Undo());
            Assert.AreEqual(x, b.Find("h4").x, 0.001f);
            Assert.IsFalse(b.Undo());
        }

        [Test]
        public void Undo_KeepsAtMostMaxUndoSteps()
        {
            var b = new Board();
            for (int i = 0; i < Board.MaxUndo + 20; i++) b.SetNumber("h1", i % 2 == 0 ? 50 : 51);
            int steps = 0;
            while (b.Undo()) steps++;
            Assert.AreEqual(Board.MaxUndo, steps);
        }

        [Test]
        public void Numbers_AndNames_AreValidated()
        {
            var b = new Board();
            Assert.IsTrue(b.SetNumber("h1", 99));
            Assert.IsFalse(b.SetNumber("h1", 100));
            Assert.IsFalse(b.SetNumber("h1", -1));
            Assert.IsFalse(b.SetNumber("nobody", 5));
            Assert.AreEqual(99, b.Find("h1").number);

            Assert.IsTrue(b.SetName("h1", "  A very long player name indeed  "));
            Assert.AreEqual(18, b.Find("h1").name.Length);
            Assert.IsFalse(b.SetName("h1", "   "), "a blank name is ignored");
            Assert.IsTrue(b.Find("h1").name.StartsWith("A very"));
        }

        [Test]
        public void NearestHome_FindsOurClosestPlayer_WithinTheRadius()
        {
            var b = new Board();
            BoardPlayer p = b.Find("h6");
            Assert.AreEqual("h6", b.NearestHome(p.x + 3f, p.y - 2f, b.SnapRadius).id);
            Assert.IsNull(b.NearestHome(-30f, -30f, b.SnapRadius));
            Assert.GreaterOrEqual(b.SnapRadius, 7f);
            b.SetFormat(5);
            Assert.GreaterOrEqual(b.SnapRadius, 7f, "small pitches still get a generous radius");
        }

        [Test]
        public void SwapSub_PutsTheSubOn_AndThePlayerOnTheBench()
        {
            var b = new Board();
            b.SetName("h9", "Leo");
            float x = b.Find("h9").x;
            Assert.IsTrue(b.SwapSub(1, "h9"));
            Assert.AreEqual(13, b.Find("h9").number);
            Assert.AreEqual("Sub 2", b.Find("h9").name);
            Assert.AreEqual(x, b.Find("h9").x, "the sub takes the player's spot");
            Assert.AreEqual(10, b.Bench[1].number);
            Assert.AreEqual("Leo", b.Bench[1].name);
            Assert.IsFalse(b.SwapSub(1, "a2"), "subs only replace our own players");
            Assert.IsFalse(b.SwapSub(9, "h2"));
            Assert.IsTrue(b.Undo());
            Assert.AreEqual("Leo", b.Find("h9").name);
        }

        [Test]
        public void Bench_AddEditRemove()
        {
            var b = new Board();
            int i = b.AddSub();
            Assert.AreEqual(5, i);
            Assert.AreEqual(17, b.Bench[i].number, "lowest free number from 12");
            Assert.IsTrue(b.SetBench(i, 23, "Mo"));
            Assert.AreEqual(23, b.Bench[i].number);
            Assert.AreEqual("Mo", b.Bench[i].name);
            Assert.IsTrue(b.SetBench(i, -1, "Mohamed"), "a bad number keeps the old one");
            Assert.AreEqual(23, b.Bench[i].number);
            Assert.IsFalse(b.SetBench(i, 23, "Mohamed"), "nothing changed");
            Assert.IsTrue(b.RemoveSub(0));
            Assert.AreEqual(5, b.Bench.Count);
            Assert.IsFalse(b.RemoveSub(10));
        }

        [Test]
        public void Changed_FiresOnEveryChange()
        {
            var b = new Board();
            int n = 0;
            b.Changed += () => n++;
            b.MovePlayer("h1", 3, 3);
            b.SetShowOpponent(true);
            b.SwapSub(0, "h1");
            b.Undo();
            Assert.AreEqual(4, n);
        }

        [Test]
        public void Json_RoundTripsTheWholeBoard()
        {
            var b = new Board();
            b.SetFormat(9);
            b.SetFormation("3-2-3");
            b.SetName("h3", "Nina");
            b.MovePlayer("a2", 12.5f, 20f);
            b.SetShowOpponent(true);
            b.AddSub();
            Board back = Board.FromJson(b.ToJson());
            Assert.AreEqual(b.ToJson(), back.ToJson());
            Assert.AreEqual("Nina", back.Find("h3").name);
            Assert.AreEqual(9, back.Home.Count);
            Assert.AreEqual(6, back.Bench.Count);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{\"version\":1,\"format\":6,\"formation\":\"4-3-3\"}")]
        [TestCase("{\"version\":1,\"format\":11,\"formation\":\"4-3-3\",\"home\":[],\"away\":[],\"bench\":[]}")]
        [TestCase("{\"version\":99}")]
        public void FromJson_WithABadSave_GivesAFreshBoard(string json)
        {
            Board b = Board.FromJson(json);
            Assert.AreEqual(11, b.Home.Count);
            Assert.AreEqual("4-3-3", b.State.formation);
        }

        [Test]
        public void PositionLabels_ReadLikeACoachWould()
        {
            var b = new Board();
            CollectionAssert.AreEqual(new[] { "GK", "LB", "CB", "CB", "RB", "CM", "CM", "CM", "LW", "ST", "RW" },
                b.Home.Select(p => p.name));
        }
    }
}
