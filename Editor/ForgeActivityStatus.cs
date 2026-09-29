// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        internal readonly CARD_TONE Tone;

        internal ForgeActivityStatus(string heading, string detail, bool isWorking, CARD_TONE tone)
        { Heading = heading; Detail = detail; IsWorking = isWorking; Tone = tone; }

        internal static ForgeActivityStatus Read(BrickManagerController controller) => Read(new ForgeActivitySnapshot
        {
            Operation = PackageOperations.instance.Record,
            Compiling = EditorApplication.isCompiling, Importing = EditorApplication.isUpdating,
            CompilationFailed = EditorUtility.scriptCompilationFailed,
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
        internal static ForgeActivityStatus Read(ForgeActivitySnapshot state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var record = state.Operation ?? new OperationRecord();
            if (state.Compiling) return Working("Compiling Scripts", "Unity is compiling scripts. Package installation does not yet verify compilation.");
            if (state.Importing) return Working("Importing Assets", "Unity is importing assets and refreshing the project. Waiting for the import to finish.");
            if (state.DocumentationBusy) return Working("Updating Documentation", state.DocumentationMessage);
            if (record.state == OPERATION_STATE.RUNNING)
            {
                if (record.jobs == null || record.index < 0 || record.index >= record.jobs.Count || record.jobs.Any(item => item == null))
                    return new ForgeActivityStatus("Package Activity Unavailable",
                        "Saved package activity is incomplete. Review installed packages and the Unity Console before retrying the operation.", false, CARD_TONE.RED);
                var job = record.jobs[record.index];
                string heading = job?.remove == true ? "Removing Packages" : record.jobs.Any(item => item.updating) ? "Installing Updates" : "Installing Packages";
                string package = job == null ? "" : "Package " + (record.index + 1) + " of " + record.jobs.Count + ": " +
                    (string.IsNullOrEmpty(job.name) ? job.id : job.name) + (string.IsNullOrEmpty(job.version) ? "" : " " + job.version) + ".\n";
                return Working(heading, record.message?.StartsWith("Package ", StringComparison.Ordinal) == true ? record.message : package + record.message);
            }
            if (state.CatalogueBusy) return Working("Updating Catalogue", state.CatalogueMessage);
            if (state.Checking) return Working("Checking for Updates", state.CheckMessage);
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
                    detail, false, state.CheckFailed ? CARD_TONE.RED : state.CheckUnavailable || state.CatalogueFailed ? CARD_TONE.ORANGE : CARD_TONE.GREEN);
            }
            if (state.CatalogueCompletedUtcTicks > 0 && state.CatalogueCompletedUtcTicks >= record.updatedUtcTicks)
                return new ForgeActivityStatus(state.CatalogueFailed ? "Catalogue Update Failed" : state.CatalogueCancelled ? "Catalogue Update Cancelled" : "Catalogue Updated",
                    state.CatalogueMessage, false, state.CatalogueFailed ? CARD_TONE.RED : state.CatalogueCancelled ? CARD_TONE.ORANGE : CARD_TONE.GREEN);

            switch (record.state)
            {
                case OPERATION_STATE.FAILED: return new ForgeActivityStatus("Package Operation Failed", record.message, false, CARD_TONE.RED);
                case OPERATION_STATE.CANCELLED: return new ForgeActivityStatus("Package Operation Cancelled", record.message, false, CARD_TONE.ORANGE);
                case OPERATION_STATE.SUCCEEDED: return new ForgeActivityStatus("Package Operations Complete", record.message, false, CARD_TONE.GREEN);
                default: return new ForgeActivityStatus("Idle", "Ready for the next catalogue check or package action.", false, CARD_TONE.NEUTRAL);
            }
        }

        private static ForgeActivityStatus Working(string heading, string detail) => new ForgeActivityStatus(heading,
            string.IsNullOrWhiteSpace(detail) ? "Waiting for the current operation to report its next stage." : detail, true, CARD_TONE.BLUE);
    }

    /// <summary>Observed activity inputs only; constructing a snapshot never starts work or changes a package.</summary>
    internal sealed class ForgeActivitySnapshot
    {
        internal OperationRecord Operation;
        internal bool Compiling, Importing, CompilationFailed, DocumentationBusy, Checking, CatalogueBusy,
            CatalogueFailed, CatalogueCancelled, CheckFailed, CheckUnavailable, SetupBusy, SetupChecking;
        internal string DocumentationMessage, CheckMessage, CatalogueMessage, SetupMessage,
            MetadataWaitReason, ActionNoticeHeading, ActionNoticeMessage;
        internal long CheckCompletedUtcTicks, CatalogueCompletedUtcTicks, ActionNoticeUtcTicks;
        internal CARD_TONE ActionNoticeTone = CARD_TONE.ORANGE;
    }
}
