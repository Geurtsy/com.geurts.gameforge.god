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
        /// <summary>Builds a registered-package fixture with the requested brick identity.</summary>
        /// <param name="id">The test package identifier.</param>
        /// <returns>The simulated Unity package information.</returns>
        private static UnityEditor.PackageManager.PackageInfo Package(string id)
        {
            var package = UpdateStatusTests.Package("1.0.0", null);
            typeof(UnityEditor.PackageManager.PackageInfo).GetField("m_Name", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(package, id);
            return package;
        }
        /// <summary>Records when the fixture&apos;s standalone menu action is invoked.</summary>
        [BrickEditorMenu(Id, PanelType = typeof(PanelFixture))]
        private static void OpenFixture() { _opened++; }
        /// <summary>Exercises Panel Fixture behavior with isolated inputs and owned fixture cleanup.</summary>
        public sealed class PanelFixture : EditorWindow
        {
            internal int Disables;
            /// <summary>Counts when a test panel&apos;s Unity window is disabled.</summary>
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
        /// <summary>Checks that registered and Odin-backed panels attach owned content without opening a native window.</summary>
        [Test]
        public void InstalledPrimaryWindowsAttachTheirOwnedContent()
        {
            var god = ScriptableObject.CreateInstance<BrickManagerWindow>();
            var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()
                .Where(package => package.name.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal) && !package.name.EndsWith(".fmod", StringComparison.Ordinal));
            try
            {
                Assert.That(packages.Any(package => package.name == BrickHost.GodId), Is.True);
                foreach (var package in packages)
                {
                    var entry = new BrickEntry { Installed = package };
                    Type registered = BrickEditorMenus.Shared.PanelType(entry, out _);
                    if (package.name == "com.geurts.gameforge.bigbang")
                        Assert.That(registered, Is.Null, "The independent installer supplies no God panel provider.");
                    Type expected = package.name == BrickHost.DocumentationId
                        ? typeof(Geurts.GameForge.God.Editor.Commandments.CommandmentsWindow)
                        : registered ?? typeof(BrickInformationWindow);
                    AssertOwnedContent(god, entry, expected);
                }
                god.PanelTypeForTests = _ => typeof(BrickManagerWindow);
                AssertOwnedContent(god, new BrickEntry { Installed = Package(Id) }, typeof(BrickManagerWindow));
            }
            finally { UnityEngine.Object.DestroyImmediate(god); }
        }

        /// <summary>Checks the registered child, body content and owned navigation lifecycle.</summary>
        /// <param name="god">The dashboard instance hosting the panel.</param>
        /// <param name="entry">The package selected for the panel.</param>
        /// <param name="expected">The expected embedded window type.</param>
        private static void AssertOwnedContent(BrickManagerWindow god, BrickEntry entry, Type expected)
        {
            god.OpenBrickPanel(entry);
            var child = god.EmbeddedWindowForTests;
            Assert.That(child, Is.Not.Null, entry.Id);
            Assert.That(child.GetType(), Is.EqualTo(expected), entry.Id);
            Assert.That(god.EmbeddedDrawFailureForTests, Is.Null, entry.Id);
            Assert.That(god.rootVisualElement.Q<Button>("brick_panel_back"), Is.Not.Null);
            var body = god.rootVisualElement.Q<VisualElement>("brick_panel_content");
            Assert.That(body.childCount, Is.EqualTo(1), entry.Id);
            if (child is Sirenix.OdinInspector.Editor.OdinEditorWindow)
            {
                var container = body.Q<IMGUIContainer>("brick_panel_imgui");
                Assert.That(container, Is.Not.Null, entry.Id);
                Assert.That(container.onGUIHandler, Is.Not.Null, entry.Id);
            }
            else
            {
                Assert.That(body[0], Is.SameAs(child.rootVisualElement), entry.Id);
                Assert.That(child.rootVisualElement.childCount, Is.GreaterThan(0), entry.Id);
            }
            god.BackToGod();
            Assert.That(child == null, Is.True, entry.Id);
            Assert.That(god.rootVisualElement.Q("brick_panel_content"), Is.Null, entry.Id);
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
