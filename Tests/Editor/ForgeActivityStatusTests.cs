// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Forge Activity Status behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeActivityStatusTests
    {
        /// <summary>Keeps the latest eight entries in order and refreshes edited or cleared history.</summary>
        [Test]
        public void DashboardHistoryRefreshesOnlyWhenTheVisibleResultsChange()
        {
            var history = new List<string> { "older 1", "older 2", "one", "two", "three", null, "five", "six", "seven", "eight" };
            var display = new BrickManagerWindow.ActivityHistory();
            display.Update(history);
            Assert.That(display.Count, Is.EqualTo(8));
            Assert.That(display.Title, Is.EqualTo("Recent results (8)"));
            string previous = display.Text;
            Assert.That(previous, Is.EqualTo("• one\n• two\n• three\n• \n• five\n• six\n• seven\n• eight"));
            history[0] = "outside the visible tail";
            display.Update(history);
            Assert.That(display.Text, Is.SameAs(previous));
            history[9] = "edited without changing count";
            display.Update(history);
            Assert.That(display.Text, Does.EndWith("• edited without changing count"));
            history.Add("new result");
            display.Update(history);
            Assert.That(display.Text, Does.StartWith("• two"));
            Assert.That(display.Text, Does.EndWith("• new result"));
            display.Update(null);
            Assert.That(display.Count, Is.Zero);
            Assert.That(display.Text, Is.Empty);
            Assert.That(display.Title, Is.Empty);
        }

        /// <summary>Updates package counts when catalogue data changes in place and reuses labels while the counts match.</summary>
        [Test]
        public void DashboardSummaryReusesLabelsAndObservesInPlacePackageChanges()
        {
            var release = new CatalogueEntry { id = "com.geurts.gameforge.fixture", released = true };
            var entries = new List<BrickEntry> { new BrickEntry { Catalogue = release }, new BrickEntry() };
            var display = new BrickManagerWindow.DashboardSummary();
            display.Refresh(entries, null);

            string inventory = display.Inventory;
            string lifecycle = display.Lifecycle;
            Assert.That(inventory, Is.EqualTo("0 INSTALLED     ·     1 AVAILABLE     ·     1 PLANNED"));
            Assert.That(lifecycle, Is.EqualTo("0 RUNNING     ·     UNITY " + Application.unityVersion));
            Assert.That(display.HasLocalPackages, Is.False);
            display.Refresh(entries, null);
            Assert.That(display.Inventory, Is.SameAs(inventory));
            Assert.That(display.Lifecycle, Is.SameAs(lifecycle));

            release.released = false;
            display.Refresh(entries, null);
            Assert.That(display.Inventory, Is.EqualTo("0 INSTALLED     ·     0 AVAILABLE     ·     2 PLANNED"));
            Assert.That(display.Lifecycle, Is.SameAs(lifecycle));

            entries.Clear();
            display.Refresh(entries, null);
            Assert.That(display.Inventory, Is.EqualTo("0 INSTALLED     ·     0 AVAILABLE     ·     0 PLANNED"));
        }

        /// <summary>Uses available package evidence when a retained queue cannot identify its active package.</summary>
        [Test]
        public void IncompleteRetainedQueueLeavesPackageCardsReadable()
        {
            var entry = new BrickEntry
            {
                Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.fixture", released = true },
                UpdateState = UPDATE_STATE.AVAILABLE
            };
            var invalid = new OperationRecord { state = OPERATION_STATE.RUNNING, jobs = null };
            Assert.That(BrickCardStatus.Read(entry, invalid).Label, Is.EqualTo("READY TO INSTALL"));
            Assert.That(BrickCardStatus.Read(entry, null).Label, Is.EqualTo("READY TO INSTALL"));

            var active = new PackageJob { id = entry.Id, remove = true };
            invalid.jobs = new List<PackageJob> { null, active };
            Assert.That(BrickCardStatus.Read(entry, invalid).Busy, Is.False);
            invalid.index = -1;
            Assert.That(BrickCardStatus.Read(entry, invalid).Busy, Is.False);
            invalid.index = 1;
            Assert.That(BrickCardStatus.Read(entry, invalid).Label, Is.EqualTo("REMOVING"));
            invalid.index = 2;
            var status = BrickCardStatus.Read(entry, invalid);
            Assert.That(status.Busy, Is.False);
            Assert.That(status.Message, Is.EqualTo(entry.CheckMessage));
        }

        /// <summary>Post-install Unity work must supersede a retained package success and keep activity running.</summary>
        /// <param name="compiling">Caller-supplied bool input selecting the compiling for this operation.</param>
        /// <param name="importing">Caller-supplied bool input selecting the importing for this operation.</param>
        /// <param name="heading">Caller-supplied string input selecting the heading for this operation.</param>
        [TestCase(true, false, "Compiling Scripts")]
        [TestCase(false, true, "Importing Assets")]
        public void UnityWorkSupersedesStalePackageSuccess(bool compiling, bool importing, string heading)
        {
            var status = ForgeActivityStatus.Read(new ForgeActivitySnapshot
            { Operation = Finished(), Compiling = compiling, Importing = importing });
            Assert.That(status.Heading, Is.EqualTo(heading));
            Assert.That(status.IsWorking, Is.True);
            Assert.That(status.Tone, Is.EqualTo(CARD_TONE.BLUE));
            Assert.That(status.Detail, Does.Not.Contain("Previous success"));
        }

        /// <summary>Current metadata and documentation phases report their real stage instead of an older package outcome.</summary>
        [Test]
        public void CurrentChecksCatalogueAndDocumentationShowChangingSourceMessages()
        {
            var snapshot = new ForgeActivitySnapshot { Operation = Finished(), CatalogueBusy = true,
                CatalogueMessage = "Validating downloaded package identities." };
            var status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Updating Catalogue"));
            Assert.That(status.Detail, Is.EqualTo(snapshot.CatalogueMessage));
            snapshot.CatalogueBusy = false; snapshot.Checking = true;
            snapshot.CheckMessage = "Package 2 of 4: Diagnostics · installed 0.6.0\nResolving the configured Git branch.";
            status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Checking for Updates"));
            Assert.That(status.Detail, Is.EqualTo(snapshot.CheckMessage));
            Assert.That(status.IsWorking, Is.True);
            snapshot.CheckMessage = "Package 2 of 4: Diagnostics · available 0.7.0\nComparing the installed package contents.";
            Assert.That(ForgeActivityStatus.Read(snapshot).Detail, Does.Contain("Comparing the installed package contents"));
            snapshot.Checking = false; snapshot.DocumentationBusy = true;
            snapshot.DocumentationMessage = "Downloading the selected documentation archive.";
            status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Updating Documentation"));
            Assert.That(status.Detail, Is.EqualTo(snapshot.DocumentationMessage));
            Assert.That(status.IsWorking, Is.True);
        }

        /// <summary>Update groups retain their intent and current ordinal, identity and version through serialized reload state.</summary>
        [Test]
        public void SerializedUpdateGroupReportsCurrentPackageAndVersion()
        {
            var operation = new OperationRecord { state = OPERATION_STATE.RUNNING, index = 1,
                message = "Waiting for Unity Package Manager.", updatedUtcTicks = 42 };
            operation.jobs.Add(new PackageJob { name = "Foundation", version = "0.13.0", updating = true });
            operation.jobs.Add(new PackageJob { name = "Diagnostics", version = "0.6.0" });
            var reloaded = JsonUtility.FromJson<OperationRecord>(JsonUtility.ToJson(operation));
            var status = ForgeActivityStatus.Read(new ForgeActivitySnapshot { Operation = reloaded });
            Assert.That(status.Heading, Is.EqualTo("Installing Updates"));
            Assert.That(status.Detail, Does.Contain("Package 2 of 2: Diagnostics 0.6.0"));
            Assert.That(status.IsWorking, Is.True);
            Assert.That(reloaded.updatedUtcTicks, Is.EqualTo(42));
            reloaded.jobs[0].updating = false;
            Assert.That(ForgeActivityStatus.Read(new ForgeActivitySnapshot { Operation = reloaded }).Heading, Is.EqualTo("Installing Packages"));
            reloaded.jobs[1].remove = true;
            Assert.That(ForgeActivityStatus.Read(new ForgeActivitySnapshot { Operation = reloaded }).Heading, Is.EqualTo("Removing Packages"));
        }

        /// <summary>Newer check outcomes replace stale operation summaries, while a subsequent package result takes precedence.</summary>
        [Test]
        public void MostRecentCompletedWorkWinsWithoutLosingFailureSeverity()
        {
            var snapshot = new ForgeActivitySnapshot { Operation = Finished(), CheckCompletedUtcTicks = 20,
                CheckMessage = "Checked four packages: one update available." };
            var status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Update Checks Complete"));
            Assert.That(status.Detail, Is.EqualTo(snapshot.CheckMessage));
            Assert.That(status.IsWorking, Is.False);
            snapshot.CheckFailed = true; snapshot.CheckMessage = "The Diagnostics source could not be reached.";
            status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Update Checks Failed"));
            Assert.That(status.Tone, Is.EqualTo(CARD_TONE.RED));
            snapshot.Operation.state = OPERATION_STATE.FAILED;
            snapshot.Operation.updatedUtcTicks = 30;
            snapshot.Operation.message = "The package request was rejected by Unity.";
            status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Package Operation Failed"));
            Assert.That(status.Detail, Is.EqualTo(snapshot.Operation.message));
        }

        /// <summary>Unavailable catalogue/check data and cancellations remain visibly non-successful and idle.</summary>
        [Test]
        public void UnavailableAndCancelledResultsRemainTruthful()
        {
            var snapshot = new ForgeActivitySnapshot { Operation = Finished(), CheckCompletedUtcTicks = 20,
                CheckMessage = "Some sources could not be checked.", CheckUnavailable = true };
            Assert.That(ForgeActivityStatus.Read(snapshot).Tone, Is.EqualTo(CARD_TONE.ORANGE));
            snapshot.CheckCompletedUtcTicks = 0; snapshot.CatalogueCompletedUtcTicks = 30;
            snapshot.CatalogueFailed = true; snapshot.CatalogueMessage = "Offline. Previous catalogue retained.";
            var status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Catalogue Update Failed"));
            Assert.That(status.Tone, Is.EqualTo(CARD_TONE.RED));
            Assert.That(status.IsWorking, Is.False);
            snapshot.CatalogueFailed = false; snapshot.CatalogueCancelled = true;
            Assert.That(ForgeActivityStatus.Read(snapshot).Heading, Is.EqualTo("Catalogue Update Cancelled"));
            snapshot.CatalogueCompletedUtcTicks = 0; snapshot.Operation.state = OPERATION_STATE.CANCELLED;
            Assert.That(ForgeActivityStatus.Read(snapshot).Heading, Is.EqualTo("Package Operation Cancelled"));
            snapshot.CompilationFailed = true;
            Assert.That(ForgeActivityStatus.Read(snapshot).Heading, Is.EqualTo("Compilation Failed"));
        }

        /// <summary>A rejected click remains visible after unrelated work ends, without changing the verified check result.</summary>
        /// <param name="heading">Caller-supplied string input selecting the heading for this operation.</param>
        [TestCase("Update Not Started")]
        [TestCase("Update Check Not Started")]
        public void ActionWarningOutranksOlderSuccessAndPendingSetup(string heading)
        {
            var snapshot = new ForgeActivitySnapshot { Operation = Finished(), CheckCompletedUtcTicks = 20,
                CatalogueCompletedUtcTicks = 25, CatalogueMessage = "Catalogue refreshed.", CheckMessage = "Checked sources.",
                SetupChecking = true, ActionNoticeHeading = heading, ActionNoticeMessage = "Unity was importing. Try again.", ActionNoticeUtcTicks = 30 };
            var status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo(heading));
            Assert.That(status.Detail, Is.EqualTo(snapshot.ActionNoticeMessage));
            Assert.That(status.IsWorking, Is.False); Assert.That(status.Tone, Is.EqualTo(CARD_TONE.ORANGE));
            snapshot.Importing = true;
            Assert.That(ForgeActivityStatus.Read(snapshot).Heading, Is.EqualTo("Importing Assets"));
            snapshot.Importing = false;
            snapshot.Operation.updatedUtcTicks = 40;
            snapshot.CatalogueCompletedUtcTicks = 50; snapshot.CheckCompletedUtcTicks = 45;
            Assert.That(ForgeActivityStatus.Read(snapshot).Heading, Is.EqualTo(heading));
            snapshot.ActionNoticeUtcTicks = 0; snapshot.SetupChecking = false;
            Assert.That(ForgeActivityStatus.Read(snapshot).Heading, Is.EqualTo("Catalogue Updated"));
        }

        /// <summary>Waiting on required tools is an idle warning rather than animated metadata work.</summary>
        [Test] public void MetadataWaitReportsReasonWithoutClaimingActiveWork()
        {
            var snapshot = new ForgeActivitySnapshot { Operation = Finished(), SetupChecking = true,
                MetadataWaitReason = "Documentation requires its tools." };
            var status = ForgeActivityStatus.Read(snapshot);
            Assert.That(status.Heading, Is.EqualTo("Update Checks Waiting"));
            Assert.That(status.Detail, Does.Contain("requires its tools").And.Contain("resume automatically"));
            Assert.That(status.Tone, Is.EqualTo(CARD_TONE.ORANGE)); Assert.That(status.IsWorking, Is.False);
        }

        /// <summary>The final install message must not promise another queued operation or assert compilation success.</summary>
        [Test]
        public void FinalPackageMessageDoesNotWaitForNonexistentNextOperation()
        {
            Assert.That(PackageOperations.InstalledItemMessage("0.13.0", false), Does.Not.Contain("next operation"));
            Assert.That(PackageOperations.InstalledItemMessage("0.13.0", false), Does.Contain("reported separately"));
            Assert.That(PackageOperations.InstalledItemMessage("0.13.0", true), Does.Contain("before the next operation"));
        }

        /// <summary>Malformed retained activity must produce a visible error instead of breaking the dashboard draw loop.</summary>
        /// <param name="index">Caller-supplied int input selecting the index for this operation.</param>
        /// <param name="missingJobs">Caller-supplied bool input selecting the missing jobs for this operation.</param>
        [TestCase(-1, false)]
        [TestCase(2, false)]
        [TestCase(0, true)]
        public void MalformedRunningRecordRemainsInspectable(int index, bool missingJobs)
        {
            var record = new OperationRecord { state = OPERATION_STATE.RUNNING, index = index };
            record.jobs.Add(new PackageJob { name = "God", updating = true });
            if (missingJobs) record.jobs = null;
            var status = ForgeActivityStatus.Read(new ForgeActivitySnapshot { Operation = record });
            Assert.That(status.Heading, Is.EqualTo("Package Activity Unavailable"));
            Assert.That(status.Tone, Is.EqualTo(CARD_TONE.RED));
            Assert.That(status.IsWorking, Is.False);
            Assert.That(status.Detail, Does.Contain("Review installed packages"));
        }

        /// <summary>Pending setup cannot mask script errors; real metadata work may still report its active stage.</summary>
        [Test]
        public void CompileErrorOutranksPendingSetupButNotAnActiveCheck()
        {
            var state = new ForgeActivitySnapshot { Operation = Finished(), SetupChecking = true, CompilationFailed = true };
            Assert.That(ForgeActivityStatus.Read(state).Heading, Is.EqualTo("Compilation Failed"));
            state.Checking = true; state.CheckMessage = "Checking the configured source.";
            Assert.That(ForgeActivityStatus.Read(state).Heading, Is.EqualTo("Checking for Updates"));
        }

        /// <summary>Unrelated controller notices cannot change the retained check result used by activity presentation.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task CompletedCheckSummaryIsStableAndUnexpectedFailureReplacesIt()
        {
            var controller = new BrickManagerController();
            await controller.Check(Array.Empty<BrickEntry>());
            string completed = controller.CheckResultMessage;
            Assert.That(completed, Does.Contain("Checked 0 package"));
            typeof(BrickManagerController).GetProperty("Message").SetValue(controller, "A brick was disabled; settings retained.");
            Assert.That(controller.CheckResultMessage, Is.EqualTo(completed));
            var error = Assert.ThrowsAsync<InvalidOperationException>(async () => await controller.Check(FailingEntries()));
            Assert.That(error.Message, Is.EqualTo("Inventory unavailable"));
            Assert.That(controller.CheckFailed, Is.True);
            Assert.That(controller.CheckResultMessage, Does.Contain("could not complete").And.Contain("Inventory unavailable"));
            Assert.That(controller.Checking, Is.False);
        }

        /// <summary>Returns one inventory result before failing to exercise partial observation.</summary>
        /// <returns>A lazy source that fails after its first entry.</returns>
        private static IEnumerable<BrickEntry> FailingEntries()
        {
            yield return new BrickEntry { Catalogue = new CatalogueEntry { released = false } };
            throw new InvalidOperationException("Inventory unavailable");
        }

        /// <summary>Supplies a retained successful package result for precedence checks.</summary>
        /// <returns>The completed package operation with a known observation time.</returns>
        private static OperationRecord Finished() => new OperationRecord
        { state = OPERATION_STATE.SUCCEEDED, message = "Previous success", updatedUtcTicks = 10 };
    }
}
