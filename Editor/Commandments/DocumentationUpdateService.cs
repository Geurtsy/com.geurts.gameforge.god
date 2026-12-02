// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Coordinates separate read-only metadata checks and acquisition for confirmed Commandments updates.</summary>
    internal sealed class DocumentationUpdateService
    {
        private readonly string _projectRoot;
        private readonly IDocumentationTransport _transport;
        private readonly DocumentationInstaller _installer;

        /// <summary>Attaches the bounded transport and installer to one project.</summary>
        /// <param name="projectRoot">The Unity root selected for this service.</param>
        /// <param name="transport">The official or controlled documentation transport.</param>
        /// <param name="installCommitStore">Optional comparison storage owned by the project.</param>
        internal DocumentationUpdateService(
            string projectRoot,
            IDocumentationTransport transport,
            IProjectInstallCommitStore installCommitStore = null)
        {
            if (projectRoot == null)
            {
                throw new ArgumentNullException(nameof(projectRoot));
            }

            _projectRoot = Path.GetFullPath(projectRoot);
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _installer = new DocumentationInstaller(_projectRoot, installCommitStore);
        }

        /// <summary>Compares the official commit and optionally probes its archive metadata for an explicit Check.</summary>
        internal async Task<DocumentationCheckResult> CheckForUpdateAsync(
            CancellationToken cancellationToken, Action<UpdateProgress> progress = null, bool includeSizeMetadata = false)
        {
            progress?.Invoke(new UpdateProgress("Resolving the latest documentation commit on main..."));
            string remoteCommit = await _transport.ResolveHeadCommitAsync(cancellationToken);
            if (!System.Text.RegularExpressions.Regex.IsMatch(remoteCommit ?? "", "^[0-9a-fA-F]{40}$"))
                throw new InvalidDataException("The documentation source did not return a valid main commit.");
            string installedCommit = _installer.ReadLastSuccessfulCommit();
            bool sameCommit = string.Equals(remoteCommit, installedCommit, StringComparison.OrdinalIgnoreCase);
            progress?.Invoke(new UpdateProgress("Reading the documentation version at Git commit " + remoteCommit.Substring(0, 8) + "..."));
            string remoteVersion;
            try { remoteVersion = await _transport.ReadVersionAsync(remoteCommit, cancellationToken); }
            catch (Exception error) when (!(error is OperationCanceledException)) { remoteVersion = "Unavailable"; }
            // Version text is optional display metadata. Checks never open any managed target,
            // and a display failure cannot invalidate an otherwise verified commit comparison.
            if (!GitVersionMetadata.IsVersion(remoteVersion)) remoteVersion = "Unavailable";
            string installedVersion = sameCommit ? remoteVersion : "Unknown";
            DOCUMENTATION_AVAILABILITY availability = sameCommit
                ? DOCUMENTATION_AVAILABILITY.CURRENT : DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE;

            CommandmentsDownloadEstimate estimate = null;
            if (includeSizeMetadata && _transport is IDocumentationSizeMetadataTransport metadata)
            {
                progress?.Invoke(new UpdateProgress("Checking download and source file sizes for the selected commit..."));
                try { estimate = await metadata.ReadDownloadEstimateAsync(remoteCommit, remoteVersion, cancellationToken); }
                catch (Exception error) when (!(error is OperationCanceledException))
                {
                    // A failed optional probe cannot invalidate the verified commit comparison.
                }
                if (estimate?.Commit != remoteCommit || estimate.Version != remoteVersion) estimate = null;
            }
            return new DocumentationCheckResult(availability, remoteCommit, installedCommit, installedVersion, remoteVersion, estimate);
        }

        // Deliberate local/offline display is separate from remote update checking.
        /// <summary>Reads the local authority for an offline display independent of remote comparison.</summary>
        /// <returns>The declared version or an actionable unavailable state.</returns>
        internal string ReadInstalledVersion() => GitVersionMetadata.ReadInstalledDocumentationVersion(_projectRoot);

        /// <summary>Resolves and acquires the exact latest candidate and validates its contract before application.</summary>
        /// <param name="cancellationToken">Cancels the owned acquisition.</param>
        /// <param name="progress">Optional observer of resolution, transfer and validation stages.</param>
        /// <returns>The validated candidate and its owned temporary acquisition directory.</returns>
        internal async Task<PreparedDocumentationUpdate> PrepareLatestAsync(
            CancellationToken cancellationToken, Action<UpdateProgress> progress = null)
        {
            progress?.Invoke(new UpdateProgress("Resolving the latest documentation revision for installation..."));
            string commit = await _transport.ResolveHeadCommitAsync(cancellationToken);
            string workingDirectory = Path.Combine(
                Path.GetTempPath(),
                "GGFDocs-" + Guid.NewGuid().ToString("N"));

            DocumentationDownload download = null;
            try
            {
                download = await _transport.DownloadCommitAsync(
                    commit,
                    workingDirectory,
                    cancellationToken, progress);
                progress?.Invoke(new UpdateProgress("Validating the documentation contract and required files..."));
                DocumentationCompanionContract contract = DocumentationContractReader.LoadAndValidate(
                    download.CandidateRoot);
                return new PreparedDocumentationUpdate(commit, download, contract);
            }
            catch
            {
                DocumentationFileOperations.DeleteDirectoryBestEffort(
                    download != null ? download.WorkingDirectory : workingDirectory);
                throw;
            }
        }

        /// <summary>Delegates the prepared candidate to the sole managed-target installer.</summary>
        /// <param name="prepared">The candidate returned by successful preparation after confirmation.</param>
        /// <returns>The managed-target result and any comparison-store warning.</returns>
        internal DocumentationApplyResult Apply(PreparedDocumentationUpdate prepared)
        {
            return _installer.Apply(prepared);
        }
    }
}
