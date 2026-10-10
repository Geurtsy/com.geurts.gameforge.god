// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor.Commandments
{
    internal static class DocumentationUpdaterController
    {
        private static readonly GitHubDocumentationTransport _transport = new GitHubDocumentationTransport();
        private static readonly string[] _logTopics = { "Commandments" };
        internal static DocumentationUpdateService Service { get; set; } = new DocumentationUpdateService(
            DocumentationPackageConstants.GetProjectRootFromAssetsPath(Application.dataPath),
            _transport);

        private static bool _installing, _updateQueued;
        internal static Func<bool> ConfirmForTests;
        internal static Func<string> ReadinessForTests;
        internal static UpdateStatus Status { get; } = new UpdateStatus();

        internal static event Action Changed;

        internal static bool IsInstalling => _installing;
        internal static bool IsBusy => _installing || _updateQueued || Status.IsChecking;
        internal static DocumentationAvailability Availability => Status.Availability;
        internal static string StatusMessage => Status.Message;
        internal static string RemoteCommit => Status.RemoteCommit;
        internal static string InstalledCommit => Status.InstalledCommit;

        static DocumentationUpdaterController() => ForgeLog.RegisterTopics(_logTopics);

        internal static async Task CheckForUpdatesAsync(bool showWindowWhenAvailable)
        {
            if (!DocumentationIntegration.ModuleEnabled || IsBusy || PackageOperations.instance.Busy || DocumentationIntegration.ExternalOperationUnavailableReason != null)
            {
                return;
            }

            Status.BeginCheck();
            NotifyChanged();

            try
            {
                DocumentationCheckResult result = await Service.CheckForUpdateAsync(CancellationToken.None, ReportProgress);
                Status.InstalledVersion = result.InstalledVersion;
                Status.InstalledCommit = result.InstalledCommit;
                Status.CompleteCheck(result.AvailableVersion, result.RemoteCommit, true);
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

            if (showWindowWhenAvailable && Availability == DocumentationAvailability.UpdateAvailable)
            {
                CommandmentsWindow.ShowWindow();
            }
        }

        internal static void ConfirmAndUpdate()
        {
            if (!CanStartUpdate()) return;
            if ((ConfirmForTests ?? DocumentationUpdateConfirmation.Confirm)())
            {
                _updateQueued = true;
                Status.Message = "Commandments update confirmed; waiting to start.";
                NotifyChanged();
                EditorApplication.delayCall += BeginConfirmedUpdate;
            }
        }

        internal static async void BeginConfirmedUpdate()
        {
            _updateQueued = false;
            await ApplyUpdateAsync(null);
        }

        internal static async Task UpdateAutomaticallyAsync(Func<bool> stillAuthorized)
        {
            if (!DocumentationIntegration.ModuleEnabled || !stillAuthorized() || !CanStartUpdate()) return;
            await CheckForUpdatesAsync(false);
            if (!stillAuthorized() || Status.Failed || Availability != DocumentationAvailability.UpdateAvailable) return;
            await ApplyUpdateAsync(stillAuthorized);
        }

        internal static async Task ApplyUpdateAsync(Func<bool> stillAuthorized)
        {
            if (stillAuthorized != null && !stillAuthorized()) return;
            if (!CanStartUpdate()) return;

            _installing = true;
            Status.Failed = false;
            ReportProgress(new UpdateProgress("Preparing the documentation update..."));

            PreparedDocumentationUpdate prepared = null;
            try
            {
                prepared = await Service.PrepareLatestAsync(CancellationToken.None, ReportProgress);
                ReportProgress(new UpdateProgress("Checking current readiness before replacing the four confirmed managed targets..."));
                await Task.Yield();

                // Both confirmed paths recheck current owners and Unity immediately before writes.
                // The controller's own installation is deliberately excluded from this guard.
                string reason = ReadinessUnavailableReason();
                if (reason == null && stillAuthorized != null && !stillAuthorized()) reason = "Automatic update consent was revoked.";
                if (reason != null)
                {
                    Status.Availability = DocumentationAvailability.Unknown;
                    Status.Failed = true;
                    Status.Message = "Commandments update stopped before replacement: " + reason + " Use Update again when ready, or deliberately reopen God with automatic updates enabled.";
                    if (ForgeLog.CaptureAvailable) ForgeLog.Warning(Status.Message, FORGE_AUDIENCE.DEVELOPER, null, _logTopics);
                    return;
                }

                DocumentationApplyResult applyResult = Service.Apply(prepared);
                Status.Availability = applyResult.CommitPersisted
                    ? DocumentationAvailability.Current
                    : DocumentationAvailability.Unknown;
                Status.RemoteCommit = prepared.Commit;
                Status.InstalledCommit = applyResult.CommitPersisted ? prepared.Commit : null;
                Status.InstalledVersion = prepared.Contract.PackageVersion;
                Status.AvailableVersion = prepared.Contract.PackageVersion;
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
                    if (stillAuthorized == null) EditorUtility.DisplayDialog(
                        "Geurts Commandments Updated With Warning",
                        applyResult.Warning + "\n\nThe content update succeeded and will not be undone.",
                        "Close");
                }
            }
            catch (Exception exception)
            {
                Status.Availability = DocumentationAvailability.Unknown;
                Status.Failed = true;
                Status.InstalledVersion = Service.ReadInstalledVersion();
                Status.Message = "Update failed: " + exception.Message;
                if (ForgeLog.CaptureAvailable) ForgeLog.Exception(exception, null, _logTopics);
                if (stillAuthorized == null) EditorUtility.DisplayDialog(
                    "Geurts Commandments Update Failed",
                    Status.Message +
                    "\n\nNo successful installed-commit value was written. Failures before replacement leave the existing managed targets unchanged.",
                    "Close");
            }
            finally
            {
                prepared?.Dispose();
                _installing = false;
                Status.Progress = null;
                NotifyChanged();
            }
        }

        private static void ReportProgress(UpdateProgress progress)
        {
            Status.Progress = progress;
            Status.Message = progress.Message;
            NotifyChanged();
        }

        internal static string BuildCheckMessage(DocumentationCheckResult result)
        {
            if (result.Availability == DocumentationAvailability.Current)
                return "Up to date with the checked Git revision. Local file contents have not been verified.";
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

        private static string ReadinessUnavailableReason() => ReadinessForTests != null ? ReadinessForTests() :
            EvaluateReadiness(DocumentationIntegration.ModuleEnabled, DocumentationDependencies.RequiredToolsAvailable,
                DocumentationIntegration.ExternalOperationUnavailableReason, PackageOperations.instance.Busy,
                EditorUtility.scriptCompilationFailed, CommandmentsHost.EditorBusy);

        internal static string EvaluateReadiness(bool moduleEnabled, bool toolsAvailable, string externalReason,
            bool packageBusy, bool compilationFailed, bool editorBusy) =>
            !moduleEnabled ? "Enable the Commandments module first." : externalReason ??
            (!toolsAvailable ? "Odin Inspector and Quantum Console are required." :
             packageBusy ? "Wait for the God package operation to finish." :
             compilationFailed ? "Unity has script compilation errors." :
             editorBusy ? "Exit Play Mode and wait for compilation, imports and builds to finish." : null);

        private static void NotifyChanged()
        {
            Changed?.Invoke();
        }
    }
}
