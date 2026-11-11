// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Brick Panel behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class BrickPanelTests
    {
        /// <summary>Restored information panels remain readable when metadata has not yet been repopulated.</summary>
        [Test]
        public void MissingPackageMetadataDoesNotBreakInformationPanel()
        {
            var empty = new BrickEntry();
            Assert.That(empty.Id, Is.Empty); Assert.That(empty.Name, Is.Empty); Assert.That(empty.Description, Is.Empty);
            var catalogueOnly = new BrickEntry { Catalogue = new CatalogueEntry { id = "fixture", name = "Fixture" } };
            Assert.That(catalogueOnly.Id, Is.EqualTo("fixture")); Assert.That(catalogueOnly.Name, Is.EqualTo("Fixture"));
            Assert.That(catalogueOnly.Description, Is.Empty); Assert.That(catalogueOnly.PackageState, Is.EqualTo(PACKAGE_STATE.PLANNED));
        }
        private const string Id = "com.geurts.gameforge.paneltest";
        private static int _opened;
        private static UnityEditor.PackageManager.PackageInfo Package(string id)
        {
            var package = UpdateStatusTests.Package("1.0.0", null);
            typeof(UnityEditor.PackageManager.PackageInfo).GetField("m_Name", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(package, id);
            return package;
        }
        [BrickEditorMenu(Id, PanelType = typeof(PanelFixture))]
        private static void OpenFixture() { _opened++; }
        /// <summary>Exercises Panel Fixture behavior with isolated inputs and owned fixture cleanup.</summary>
        public sealed class PanelFixture : EditorWindow
        {
            internal int Disables;
            private void OnDisable() { Disables++; }
            /// <summary>Constructs this owner&apos;s Editor controls and binds their supported explicit actions and current status.</summary>
            public void CreateGUI()
            {
                rootVisualElement.Add(new Label("Actual brick tools") { name = "fixture_tools" });
                var card = new VisualElement(); card.AddToClassList("forge-card");
                card.Add(new Label("Install and update")); card.Add(new Button { name = "open-game-forge-god" });
                rootVisualElement.Add(card);
                var scroll = new ScrollView { name = "fixture_scroll" }; scroll.style.flexGrow = 1;
                for (int i = 0; i < 80; i++) scroll.Add(new Label("Tool setting " + i));
                rootVisualElement.Add(scroll);
            }
        }
        /// <summary>Asserts resolving Panel Type Does Not Invoke The Opener And Rechecks Installation using isolated fixture state.</summary>
        [Test] public void ResolvingPanelTypeDoesNotInvokeTheOpenerAndRechecksInstallation()
        {
            _opened = 0;
            var package = Package(Id);
            var packages = new[] { package };
            var menus = new BrickEditorMenus(() => packages, () => new[] { GetType().GetMethod(nameof(OpenFixture), BindingFlags.Static | BindingFlags.NonPublic) });
            var entry = new BrickEntry { Installed = package };
            Assert.That(menus.PanelType(entry, out string reason), Is.EqualTo(typeof(PanelFixture)));
            Assert.That(reason, Is.Null); Assert.That(_opened, Is.Zero);
            packages = Array.Empty<UnityEditor.PackageManager.PackageInfo>();
            Assert.That(menus.PanelType(entry, out reason), Is.Null); Assert.That(reason, Does.Contain("no longer installed"));
        }
        /// <summary>Asserts panel Has Pinned Back And Hides Updates Without Closing A Standalone Window using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator PanelHasPinnedBackAndHidesUpdatesWithoutClosingAStandaloneWindow()
        {
            var standalone = ScriptableObject.CreateInstance<PanelFixture>(); standalone.Show();
            var god = ScriptableObject.CreateInstance<BrickManagerWindow>();
            god.PanelTypeForTests = entry => typeof(PanelFixture);
            god.Show(); god.position = new Rect(40, 40, 560, 760);
            var entry = new BrickEntry { Installed = Package(Id), Catalogue = new CatalogueEntry { id = Id, name = "Test brick with a longer panel title" } };
            int updateDraws = 0; god.UpdateButtonDrawnForTests = (item, rect) => updateDraws++;
            try
            {
                god.OpenBrickPanel(entry);
                var child = god.EmbeddedWindowForTests;
                for (int frame = 0; frame < 15; frame++) { god.Repaint(); yield return null; }
                Assert.That(god.ViewingBrickPanel, Is.True);
                Assert.That(child, Is.Not.SameAs(standalone));
                Assert.That(typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(child), Is.Null, "Embedding must not create a native floating/docked window.");
                Assert.That(god.rootVisualElement.Q<Label>("fixture_tools"), Is.Not.Null);
                Assert.That(god.rootVisualElement.Q<Button>("open-game-forge-god"), Is.Null);
                Assert.That(updateDraws, Is.Zero);
                var back = god.rootVisualElement.Q<Button>("brick_panel_back");
                Assert.That(back.worldBound.height, Is.GreaterThan(20));
                Assert.That(back.worldBound.y, Is.LessThan(40));
                float y = back.worldBound.y;
                god.rootVisualElement.Q<ScrollView>("fixture_scroll").scrollOffset = new Vector2(0, 500);
                yield return null;
                Assert.That(back.worldBound.y, Is.EqualTo(y));
                god.BackToGod();
                Assert.That(god.ViewingBrickPanel, Is.False);
                Assert.That(child == null, Is.True);
                Assert.That(standalone, Is.Not.Null);
                Assert.That(standalone.Disables, Is.Zero);
                Assert.That(god.rootVisualElement.Q("brick_panel_host"), Is.Null);
            }
            finally { god.Close(); standalone.Close(); }
        }
        /// <summary>Asserts installed Primary Windows Render Inside God Including Odin using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator InstalledPrimaryWindowsRenderInsideGodIncludingOdin()
        {
            var god = ScriptableObject.CreateInstance<BrickManagerWindow>(); god.Show();
            god.position = new Rect(40, 40, 1000, 760);
            var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()
                .Where(package => package.name.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal) && !package.name.EndsWith(".fmod", StringComparison.Ordinal)).ToArray();
            try
            {
                Assert.That(packages.Length, Is.GreaterThanOrEqualTo(1));
                foreach (var package in packages)
                {
                    god.OpenBrickPanel(new BrickEntry { Installed = package });
                    double deadline = EditorApplication.timeSinceStartup + 5;
                    while (!god.EmbeddedDrawingReadyForTests && EditorApplication.timeSinceStartup < deadline) { god.Repaint(); yield return null; }
                    for (int frame = 0; frame < 10; frame++) { god.Repaint(); yield return null; }
                    Assert.That(god.EmbeddedWindowForTests, Is.Not.Null, package.name);
                    if (package.name == "com.geurts.gameforge.bigbang")
                        Assert.That(god.EmbeddedWindowForTests.GetType().Name, Is.EqualTo("BrickInformationWindow"), "The independent initial installer has no God panel provider; retain the supported information fallback.");
                    else
                        Assert.That(god.EmbeddedWindowForTests.GetType().Name, Is.Not.EqualTo("BrickInformationWindow"), package.name + " should display its real primary panel.");
                    Assert.That(god.EmbeddedDrawFailureForTests, Is.Null, package.name + " must draw its tools successfully.");
                    Assert.That(god.EmbeddedDrawingReadyForTests, Is.True);
                    Assert.That(god.rootVisualElement.Q<Button>("brick_panel_back"), Is.Not.Null);
                    AssertBodyHasVisibleContent(god, package.name);
                    god.BackToGod(); yield return null;
                }
            }
            finally { god.Close(); }
        }

        // A callable Odin handler can still draw an empty panel when its native clipping is nested.
        // Verify real rendered foreground below the navigation bar, rather than only window existence.
        internal static void AssertBodyHasVisibleContent(EditorWindow window, string id, string evidenceName = null)
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var parent = typeof(EditorWindow).GetField("m_Parent", flags).GetValue(window);
            var render = new RenderTexture((int)window.position.width, (int)window.position.height, 0);
            var previous = RenderTexture.active;
            Texture2D pixels = null;
            try
            {
                render.Create();
                parent.GetType().GetMethod("GrabPixels", flags).Invoke(parent, new object[] { render, new Rect(0, 0, window.position.width, window.position.height) });
                RenderTexture.active = render;
                pixels = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0); pixels.Apply();
                var colors = pixels.GetPixels32(); int foreground = 0;
                for (int y = 100; y < render.height - 100; y += 2)
                    for (int x = 10; x < render.width - 10; x += 2)
                    {
                        var color = colors[y * render.width + x];
                        if (color.r > 100 && color.g > 100 && color.b > 100) foreground++;
                    }
                Assert.That(foreground, Is.GreaterThan(100), id + " must render actual tools below Back, not a blank embedded body.");
                string output = Environment.GetEnvironmentVariable("GGF_SETUP_EVIDENCE");
                if (evidenceName != null && !string.IsNullOrEmpty(output))
                {
                    string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(output, evidenceName + ".png"));
                    Assert.That(path.Length, Is.LessThanOrEqualTo(259));
                    if (SystemInfo.graphicsUVStartsAtTop)
                    {
                        var source = pixels.GetPixels(); var flipped = new Color[source.Length];
                        for (int y = 0; y < render.height; y++) Array.Copy(source, y * render.width, flipped, (render.height - 1 - y) * render.width, render.width);
                        pixels.SetPixels(flipped); pixels.Apply();
                    }
                    System.IO.File.WriteAllBytes(path, pixels.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = previous;
                if (pixels) UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }

        /// <summary>Asserts leaving Documentation Cancels Its Pending Nested Navigation using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator LeavingDocumentationCancelsItsPendingNestedNavigation()
        {
            var god = ScriptableObject.CreateInstance<BrickManagerWindow>(); god.Show();
            try
            {
                god.OpenCommandmentsPanel();
                var child = god.EmbeddedWindowForTests;
                Assert.That((bool)child.GetType().GetField("EmbeddedInGod", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(child), Is.True, "Actual installed identity must select the update-free documentation view.");
                var navigate = (Action<string>)child.GetType().GetField("EmbeddedNavigation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(child);
                Assert.That(navigate, Is.Not.Null);
                god.BackToGod();
                navigate(BrickHost.GodId);
                for (int frame = 0; frame < 3; frame++) yield return null;
                Assert.That(god.ViewingBrickPanel, Is.False);
                Assert.That(god.EmbeddedWindowForTests, Is.Null);
            }
            finally { god.Close(); }
        }
    }
}
