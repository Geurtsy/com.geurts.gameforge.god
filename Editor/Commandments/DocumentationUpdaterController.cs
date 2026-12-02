// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Owns read-only Commandments checks and separately confirmed acquisition and replacement for all God hosts.</summary>
    internal static class DocumentationUpdaterController
    {
        private static readonly GitHubDocumentationTransport _transport = new GitHubDocumentationTransport();
        private static readonly string[] _logTopics = { "Commandments" };
        internal static DocumentationUpdateService Service { get; set; } = new DocumentationUpdateService(
            DocumentationPackageConstants.GetProjectRootFromAssetsPath(Application.dataPath),
            _transport);

        private static bool _installing, _updateQueued, _confirming;
        internal static Func<bool> ConfirmForTests;
        internal static Func<string> ReadinessForTests;
        internal static Action<string, string> OutcomeDialogForTests;
        internal static UpdateStatus Status { get; } = new UpdateStatus();

        internal static event Action Changed;

        internal static bool IsInstalling => _installing;
        internal static bool IsBusy => _installing || _updateQueued || _confirming || Status.IsChecking;
        internal static DOCUMENTATION_AVAILABILITY Availability => Status.Availability;
        internal static string StatusMessage => Status.Message;
        internal static string RemoteCommit => Status.RemoteCommit;
        internal static string InstalledCommit => Status.InstalledCommit;

        /// <summary>Reads the local manifest for display outside remote checks and confirmed updates.</summary>
        internal static void ObserveLocalVersionForDisplay()
        {
            if (IsBusy) return;
            Status.ObserveLocalVersion(Service.ReadInstalledVersion());
            NotifyChanged();
        }

        /// <summary>Registers the owning log topic without running a content or metadata operation.</summary>
        static DocumentationUpdaterController() => ForgeLog.RegisterTopics(_logTopics);

        /// <summary>Runs a bounded metadata comparison without acquiring or replacing local content.</summary>
        /// <param name="showWindowWhenAvailable">Whether this authorized caller may reveal the owner view upon availability.</param>
        /// <param name="includeSizeMetadata">True only for the explicit Check action.</param>
        /// <returns>The task completing the current display-only comparison.</returns>
        internal static async Task CheckForUpdatesAsync(bool showWindowWhenAvailable, bool includeSizeMetadata = false)
        {
            if (!DocumentationIntegration.ModuleEnabled || IsBusy || PackageOperations.instance.Busy || DocumentationIntegration.ExternalOperationUnavailableReason != null)
            {
                return;
            }

            Status.BeginCheck();
            NotifyChanged();

            try
            {
                DocumentationCheckResult result = await Service.CheckForUpdateAsync(CancellationToken.None, ReportProgress, includeSizeMetadata);
                Status.InstalledVersion = result.InstalledVersion;
                Status.InstalledCommit = result.InstalledCommit;
                Status.CompleteCheck(result.AvailableVersion, result.RemoteCommit, true, result.Estimate);
                Status.Availability = result.Availability;
                Status.Message = BuildCheckMessage(result);
            }
            catch (Exception exception)
            {
                Status.FailCheck("Documentation check failed: " + exception.Message);
                if (ForgeLog.CaptureAvailable) ForgeLog.Exception(exception, null, _logTopics);
            }
            finally
            {
                NotifyChanged();
            }

            if (showWindowWhenAvailable && Availability == DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE)
            {
                CommandmentsWindow.ShowWindow();
            }
        }

        /// <summary>Records exactly one affirmative response to the current Commandments Update action.</summary>
        internal static void ConfirmAndUpdate()
        {
            if (!CanStartUpdate()) return;

            bool confirmed;
            _confirming = true;
            try { confirmed = (ConfirmForTests ?? DocumentationUpdateConfirmation.Confirm)(); }
            finally { _confirming = false; }

            if (!confirmed) return;
            _updateQueued = true;
            Status.Message = "Commandments update confirmed. Waiting to start.";
            EditorApplication.delayCall += BeginConfirmedUpdate;
            NotifyChanged();
        }

        /// <summary>Runs the confirmed update after the modal event loop has returned.</summary>
        internal static async void BeginConfirmedUpdate() => await RunConfirmedUpdateAsync();

        /// <summary>Consumes one in-memory confirmation and starts replacement only if the owner is still ready.</summary>
        /// <returns>The current confirmed operation, or a completed task when no action was confirmed.</returns>
        internal static Task RunConfirmedUpdateAsync()
        {
            EditorApplication.delayCall -= BeginConfirmedUpdate;
            if (!_updateQueued) return Task.CompletedTask;
            _updateQueued = false;
            return ApplyConfirmedUpdateAsync();
        }

        /// <summary>Refuses legacy automatic callers before checking metadata or invoking their callback.</summary>
        /// <param name="stillAuthorized">Retained compatibility argument, never evaluated.</param>
        /// <returns>No task is started; an actionable refusal is thrown.</returns>
        internal static Task UpdateAutomaticallyAsync(Func<bool> stillAuthorized)
        {
            throw new InvalidOperationException(CommandmentsIntegration.AutomaticUpdateUnavailableReason);
        }

        /// <summary>Acquires the confirmed archive and revalidates readiness before applying the reviewed targets.</summary>
        /// <returns>The task that reports the actual acquisition and installation outcome.</returns>
        private static async Task ApplyConfirmedUpdateAsync()
        {
            if (!CanStartUpdate()) return;

            _installing = true;
            Status.Failed = false;
            Status.ClearDownload();
            Status.ClearCandidate();
            ReportProgress(new UpdateProgress("Preparing the documentation update..."));

            PreparedDocumentationUpdate prepared = null;
            try
            {
                prepared = await Service.PrepareLatestAsync(CancellationToken.None, ReportProgress);
                ReportProgress(new UpdateProgress("Checking current readiness before replacing the confirmed managed targets..."));
                await Task.Yield();

                // The confirmed manual action rechecks current owners and Unity immediately before writes.
                // The controller's own installation is deliberately excluded from this guard.
                string reason = ReadinessUnavailableReason();
                if (reason != null)
                {
                    Status.Availability = DOCUMENTATION_AVAILABILITY.UNKNOWN;
                    Status.Failed = true;
                    Status.Message = "Commandments update stopped before replacement: " + reason + " Select Update again and confirm when ready.";
                    if (ForgeLog.CaptureAvailable) ForgeLog.Warning(Status.Message, FORGE_AUDIENCE.DEVELOPER, null, _logTopics);
                    return;
                }

                DocumentationApplyResult applyResult = Service.Apply(prepared);
                Status.Availability = applyResult.CommitPersisted
                    ? DOCUMENTATION_AVAILABILITY.CURRENT
                    : DOCUMENTATION_AVAILABILITY.UNKNOWN;
                Status.ObserveCandidate(prepared.Contract.PackageVersion, prepared.Commit);
                Status.InstalledCommit = applyResult.CommitPersisted ? prepared.Commit : null;
                Status.ObserveLocalVersion(prepared.Contract.PackageVersion);
                Status.Message = applyResult.CommitPersisted
                    ? "Geurts Game Forge documentation and AI routes are current."
                    : applyResult.Warning;
                if (applyResult.CommitPersisted)
                {
                    if (ForgeLog.CaptureAvailable) ForgeLog.Info("Commandments update completed at commit " + prepared.Commit + ".", FORGE_AUDIENCE.DEVELOPER, null, _logTopics);
                }
                else
                {
                    if (ForgeLog.CaptureAvailable) ForgeLog.Warning(applyResult.Warning, FORGE_AUDIENCE.DEVELOPER, null, _logTopics);
                    ShowOutcome(
                        "Geurts Commandments Updated With Warning",
                        applyResult.Warning + "\n\nThe content update succeeded and will not be undone.");
                }
            }
            catch (Exception exception)
            {
                Status.Availability = DOCUMENTATION_AVAILABILITY.UNKNOWN;
                Status.Failed = true;
                Status.ObserveLocalVersion(Service.ReadInstalledVersion());
                Status.Message = "Update failed: " + exception.Message;
                if (ForgeLog.CaptureAvailable) ForgeLog.Exception(exception, null, _logTopics);
                ShowOutcome(
                    "Geurts Commandments Update Failed",
                    Status.Message +
                    "\n\nNo successful installed-commit value was written. Failures before replacement leave the existing managed targets unchanged.");
            }
            finally
            {
                prepared?.Dispose();
                _installing = false;
                Status.Progress = null;
                NotifyChanged();
            }
        }

        /// <summary>Reports manual outcomes in the existing dialog, with a fixture observer for unattended validation.</summary>
        /// <param name="title">The actual operation outcome heading.</param>
        /// <param name="message">The complete outcome and preservation explanation.</param>
        private static void ShowOutcome(string title, string message)
        {
            if (OutcomeDialogForTests != null) OutcomeDialogForTests(title, message);
            else EditorUtility.DisplayDialog(title, message, "Close");
        }

        /// <summary>Publishes actual progress from the active owner operation.</summary>
        /// <param name="progress">The reported stage and optional transfer measurements.</param>
        private static void ReportProgress(UpdateProgress progress)
        {
            Status.Report(progress);
            NotifyChanged();
        }

        /// <summary>Explains the checked Git comparison without treating it as local-integrity evidence.</summary>
        /// <param name="result">The observed remote and saved comparison state.</param>
        /// <returns>The status for the current check.</returns>
        internal static string BuildCheckMessage(DocumentationCheckResult result)
        {
            if (result.Availability == DOCUMENTATION_AVAILABILITY.CURRENT)
                return "The checked source matches the last successful Update commit. Local file integrity is unknown.";
            if (result.InstalledVersion == "Not installed")
                return "Documentation is not installed. Use Update to install the available Git version.";
            if (string.IsNullOrEmpty(result.InstalledCommit))
                return "The installed Git revision is not recorded, so its update status cannot be verified. " +
                       "A confirmed update will install Git's current content and record its revision.";
            if (result.InstalledVersion == result.AvailableVersion)
                return "Git has a different revision with the same version number (" + result.AvailableVersion + "). " +
                       "Update to install those changes; the version number may stay the same.";
            return "Commandments update available. Install the latest Git revision using the button below.";
        }

        /// <summary>Checks owner readiness and reports why the requested update cannot start.</summary>
        /// <returns>Whether a new explicit update can proceed.</returns>
        private static bool CanStartUpdate()
        {
            string reason = ReadinessUnavailableReason() ?? (IsBusy ? "Another documentation operation is still running." : null);
            if (reason == null) return true;
            // Do not replace progress from an active operation, but never silently discard an accepted action.
            string message = "Commandments update could not start: " + reason + " Try Update again when Unity is ready.";
            if (!IsBusy)
            {
                Status.Message = message;
                Status.Failed = true;
                NotifyChanged();
            }
            if (ForgeLog.CaptureAvailable) ForgeLog.Warning(message, FORGE_AUDIENCE.DEVELOPER, null, _logTopics);
            return false;
        }

        /// <summary>Rechecks owner and Unity operation blockers without treating this install as a conflicting owner.</summary>
        /// <returns>An actionable reason or null when ready.</returns>
        private static string ReadinessUnavailableReason() => ReadinessForTests != null ? ReadinessForTests() :
            EvaluateReadiness(DocumentationIntegration.ModuleEnabled, DocumentationDependencies.RequiredToolsAvailable,
                DocumentationIntegration.ExternalOperationUnavailableReason, PackageOperations.instance.Busy,
                EditorUtility.scriptCompilationFailed, CommandmentsHost.EditorBusy);

        /// <summary>Maps the actual module, tools, owner and Unity state to an update blocker.</summary>
        /// <param name="moduleEnabled">Whether managed content operations are enabled.</param>
        /// <param name="toolsAvailable">Whether the owner's licensed tools are ready.</param>
        /// <param name="externalReason">The active external owner conflict.</param>
        /// <param name="packageBusy">Whether Unity package work is active.</param>
        /// <param name="compilationFailed">Whether Unity reports script compilation errors.</param>
        /// <param name="editorBusy">Whether play, import or build blocks mutation.</param>
        /// <returns>An actionable blocker or null when the owner is ready.</returns>
        internal static string EvaluateReadiness(bool moduleEnabled, bool toolsAvailable, string externalReason,
            bool packageBusy, bool compilationFailed, bool editorBusy) =>
            !moduleEnabled ? "Enable the Commandments module first." : externalReason ??
            (!toolsAvailable ? "Odin Inspector and Quantum Console are required." :
             packageBusy ? "Wait for the God package operation to finish." :
             compilationFailed ? "Unity has script compilation errors." :
             editorBusy ? "Exit Play Mode and wait for compilation, imports and builds to finish." : null);

        /// <summary>Notifies shared owner status listeners.</summary>
        private static void NotifyChanged()
        {
            Changed?.Invoke();
        }
    }
}
