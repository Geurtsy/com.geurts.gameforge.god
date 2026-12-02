// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using UnityEditor;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Immutable display result for the current work or most recent reported outcome.</summary>
    internal sealed class ForgeActivityStatus
    {
        internal readonly string Heading, Detail;
        internal readonly bool IsWorking;
        internal readonly float? Progress;
        internal readonly string ProgressLabel;
        internal readonly CARD_TONE Tone;

        /// <summary>Creates the complete Editor activity display for one observed outcome.</summary>
        /// <param name="heading">Visible stage or outcome title.</param>
        /// <param name="detail">Current work or latest outcome explanation.</param>
        /// <param name="working">Whether active work should animate.</param>
        /// <param name="tone">Semantic severity of the outcome.</param>
        /// <param name="progress">Measured progress, when supplied.</param>
        /// <param name="progressLabel">Current stage shown beside progress.</param>
        internal ForgeActivityStatus(string heading, string detail, bool isWorking, CARD_TONE tone, float? progress = null, string progressLabel = null)
        { Heading = heading; Detail = detail; IsWorking = isWorking; Tone = tone; Progress = ForgeProgressBar.Normalize(progress); ProgressLabel = progressLabel ?? heading; }

        /// <summary>Samples the dashboard's package, documentation, setup and Unity activity inputs.</summary>
        /// <param name="controller">Dashboard controller providing current and retained metadata outcomes.</param>
        /// <returns>The activity state with precedence applied.</returns>
        internal static ForgeActivityStatus Read(BrickManagerController controller) => Read(new ForgeActivitySnapshot
        {
            Operation = PackageOperations.instance.Record,
            Compiling = EditorApplication.isCompiling, Importing = EditorApplication.isUpdating,
            CompilationFailed = EditorUtility.scriptCompilationFailed,
            DocumentationProgress = DocumentationBridge.ContentProgress,
            CheckCompletedCount = controller?.CheckCompletedCount ?? 0, CheckTotalCount = controller?.CheckTotalCount ?? 0,
            CatalogueProgress = controller?.Catalogue.Progress,
            DocumentationBusy = DocumentationBridge.IsBusy, DocumentationMessage = DocumentationBridge.StatusMessage,
            Checking = controller?.Checking == true,
            CheckMessage = controller?.Checking == true ? controller.Message : controller?.CheckResultMessage,
            CheckCompletedUtcTicks = controller?.CheckCompletedUtcTicks ?? 0,
            CheckFailed = controller?.CheckFailed == true, CheckUnavailable = controller?.CheckUnavailable == true,
            CatalogueBusy = controller?.Catalogue.Busy == true, CatalogueMessage = controller?.Catalogue.Message,
            CatalogueFailed = controller?.Catalogue.Failed == true, CatalogueCancelled = controller?.Catalogue.Cancelled == true,
            CatalogueCompletedUtcTicks = controller?.Catalogue.CompletedUtcTicks ?? 0,
            MetadataWaitReason = controller?.MetadataWaitReason,
            ActionNoticeHeading = controller?.ActionNoticeHeading, ActionNoticeMessage = controller?.ActionNoticeMessage,
            ActionNoticeUtcTicks = controller?.ActionNoticeUtcTicks ?? 0,
            ActionNoticeTone = controller?.ActionNoticeTone ?? CARD_TONE.ORANGE,
            SetupBusy = BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy,
            SetupChecking = !BuildForgeStatus.IsCurrent && BuildForgeStatus.WaitingReason == null,
            SetupMessage = BuildForgeStatus.ProgressText
        });

        // Pure precedence policy: read-only snapshots make reload and overlapping stages testable.
        /// <summary>Selects the highest-priority activity or latest meaningful completed outcome.</summary>
        /// <param name="state">Read-only inputs from the current Editor sampling pass.</param>
        /// <returns>The visible stage, outcome and available progress.</returns>
        internal static ForgeActivityStatus Read(ForgeActivitySnapshot state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var record = state.Operation ?? new OperationRecord();
            if (state.Compiling) return Working("Compiling Scripts", "Unity is compiling scripts. Package installation does not yet verify compilation.");
            if (state.Importing) return Working("Importing Assets", "Unity is importing assets and refreshing the project. Waiting for the import to finish.");
            if (state.DocumentationBusy) return Working("Updating Documentation", state.DocumentationMessage, state.DocumentationProgress, state.DocumentationProgress.HasValue ? "Documentation download" : ForgeProgressBar.DocumentationStage(state.DocumentationMessage));
            if (record.state == OPERATION_STATE.RUNNING)
            {
                if (record.jobs == null || record.index < 0 || record.index >= record.jobs.Count || record.jobs.Any(item => item == null))
                    return new ForgeActivityStatus("Package Activity Unavailable",
                        "Saved package activity is incomplete. Review installed packages and the Unity Console before retrying the operation.", false, CARD_TONE.RED);
                var job = record.jobs[record.index];
                string heading = job?.remove == true ? "Removing Packages" : record.jobs.Any(item => item.updating) ? "Installing Updates" : "Installing Packages";
                string package = job == null ? "" : "Package " + (record.index + 1) + " of " + record.jobs.Count + ": " +
                    (string.IsNullOrEmpty(job.name) ? job.id : job.name) + (string.IsNullOrEmpty(job.version) ? "" : " " + job.version) + ".\n";
                return Working(heading, record.message?.StartsWith("Package ", StringComparison.Ordinal) == true ? record.message : package + record.message, PackageFraction(record), PackageLabel(record));
            }
            if (state.CatalogueBusy) return Working("Updating Catalogue", state.CatalogueMessage, state.CatalogueProgress, state.CatalogueProgress.HasValue ? "Catalogue download" : "Refreshing catalogue");
            if (state.Checking) return Working("Checking for Updates", state.CheckMessage, CheckFraction(state), CheckLabel(state));
            if (state.CompilationFailed) return new ForgeActivityStatus("Compilation Failed", "Unity reports script errors. Review the Console before continuing package or setup operations.", false, CARD_TONE.RED);
            if (state.SetupBusy) return Working("Building Forge Setup", state.SetupMessage);
            if (!string.IsNullOrEmpty(state.MetadataWaitReason))
                return new ForgeActivityStatus("Update Checks Waiting", state.MetadataWaitReason + " The check will resume automatically when ready.", false, CARD_TONE.ORANGE);
            // Rejected actions remain actionable guidance after their blocker completes.
            // The controller clears the notice only when accepting the next explicit action/check.
            if (state.ActionNoticeUtcTicks > 0)
                return new ForgeActivityStatus(state.ActionNoticeHeading, state.ActionNoticeMessage, false, state.ActionNoticeTone);
            if (state.SetupChecking) return Working("Checking Forge Setup", state.SetupMessage);

            // A newer completed check must not remain hidden behind yesterday's package success.
            if (state.CheckCompletedUtcTicks > 0 && state.CheckCompletedUtcTicks >= record.updatedUtcTicks &&
                state.CheckCompletedUtcTicks >= state.CatalogueCompletedUtcTicks)
            {
                string detail = state.CheckMessage;
                if (state.CatalogueFailed) detail += "\n" + state.CatalogueMessage;
                return new ForgeActivityStatus(state.CheckFailed ? "Update Checks Failed" : state.CheckUnavailable || state.CatalogueFailed ? "Update Checks Need Attention" : "Update Checks Complete",
                    detail, false, state.CheckFailed ? CARD_TONE.RED : state.CheckUnavailable || state.CatalogueFailed ? CARD_TONE.ORANGE : CARD_TONE.GREEN, CheckFraction(state), CheckLabel(state));
            }
            if (state.CatalogueCompletedUtcTicks > 0 && state.CatalogueCompletedUtcTicks >= record.updatedUtcTicks)
                return new ForgeActivityStatus(state.CatalogueFailed ? "Catalogue Update Failed" : state.CatalogueCancelled ? "Catalogue Update Cancelled" : "Catalogue Updated",
                    state.CatalogueMessage, false, state.CatalogueFailed ? CARD_TONE.RED : state.CatalogueCancelled ? CARD_TONE.ORANGE : CARD_TONE.GREEN, state.CatalogueFailed || state.CatalogueCancelled ? (float?)null : 1, "Catalogue refresh");

            switch (record.state)
            {
                case OPERATION_STATE.FAILED: return new ForgeActivityStatus("Package Operation Failed", record.message, false, CARD_TONE.RED, PackageFraction(record), PackageLabel(record));
                case OPERATION_STATE.CANCELLED: return new ForgeActivityStatus("Package Operation Cancelled", record.message, false, CARD_TONE.ORANGE, PackageFraction(record), PackageLabel(record));
                case OPERATION_STATE.SUCCEEDED: return new ForgeActivityStatus("Package Operations Complete", record.message, false, CARD_TONE.GREEN, PackageFraction(record), PackageLabel(record));
                default: return new ForgeActivityStatus("Idle", "Ready for the next catalogue check or package action.", false, CARD_TONE.NEUTRAL);
            }
        }

        /// <summary>Computes the verified job count as a fraction when the retained range is valid.</summary>
        /// <param name="record">Current package operation and completed job index.</param>
        /// <returns>The fraction or null when unavailable.</returns>
        private static float? PackageFraction(OperationRecord record) => record.jobs != null && record.jobs.Count > 0 && record.index >= 0 && record.index <= record.jobs.Count
            ? (float)record.index / record.jobs.Count : (float?)null;
        /// <summary>Formats the completed job count against the reported total.</summary>
        /// <param name="record">Current package operation and its job list.</param>
        /// <returns>The measured package progress label.</returns>
        private static string PackageLabel(OperationRecord record) => "Packages verified · " + record.index + " of " + (record.jobs?.Count ?? 0);
        /// <summary>Computes measured update-check progress once a positive total is known.</summary>
        /// <param name="state">Snapshot containing completed and total checks.</param>
        /// <returns>The fraction or null before a total is known.</returns>
        private static float? CheckFraction(ForgeActivitySnapshot state) => state.CheckTotalCount > 0 ? (float)state.CheckCompletedCount / state.CheckTotalCount : (float?)null;
        /// <summary>Formats measured check counts or the current indeterminate stage.</summary>
        /// <param name="state">Snapshot containing completed and total checks.</param>
        /// <returns>The check progress label.</returns>
        private static string CheckLabel(ForgeActivitySnapshot state) => state.CheckTotalCount > 0 ? "Packages checked · " + state.CheckCompletedCount + " of " + state.CheckTotalCount : "Checking packages";
        /// <summary>Creates a running result with useful fallback detail while the owner reports its next stage.</summary>
        /// <param name="heading">Active operation title.</param>
        /// <param name="detail">Owner-supplied detail.</param>
        /// <param name="progress">Measured fraction, when supplied.</param>
        /// <param name="progressLabel">Stage label beside progress.</param>
        /// <returns>The visible working result.</returns>
        private static ForgeActivityStatus Working(string heading, string detail, float? progress = null, string progressLabel = null) => new ForgeActivityStatus(heading,
            string.IsNullOrWhiteSpace(detail) ? "Waiting for the current operation to report its next stage." : detail, true, CARD_TONE.BLUE, progress, progressLabel);
    }

    /// <summary>Observed activity inputs only; constructing a snapshot never starts work or changes a package.</summary>
    internal sealed class ForgeActivitySnapshot
    {
        internal OperationRecord Operation;
        internal float? DocumentationProgress, CatalogueProgress;
        internal int CheckCompletedCount, CheckTotalCount;
        internal bool Compiling, Importing, CompilationFailed, DocumentationBusy, Checking, CatalogueBusy,
            CatalogueFailed, CatalogueCancelled, CheckFailed, CheckUnavailable, SetupBusy, SetupChecking;
        internal string DocumentationMessage, CheckMessage, CatalogueMessage, SetupMessage,
            MetadataWaitReason, ActionNoticeHeading, ActionNoticeMessage;
        internal long CheckCompletedUtcTicks, CatalogueCompletedUtcTicks, ActionNoticeUtcTicks;
        internal CARD_TONE ActionNoticeTone = CARD_TONE.ORANGE;
    }
}
