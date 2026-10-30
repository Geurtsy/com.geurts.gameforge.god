// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God.Editor.Commandments
{
    internal sealed class DocumentationUpdateService
    {
        private readonly string _projectRoot;
        private readonly IDocumentationTransport _transport;
        private readonly DocumentationInstaller _installer;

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

        internal async Task<DocumentationCheckResult> CheckForUpdateAsync(
            CancellationToken cancellationToken, Action<UpdateProgress> progress = null)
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
            if (_transport is IDocumentationSizeMetadataTransport metadata)
            {
                progress?.Invoke(new UpdateProgress("Checking candidate download and source-file size metadata..."));
                try { estimate = await metadata.ReadDownloadEstimateAsync(remoteCommit, remoteVersion, cancellationToken); }
                catch (Exception error) when (!(error is OperationCanceledException)) { /* Optional size must not invalidate commit comparison. */ }
            }
            if (estimate == null || estimate.Commit != remoteCommit || estimate.Version != remoteVersion)
                estimate = new CommandmentsDownloadEstimate(remoteCommit, remoteVersion, null, "candidate size metadata was unavailable.");
            return new DocumentationCheckResult(availability, remoteCommit, installedCommit, installedVersion, remoteVersion, estimate);
        }

        // Deliberate local/offline display is separate from remote update checking.
        internal string ReadInstalledVersion() => GitVersionMetadata.ReadInstalledDocumentationVersion(_projectRoot);
        internal string DocumentationDirectory => Path.Combine(_projectRoot, DocumentationPackageConstants.ManagedDocumentationDirectory);
        internal string ReadLastSuccessfulCommit() => _installer.ReadLastSuccessfulCommit();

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

        internal DocumentationApplyResult Apply(PreparedDocumentationUpdate prepared)
        {
            return _installer.Apply(prepared);
        }
    }
}
