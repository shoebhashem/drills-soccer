using System.Collections;
using DrillsSoccer.Core;
using DrillsSoccer.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DrillsSoccer.Tests
{
    public class AppScreensPlayModeTests
    {
        [UnityTearDown]
        public IEnumerator CleanScene()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("Code-based tests runner")) continue;
                Object.Destroy(root);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryOfficialDrill_UsesOnlyShadersTheBuildKeeps()
        {
            var player = new GameObject("TestDrillPlayer").AddComponent<DrillPlayer>();
            foreach (Drill d in OfficialDrills.LoadAll())
            {
                player.Load(d);
                player.Seek(player.Timeline.TotalDuration / 2f);
                yield return null;
                foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
                {
                    Assert.IsNotNull(r.sharedMaterial, $"{d.id}: {r.name} has no material");
                    CollectionAssert.Contains(Materials.RequiredShaders, r.sharedMaterial.shader.name,
                        $"{d.id}: {r.name} uses '{r.sharedMaterial.shader.name}', which the build may strip (pink)");
                }
            }
        }

        [UnityTest]
        public IEnumerator Library_ShowsAllDrills_AndFiltersByCategory()
        {
            AppBootstrap app = new GameObject("App").AddComponent<AppBootstrap>();
            yield return null;
            Assert.AreEqual(6, app.Drills.Count);
            Assert.AreEqual(6, app.UI.Library.VisibleCardCount);
            app.UI.Library.SetFilter("Finishing");
            Assert.AreEqual(2, app.UI.Library.VisibleCardCount);
            app.UI.Library.SetFilter("All");
            Assert.AreEqual(6, app.UI.Library.VisibleCardCount);
        }

        [UnityTest]
        public IEnumerator OpeningADrill_PlaysIt_AndBackReturnsToTheLibrary()
        {
            AppBootstrap app = new GameObject("App").AddComponent<AppBootstrap>();
            yield return null;
            DrillPlayer player = Object.FindAnyObjectByType<DrillPlayer>();

            app.UI.OpenDrill(app.Drills[2]);
            Assert.IsTrue(app.UI.Viewer.IsVisible);
            Assert.IsFalse(app.UI.Library.Root.gameObject.activeSelf);
            Assert.AreEqual(app.Drills[2].id, player.Timeline.Drill.id);
            Assert.IsTrue(player.IsPlaying);
            float before = player.CurrentTime;
            for (int i = 0; i < 5; i++) yield return null;
            Assert.Greater(player.CurrentTime, before, "the drill does not play");

            app.UI.ShowLibrary();
            Assert.IsFalse(app.UI.Viewer.IsVisible);
            Assert.IsTrue(app.UI.Library.Root.gameObject.activeSelf);
            Assert.IsFalse(player.IsPlaying);
        }

        [UnityTest]
        public IEnumerator Loop_StartsTheDrillAgain()
        {
            var player = new GameObject("TestDrillPlayer").AddComponent<DrillPlayer>();
            player.loop = true;
            player.Load(OfficialDrills.LoadAll()[0]);
            player.Advance(player.Timeline.TotalDuration + 1f);
            Assert.IsTrue(player.IsFinished);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!player.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(player.IsPlaying, "did not loop");
            Assert.Less(player.CurrentTime, 1f);
        }
    }
}
