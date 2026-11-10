// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Forge Activity Animation behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeActivityAnimationTests
    {
        /// <summary>The real dashboard keeps activity readable and animated while its content scrolls.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator PinnedActivitySurvivesScrollingAndStopsWhenIdle()
        {
            int observers = BuildForgeStatus.ObserverCount;
            BrickManagerWindow window = null;
            bool working = true, animated = false;
            int frame = -1, paints = 0;
            string message = null;
            Rect header = default, text = default, icon = default;
            const string stage = "Resolving and installing Geurts Game Forge Commandments. Unity is downloading packages, resolving dependencies and preparing scripts. This stage has no measurable percentage.";
            var scrollField = typeof(BrickManagerWindow).GetField("_scroll", BindingFlags.Instance | BindingFlags.NonPublic);
            try
            {
                window = CreateTestWindow();
                window.ActivityForTests = () => working ? stage : null;
                window.PinnedActivityDrawnForTests = (row, label, image, current, index, active) =>
                { header = row; text = label; icon = image; message = current; frame = index; animated = active; paints++; };
                foreach (Vector2 size in new[] { new Vector2(720, 900), new Vector2(560, 440) })
                {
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
                    Assert.That(icon.width, Is.EqualTo(112));
                    Assert.That(header.height, Is.LessThanOrEqualTo(size.y * .44f + 1), "The pinned activity leaves room for scrolling content.");
                    if (size.x == 560) Assert.That(text.height, Is.GreaterThan(35), "A long progress message must wrap at narrow width.");
                    Rect before = header;
                    scrollField.SetValue(window, new Vector2(0, 1800));
                    targetPaints = paints + 3;
                    deadline = EditorApplication.timeSinceStartup + 5;
                    while (paints < targetPaints && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                    Assert.That(paints, Is.GreaterThanOrEqualTo(targetPaints));
                    Assert.That(((Vector2)scrollField.GetValue(window)).y, Is.GreaterThan(0), "The test must actually scroll.");
                    Assert.That(header, Is.EqualTo(before), "Scrolling must not move the activity strip.");

                    int firstFrame = frame;
                    deadline = EditorApplication.timeSinceStartup + 3;
                    while (frame == firstFrame && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
                    Assert.That(frame, Is.Not.EqualTo(firstFrame), "The pinned icon keeps animating while dashboard content is scrolled.");
                }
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
                Assert.That(BuildForgeStatus.ObserverCount, Is.EqualTo(observers));
            }
        }

        /// <summary>Changing stages, long retained history and deferred actions stay usable above the dashboard.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator PinnedActivityChangesStagesAndKeepsHistoryAndActionsReachable()
        {
            int observers = BuildForgeStatus.ObserverCount;
            string realOperation = JsonUtility.ToJson(PackageOperations.instance.Record);
            BrickManagerWindow window = null;
            var record = new OperationRecord { state = OPERATION_STATE.FAILED };
            record.jobs.Add(new PackageJob { id = "com.geurts.gameforge.example", name = "Example brick" });
            record.jobs.Add(new PackageJob { id = "com.geurts.gameforge.next", name = "Next brick" });
            for (int i = 0; i < 12; i++) record.history.Add("Package " + i + ": completed an earlier operation. This long retained result must remain reachable without taking over the dashboard.");
            var status = new ForgeActivityStatus("Package Operation Failed", "The package source could not be reached. Check the connection and retry the failed package.", false, CARD_TONE.RED);
            Rect header = default, action = default;
            string message = null, actionLabel = null, invoked = null;
            bool enabled = false, duringGui = false, animated = false;
            int paints = 0, frame = -1;
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var mainScroll = typeof(BrickManagerWindow).GetField("_scroll", fields);
            var detailScroll = typeof(BrickManagerWindow).GetField("_activityScroll", fields);
            try
            {
                window = CreateTestWindow();
                window.ActivityStatusForTests = () => status;
                typeof(BrickManagerWindow).GetField("_showActivity", fields).SetValue(window, true);
                typeof(BrickManagerWindow).GetField("_showActivityDetails", fields).SetValue(window, true);
                window.ActivityRecordForTests = () => record;
                window.ActivityActionForTests = label => { invoked = label; duringGui = Event.current != null; };
                window.ActivityActionDrawnForTests = (rect, label, canRun) => { action = new Rect(GUIUtility.GUIToScreenPoint(rect.position) - window.position.position, rect.size); actionLabel = label; enabled = canRun; };
                window.PinnedActivityDrawnForTests = (row, text, icon, current, index, working) =>
                { header = row; message = current; animated = working; frame = index; paints++; };
                window.Show();
                yield return null;
                window.position = new Rect(30, 30, 560, 440);
                int target = paints + 3;
                yield return WaitForPaint(window, () => paints >= target);
                Assert.That(header.height, Is.LessThanOrEqualTo(440 * .44f + 1));
                Assert.That(actionLabel, Is.EqualTo("Retry failed operation"));
                Assert.That(enabled, Is.True);
                Assert.That(action.yMin, Is.GreaterThanOrEqualTo(header.yMin));
                Assert.That(action.yMax, Is.LessThanOrEqualTo(header.yMax));
                Rect pinned = header;
                mainScroll.SetValue(window, new Vector2(0, 1800));
                detailScroll.SetValue(window, new Vector2(0, 1800));
                target = paints + 3;
                yield return WaitForPaint(window, () => paints >= target);
                Assert.That(header, Is.EqualTo(pinned));
                Assert.That(((Vector2)mainScroll.GetValue(window)).y, Is.GreaterThan(0));
                Assert.That(((Vector2)detailScroll.GetValue(window)).y, Is.GreaterThan(0), "Long history has its own scroll viewport.");
                window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = action.center });
                window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = action.center });
                yield return WaitForPaint(window, () => invoked != null);
                Assert.That(invoked, Is.EqualTo("Retry failed operation"));
                Assert.That(duringGui, Is.False, "A pinned action must execute after the current GUI event.");

                foreach (string heading in new[] { "Updating Catalogue", "Checking for Updates", "Compiling Scripts" })
                {
                    status = new ForgeActivityStatus(heading, "Current stage details change here while prior package results remain available.", true, CARD_TONE.BLUE);
                    yield return WaitForPaint(window, () => message != null && message.StartsWith(heading));
                    Assert.That(animated, Is.True);
                    Assert.That(enabled, Is.False, "A retained failure must not allow retry during another operation.");
                    Assert.That(((Vector2)detailScroll.GetValue(window)).y, Is.Zero, "A changed stage returns to its current detail.");
                }
                record.state = OPERATION_STATE.RUNNING;
                status = new ForgeActivityStatus("Installing Updates", "Package 1 of 2: Example brick. Waiting for Unity Package Manager.", true, CARD_TONE.BLUE);
                yield return WaitForPaint(window, () => actionLabel == "Cancel remaining queued operations");
                Assert.That(enabled, Is.True);
                invoked = null;
                window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = action.center });
                window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = action.center });
                yield return WaitForPaint(window, () => invoked != null);
                Assert.That(invoked, Is.EqualTo("Cancel remaining queued operations"));
                Assert.That(duringGui, Is.False);
                record.state = OPERATION_STATE.SUCCEEDED;
                status = new ForgeActivityStatus("Package Operations Complete", "Both requested packages were installed.", false, CARD_TONE.GREEN);
                yield return WaitForPaint(window, () => message != null && message.StartsWith("Package Operations Complete"));
                Assert.That(animated, Is.False);
                Assert.That(frame, Is.Zero);
                Assert.That(JsonUtility.ToJson(PackageOperations.instance.Record), Is.EqualTo(realOperation), "Preview callbacks must never mutate the real package queue.");
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window) window.Close();
                Assert.That(BuildForgeStatus.ObserverCount, Is.EqualTo(observers));
            }
        }

        /// <summary>Metadata cancellation remains reachable in the actual pinned panel at narrow and normal widths without touching package operations.</summary>
        [UnityTest]
        public IEnumerator MetadataCancellationIsPinnedAndRetiresTheOwnedRequest()
        {
            string root = Path.Combine(Path.GetTempPath(), "GodMetadataPanel-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            BrickManagerWindow window = null;
            var stalled = new TaskCompletionSource<string>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            string operationBefore = JsonUtility.ToJson(PackageOperations.instance.Record);
            try
            {
                window = CreateTestWindow();
                var ownerField = typeof(BrickManagerWindow).GetField("_controller", fields);
                ((BrickManagerController)ownerField.GetValue(window)).Dispose();
                var catalogue = new CatalogueService(Path.Combine(root, "cache.json"), Path.Combine(root, "absent.json"), (url, token) => stalled.Task);
                var controller = new BrickManagerController(catalogue, () => System.Array.Empty<UnityEditor.PackageManager.PackageInfo>());
                controller.ExternalBusyReasonForTests = () => null;
                ownerField.SetValue(window, controller);
                controller.Changed += window.Repaint;
                Task refresh = controller.RefreshCatalogue();
                Rect header = default, action = default; string label = null; bool enabled = false;
                window.PinnedActivityDrawnForTests = (panel, text, image, message, frame, animated) => header = panel;
                window.ActivityActionDrawnForTests = (rectangle, text, available) => { action = rectangle; label = text; enabled = available; };
                foreach (int width in new[] { 560, 760 })
                {
                    label = null;
                    window.position = new Rect(30, 30, width, 620);
                    yield return WaitForPaint(window, () => label == "Cancel catalogue/update checks");
                    Assert.That(enabled, Is.True);
                    Assert.That(action.yMin, Is.GreaterThanOrEqualTo(header.yMin));
                    Assert.That(action.yMax, Is.LessThanOrEqualTo(header.yMax));
                    Assert.That(action.width, Is.GreaterThanOrEqualTo(260));
                    CaptureMetadataPanel(window, width);
                }
                // Invoke the owned action directly; no OS mouse/keyboard input is injected.
                typeof(BrickManagerWindow).GetMethod("InvokeActivityAction", fields).Invoke(window, new object[] { "Cancel catalogue/update checks" });
                double deadline = EditorApplication.timeSinceStartup + 3;
                while (!refresh.IsCompleted && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(refresh.IsCompleted, Is.True); Assert.That(refresh.IsFaulted, Is.False);
                Assert.That(controller.Busy, Is.False); Assert.That(controller.ActionNoticeHeading, Does.Contain("Cancelled"));
                Assert.That(JsonUtility.ToJson(PackageOperations.instance.Record), Is.EqualTo(operationBefore));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window) window.Close();
                stalled.TrySetResult("{\"schemaVersion\":1,\"bricks\":[]}");
                Directory.Delete(root, true);
            }
        }

        /// <summary>Captures the isolated native view render target only when the fixture explicitly opts into evidence output.</summary>
        private static void CaptureMetadataPanel(BrickManagerWindow window, int width)
        {
            string root = CatalogueService.ProjectRoot;
            if (!File.Exists(Path.Combine(root, "ComplianceValidation.marker"))) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            object view = typeof(EditorWindow).GetField("m_Parent", flags).GetValue(window);
            var capture = view.GetType().GetMethod("GrabPixels", flags);
            Assert.That(capture, Is.Not.Null, "The selected native Editor must expose its view render-target capture.");
            int pixelsWide = Mathf.CeilToInt(window.position.width * EditorGUIUtility.pixelsPerPoint);
            int pixelsHigh = Mathf.CeilToInt(window.position.height * EditorGUIUtility.pixelsPerPoint);
            var target = new RenderTexture(pixelsWide, pixelsHigh, 0, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(pixelsWide, pixelsHigh, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                target.Create(); capture.Invoke(view, new object[] { target, new Rect(0, 0, pixelsWide, pixelsHigh) });
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, pixelsWide, pixelsHigh), 0, 0); pixels.Apply();
                string output = Path.Combine(root, "Evidence"); Directory.CreateDirectory(output);
                File.WriteAllBytes(Path.Combine(output, "metadata_cancel_" + width + ".png"), pixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(pixels); }
        }

        private static BrickManagerWindow CreateTestWindow()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            var refresh = (EditorApplication.CallbackFunction)System.Delegate.CreateDelegate(typeof(EditorApplication.CallbackFunction), window,
                typeof(BrickManagerWindow).GetMethod("RefreshOnOpen", BindingFlags.NonPublic | BindingFlags.Instance));
            EditorApplication.delayCall -= refresh;
            window.minSize = new Vector2(560, 440);
            window.Show();
            return window;
        }
        private static IEnumerator WaitForPaint(BrickManagerWindow window, System.Func<bool> ready)
        {
            double deadline = EditorApplication.timeSinceStartup + 5;
            while (!ready() && EditorApplication.timeSinceStartup < deadline) { window.Repaint(); yield return null; }
            Assert.That(ready(), Is.True, "The real pinned panel must draw the requested state.");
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
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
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
                window = CreateTestWindow();
                window.position = new Rect(30, 30, 720, 900);
                window.ActivityForTests = () => working ? "Test operation" : null;
                window.PinnedForgeDrawnForTests = (rect, image, frame, animated) =>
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
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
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
                window = CreateTestWindow();
                window.ActivityForTests = () => working ? "Texture recovery test" : null;
                window.PinnedForgeDrawnForTests = (rect, image, frame, animated) => drawn = image;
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
