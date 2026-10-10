// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.God.Editor.Commandments;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Verifies God's compact content card independently of package updates and download progress state.</summary>
    public sealed class DocumentationCardTests
    {
        /// <summary>Guidance remains independently updatable for current or local packages, while an absent companion explains installation.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator ContentUpdateWorksIndependentlyOfPackageUpdateAndExplainsMissingCompanion()
        {
            var previousResolver = DocumentationBridge.ResolveTypeForTests;
            var previousWindow = EditorWindow.focusedWindow;
            BrickManagerWindow window = null;
            FakeContent.Updates = 0;
            FakeContent.InvokedDuringGui = false;
            try
            {
                DocumentationBridge.ResolveTypeForTests = name => name.Contains("CommandmentsSetupIntegration") ? typeof(FakeSetup) : typeof(FakeContent);
                var entry = DocumentationEntry();
                window = OpenDashboard(entry);
                bool? packageEnabled = null, contentEnabled = null;
                string contentStatus = null;
                Rect contentButton = default;
                window.UpdateButtonDrawnForTests = (item, rect) => { if (item == entry) packageEnabled = GUI.enabled; };
                window.DocumentationContentDrawnForTests = (status, enabled, rect) =>
                {
                    contentEnabled = GUI.enabled;
                    contentStatus = status;
                    contentButton = new Rect(GUIUtility.GUIToScreenPoint(rect.position) - window.position.position, rect.size);
                };
                double deadline = EditorApplication.timeSinceStartup + 5;
                while ((!packageEnabled.HasValue || !contentEnabled.HasValue) && EditorApplication.timeSinceStartup < deadline)
                { window.Repaint(); yield return null; }
                Assert.That(packageEnabled, Is.False, "A package already at its checked release has no package Update action.");
                Assert.That(contentEnabled, Is.True, "Current package code must not prevent fetching newer guidance.");
                Assert.That(contentStatus, Is.EqualTo(FakeContent.StatusMessage), "The content status must be independent of the package status.");

                // Local package development also must not block the independent guidance lifecycle.
                entry.Installed = UpdateStatusTests.Package("0.9.0", null, "file:documentation-source", PackageSource.Local);
                entry.UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT;
                entry.TargetSource = null; entry.TargetCommit = null;
                packageEnabled = contentEnabled = null;
                deadline = EditorApplication.timeSinceStartup + 5;
                while ((!packageEnabled.HasValue || !contentEnabled.HasValue) && EditorApplication.timeSinceStartup < deadline)
                { window.Repaint(); yield return null; }
                Assert.That(packageEnabled, Is.False, "An unverified local source cannot be replaced by the package Update button.");
                Assert.That(contentEnabled, Is.True, "Local package source must not disable updating real documentation.");

                // Scroll and click the actual drawn button; never invoke its handler directly.
                deadline = EditorApplication.timeSinceStartup + 5;
                while (contentButton.yMax >= window.position.height - 25 && EditorApplication.timeSinceStartup < deadline)
                {
                    window.SendEvent(new Event { type = EventType.ScrollWheel,
                        mousePosition = new Vector2(window.position.width / 2, window.position.height / 2), delta = new Vector2(0, 3) });
                    window.Repaint(); yield return null;
                }
                Assert.That(contentButton.width, Is.GreaterThan(0));
                Assert.That(contentButton.yMin, Is.GreaterThanOrEqualTo(0));
                Assert.That(contentButton.yMax, Is.LessThan(window.position.height - 25), "The content action must be reachable by scrolling.");
                window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = contentButton.center });
                window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = contentButton.center });
                deadline = EditorApplication.timeSinceStartup + 5;
                while (FakeContent.Updates == 0 && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(FakeContent.Updates, Is.EqualTo(1), "The real content action must call the companion once.");
                Assert.That(FakeContent.InvokedDuringGui, Is.False, "The companion confirmation must run after Odin layout ends.");
                Assert.That(PackageOperations.instance.Busy, Is.False, "A content update must not start a UPM package operation.");

                // Close first so the window unsubscribes from exactly the API it subscribed to.
                window.Close(); window = null;
                Assert.That(FakeContent.ObserverCount, Is.Zero);
                DocumentationBridge.ResolveTypeForTests = _ => null;
                entry.Installed = null;
                entry.UpdateState = UPDATE_STATE.AVAILABLE;
                window = OpenDashboard(entry);
                contentEnabled = null; contentStatus = null;
                window.DocumentationContentDrawnForTests = (status, enabled, rect) =>
                { contentEnabled = GUI.enabled; contentStatus = status; };
                deadline = EditorApplication.timeSinceStartup + 5;
                while (!contentEnabled.HasValue && EditorApplication.timeSinceStartup < deadline)
                { window.Repaint(); yield return null; }
                Assert.That(contentEnabled, Is.False, "An absent companion cannot perform content replacement.");
                Assert.That(contentStatus, Is.EqualTo(DocumentationBridge.MissingMessage));
                Assert.That(contentStatus, Does.Contain("The God Commandments Editor service is unavailable"));
                Assert.That(FakeContent.Updates, Is.EqualTo(1));
                Assert.That(PackageOperations.instance.Busy, Is.False);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window) window.Close();
                DocumentationBridge.ResolveTypeForTests = previousResolver;
                if (previousWindow) previousWindow.Focus();
            }
        }

        /// <summary>Measures the compact card's real bar and ensures collapsed details retain the download size and progress.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator CompactCardDisplaysMeasuredAndUnknownDownloadProgressOutsideItsDetails()
        {
            var status = DocumentationUpdaterController.Status;
            var previousDownload = status.Download; var previousProgress = status.Progress;
            string previousMessage = status.Message; bool previousFailed = status.Failed;
            BrickManagerWindow window = null;
            try
            {
                window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                window.minSize = new Vector2(560, 440);
                window.Show();
                foreach (int width in new[] { 1000, 560 })
                foreach (bool expanded in new[] { true, false })
                foreach (bool known in new[] { true, false })
                {
                    status.BeginCheck(); status.Report(UpdateProgress.ForDownload(409600, known ? 819200 : (long?)null));
                    window.position = new Rect(40, 40, width, 900); Set(window, "_showDocumentationDetails", expanded); Set(window, "_scroll", Vector2.zero);
                    CommandmentsDownloadProgress observed = null; float? fraction = null; Rect bounds = default; bool working = false;
                    GUIContent heading = null; Rect headingBounds = default; float headingLabelWidth = 0;
                    window.DocumentationHeadingDrawnForTests = (content, rect, labelWidth) =>
                    { heading = content; headingBounds = rect; headingLabelWidth = labelWidth; };
                    window.DocumentationProgressDrawnForTests = (value, measured, busy, rect) =>
                    { observed = value; fraction = measured; working = busy; bounds = rect; };
                    for (int frame = 0; frame < 12; frame++) { window.Repaint(); yield return null; }
                    Assert.That(observed, Is.SameAs(CommandmentsIntegration.DownloadProgress));
                    Assert.That(observed.ReceivedBytes, Is.EqualTo(409600));
                    Assert.That(fraction, known ? Is.EqualTo(.5f) : Is.Null);
                    Assert.That(working, Is.True);
                    Assert.That(heading, Is.Not.Null);
                    Assert.That(headingLabelWidth, Is.EqualTo(headingBounds.width), "Native foldout text must use its measured width to avoid overlapping fields.");
                    var headingStyle = (GUIStyle)typeof(BrickManagerWindow).GetField("_catalogueFoldout", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                    Assert.That(headingBounds.height, Is.GreaterThanOrEqualTo(Mathf.Floor(headingStyle.CalcHeight(heading, headingBounds.width))), "Allow native layout rounding to whole Editor pixels.");
                    Assert.That(bounds.height, Is.GreaterThanOrEqualTo(ForgeProgressBar.Height));
                    Assert.That(bounds.width, Is.GreaterThan(200));
                    Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(12));
                    CaptureCard(window, "dashboard_" + width + "_" + (expanded ? "expanded" : "collapsed") + "_" + (known ? "known" : "unknown"));
                    Assert.That(window.position.width, Is.EqualTo(width), "Match God's configured window minimum.");
                    Assert.That(bounds.xMax, Is.LessThanOrEqualTo(window.position.width - 12));
                }
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window) window.Close();
                status.CompleteCheck(status.AvailableVersion, status.RemoteCommit, false); status.ClearDownload();
                if (previousDownload != null) status.Report(UpdateProgress.ForDownload(previousDownload.ReceivedBytes, previousDownload.TotalBytes, previousDownload.Complete));
                status.Progress = previousProgress; status.Message = previousMessage; status.Failed = previousFailed;
            }
        }

        private static void CaptureCard(EditorWindow window, string name)
        {
            string output = Environment.GetEnvironmentVariable("GGF_COMMANDMENTS_RENDER"); if (string.IsNullOrEmpty(output)) return;
            System.IO.Directory.CreateDirectory(output);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            object parent = typeof(EditorWindow).GetField("m_Parent", flags).GetValue(window);
            var render = new RenderTexture((int)window.position.width, (int)window.position.height, 0);
            var previous = RenderTexture.active; Texture2D pixels = null;
            try
            {
                render.Create(); parent.GetType().GetMethod("GrabPixels", flags).Invoke(parent, new object[] { render, new Rect(0, 0, render.width, render.height) });
                RenderTexture.active = render; pixels = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0); pixels.Apply();
                if (SystemInfo.graphicsUVStartsAtTop)
                {
                    var source = pixels.GetPixels(); var flipped = new Color[source.Length];
                    for (int y = 0; y < render.height; y++) Array.Copy(source, y * render.width, flipped, (render.height - 1 - y) * render.width, render.width);
                    pixels.SetPixels(flipped); pixels.Apply();
                }
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; if (pixels) UnityEngine.Object.DestroyImmediate(pixels); UnityEngine.Object.DestroyImmediate(render); }
        }

        private static BrickEntry DocumentationEntry()
        {
            const string source = "https://github.com/Geurtsy/com.geurts.gameforge.commandments.git";
            return new BrickEntry
            {
                Installed = UpdateStatusTests.Package("0.9.0", new string('a', 40)),
                Catalogue = new CatalogueEntry { id = BrickHost.DocumentationId, name = "Geurts Game Forge Commandments Companion",
                    description = "Editor companion package", website = source, released = true, version = "0.9.0",
                    sourceKind = "git", source = source + "#" + new string('a', 40) },
                UpdateState = UPDATE_STATE.UP_TO_DATE, AvailableVersion = "0.9.0",
                CheckMessage = "The installed package matches its checked release."
            };
        }

        private static BrickManagerWindow OpenDashboard(BrickEntry entry)
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            // Keep this focused GUI test offline, including when run interactively.
            var refresh = (EditorApplication.CallbackFunction)Delegate.CreateDelegate(typeof(EditorApplication.CallbackFunction), window,
                typeof(BrickManagerWindow).GetMethod("RefreshOnOpen", BindingFlags.NonPublic | BindingFlags.Instance));
            EditorApplication.delayCall -= refresh;
            window.position = new Rect(40, 40, 700, 900);
            Set(window, "_expandedDependencies", false); Set(window, "_showActivity", false);
            var controller = (BrickManagerController)typeof(BrickManagerWindow).GetField("_controller", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
            controller.Entries.Clear(); controller.Entries.Add(entry);
            Set(window, "_expandedCatalogueEntries", new List<string> { entry.Id });
            window.Show();
            return window;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static class FakeSetup
        {
            public static bool IsBusy => false;
        }

        private static class FakeContent
        {
            private static Action _changed;
            public static int Updates;
            public static bool InvokedDuringGui;
            public static bool IsBusy => false;
            public static string ActionUnavailableReason => null;
            public static string InstalledVersion => "0.17.0";
            public static string AvailableVersion => "0.18.0";
            public static string StatusMessage => "Documentation content 0.18.0 is available; installed guidance is 0.17.0.";
            public static int ObserverCount => _changed?.GetInvocationList().Length ?? 0;
            public static event Action Changed { add { _changed += value; } remove { _changed -= value; } }
            public static void UpdateDocumentation() { Updates++; InvokedDuringGui = Event.current != null; }
        }
    }
}
