// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    public sealed class ForgeActivityAnimationTests
    {
        /// <summary>The animation advances only for active work, stops immediately and starts fresh for another operation.</summary>
        [Test]
        public void WorkTransitionsControlFrameTimingAndIdleDoesNotRepaint()
        {
            var animation = new ForgeActivityAnimation();
            Assert.That(animation.Advance(false, 100), Is.False);
            Assert.That(animation.Advance(true, 100), Is.True);
            Assert.That(animation.Frame, Is.Zero);
            Assert.That(animation.Advance(true, 100.04), Is.False, "Unchanged frames should not repaint.");
            Assert.That(animation.Advance(true, 100.1), Is.True);
            Assert.That(animation.Frame, Is.EqualTo(1));
            animation.Advance(true, 102);
            Assert.That(animation.Frame, Is.Zero, "The two-second cycle must loop.");
            Assert.That(animation.Advance(false, 102.1), Is.True);
            Assert.That(animation.Frame, Is.Zero);
            Assert.That(animation.Advance(false, 1000), Is.False);
            animation.Advance(true, 1000);
            Assert.That(animation.Frame, Is.Zero, "A new operation must restart the animation.");
            animation.Reset();
            Assert.That(animation.IsWorking, Is.False);
            Assert.That(animation.Frame, Is.Zero);
        }

        /// <summary>Every exported GIF frame maps to exactly one atlas tile without crossing its edges.</summary>
        [Test]
        public void AtlasFramesCoverAllTilesInReadingOrder()
        {
            var frames = Enumerable.Range(0, ForgeActivityAnimation.FrameCount).Select(ForgeActivityAnimation.FrameUv).ToArray();
            Assert.That(frames.Distinct().Count(), Is.EqualTo(24));
            Assert.That(frames[0], Is.EqualTo(new Rect(0, .75f, 1f / 6, .25f)));
            Assert.That(frames[23], Is.EqualTo(new Rect(5f / 6, 0, 1f / 6, .25f)));
            Assert.That(frames.All(rect => rect.xMin >= 0 && rect.yMin >= 0 && rect.xMax <= 1 && rect.yMax <= 1), Is.True);
        }

        /// <summary>The renamed real dashboard uses the idle image, advances the working atlas and stops after work ends.</summary>
        [UnityTest]
        public IEnumerator DashboardShowsOutlinedIdleAndWorkingAtlasAndReleasesObservers()
        {
            int observers = BuildForgeStatus.ObserverCount;
            BrickManagerWindow window = null;
            bool working = false;
            bool? drawnWorking = null;
            int firstFrame = -1, nextFrame = -1;
            Texture2D texture = null;
            try
            {
                BrickManagerWindow.Open();
                window = EditorWindow.GetWindow<BrickManagerWindow>();
                window.position = new Rect(30, 30, 720, 900);
                window.ActivityForTests = () => working ? "Test operation" : null;
                window.FurnaceAnimationDrawnForTests = (rect, image, frame, animated) =>
                {
                    drawnWorking = animated;
                    texture = image;
                    if (animated) { if (firstFrame < 0) firstFrame = frame; else if (frame != firstFrame) nextFrame = frame; }
                };
                window.Show();
                for (int attempt = 0; attempt < 120 && drawnWorking != false; attempt++) { window.Repaint(); yield return null; }
                Assert.That(window.titleContent.text, Is.EqualTo("Game Forge God"));
                Assert.That(drawnWorking, Is.False);
                Assert.That(texture, Is.Not.Null);
                Assert.That(texture.name, Is.EqualTo("ForgeFurnaceIdle"));
                Assert.That(texture.width, Is.EqualTo(256));

                working = true;
                for (int attempt = 0; attempt < 180 && nextFrame < 0; attempt++) { window.Repaint(); yield return null; }
                Assert.That(drawnWorking, Is.True);
                Assert.That(nextFrame, Is.GreaterThanOrEqualTo(0), "Active work must visibly advance its frame.");
                Assert.That(texture.name, Is.EqualTo("ForgeFurnaceWorking"));
                Assert.That(texture.width, Is.EqualTo(1536));
                Assert.That(texture.height, Is.EqualTo(1024));

                working = false;
                for (int attempt = 0; attempt < 120 && drawnWorking != false; attempt++) { window.Repaint(); yield return null; }
                Assert.That(drawnWorking, Is.False);
                Assert.That(texture.name, Is.EqualTo("ForgeFurnaceIdle"));
            }
            finally
            {
                if (window) window.Close();
                Assert.That(BuildForgeStatus.ObserverCount, Is.EqualTo(observers), "Closing the dashboard must release its observer.");
            }
        }

        /// <summary>An already-open dashboard recovers missing imported images without owning their lifetime.</summary>
        [UnityTest]
        public IEnumerator DashboardRecoversTexturesMissingDuringPackageImport()
        {
            var idle = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.geurts.gameforge.god/Editor/Art/ForgeFurnaceIdle.png");
            var workingAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.geurts.gameforge.god/Editor/Art/ForgeFurnaceWorking.png");
            Assert.That(idle, Is.Not.Null);
            Assert.That(workingAtlas, Is.Not.Null);
            BrickManagerWindow window = null;
            Texture2D drawn = null;
            bool working = false;
            try
            {
                BrickManagerWindow.Open();
                window = EditorWindow.GetWindow<BrickManagerWindow>();
                window.ActivityForTests = () => working ? "Texture recovery test" : null;
                window.FurnaceDrawnForTests = (rect, image) => drawn = image;
                // Reproduce the cached-null state when OnEnable runs before the package image imports finish.
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(BrickManagerWindow).GetField("_furnace", fields).SetValue(window, null);
                typeof(BrickManagerWindow).GetField("_workingFurnace", fields).SetValue(window, null);
                double deadline = EditorApplication.timeSinceStartup + 4;
                while (drawn != idle && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                Assert.That(drawn, Is.SameAs(idle), "Recover the original imported idle asset without reopening the window.");
                working = true;
                deadline = EditorApplication.timeSinceStartup + 4;
                while (drawn != workingAtlas && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                Assert.That(drawn, Is.SameAs(workingAtlas), "The working atlas must also recover after import.");
            }
            finally { if (window) window.Close(); }
            Assert.That(idle != null && workingAtlas != null, Is.True, "Closing the dashboard must not destroy imported textures.");
        }
    }
}
