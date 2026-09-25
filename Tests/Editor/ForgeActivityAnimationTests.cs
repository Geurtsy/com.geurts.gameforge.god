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
        /// <summary>The real dashboard keeps activity readable and animated while its content scrolls in either mode.</summary>
        [UnityTest]
        public IEnumerator PinnedActivitySurvivesScrollingAndSharesTheLargeFurnaceFrame()
        {
            bool previousMode = DeveloperModeSettings.instance.Enabled;
            int observers = BuildForgeStatus.ObserverCount;
            BrickManagerWindow window = null;
            bool working = true, animated = false, synchronized = true;
            int frame = -1, paints = 0;
            string message = null;
            Rect header = default, text = default, icon = default, developer = default;
            const string stage = "Resolving and installing Geurts Game Forge Documentation. Unity is downloading packages, resolving dependencies and preparing scripts. This stage has no measurable percentage.";
            var scrollField = typeof(BrickManagerWindow).GetField("_scroll", BindingFlags.Instance | BindingFlags.NonPublic);
            try
            {
                BrickManagerWindow.Open();
                window = EditorWindow.GetWindow<BrickManagerWindow>();
                window.ActivityForTests = () => working ? stage : null;
                window.PinnedActivityDrawnForTests = (row, label, image, current, index, active) =>
                { header = row; text = label; icon = image; message = current; frame = index; animated = active; paints++; };
                window.FurnaceAnimationDrawnForTests = (rect, image, index, active) =>
                    synchronized &= frame == index && animated == active;
                window.DeveloperHeaderDrawnForTests = (rect, enabled) => { if (enabled) developer = rect; };
                foreach (bool mode in new[] { false, true })
                foreach (Vector2 size in new[] { new Vector2(720, 900), new Vector2(560, 440) })
                {
                    DeveloperModeSettings.instance.SetEnabled(mode);
                    window.position = new Rect(30, 30, size.x, size.y);
                    scrollField.SetValue(window, Vector2.zero);
                    int targetPaints = paints + 3;
                    double deadline = EditorApplication.timeSinceStartup + 5;
                    while (paints < targetPaints && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                    Assert.That(paints, Is.GreaterThanOrEqualTo(targetPaints), "The actual window must repaint.");
                    Assert.That(message, Is.EqualTo("Working · " + stage));
                    Assert.That(animated, Is.True);
                    Assert.That(text.xMax, Is.LessThan(icon.xMin), "Progress text stays left of the forge icon.");
                    Assert.That(text.xMin, Is.GreaterThanOrEqualTo(header.xMin));
                    Assert.That(text.yMin, Is.GreaterThanOrEqualTo(header.yMin));
                    Assert.That(text.yMax, Is.LessThanOrEqualTo(header.yMax));
                    Assert.That(icon.xMax, Is.LessThanOrEqualTo(header.xMax));
                    Assert.That(icon.width, Is.EqualTo(48));
                    Assert.That(header.yMax, Is.LessThan(size.y * .3f), "The compact header leaves room for scrolling content.");
                    if (size.x == 560) Assert.That(text.height, Is.GreaterThan(35), "A long progress message must wrap at narrow width.");
                    Rect before = header, developerBefore = developer;
                    scrollField.SetValue(window, new Vector2(0, 1800));
                    targetPaints = paints + 3;
                    deadline = EditorApplication.timeSinceStartup + 5;
                    while (paints < targetPaints && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                    Assert.That(paints, Is.GreaterThanOrEqualTo(targetPaints));
                    Assert.That(((Vector2)scrollField.GetValue(window)).y, Is.GreaterThan(0), "The test must actually scroll.");
                    Assert.That(header, Is.EqualTo(before), "Scrolling must not move the activity strip.");
                    if (mode)
                    {
                        Assert.That(developer, Is.EqualTo(developerBefore), "Developer Mode warning must remain fixed.");
                        Assert.That(developer.yMin, Is.GreaterThanOrEqualTo(header.yMax));
                    }
                    int firstFrame = frame;
                    deadline = EditorApplication.timeSinceStartup + 3;
                    while (frame == firstFrame && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                    Assert.That(frame, Is.Not.EqualTo(firstFrame), "The pinned icon animates when the large icon is off-screen.");
                }
                Assert.That(synchronized, Is.True, "Both icons must use the same frame within every repaint.");
                working = false;
                double idleDeadline = EditorApplication.timeSinceStartup + 3;
                while (animated && EditorApplication.timeSinceStartup < idleDeadline) { window.Repaint(); yield return null; }
                Assert.That(animated, Is.False);
                Assert.That(frame, Is.Zero);
                Assert.That(message, Is.EqualTo("Idle · No operation in progress."));
            }
            finally
            {
                if (window) window.Close();
                DeveloperModeSettings.instance.SetEnabled(previousMode);
                Assert.That(BuildForgeStatus.ObserverCount, Is.EqualTo(observers));
            }
        }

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
