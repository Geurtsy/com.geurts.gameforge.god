// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    public sealed class DocumentationCardTests
    {
        /// <summary>Guidance remains independently updatable for current or local packages, while an absent companion explains installation.</summary>
        [UnityTest]
        public IEnumerator ContentUpdateWorksIndependentlyOfPackageUpdateAndExplainsMissingCompanion()
        {
            var previousResolver = DocumentationBridge.ResolveTypeForTests;
            bool previousDeveloperMode = DeveloperModeSettings.instance.Enabled;
            var previousWindow = EditorWindow.focusedWindow;
            BrickManagerWindow window = null;
            FakeContent.Updates = 0;
            FakeContent.InvokedDuringGui = false;
            try
            {
                DocumentationBridge.ResolveTypeForTests = name => name.Contains("BuildForgeIntegration") ? typeof(FakeSetup) : typeof(FakeContent);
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
                DeveloperModeSettings.instance.SetEnabled(true);
                entry.Installed = UpdateStatusTests.Package("0.9.0", null, "file:documentation-source", PackageSource.Local);
                entry.UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT;
                packageEnabled = contentEnabled = null;
                deadline = EditorApplication.timeSinceStartup + 5;
                while ((!packageEnabled.HasValue || !contentEnabled.HasValue) && EditorApplication.timeSinceStartup < deadline)
                { window.Repaint(); yield return null; }
                Assert.That(packageEnabled, Is.False, "A local source cannot be replaced by the package Update button in Developer Mode.");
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
                Assert.That(contentStatus, Does.Contain("Install the Documentation package in Game Forge God"));
                Assert.That(FakeContent.Updates, Is.EqualTo(1));
                Assert.That(PackageOperations.instance.Busy, Is.False);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window) window.Close();
                DocumentationBridge.ResolveTypeForTests = previousResolver;
                DeveloperModeSettings.instance.SetEnabled(previousDeveloperMode);
                if (previousWindow) previousWindow.Focus();
            }
        }

        private static BrickEntry DocumentationEntry()
        {
            const string source = "https://github.com/Geurtsy/com.geurts.gameforge.documentation.git";
            return new BrickEntry
            {
                Installed = UpdateStatusTests.Package("0.9.0", new string('a', 40)),
                Catalogue = new CatalogueEntry { id = BrickHost.DocumentationId, name = "Geurts Game Forge Documentation",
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
            Set(window, "_showDependencies", false); Set(window, "_showActivity", false);
            var controller = (BrickManagerController)typeof(BrickManagerWindow).GetField("_controller", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
            controller.Entries.Clear(); controller.Entries.Add(entry);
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
