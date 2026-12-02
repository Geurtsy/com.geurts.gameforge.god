// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Optional Documentation behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class OptionalDocumentationTests
    {
        private Func<string, Type> _previousResolver;
        private Func<string, bool> _previousMenuExecutor;

        /// <summary>Retains the production API and menu resolvers before installing isolated test doubles.</summary>
        [SetUp] public void SetUp()
        {
            _previousResolver = DocumentationBridge.ResolveTypeForTests;
            _previousMenuExecutor = DocumentationBridge.ExecuteMenuItemForTests;
        }
        /// <summary>Restores both bridge resolvers so fixtures cannot affect later integrations.</summary>
        [TearDown] public void TearDown()
        {
            DocumentationBridge.ResolveTypeForTests = _previousResolver;
            DocumentationBridge.ExecuteMenuItemForTests = _previousMenuExecutor;
        }

        /// <summary>God remains idle and reports an actionable setup prerequisite when the companion assembly is absent.</summary>
        [Test] public void MissingCompanionDoesNotBlockPackageManagerOrPretendToBeWorking()
        {
            DocumentationBridge.ResolveTypeForTests = _ => null;
            Assert.That(DocumentationBridge.IsInstalled, Is.False);
            Assert.That(DocumentationBridge.IsBusy, Is.False);
            Assert.That(DocumentationBridge.IsSetupBlocked, Is.True);
            Assert.That(DocumentationBridge.StatusMessage, Does.Contain("The God Commandments Editor service is unavailable"));
            Assert.That(BuildForgeStatus.ReadWaitingReason(), Is.Null, "Local foundation readiness is separate from the old optional shim simulation.");
            Assert.That(DocumentationBridge.ContentAvailability, Is.EqualTo("Unknown"));
            var error = Assert.Throws<InvalidOperationException>(() => DocumentationBridge.UpdateContent());
            Assert.That(error.Message, Is.EqualTo(DocumentationBridge.MissingMessage));
            Assert.Throws<InvalidOperationException>(() => DocumentationBridge.InstallGitIgnore("uninspected-project"));
        }

        /// <summary>A catalogue can install God alone while keeping Documentation as a separate user-selected package.</summary>
        [Test] public void GodCatalogueDoesNotAutomaticallySelectDocumentation()
        {
            CatalogueEntry Entry(string id, string name) => new CatalogueEntry
            {
                id = id, name = name, description = "Available package", website = "https://github.com/Geurtsy",
                version = "0.8.0", released = true, sourceKind = "git",
                source = "https://github.com/Geurtsy/" + id + ".git#" + new string('a', 40)
            };
            var catalogue = BrickCatalogue.Parse(JsonUtility.ToJson(new BrickCatalogue
            {
                schemaVersion = 1, bricks = new[] { Entry(BrickHost.GodId, "Geurts Game Forge God"),
                    Entry(BrickHost.DocumentationId, "Geurts Game Forge Commandments Companion") }
            }));
            var entries = BrickInventory.Merge(catalogue, Array.Empty<UnityEditor.PackageManager.PackageInfo>());
            foreach (var entry in entries) { entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.TargetSource = entry.Catalogue.source; }
            var god = entries.Single(entry => entry.Id == BrickHost.GodId);
            var selected = new Dictionary<string, BrickEntry> { [god.Id] = god };
            BrickManagerController.AddDependencies(selected, entries, Array.Empty<UnityEditor.PackageManager.PackageInfo>());
            Assert.That(selected.Keys, Is.EquivalentTo(new[] { BrickHost.GodId }));
            Assert.That(entries.Single(entry => entry.Id == BrickHost.DocumentationId).IsInstallable, Is.True);
        }

        /// <summary>Existing setup APIs continue working with an older companion, while new content actions explain the needed update.</summary>
        [Test] public void OldCompanionKeepsSetupAndExplainsContentUpgrade()
        {
            DocumentationBridge.ResolveTypeForTests = name => name.Contains("CommandmentsSetupIntegration") ? typeof(FakeSetup) : null;
            Assert.That(DocumentationBridge.IsInstalled, Is.True);
            Assert.That(DocumentationBridge.SupportsContentActions, Is.False);
            Assert.That(DocumentationBridge.IsBusy, Is.False);
            Assert.That(DocumentationBridge.IsGitIgnoreInstalled("project"), Is.True);
            Assert.That(DocumentationBridge.ContentActionUnavailableReason, Is.EqualTo(DocumentationBridge.UpgradeMessage));
        }

        /// <summary>Legacy API companions try only the current fixed menu followed by the fixed legacy fallback when needed.</summary>
        /// <param name="currentAvailable">Caller-supplied bool input selecting the current available for this operation.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void OldCompanionWindowUsesOnlyTheFixedCurrentAndLegacyMenuRoutes(bool currentAvailable)
        {
            DocumentationBridge.ResolveTypeForTests = name => name.Contains("CommandmentsSetupIntegration") ? typeof(FakeSetup) : null;
            var attempted = new List<string>();
            DocumentationBridge.ExecuteMenuItemForTests = path =>
            {
                attempted.Add(path);
                return currentAvailable || path == "Tools/Geurts Game Forge/Documentation";
            };
            DocumentationBridge.OpenDocumentation();
            Assert.That(attempted, Is.EqualTo(currentAvailable
                ? new[] { "Tools/Geurts Game Forge/Commandments Companion" }
                : new[] { "Tools/Geurts Game Forge/Commandments Companion", "Tools/Geurts Game Forge/Documentation Companion", "Tools/Geurts Game Forge/Documentation" }));
        }

        /// <summary>Missing companion menus report an actionable package upgrade after exhausting only the three known routes.</summary>
        [Test] public void UnavailableOldCompanionWindowReportsItsUpgradeWithoutInvokingOtherMenus()
        {
            DocumentationBridge.ResolveTypeForTests = name => name.Contains("CommandmentsSetupIntegration") ? typeof(FakeSetup) : null;
            var attempted = new List<string>();
            DocumentationBridge.ExecuteMenuItemForTests = path => { attempted.Add(path); return false; };
            var error = Assert.Throws<InvalidOperationException>(() => DocumentationBridge.OpenDocumentation());
            Assert.That(attempted, Is.EqualTo(new[] { "Tools/Geurts Game Forge/Commandments Companion", "Tools/Geurts Game Forge/Documentation Companion", "Tools/Geurts Game Forge/Documentation" }));
            Assert.That(error.Message, Does.Contain("Update Game Forge God"));
        }

        /// <summary>The bridge forwards content checks, updates and events to one public API and retains useful underlying errors.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task PublicApiCallsAndEventsAreForwardedWithoutAnotherUpdater()
        {
            FakeContent.Checks = FakeContent.Updates = FakeContent.Opens = 0;
            DocumentationBridge.ResolveTypeForTests = name => name.Contains("CommandmentsSetupIntegration") ? typeof(FakeSetup) : typeof(FakeContent);
            DocumentationBridge.ExecuteMenuItemForTests = _ => throw new InvalidOperationException("The public API must take precedence over menu paths.");
            int changes = 0;
            Action handler = () => changes++;
            DocumentationBridge.Changed += handler;
            try
            {
                await DocumentationBridge.CheckContentForUpdatesAsync();
                DocumentationBridge.UpdateContent();
                DocumentationBridge.OpenDocumentation();
                Assert.That(FakeContent.Checks, Is.EqualTo(1));
                Assert.That(FakeContent.Updates, Is.EqualTo(1));
                Assert.That(FakeContent.Opens, Is.EqualTo(1));
                Assert.That(changes, Is.EqualTo(2));
                Assert.That(DocumentationBridge.ContentProgress, Is.EqualTo(.5f));
                var error = Assert.Throws<InvalidOperationException>(() => DocumentationBridge.InstallGitIgnore("project"));
                Assert.That(error.Message, Is.EqualTo("Preserved existing file."));
            }
            finally { DocumentationBridge.Changed -= handler; }
            FakeContent.RaiseChanged();
            Assert.That(changes, Is.EqualTo(2));
        }

        /// <summary>Simulates the optional setup interface for installed Git ignore observations and installer failures.</summary>
        private static class FakeSetup
        {
            public static bool IsBusy => false;
            /// <summary>Reports the fixture project as containing the approved Git ignore.</summary>
            /// <param name="root">The project root presented to the fake setup owner.</param>
            /// <returns>Whether it is the designated fixture root.</returns>
            public static bool IsGitIgnoreInstalled(string root) => root == "project";
            /// <summary>Simulates refusal to overwrite an existing project file.</summary>
            /// <param name="root">The project root presented to the fake installer.</param>
            /// <returns>This fixture always throws instead of installing a file.</returns>
            public static bool InstallGitIgnore(string root) => throw new InvalidOperationException("Preserved existing file.");
        }

        /// <summary>Tracks calls to the optional Commandments content API and emits status changes.</summary>
        private static class FakeContent
        {
            public static int Checks, Updates, Opens;
            public static bool IsBusy => false;
            public static string ActionUnavailableReason => null;
            public static float? Progress => .5f;
            public static event Action Changed;
            /// <summary>Counts an explicit metadata check and publishes the resulting notification.</summary>
            /// <returns>The completed check task.</returns>
            public static Task CheckForUpdatesAsync() { Checks++; Changed?.Invoke(); return Task.CompletedTask; }
            /// <summary>Counts an explicit content update and publishes the resulting notification.</summary>
            public static void UpdateDocumentation() { Updates++; Changed?.Invoke(); }
            /// <summary>Records public API openings without displaying a native Editor window.</summary>
            public static void OpenWindow() { Opens++; }
            /// <summary>Emits a fake content change without requesting an update.</summary>
            public static void RaiseChanged() => Changed?.Invoke();
        }
    }
}
