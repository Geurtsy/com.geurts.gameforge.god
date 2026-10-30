// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Editor Layout behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class EditorLayoutTests
    {
        /// <summary>Asserts menu Opening Applies Once And Honours Opt Out using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator MenuOpeningAppliesOnceAndHonoursOptOut()
        {
            string session = SessionState.GetString("GeurtsGameForge.God.OpenSession", "");
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            try
            {
                var controller = (BrickManagerController)Field("_controller").GetValue(window);
                controller.ExternalBusyReasonForTests = () => null;
                Field("_autoRefreshCatalogueEnabled").SetValue(window, false);
                int loads = 0;
                window.ApplyEditorLayoutForTests = () => loads++;
                window.ApplyEditorLayoutOnOpenForTests = () => true;
                typeof(BrickManagerWindow).GetMethod("RunLayoutOpening", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                for (int frame = 0; frame < 5; frame++) yield return null;
                Assert.That(loads, Is.EqualTo(1), "Restored opening continuation must not load another layout.");
                window.ApplyEditorLayoutOnOpenForTests = () => false;
                typeof(BrickManagerWindow).GetMethod("RunLayoutOpening", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                for (int frame = 0; frame < 5; frame++) yield return null;
                Assert.That(loads, Is.EqualTo(1), "An opted-out menu opening retains the current arrangement.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
                SessionState.SetString("GeurtsGameForge.God.OpenSession", session);
            }
        }
        /// <summary>Asserts layout Controls Stay Above Pinned Activity At Supported Widths using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator LayoutControlsStayAbovePinnedActivityAtSupportedWidths()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            try
            {
                window.Show();
                foreach (float width in new[] { 560f, 800f, 1100f })
                {
                    bool drawn = false;
                    Rect button = default, toggle = default, activity = default;
                    window.position = new Rect(20, 20, width, 760);
                    window.EditorLayoutControlsDrawnForTests = (b, t, enabled) => { button = b; toggle = t; drawn = true; };
                    window.PinnedActivityDrawnForTests = (row, text, icon, message, frame, working) => activity = row;
                    for (int frame = 0; frame < 30 && (!drawn || activity.height == 0); frame++) { window.Repaint(); yield return null; }
                    Assert.That(drawn, Is.True);
                    Assert.That(button.height, Is.GreaterThanOrEqualTo(28));
                    Assert.That(button.yMax, Is.LessThanOrEqualTo(toggle.y));
                    Assert.That(toggle.yMax, Is.LessThan(activity.y));
                    Assert.That(button.xMax, Is.LessThanOrEqualTo(window.position.width));
                    Geurts.GameForge.God.Editor.Commandments.Tests.CommandmentsViewTests.Capture(window, (int)width, "manual_update_settings");
                    Rect catalogueToggle = default;
                    window.AutoRefreshToggleDrawnForTests = (_, rect) =>
                        catalogueToggle = new Rect(GUIUtility.GUIToScreenPoint(rect.position) - window.position.position, rect.size);
                    for (int frame = 0; frame < 60 && (catalogueToggle.height == 0 || catalogueToggle.yMax > window.position.height - 20); frame++)
                    {
                        window.SendEvent(new Event { type = EventType.ScrollWheel,
                            mousePosition = new Vector2(width / 2, window.position.height - 80), delta = new Vector2(0, 4) });
                        window.Repaint(); yield return null;
                    }
                    Assert.That(catalogueToggle.height, Is.GreaterThan(0));
                    Assert.That(catalogueToggle.yMin, Is.GreaterThan(0));
                    Assert.That(catalogueToggle.yMax, Is.LessThan(window.position.height));
                    Geurts.GameForge.God.Editor.Commandments.Tests.CommandmentsViewTests.Capture(window, (int)width, "catalogue_refresh_settings");
                }
            }
            finally { window.Close(); }
        }
        /// <summary>Asserts fresh And Previously Saved Settings Default To Applying Layout using isolated fixture state.</summary>
        [Test]
        public void FreshAndPreviouslySavedSettingsDefaultToApplyingLayout()
        {
            string root = Path.Combine(Path.GetTempPath(), "ForgeLayout-" + Guid.NewGuid().ToString("N"));
            var store = new BrickSettingsStore(root);
            var settings = new DependencyList(store);
            try
            {
                Assert.That(settings.ApplyEditorLayoutOnOpen, Is.True);
                Assert.That(Directory.Exists(root), Is.False);
                store.SaveJson(BrickHost.GodId, "{\"dependencies\":[],\"autoUpdateOnOpen\":true,\"autoRefreshCatalogueOnOpen\":true}");
                Assert.That(settings.ApplyEditorLayoutOnOpen, Is.True);
                settings.ApplyEditorLayoutOnOpen = false;
                settings.Add(AssetDependency.Create("Example", "12345", "Example.Editor"));
                var reloaded = new DependencyList(new BrickSettingsStore(root));
                Assert.That(reloaded.ApplyEditorLayoutOnOpen, Is.False);
                Assert.That(reloaded.AutoUpdateOnOpen, Is.False, "Legacy consent cannot authorize the renamed targets.");
                Assert.That(reloaded.AutoRefreshCatalogueOnOpen, Is.True);
                Assert.That(reloaded.Read().Length, Is.EqualTo(3));
                reloaded.ApplyEditorLayoutOnOpen = true;
                Assert.That(new DependencyList(store).ApplyEditorLayoutOnOpen, Is.True);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        /// <summary>Asserts packaged Layout And Unity Loader Are Available using isolated fixture state.</summary>
        [Test]
        public void PackagedLayoutAndUnityLoaderAreAvailable()
        {
            Assert.That(ForgeEditorLayout.Loader, Is.Not.Null);
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ForgeEditorLayout.AssetPath);
            Assert.That(package, Is.Not.Null);
            string layout = File.ReadAllText(Path.Combine(package.resolvedPath, "Editor/Layouts/GeurtsGameForgeLayout.wlt"));
            Assert.That(layout, Does.Contain("guid: b20c37104237e57429769eb35f10589b"));
            Assert.That(layout, Does.Contain("BrickManagerWindow"));
            Assert.That(layout, Does.Contain("SceneView"));
        }

        /// <summary>Asserts manual Layout Preserves Opening State And Reports Failure using isolated fixture state.</summary>
        /// <param name="fail">Caller-supplied bool input selecting the fail for this operation.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ManualLayoutPreservesOpeningStateAndReportsFailure(bool fail)
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            try
            {
                // No remote checks and no native layout manipulation in this policy test.
                var controller = (BrickManagerController)Field("_controller").GetValue(window);
                controller.ExternalBusyReasonForTests = () => null;
                Field("_openingSession").SetValue(window, "current-opening");
                Field("_openingCatalogueRefreshPending").SetValue(window, true);
                int loads = 0;
                window.ApplyEditorLayoutForTests = () => { loads++; if (fail) throw new InvalidOperationException("layout failure"); };
                typeof(BrickManagerWindow).GetMethod("ApplyEditorLayout", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { false });
                Assert.That(loads, Is.EqualTo(1));
                Assert.That(Field("_openingSession").GetValue(window), Is.EqualTo("current-opening"));
                Assert.That(Field("_openingCatalogueRefreshPending").GetValue(window), Is.True);
                Assert.That(controller.ActionNoticeHeading, Is.EqualTo(fail ? "Layout not applied" : "Forge layout applied"));
                Assert.That(BrickManagerWindow.EditorLayoutBlockedReason(), Is.Null);
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        /// <summary>Asserts active Forge Operation Prevents Layout Loading using isolated fixture state.</summary>
        [Test]
        public void ActiveForgeOperationPreventsLayoutLoading()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            try
            {
                int loads = 0;
                window.ApplyEditorLayoutForTests = () => loads++;
                var controller = (BrickManagerController)Field("_controller").GetValue(window);
                controller.ExternalBusyReasonForTests = () => "test operation running";
                typeof(BrickManagerWindow).GetMethod("ApplyEditorLayout", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { false });
                Assert.That(loads, Is.Zero);
                Assert.That(controller.IsDisposed, Is.False);
                Assert.That(controller.ActionNoticeHeading, Is.EqualTo("Layout not applied"));
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }
        private static FieldInfo Field(string name) => typeof(BrickManagerWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    }
}
