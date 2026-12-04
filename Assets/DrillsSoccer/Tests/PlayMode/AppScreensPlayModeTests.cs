using System.Collections;
using System.IO;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Boards;
using DrillsSoccer.Runtime;
using DrillsSoccer.Runtime.Views;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DrillsSoccer.Tests
{
    public class AppScreensPlayModeTests
    {
        const string SamplePath = "Assets/DrillsSoccer/Tests/Data/sample-passing-triangle.json";

        [SetUp]
        public void ForgetSavedBoard()
        {
            PlayerPrefs.DeleteKey(AppUI.SaveKey);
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
            yield return null;
        }

        static IEnumerator StartApp(System.Action<AppBootstrap> got)
        {
            AppBootstrap app = new GameObject("App").AddComponent<AppBootstrap>();
            yield return null;
            yield return null; // let the canvas scaler settle
            got(app);
        }

        [UnityTest]
        public IEnumerator SampleDrill_UsesOnlyShadersTheBuildKeeps()
        {
            var player = new GameObject("TestDrillPlayer").AddComponent<DrillPlayer>();
            player.LoadJson(File.ReadAllText(SamplePath));
            player.Seek(player.Timeline.TotalDuration / 2f);
            yield return null;
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
            {
                Assert.IsNotNull(r.sharedMaterial, $"{r.name} has no material");
                CollectionAssert.Contains(Materials.RequiredShaders, r.sharedMaterial.shader.name,
                    $"{r.name} uses '{r.sharedMaterial.shader.name}', which the build may strip (pink)");
            }
        }

        [UnityTest]
        public IEnumerator Loop_StartsTheDrillAgain()
        {
            var player = new GameObject("TestDrillPlayer").AddComponent<DrillPlayer>();
            player.loop = true;
            player.LoadJson(File.ReadAllText(SamplePath));
            player.Advance(player.Timeline.TotalDuration + 1f);
            Assert.IsTrue(player.IsFinished);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!player.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(player.IsPlaying, "did not loop");
            Assert.Less(player.CurrentTime, 1f);
        }

        [UnityTest]
        public IEnumerator App_OpensOnTheBoard_With11Players()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            Assert.IsTrue(app.UI.BoardView.Root.gameObject.activeSelf);
            Assert.IsFalse(app.UI.DrillsVisible);
            Assert.AreEqual(11, app.UI.BoardView.VisibleMarkerCount);
            Assert.AreEqual(1f, app.UI.BoardView.Zoom);
            Assert.IsFalse(app.UI.BoardView.FitVisible, "Fit only shows when zoomed in");

            app.Board.SetShowOpponent(true);
            Assert.AreEqual(22, app.UI.BoardView.VisibleMarkerCount);
            app.Board.SetFormat(7);
            yield return null;
            Assert.AreEqual(14, app.UI.BoardView.VisibleMarkerCount);
            app.Board.SetShowOpponent(false);
            Assert.AreEqual(7, app.UI.BoardView.VisibleMarkerCount);
        }

        [UnityTest]
        public IEnumerator Markers_SitWhereTheBoardSays()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            BoardView view = app.UI.BoardView;
            BoardPlayer p = app.Board.Find("h9");
            Vector2 m = view.ScreenToMetres(view.MarkerScreenPosition("h9"));
            Assert.AreEqual(p.x, m.x, 0.1f);
            Assert.AreEqual(p.y, m.y, 0.1f);
        }

        [UnityTest]
        public IEnumerator DroppingASubNearAPlayer_AtFit_SwapsThem()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            BoardView view = app.UI.BoardView;
            Assert.AreEqual(1f, view.Zoom);

            // Not on the marker: 4 m to its right, the kind of miss a finger makes at Fit.
            Vector2 near = view.MarkerScreenPosition("h9") + new Vector2(4f * view.PointsPerMetre * AppUI.Scale, 0f);
            Assert.AreEqual("h9", view.TargetAt(near)?.id);
            Assert.IsTrue(view.DropSubAt(0, near));
            Assert.AreEqual(12, app.Board.Find("h9").number);
            Assert.AreEqual(10, app.Board.Bench[0].number);
            yield return null;
            Assert.AreEqual("12", view.MarkerNumberText("h9"));

            // Far from everyone (off the pitch): nothing happens.
            Assert.IsFalse(view.DropSubAt(0, new Vector2(1f, 1f)));
        }

        [UnityTest]
        public IEnumerator Zoom_ShowsFit_AndFitGoesBack()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            BoardView view = app.UI.BoardView;
            Vector2 before = view.MarkerScreenPosition("h5");
            view.ZoomAround(view.MarkerScreenPosition("h5"), 2.5f);
            Assert.AreEqual(2.5f, view.Zoom, 0.001f);
            Assert.IsTrue(view.FitVisible);
            Assert.Less(Vector2.Distance(before, view.MarkerScreenPosition("h5")), 2f, "zoom keeps the point under the fingers");
            view.SetZoom(10f);
            Assert.AreEqual(BoardView.MaxZoom, view.Zoom);
            view.FitToPitch();
            Assert.AreEqual(1f, view.Zoom);
            Assert.IsFalse(view.FitVisible);
            Assert.Less(Vector2.Distance(before, view.MarkerScreenPosition("h5")), 0.5f);
        }

        [UnityTest]
        public IEnumerator EditingInPlace_ChangesNumberAndName()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            BoardView view = app.UI.BoardView;

            view.EditInline("h1", false);
            Assert.IsTrue(view.IsEditing);
            view.TypeInEditor("7");
            Assert.IsFalse(view.IsEditing);
            Assert.AreEqual(7, app.Board.Find("h1").number);
            Assert.AreEqual("7", view.MarkerNumberText("h1"));

            view.EditInline("h1", true);
            view.TypeInEditor("Kim");
            Assert.AreEqual("Kim", app.Board.Find("h1").name);

            view.EditBench(2);
            Assert.IsTrue(view.IsEditing);
            view.TypeInEditor("Jo");
            Assert.AreEqual("Jo", app.Board.Bench[2].name);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Board_IsSaved_AndComesBackNextTime()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            app.Board.SetFormat(9);
            app.Board.SetName("h2", "Noor");
            app.UI.SaveNow();
            Board loaded = AppUI.LoadBoard();
            Assert.AreEqual(9, loaded.Home.Count);
            Assert.AreEqual("Noor", loaded.Find("h2").name);
        }

        [UnityTest]
        public IEnumerator DrillsTab_ShowsTheDrillsList_AndBack()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            app.UI.ShowDrills();
            Assert.IsTrue(app.UI.DrillsVisible);
            Assert.IsTrue(app.UI.Drills.List.Root.gameObject.activeSelf);
            Assert.IsFalse(app.UI.BoardView.Root.gameObject.activeSelf);
            Assert.IsTrue(app.UI.TabBarVisible);
            app.UI.ShowBoard();
            Assert.IsFalse(app.UI.DrillsVisible);
            Assert.IsTrue(app.UI.BoardView.Root.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator TheBoard_IsCalledFormationBoard()
        {
            AppBootstrap app = null;
            yield return StartApp(a => app = a);
            bool found = false;
            foreach (Text t in app.UI.GetComponentsInChildren<Text>(true))
                if (t.text == "Formation board") found = true;
            Assert.IsTrue(found);
            CollectionAssert.DoesNotContain(System.Array.ConvertAll(app.UI.GetComponentsInChildren<Text>(true), t => t.text), "Board");
        }
    }
}
