using System.Collections.Generic;
using System.Linq;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using NUnit.Framework;

namespace DrillsSoccer.Tests
{
    /// <summary>The drill editor's rules: ball sides, passes, aiming, snapping, timing and repeating drills.</summary>
    public class DrillEditorTests
    {
        static DrillDoc Empty(DrillArea area = null) => new DrillDoc { id = "t", area = area ?? DrillArea.Box() };

        static DrillAct Pass(DrillItem p, DrillItem q) => new DrillAct { t = DrillAct.Pass, p = p.id, toId = q.id, foot = "R", part = "inside", recv = "R" };

        static void Near(Vec2 expected, Vec2? actual, float tol = 0.01f)
        {
            Assert.IsTrue(actual.HasValue, "no point");
            Assert.AreEqual(expected.x, actual.Value.x, tol, "x");
            Assert.AreEqual(expected.y, actual.Value.y, tol, "y");
        }

        // ---------- Areas ----------

        [Test]
        public void Areas_HaveTheRightSizes_AndGoals()
        {
            DrillArea full = DrillArea.Full(), half = DrillArea.Half(), box = DrillArea.Box();
            Assert.IsTrue(full.HasGoal && full.HasBottomGoal);
            Assert.IsTrue(half.HasGoal && !half.HasBottomGoal);
            Assert.IsTrue(box.HasGoal);
            Assert.AreEqual(22f, box.GoalX, 0.001f, "the goal is in the middle of the penalty area");
            Assert.AreEqual(0.042f * (44f + 6f), box.R, 0.001f);
            Assert.AreEqual(7.32f, DrillArea.Custom(20, 20, 40, 40).GoalW, 0.001f, "goals are never smaller than real ones");
            Assert.LessOrEqual(full.GoalW, 16f);
        }

        [Test]
        public void CustomArea_CoveringThePitch_IsTheFullPitch()
        {
            Assert.AreEqual("full", DrillArea.Custom(0, 0, 68, 105).kind);
            DrillArea c = DrillArea.Custom(12, 62, 56, 100);
            Assert.AreEqual("custom", c.kind);
            Assert.AreEqual(44f, c.W, 0.001f);
            Assert.AreEqual(38f, c.L, 0.001f);
            Assert.AreEqual(62f, c.off, 0.001f);
            Assert.AreEqual(12f, c.xo, 0.001f);
            Assert.IsFalse(c.HasGoal);
        }

        [Test]
        public void ChangingTheArea_KeepsTheDrillsShape()
        {
            DrillDoc d = Empty(DrillArea.Full());
            DrillItem a = d.AddItem(DrillItem.Home, 34f, 52.5f);
            d.steps.Add(new DrillStepDoc { a = { new DrillAct { t = DrillAct.Run, p = a.id, to = new Vec2(68f, 105f) } } });
            d.ChangeArea(DrillArea.Half());
            Assert.AreEqual(34f, a.x, 0.001f);
            Assert.AreEqual(26.25f, a.y, 0.001f);
            Near(new Vec2(68f, 52.5f), d.steps[0].a[0].to);
            Assert.AreEqual("half", d.area.kind);
        }

        // ---------- Items ----------

        [Test]
        public void Labels_AreLetters_NumbersAndGK()
        {
            DrillDoc d = Empty();
            Assert.AreEqual("A", d.AddItem(DrillItem.Home, 1, 1).label);
            Assert.AreEqual("B", d.AddItem(DrillItem.Home, 2, 1).label);
            Assert.AreEqual("1", d.AddItem(DrillItem.Away, 3, 1).label);
            Assert.AreEqual("GK", d.AddItem(DrillItem.Keeper, 4, 1).label);
            Assert.AreEqual("GK2", d.AddItem(DrillItem.Keeper, 5, 1).label);
            Assert.AreEqual("", d.AddItem(DrillItem.Cone, 6, 1).label);
            Assert.AreEqual(6, d.items.Select(x => x.id).Distinct().Count(), "ids are unique");
        }

        [Test]
        public void RemovingAPlayer_RemovesTheirActionsAndTheBall()
        {
            DrillDoc d = Empty();
            DrillItem a = d.AddItem(DrillItem.Home, 5, 5), b = d.AddItem(DrillItem.Home, 15, 5);
            d.ball = new DrillBall { holder = a.id };
            d.steps.Add(new DrillStepDoc { a = { Pass(a, b), new DrillAct { t = DrillAct.Run, p = b.id, to = new Vec2(1, 1) } } });
            d.RemoveItem(a.id);
            Assert.IsNull(d.ball);
            Assert.AreEqual(1, d.steps[0].a.Count);
            d.RemoveItem(b.id);
            Assert.AreEqual(0, d.steps[0].a.Count);
        }

        // ---------- Ball sides and passes ----------

        [Test]
        public void TheBall_SitsOnTheHoldersSide()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10);
            d.ball = new DrillBall { holder = a.id };
            float k = e.R * 1.7f;
            Near(new Vec2(10, 10 + k), e.BallAt(e.StartState()), 0.001f);
            Assert.IsTrue(e.SetSide(a, new Vec2(13, 10.5f), new Vec2(10, 10)));
            Assert.AreEqual("right", a.side);
            Near(new Vec2(10 + k, 10), e.BallAt(e.StartState()), 0.001f);
            Assert.IsFalse(e.SetSide(a, new Vec2(10.1f, 10f), new Vec2(10, 10)), "dropped right on the player keeps the side");
            Assert.AreEqual("right", a.side);
        }

        [Test]
        public void APass_GivesTheBallToTheReceiver_OnTheSideItArrives()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10), b = d.AddItem(DrillItem.Home, 30, 10);
            b.side = "down";
            d.ball = new DrillBall { holder = a.id };
            DrillAct p = Pass(a, b);
            d.steps.Add(new DrillStepDoc { a = { p } });
            DrillState s1 = e.StateAt(1);
            Assert.AreEqual(b.id, s1.holder);
            Assert.AreEqual("down", s1.side, "the receiver's own side when the pass says none");
            p.side = "left";
            s1 = e.StateAt(1);
            Assert.AreEqual("left", s1.side);
            Near(new Vec2(30 - e.R * 1.7f, 10), e.TargetPt(p, s1.pos), 0.001f);
        }

        [Test]
        public void AStep_CanTurnTheBall_ToAnotherSide()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10);
            d.ball = new DrillBall { holder = a.id };
            d.steps.Add(new DrillStepDoc { side = "left" });
            Assert.AreEqual("left", e.StateAt(0).side, "the step's side applies from its start");
            Assert.AreEqual("left", e.StateAt(1).side, "and carries on");
        }

        [Test]
        public void APassByAPlayerWithoutTheBall_IsMarkedAsNotPossible()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10), b = d.AddItem(DrillItem.Home, 30, 10);
            d.ball = new DrillBall { holder = a.id };
            DrillAct wrong = Pass(b, a);
            d.steps.Add(new DrillStepDoc { a = { wrong } });
            DrillState s1 = e.ApplyStep(d.steps[0], e.StateAt(0));
            CollectionAssert.Contains(s1.bad, wrong);
            Assert.AreEqual(a.id, s1.holder);
            StringAssert.Contains("has no ball here", e.Describe(d.steps[0], e.StateAt(0)));
        }

        [Test]
        public void ABallIntoSpace_IsPickedUpByTheClosestPlayer_ButAShotIsNot()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 5), b = d.AddItem(DrillItem.Home, 30, 20);
            d.ball = new DrillBall { holder = a.id };
            d.steps.Add(new DrillStepDoc
            {
                a =
                {
                    new DrillAct { t = DrillAct.Pass, p = a.id, to = new Vec2(30, 15), foot = "R", part = "inside" },
                    new DrillAct { t = DrillAct.Run, p = b.id, to = new Vec2(30, 15.5f) },
                },
            });
            Assert.AreEqual(b.id, e.StateAt(1).holder, "the runner gets onto it");
            d.steps[0].a[0] = new DrillAct { t = DrillAct.Shot, p = a.id, to = new Vec2(30, 15), foot = "R", part = "laces" };
            DrillState s = e.StateAt(1);
            Assert.IsNull(s.holder);
            Near(new Vec2(30, 15), s.ball);
        }

        [Test]
        public void SettingTheBallAction_ReplacesTheOldOne()
        {
            var step = new DrillStepDoc();
            DrillEngine.SetBallAction(step, new DrillAct { t = DrillAct.Pass, p = "a", toId = "b" });
            DrillEngine.SetRun(step, new DrillAct { t = DrillAct.Run, p = "c", to = new Vec2(1, 1) });
            DrillEngine.SetBallAction(step, new DrillAct { t = DrillAct.Shot, p = "a", to = new Vec2(2, 2) });
            Assert.AreEqual(2, step.a.Count);
            Assert.AreEqual(DrillAct.Shot, DrillEngine.BallAction(step).t);
            DrillEngine.SetRun(step, new DrillAct { t = DrillAct.Run, p = "c", to = new Vec2(3, 3), speed = "sprint" });
            Assert.AreEqual(2, step.a.Count);
        }

        // ---------- Aiming ----------

        [Test]
        public void AShotInsideTheGoalMouth_AimsThere_NotAtTheKeeper()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem gk = d.AddItem(DrillItem.Keeper, 22, 29);
            DrillItem a = d.AddItem(DrillItem.Home, 22, 10);
            DrillState s = e.StartState();
            float hw = d.area.GoalW / 2f;
            DrillAim aim = e.AimAt(new Vec2(22 - hw * 0.7f, 30.5f), a.id, s);
            Assert.IsNull(aim.mate);
            Near(new Vec2(22 - hw * 0.7f, 30.8f), aim.goal);
            aim = e.AimAt(new Vec2(22 - hw - e.R * 0.4f, 30.8f), a.id, s);
            Near(new Vec2(22 - hw * 0.85f, 30.8f), aim.goal, 0.001f);
            Assert.AreNotEqual(gk.id, e.AimAt(new Vec2(22, 29), a.id, s).mate?.id, "the keeper is not a team-mate");
        }

        [Test]
        public void APassAimsAtATeamMate_ThenANearbyGoal()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 5), b = d.AddItem(DrillItem.Home, 30, 5);
            d.AddItem(DrillItem.Away, 20, 15);
            DrillState s = e.StartState();
            Assert.AreEqual(b.id, e.AimAt(new Vec2(31, 6), a.id, s).mate.id);
            Assert.IsTrue(e.AimAt(new Vec2(20, 15), a.id, s).IsNone, "never a pass to the other team");
            DrillItem mini = d.AddItem(DrillItem.MiniGoal, 5, 20);
            DrillAim m = e.AimAt(new Vec2(5.5f, 20.5f), a.id, e.StartState());
            Near(new Vec2(5.5f, 20f), m.goal);
            Assert.IsNotNull(mini);
        }

        // ---------- Snapping ----------

        [Test]
        public void ItemsLineUp_InColumnsAndRows()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem c1 = d.AddItem(DrillItem.Cone, 10, 10), c2 = d.AddItem(DrillItem.Cone, 20, 20);
            DrillAlign g = e.AlignSnap(new Vec2(10.5f, 19.6f), null);
            Near(new Vec2(10, 20), g.pt, 0.0001f);
            Assert.AreSame(c1, g.column);
            Assert.AreSame(c2, g.row);
            g = e.AlignSnap(new Vec2(15, 15), null);
            Near(new Vec2(15, 15), g.pt, 0.0001f);
            Assert.IsNull(g.column);
            g = e.AlignSnap(new Vec2(10.2f, 10.2f), c1.id);
            Assert.IsNull(g.column, "an item does not line up with itself");
        }

        [Test]
        public void ARunnerDroppedNearATeamMatesSpot_LandsOnIt()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10), b = d.AddItem(DrillItem.Home, 20, 10);
            Assert.AreSame(b, e.SpotSnap(new Vec2(20.8f, 10.5f), a.id, e.StartState()));
            Assert.IsNull(e.SpotSnap(new Vec2(15, 10), a.id, e.StartState()));
        }

        // ---------- Suggestions ----------

        [Test]
        public void Suggestions_PreferTeamMatesTheBallFaces_AtMostThree_PlusAShot()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 22, 5);
            DrillItem up1 = d.AddItem(DrillItem.Home, 22, 12), up2 = d.AddItem(DrillItem.Home, 15, 15), up3 = d.AddItem(DrillItem.Home, 30, 16), up4 = d.AddItem(DrillItem.Home, 22, 25);
            DrillItem behind = d.AddItem(DrillItem.Home, 22, 1);
            d.AddItem(DrillItem.Away, 22, 8);
            d.ball = new DrillBall { holder = a.id };
            d.steps.Add(new DrillStepDoc());
            List<DrillSuggestion> s = e.Suggestions(0, e.StateAt(0));
            List<string> to = s.Where(x => x.act.t == DrillAct.Pass).Select(x => x.act.toId).ToList();
            Assert.AreEqual(3, to.Count);
            Assert.AreEqual(up1.id, to[0], "closest first");
            CollectionAssert.DoesNotContain(to, behind.id);
            Assert.IsTrue(s.Any(x => x.act.t == DrillAct.Shot), "the goal is close");
            Assert.AreEqual("Pass to B", s[0].label);
            DrillEngine.SetBallAction(d.steps[0], s[0].act);
            Assert.AreEqual(0, e.Suggestions(0, e.StateAt(0)).Count, "no suggestions once the step has a pass");
            Assert.IsNotNull(up2);
            Assert.IsNotNull(up3);
            Assert.IsNotNull(up4);
        }

        // ---------- Words ----------

        [Test]
        public void Describe_SaysWhatHappens_PassesFirst()
        {
            DrillDoc d = Empty();
            var e = new DrillEngine(d);
            DrillItem a = d.AddItem(DrillItem.Home, 10, 5), b = d.AddItem(DrillItem.Home, 30, 5);
            d.ball = new DrillBall { holder = a.id };
            DrillAct p = Pass(a, b);
            p.foot = "L";
            d.steps.Add(new DrillStepDoc { a = { new DrillAct { t = DrillAct.Run, p = a.id, to = new Vec2(20, 20), speed = "sprint" }, p } });
            Assert.AreEqual("A passes to B (left foot, inside), B controls with the right. A sprints.", e.Describe(d.steps[0], e.StateAt(0)));
            p.lift = "cross";
            StringAssert.StartsWith("A crosses to B", e.Describe(d.steps[0], e.StateAt(0)));
            Assert.AreEqual("Nothing happens yet in this step.", e.Describe(new DrillStepDoc(), e.StateAt(0)));
        }

        // ---------- Timing and playback ----------

        [Test]
        public void Timing_EveryActionHasItsOwnSpeed()
        {
            DrillDoc d = Empty(DrillArea.Full());
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10), b = d.AddItem(DrillItem.Home, 10, 52);
            b.side = "down";
            d.ball = new DrillBall { holder = a.id };
            var pb = new DrillPlayback(d);
            DrillState s0 = pb.E.StateAt(0);
            DrillAct pass = Pass(a, b);
            d.steps.Add(new DrillStepDoc { a = { pass } });
            s0 = pb.E.StateAt(0);
            DrillState s1 = pb.E.ApplyStep(d.steps[0], s0);
            float dist = 52f - 10f - d.area.R * 1.7f; // from the ball above A to B (the pass names no side)
            Assert.AreEqual(dist / DrillPlayback.PassSpeed, pb.ActDur(pass, s0, s1), 0.01f);
            pass.lift = "cross";
            Assert.AreEqual(dist / DrillPlayback.CrossSpeed, pb.ActDur(pass, s0, s1), 0.01f);
            var shot = new DrillAct { t = DrillAct.Shot, p = a.id, to = new Vec2(10, 12) };
            Assert.AreEqual(0.45f, pb.ActDur(shot, s0, s1), 0.001f, "a very short ball still takes a moment");
            var jog = new DrillAct { t = DrillAct.Run, p = a.id, to = new Vec2(10, 21), speed = "jog" };
            var sprint = new DrillAct { t = DrillAct.Run, p = a.id, to = new Vec2(10, 24), speed = "sprint" };
            Assert.AreEqual(2f, pb.ActDur(jog, s0, s1), 0.001f);
            Assert.AreEqual(2f, pb.ActDur(sprint, s0, s1), 0.001f);
        }

        [Test]
        public void Timeline_StepsFollowEachOther_WithAShortGap()
        {
            DrillDoc d = DrillSamples.Square();
            var pb = new DrillPlayback(d);
            Assert.AreEqual(4, pb.Steps.Count);
            for (int i = 1; i < 4; i++) Assert.AreEqual(pb.Steps[i - 1].End + DrillPlayback.Gap, pb.Steps[i].t0, 0.0001f);
            foreach (var st in pb.Steps) Assert.GreaterOrEqual(st.d, DrillPlayback.MinStep);
            Assert.AreEqual(pb.Steps[3].End + DrillPlayback.Gap, pb.Total, 0.0001f);
            Assert.AreEqual(2, pb.StepAt(pb.Steps[2].t0 + 0.01f));
            Assert.AreEqual(3, pb.StepAt(pb.Total + 5f));
        }

        [Test]
        public void Frames_PassOnTheGround_CrossInTheAir_ShotLow()
        {
            DrillDoc d = Empty(DrillArea.Full());
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10), b = d.AddItem(DrillItem.Home, 50, 50);
            d.ball = new DrillBall { holder = a.id };
            DrillAct pass = Pass(a, b);
            d.steps.Add(new DrillStepDoc { a = { pass } });

            var pb = new DrillPlayback(d);
            PlayFrame mid = pb.Frame(pb.Steps[0].d / 2f);
            Assert.AreEqual(0f, mid.hop, "a pass stays on the grass");
            Assert.AreEqual(0f, mid.bow.x);
            PlayFrame start = pb.Frame(0.1f);
            Assert.AreEqual(a.id, start.touchId);
            Assert.AreEqual("R · inside", start.touchText);
            PlayFrame end = pb.Frame(pb.Steps[0].End);
            Near(new Vec2(50, 50 + d.area.R * 1.7f), end.ball, 0.01f);
            Assert.AreEqual(b.id, end.touchId, "the receiver's control shows");

            pass.lift = "cross";
            pb = new DrillPlayback(d);
            mid = pb.Frame(pb.Steps[0].d / 2f);
            Assert.Greater(mid.hop, 1f, "a cross is in the air");
            Assert.LessOrEqual(mid.hop, 6f);
            Assert.AreNotEqual(0f, mid.bow.x, "and curves in 2D");

            d.steps[0].a[0] = new DrillAct { t = DrillAct.Shot, p = a.id, to = new Vec2(34, 105.8f), foot = "R", part = "laces" };
            pb = new DrillPlayback(d);
            mid = pb.Frame(pb.Steps[0].d / 2f);
            Assert.Greater(mid.hop, 0f);
            Assert.LessOrEqual(mid.hop, 0.35f);
            Assert.Less(pb.Steps[0].d, 4f, "a shot is fast");
        }

        [Test]
        public void Frames_RunnersMoveSmoothly_AndStopAtTheEnd()
        {
            DrillDoc d = Empty(DrillArea.Full());
            DrillItem a = d.AddItem(DrillItem.Home, 10, 10);
            d.steps.Add(new DrillStepDoc { a = { new DrillAct { t = DrillAct.Run, p = a.id, to = new Vec2(10, 21), speed = "jog" } } });
            var pb = new DrillPlayback(d);
            Assert.AreEqual(2f, pb.Steps[0].d, 0.001f);
            Near(new Vec2(10, 15.5f), pb.Frame(1f).pos[a.id], 0.01f);
            Assert.IsTrue(pb.Frame(1f).moving[a.id]);
            Near(new Vec2(10, 21), pb.Frame(2f).pos[a.id], 0.001f);
            Assert.IsFalse(pb.Frame(2.1f).moving[a.id]);
        }

        [Test]
        public void PassAndFollow_Repeats_WithThePlayersInTheirNewSpots()
        {
            DrillDoc d = DrillSamples.Square();
            var pb = new DrillPlayback(d);
            Dictionary<string, string> perm = pb.NextPerm();
            Assert.IsNotNull(perm, "the square ends as it started, with players swapped round");
            DrillItem A = d.items.First(x => x.label == "A"), E = d.items.First(x => x.label == "E");
            Assert.AreEqual(E.id, perm[A.id], "E is now where A started");
            Assert.AreEqual(5, perm.Values.Distinct().Count());

            pb.Perm = perm;
            PlayFrame f = pb.Frame(0f);
            Near(new Vec2(A.x, A.y), f.pos[E.id], 0.001f);
            StringAssert.StartsWith("E passes to", pb.Caption(0));

            // Two loops later the map follows on from the first one.
            pb.Perm = pb.NextPerm();
            Assert.IsNotNull(pb.Perm);
            Assert.AreEqual(5, pb.Perm.Values.Distinct().Count());
            Assert.AreNotEqual(perm[A.id], pb.Perm[A.id], "the rotation moves on");
        }

        [Test]
        public void ADrillThatDoesNotEndWhereItStarted_StartsFreshEachLoop()
        {
            var pb = new DrillPlayback(DrillSamples.OneTwo());
            Assert.IsNull(pb.NextPerm());
        }

        // ---------- Saving ----------

        [Test]
        public void Drills_SurviveSavingAndLoading()
        {
            var list = DrillSamples.All();
            list[0].items[0].side = "left";
            list[0].steps[0].side = "right";
            string json = DrillJson.ListToJson(list);
            List<DrillDoc> back = DrillJson.ListFromJson(json);
            Assert.AreEqual(2, back.Count);
            Assert.AreEqual(DrillJson.ListToJson(list), DrillJson.ListToJson(back));
            Assert.AreEqual("left", back[0].items[0].side);
            DrillAct shot = back[0].steps[2].a[0];
            Assert.AreEqual(DrillAct.Shot, shot.t);
            Near(new Vec2(19.6f, 30.8f), shot.to);
            Assert.IsNull(back[0].steps[0].a[0].to, "a pass to a player has no point");
        }

        [Test]
        public void ABrokenSave_GivesAnEmptyList()
        {
            Assert.AreEqual(0, DrillJson.ListFromJson("").Count);
            Assert.AreEqual(0, DrillJson.ListFromJson("{not json").Count);
            List<DrillDoc> l = DrillJson.ListFromJson("[{\"id\":\"x\",\"steps\":[{\"a\":[null,{\"t\":\"run\"}]}]}]");
            Assert.AreEqual(1, l.Count);
            Assert.AreEqual("full", l[0].area.kind);
            Assert.AreEqual(0, l[0].steps[0].a.Count, "actions without a player are dropped");
        }

        [Test]
        public void Samples_PlayWithoutProblems()
        {
            foreach (DrillDoc d in DrillSamples.All())
            {
                var pb = new DrillPlayback(d);
                for (int i = 0; i <= d.steps.Count; i++)
                {
                    DrillState s = pb.E.StateAt(i);
                    if (i > 0) Assert.AreEqual(0, pb.E.ApplyStep(d.steps[i - 1], pb.E.StateAt(i - 1)).bad.Count, d.title + " step " + i);
                    Assert.IsNotNull(s);
                }
                for (float t = 0f; t < pb.Total; t += 0.1f)
                {
                    PlayFrame f = pb.Frame(t);
                    Assert.AreEqual(d.items.Count, f.pos.Count);
                    Assert.IsTrue(f.ball.HasValue, d.title + " has a ball at " + t);
                }
            }
        }
    }
}
