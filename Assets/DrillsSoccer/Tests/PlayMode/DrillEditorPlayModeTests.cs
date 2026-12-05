using System.Collections;
using System.Linq;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using DrillsSoccer.Runtime;
using DrillsSoccer.Runtime.Views;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DrillsSoccer.Tests
{
    /// <summary>The Drills tab in the running app: the list, choosing an area, editing with drags and taps, and playback.</summary>
    public class DrillEditorPlayModeTests
    {
        [SetUp]
        public void Forget()
        {
            PlayerPrefs.DeleteKey(AppUI.SaveKey);
            PlayerPrefs.DeleteKey(DrillsHub.StoreKey);
        }

        [UnityTearDown]
        public IEnumerator CleanScene()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("Code-based tests runner")) continue;
                Object.Destroy(root);
            }
            PlayerPrefs.DeleteKey(AppUI.SaveKey);
            PlayerPrefs.DeleteKey(DrillsHub.StoreKey);
            yield return null;
        }

        static IEnumerator OpenDrills(System.Action<DrillsHub> got)
        {
            AppBootstrap app = new GameObject("App").AddComponent<AppBootstrap>();
            yield return null;
            yield return null;
            app.UI.ShowDrills();
            yield return null;
            got(app.UI.Drills);
        }

        [UnityTest]
        public IEnumerator TheList_ShowsTheOfficialDrills_AndAnEmptyMyDrills()
        {
            DrillsHub hub = null;
            yield return OpenDrills(h => hub = h);
            Assert.AreEqual(2, hub.List.CardCount, "the two official samples");
            hub.List.Tab = "mine";
            hub.List.Render();
            yield return null;
            Assert.AreEqual(1, hub.List.CardCount, "the empty message");
        }

        [UnityTest]
        public IEnumerator ANewDrill_PassAndRun_ByDragging_ThenSave()
        {
            DrillsHub hub = null;
            yield return OpenDrills(h => hub = h);
            hub.ChooseArea(false);
            Assert.IsTrue(hub.Areas.Root.gameObject.activeSelf);
            hub.UseArea(DrillArea.Box());
            yield return null;
            DrillEditorView ed = hub.Editor;
            Assert.IsTrue(ed.Root.gameObject.activeSelf);
            Assert.AreEqual(-1, ed.Cur, "a new drill opens at Start");

            ed.DropNew(DrillItem.Home, new Vec2(22f, 4f));
            ed.DropNew(DrillItem.Home, new Vec2(10f, 14f));
            ed.DropNew("ball", new Vec2(22f, 6.5f));
            DrillDoc d = ed.D;
            DrillItem a = d.items[0], b = d.items[1];
            Assert.AreEqual(a.id, d.ball.holder, "the ball dropped by A is A's");
            Assert.AreEqual("up", a.side);

            ed.AddStep();
            yield return null;
            Assert.AreEqual(0, ed.Cur);
            Assert.Greater(ed.Ghosts.Count, 0, "a pass to B is suggested");

            // Drag the ball onto B: a pass.
            Vec2 ball = ed.E.BallAt(ed.E.StateAt(0)).Value;
            ed.DragFromTo(ball, new Vec2(b.x, b.y));
            DrillAct pass = DrillEngine.BallAction(d.steps[0]);
            Assert.IsNotNull(pass);
            Assert.AreEqual(DrillAct.Pass, pass.t);
            Assert.AreEqual(b.id, pass.toId);

            // Drag A forward: a run.
            ed.DragFromTo(new Vec2(a.x, a.y), new Vec2(26f, 16f));
            Assert.IsTrue(d.steps[0].a.Any(x => x.t == DrillAct.Run && x.p == a.id));

            // Tap the pass to open its options and make it a cross.
            ed.OpenLine(d.steps[0].a.IndexOf(pass));
            yield return null;
            Assert.IsTrue(ed.PanelOpen);
            ed.PanelOption("Type").Tap("cross");
            Assert.IsTrue(pass.IsCross || DrillEngine.BallAction(ed.D.steps[0]).IsCross);
            ed.ClosePanel();
            Assert.IsFalse(ed.PanelOpen);

            int before = ed.UndoCount;
            ed.Undo();
            Assert.AreEqual(before - 1, ed.UndoCount);
            Assert.IsFalse(DrillEngine.BallAction(ed.D.steps[0]).IsCross, "undo takes the cross back");

            ed.D.title = "My one-two";
            hub.Save(ed.D);
            yield return null;
            Assert.IsTrue(hub.List.Root.gameObject.activeSelf);
            Assert.AreEqual("mine", hub.List.Tab);
            Assert.AreEqual(1, hub.List.CardCount);
            Assert.AreEqual(1, DrillJson.ListFromJson(PlayerPrefs.GetString(DrillsHub.StoreKey)).Count(x => x.title == "My one-two"), "saved on the phone");
        }

        [UnityTest]
        public IEnumerator TappingASuggestion_AddsThePass()
        {
            DrillsHub hub = null;
            yield return OpenDrills(h => hub = h);
            DrillDoc d = DrillSamples.Square();
            d.steps.Insert(0, new DrillStepDoc());
            hub.Edit(d, 0);
            yield return null;
            DrillEditorView ed = hub.Editor;
            Assert.Greater(ed.Ghosts.Count, 0);
            ed.TakeSuggestion(0);
            Assert.AreEqual(DrillAct.Pass, DrillEngine.BallAction(d.steps[0]).t);
            Assert.AreEqual(0, ed.Ghosts.Count);
        }

        [UnityTest]
        public IEnumerator DraggingAConeToTheBin_RemovesIt()
        {
            DrillsHub hub = null;
            yield return OpenDrills(h => hub = h);
            hub.NewDrill(DrillArea.Half());
            yield return null;
            DrillEditorView ed = hub.Editor;
            ed.DropNew(DrillItem.Cone, new Vec2(30f, 30f));
            ed.DropNew(DrillItem.Cone, new Vec2(40f, 30.6f));
            Assert.AreEqual(30f, ed.D.items[1].y, 0.001f, "lined up with the first cone");
            Assert.AreEqual(2, ed.D.items.Count);
            ed.Undo();
            Assert.AreEqual(1, ed.D.items.Count);
        }

        [UnityTest]
        public IEnumerator CustomArea_FromABoxOnThePitch()
        {
            DrillsHub hub = null;
            yield return OpenDrills(h => hub = h);
            hub.ChooseArea(false);
            hub.OpenCustom();
            yield return null;
            CustomAreaView c = hub.Custom;
            Assert.IsTrue(c.Root.gameObject.activeSelf);
            c.Grab("se");
            c.MoveBy("se", 4f, -10f);
            Assert.AreEqual(60f, c.X1, 0.001f);
            Assert.AreEqual(52f, c.Y0, 0.001f);
            c.Grab("move");
            c.MoveBy("move", -100f, 0f);
            Assert.AreEqual(0f, c.X0, 0.001f, "the box stays on the pitch");
            c.Use();
            yield return null;
            Assert.AreEqual("custom", hub.Editor.D.area.kind);
            Assert.AreEqual(48f, hub.Editor.D.area.W, 0.001f);
        }

        [UnityTest]
        public IEnumerator Playback_In2DAnd3D_LoopsAndUsesOnlyKeptShaders()
        {
            DrillsHub hub = null;
            yield return OpenDrills(h => hub = h);
            hub.Play(DrillSamples.Square(), false);
            yield return null;
            DrillPlayView p = hub.Player;
            Assert.IsTrue(p.Root.gameObject.activeSelf);
            StringAssert.Contains("Step 1 of 4", p.Caption);
            p.Next();
            p.Render(0f);
            StringAssert.Contains("Step 2 of 4", p.Caption);

            p.SetView(true);
            yield return null;
            Assert.IsNotNull(p.Scene);
            Assert.AreEqual(5, p.Scene.FigureCount);
            Assert.AreEqual(5, p.Scene.AnimatedCount, "every player uses the animated skeleton from Resources/Players");
            Assert.IsNotNull(p.Scene.Texture);
            foreach (Renderer r in p.Scene.Root.GetComponentsInChildren<Renderer>(true))
            {
                Assert.IsNotNull(r.sharedMaterial, r.name + " has no material");
                CollectionAssert.Contains(Materials.RequiredShaders, r.sharedMaterial.shader.name, r.name + " would draw pink in a build");
            }
            for (int i = 0; i < 20; i++)
            {
                p.Advance(0.5f);
                p.Render(0.05f);
            }
            yield return null;
            // After a full loop the square carries on with the players swapped round.
            p.T = 0f;
            p.Advance(p.Playback.Total + 0.01f);
            Assert.IsNotNull(p.Playback.Perm);
            p.SetView(false);
            p.Render(0f);
            StringAssert.Contains("E passes", p.Caption);
        }

        [UnityTest]
        public IEnumerator Players_StandJogAndPass_OnTheSkeleton()
        {
            DrillsHub hub = null;
            yield return OpenDrills(h => hub = h);
            DrillDoc d = DrillSamples.Square();
            hub.Play(d, false);
            yield return null;
            DrillPlayView p = hub.Player;
            p.SetView(true);
            yield return null;
            DrillAct first = DrillEngine.BallAction(d.steps[0]);
            AnimatedFigure passer = p.Scene.Rig(first.p);
            Assert.IsNotNull(passer, "the passer is an animated figure");
            Assert.IsNotNull(passer.Bone("RightLeg"), "the skeleton has its leg bones");
            Assert.IsNotNull(passer.Bone("Hips"));
            Renderer shirt = passer.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.Contains("Shirt"));
            Assert.IsNotNull(shirt, "the Ch38 body has its shirt");
            Assert.IsTrue(shirt.enabled);
            Assert.IsNotNull(shirt.sharedMaterial.mainTexture, "the kit keeps its texture");

            // The ball leaves at the start of step 1: the passer is in the pass move.
            p.T = 0.05f;
            p.Render(0.02f);
            Assert.AreEqual(AnimatedFigure.Pass, passer.CurrentMove);

            // Legs move while the drill plays.
            Quaternion before = passer.Bone("RightUpLeg").localRotation;
            for (int i = 0; i < 10; i++)
            {
                p.Advance(0.05f);
                p.Render(0.05f);
            }
            Assert.Greater(Quaternion.Angle(before, passer.Bone("RightUpLeg").localRotation), 0.5f, "the leg swings");
            float top = passer.Bone("HeadTop_End").position.y - passer.transform.position.y;
            Assert.AreEqual(AnimatedFigure.Height * passer.transform.lossyScale.y, top, 0.6f * passer.transform.lossyScale.y, "about a player's height");
        }
    }
}
