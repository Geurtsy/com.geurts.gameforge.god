// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Checks the Editor service owner, compatible public API and passive-adapter transition guards.</summary>
    public sealed class OwnershipTests
    {
        /// <summary>God owns the versioned Editor API without an adapter or runtime content dependency.</summary>
        [Test] public void GodOwnsEditorApiWithoutCompanionOrRuntimeDocumentationDependency()
        {
            Assert.That(CommandmentsIntegration.OwnerPackageId, Is.EqualTo(BrickHost.GodId));
            Assert.That(typeof(CommandmentsIntegration).Assembly.GetName().Name, Is.EqualTo("Geurts.GameForge.God.Editor"));
            Assert.That(typeof(BrickHost).Assembly.GetReferencedAssemblies().Select(x => x.Name),
                Has.None.EqualTo("Geurts.GameForge.Documentation.Editor"));
            Assert.That(CommandmentsIntegration.ApiVersion, Is.EqualTo("1.3.0"));
        }

        /// <summary>Asserts old Implementation Blocks Both Owners Without Blocking Package Transition using isolated fixture state.</summary>
        [Test] public void OldImplementationBlocksBothOwnersWithoutBlockingPackageTransition()
        {
            var old = CommandmentsHost.LegacyForTests;
            try
            {
                CommandmentsHost.LegacyForTests = () => typeof(OldOwner);
                Assert.That(CommandmentsIntegration.ActionUnavailableReason, Is.EqualTo(CommandmentsHost.TransitionMessage));
                Assert.That(CommandmentsIntegration.StatusMessage, Is.EqualTo(CommandmentsHost.TransitionMessage));
                Assert.That(CommandmentsIntegration.IsBusy, Is.False, "An idle legacy implementation must not prevent updating its package.");
                Assert.Throws<InvalidOperationException>(() => CommandmentsIntegration.CheckForUpdatesAsync());
                Assert.That(CommandmentsHost.IsLegacyOwner(typeof(Adapter)), Is.False);
                Assert.That(CommandmentsHost.IsLegacyOwner(null), Is.False);
            }
            finally { CommandmentsHost.LegacyForTests = old; }
        }

        /// <summary>Asserts active Legacy Work Blocks Package Changes Until It Finishes using isolated fixture state.</summary>
        [Test] public void ActiveLegacyWorkBlocksPackageChangesUntilItFinishes()
        {
            var old = CommandmentsHost.LegacyForTests;
            try
            {
                CommandmentsHost.LegacyForTests = () => typeof(BusyOwner);
                Assert.That(CommandmentsIntegration.IsBusy, Is.True);
                Assert.That(DocumentationBridge.BlocksPackageOperations, Is.True);
            }
            finally { CommandmentsHost.LegacyForTests = old; }
        }

        /// <summary>Asserts adapter Is Released For Existing Installations But Excluded From Fresh Install Selection using isolated fixture state.</summary>
        [Test] public void AdapterIsReleasedForExistingInstallationsButExcludedFromFreshInstallSelection()
        {
            var adapter = new BrickEntry
            {
                Catalogue = new CatalogueEntry { id = BrickHost.DocumentationId, compatibilityOnly = true, released = true,
                    sourceKind = "git", source = "https://github.com/Geurtsy/com.geurts.gameforge.commandments.git#" + new string('a',40) },
                UpdateState = UPDATE_STATE.AVAILABLE, TargetSource = "verified"
            };
            Assert.That(adapter.IsInstallable, Is.False);
            adapter.Installed = Geurts.GameForge.God.Tests.UpdateStatusTests.Package("0.14.1", new string('b', 40));
            adapter.AvailableVersion = "0.15.0";
            Assert.That(adapter.CanUpdate, Is.True, "Compatibility-only must not strand an existing installation.");
        }

        /// <summary>Asserts catalogue Accepts Independent Big Bang And Passive Adapter But Still Requires God For Ordinary Bricks using isolated fixture state.</summary>
        [Test] public void CatalogueAcceptsIndependentBigBangAndPassiveAdapterButStillRequiresGodForOrdinaryBricks()
        {
            const string json = "{\"schemaVersion\":1,\"bricks\":[{\"id\":\"com.geurts.gameforge.bigbang\",\"name\":\"Geurts Game Forge BigBang\",\"description\":\"Initial installer\",\"website\":\"https://github.com/Geurtsy/GeurtsGameForgeBigBang\",\"dependencies\":[]},{\"id\":\"com.geurts.gameforge.documentation\",\"name\":\"Geurts Game Forge Commandments Compatibility\",\"description\":\"Passive adapter\",\"website\":\"https://github.com/Geurtsy/com.geurts.gameforge.commandments\",\"compatibilityOnly\":true,\"dependencies\":[]}]}";
            Assert.That(BrickCatalogue.Parse(json).bricks[1].compatibilityOnly, Is.True);
            Assert.Throws<InvalidDataException>(() => BrickCatalogue.Parse(json.Replace("com.geurts.gameforge.bigbang", "com.geurts.gameforge.ordinary")));
        }

        /// <summary>Asserts local Reader Is Offline Bounded And Does Not Access Game Design Or Legacy Content using isolated fixture state.</summary>
        [Test] public void LocalReaderIsOfflineBoundedAndDoesNotAccessGameDesignOrLegacyContent()
        {
            string root = Path.Combine(Path.GetTempPath(), "GeurtsReader-" + Guid.NewGuid().ToString("N"));
            string folder = Path.Combine(root, "GeurtsGameForgeCommandments");
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "AI_READ_FIRST.md"), "read the manifest");
                Assert.That(CommandmentsIntegration.ReadLocalDocumentAt(root, "AI_READ_FIRST.md"), Is.EqualTo("read the manifest"));
                Assert.Throws<InvalidDataException>(() => CommandmentsIntegration.ReadLocalDocumentAt(root, "../Docs/GameDesign/private.md"));
                Assert.Throws<FileNotFoundException>(() => CommandmentsIntegration.ReadLocalDocumentAt(root, "missing.md"));
                Assert.That(Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length, Is.EqualTo(1));
                Assert.That(Directory.Exists(Path.Combine(root, "Docs")), Is.False);
            }
            finally { DocumentationFileOperations.DeleteDirectoryBestEffort(root); }
        }

        /// <summary>Asserts preference Identities And Content Mutation Boundary Are Unchanged using isolated fixture state.</summary>
        [Test] public void PreferenceIdentitiesAndContentMutationBoundaryAreUnchanged()
        {
            Assert.That(DocumentationModule.KeyForProject("C:/Forge/Test"), Is.EqualTo("GeurtsGameForge.Documentation.ModuleEnabled.C:\\FORGE\\TEST"));
            Assert.That(DocumentationPackageConstants.LegacyPreferenceIdentity, Is.EqualTo("com.geurts.gameforge.documentation"));
            Assert.That(DocumentationPackageConstants.ExpectedSchemaVersion, Is.EqualTo("3.0.0"));
            Assert.That(DocumentationPackageConstants.ManagedDocumentationDirectory, Is.EqualTo("GeurtsGameForgeCommandments"));
            Assert.That(DocumentationPackageConstants.ExpectedManagedAiRoutes.Select(x => x.Destination), Is.EqualTo(new[] {
                ".github/copilot-instructions.md", ".github/instructions/geurts-unity.instructions.md", ".github/instructions/geurts-game-design.instructions.md" }));
        }

        /// <summary>Simulates an idle legacy service that still occupies the Commandments owner slot.</summary>
        private static class OldOwner { public static bool IsBusy => false; }
        /// <summary>Simulates a legacy service that must finish active work before package changes.</summary>
        private static class BusyOwner { public static bool IsBusy => true; }
        /// <summary>Models the passive forwarding protocol that is excluded from legacy-owner conflicts.</summary>
        private static class Adapter { public static int AdapterProtocolVersion => 1; }
    }
}
