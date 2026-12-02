// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Planned Catalogue behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class PlannedCatalogueTests
    {
        /// <summary>Builds an unreleased Settings catalogue entry with no install source.</summary>
        /// <returns>The planned brick entry used to test display and operation admission.</returns>
        internal static BrickEntry Planned() => new BrickEntry
        {
            Catalogue = new CatalogueEntry
            {
                id = "com.geurts.gameforge.settings", name = "Geurts Game Forge Settings System",
                description = "Shared configuration and settings.", website = "https://github.com/Geurtsy/GeurtsGameForge",
                released = false, version = "", source = "", sourceKind = "",
                dependencies = new[] { new CatalogueDependency { id = BrickHost.GodId, minimumVersion = "" } }
            }
        };

        /// <summary>Asserts unreleased Entries Parse And Stay Planned Without Invented Release Metadata using isolated fixture state.</summary>
        [Test] public void UnreleasedEntriesParseAndStayPlannedWithoutInventedReleaseMetadata()
        {
            var entry = Planned();
            var catalogue = BrickCatalogue.Parse(JsonUtility.ToJson(new BrickCatalogue { schemaVersion = 1, bricks = new[] { entry.Catalogue } }));
            var merged = BrickInventory.Merge(catalogue, Array.Empty<UnityEditor.PackageManager.PackageInfo>())[0];
            Assert.That(merged.PackageState, Is.EqualTo(PACKAGE_STATE.PLANNED));
            Assert.That(merged.IsInstallable, Is.False); Assert.That(merged.CanUpdate, Is.False);
            var status = BrickCardStatus.Read(merged, new OperationRecord());
            Assert.That(status.Label, Is.EqualTo("NOT RELEASED")); Assert.That(status.Tone, Is.EqualTo(CARD_TONE.PURPLE));
            Assert.That(status.Busy, Is.False); Assert.That(status.Progress, Is.Zero);
        }

        /// <summary>Asserts planned Checks Make No Remote Request And Clear Any Stale Target using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task PlannedChecksMakeNoRemoteRequestAndClearAnyStaleTarget()
        {
            var entry = Planned();
            entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "1.0.0"; entry.TargetSource = "old source"; entry.TargetCommit = new string('a', 40);
            await UpdateChecker.Check(entry, (url, token, accept) => throw new Exception("Planned entries must not contact a package source."));
            Assert.That(entry.PackageState, Is.EqualTo(PACKAGE_STATE.PLANNED));
            Assert.That(entry.TargetSource, Is.Null); Assert.That(entry.TargetCommit, Is.Null); Assert.That(entry.AvailableVersion, Is.Null);
            Assert.That(entry.LastChecked, Is.Null); Assert.That(entry.IsInstallable, Is.False);
        }

        /// <summary>Asserts bulk Checks Skip Planned Entries using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task BulkChecksSkipPlannedEntries()
        {
            var controller = new BrickManagerController();
            var entry = Planned(); bool displayedChecking = false;
            controller.Changed += () => displayedChecking |= entry.UpdateState == UPDATE_STATE.CHECKING;
            await controller.Check(new[] { entry });
            Assert.That(displayedChecking, Is.False); Assert.That(entry.LastChecked, Is.Null);
            Assert.That(entry.IsInstallable, Is.False); Assert.That(entry.CanUpdate, Is.False);
        }

        /// <summary>Asserts installed State Overrides An Unreleased Catalogue Entry using isolated fixture state.</summary>
        [Test] public void InstalledStateOverridesAnUnreleasedCatalogueEntry()
        {
            var entry = Planned(); entry.Installed = UpdateStatusTests.Package("0.5.2", new string('a', 40));
            Assert.That(entry.PackageState, Is.EqualTo(PACKAGE_STATE.INSTALLED)); Assert.That(entry.IsPlanned, Is.False);
            entry.UpdateState = UPDATE_STATE.AVAILABLE;
            Assert.That(BrickCardStatus.Read(entry, new OperationRecord()).Label, Is.EqualTo("UPDATE AVAILABLE"));
            Assert.That(entry.PackageState, Is.EqualTo(PACKAGE_STATE.INSTALLED));
        }

        /// <summary>Asserts published Package Remains Available While Its Source Check Fails using isolated fixture state.</summary>
        [Test] public void PublishedPackageRemainsAvailableWhileItsSourceCheckFails()
        {
            var entry = Planned(); entry.Catalogue.released = true; entry.UpdateState = UPDATE_STATE.FAILED;
            Assert.That(entry.PackageState, Is.EqualTo(PACKAGE_STATE.AVAILABLE));
            Assert.That(BrickCardStatus.Read(entry, new OperationRecord()).Label, Is.EqualTo("CHECK FAILED"));
            Assert.That(entry.IsInstallable, Is.False);
        }
    }
}
