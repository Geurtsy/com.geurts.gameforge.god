// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Pairs an archive-relative instruction template with its exact approved project destination.</summary>
    internal sealed class ManagedAiRoute : IEquatable<ManagedAiRoute>
    {
        /// <summary>Captures the template and target of one managed instruction mapping.</summary>
        /// <param name="source">The archive-relative template path.</param>
        /// <param name="destination">The approved project-relative target.</param>
        internal ManagedAiRoute(string source, string destination)
        {
            Source = source;
            Destination = destination;
        }

        internal string Source { get; }
        internal string Destination { get; }

        /// <summary>Compares both route paths using ordinal equality.</summary>
        /// <param name="other">The mapping to compare.</param>
        /// <returns>Whether both route paths match.</returns>
        public bool Equals(ManagedAiRoute other)
        {
            return other != null &&
                   string.Equals(Source, other.Source, StringComparison.Ordinal) &&
                   string.Equals(Destination, other.Destination, StringComparison.Ordinal);
        }

        /// <summary>Compares another route object by its exact mapped paths.</summary>
        /// <param name="obj">The object to compare.</param>
        /// <returns>Whether the object represents the same route.</returns>
        public override bool Equals(object obj)
        {
            return Equals(obj as ManagedAiRoute);
        }

        /// <summary>Hashes both path components consistently with route equality.</summary>
        /// <returns>The route hash code.</returns>
        public override int GetHashCode()
        {
            unchecked
            {
                return ((Source != null ? Source.GetHashCode() : 0) * 397) ^
                       (Destination != null ? Destination.GetHashCode() : 0);
            }
        }
    }

    /// <summary>Retains the verified source, closed managed targets and required archive entries.</summary>
    internal sealed class DocumentationCompanionContract
    {
        /// <summary>Records the compatible companion contract after shape and value checks.</summary>
        /// <param name="schemaVersion">The supported replacement schema.</param>
        /// <param name="packageVersion">The exact package content version.</param>
        /// <param name="repository">The approved repository.</param>
        /// <param name="branch">The approved branch.</param>
        /// <param name="managedDocumentationDestination">The approved project-relative documentation directory.</param>
        /// <param name="requiredCandidateEntries">The complete list of required archive files.</param>
        /// <param name="managedAiRoutes">The supported ordered AI instruction mappings.</param>
        internal DocumentationCompanionContract(
            string schemaVersion,
            string packageVersion,
            string repository,
            string branch,
            string managedDocumentationDestination,
            IReadOnlyList<string> requiredCandidateEntries,
            IReadOnlyList<ManagedAiRoute> managedAiRoutes)
        {
            SchemaVersion = schemaVersion;
            PackageVersion = packageVersion;
            Repository = repository;
            Branch = branch;
            ManagedDocumentationDestination = managedDocumentationDestination;
            RequiredCandidateEntries = requiredCandidateEntries;
            ManagedAiRoutes = managedAiRoutes;
        }

        internal string SchemaVersion { get; }
        internal string PackageVersion { get; }
        internal string Repository { get; }
        internal string Branch { get; }
        internal string ManagedDocumentationDestination { get; }
        internal IReadOnlyList<string> RequiredCandidateEntries { get; }
        internal IReadOnlyList<ManagedAiRoute> ManagedAiRoutes { get; }
    }

    /// <summary>Identifies the owned temporary archive workspace and its unpacked candidate.</summary>
    internal sealed class DocumentationDownload
    {
        /// <summary>Captures the roots created by the owner for one archive acquisition.</summary>
        /// <param name="workingDirectory">The owned temporary workspace.</param>
        /// <param name="candidateRoot">The root of the extracted documentation candidate.</param>
        internal DocumentationDownload(string workingDirectory, string candidateRoot)
        {
            WorkingDirectory = workingDirectory;
            CandidateRoot = candidateRoot;
        }

        internal string WorkingDirectory { get; }
        internal string CandidateRoot { get; }
    }

    /// <summary>Binds a resolved commit and validated replacement contract to an owned temporary archive.</summary>
    internal sealed class PreparedDocumentationUpdate : IDisposable
    {
        private bool _disposed;

        /// <summary>Creates the disposable result of validating a complete exact-commit archive.</summary>
        /// <param name="commit">The resolved immutable source revision.</param>
        /// <param name="download">The owned downloaded and extracted candidate.</param>
        /// <param name="contract">The validated companion contract.</param>
        internal PreparedDocumentationUpdate(
            string commit,
            DocumentationDownload download,
            DocumentationCompanionContract contract)
        {
            Commit = commit;
            Download = download;
            Contract = contract;
        }

        internal string Commit { get; }
        internal DocumentationDownload Download { get; }
        internal DocumentationCompanionContract Contract { get; }

        /// <summary>Releases only this update's temporary workspace and permits repeated disposal.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            DocumentationFileOperations.DeleteDirectoryBestEffort(Download.WorkingDirectory);
        }
    }

    /// <summary>Reports whether a successful content application also recorded its comparison revision.</summary>
    internal sealed class DocumentationApplyResult
    {
        /// <summary>Captures comparison-revision persistence and any remaining actionable warning.</summary>
        /// <param name="commitPersisted">Whether the comparison revision was saved.</param>
        /// <param name="warning">The warning to present when applicable.</param>
        internal DocumentationApplyResult(bool commitPersisted, string warning)
        {
            CommitPersisted = commitPersisted;
            Warning = warning;
        }

        internal bool CommitPersisted { get; }
        internal string Warning { get; }
    }

    internal enum DOCUMENTATION_AVAILABILITY
    {
        UNKNOWN,
        NOT_INSTALLED,
        CURRENT,
        UPDATE_AVAILABLE
    }

    /// <summary>Carries a remote revision comparison and the version labels supported by that check.</summary>
    internal sealed class DocumentationCheckResult
    {
        /// <summary>Captures the outcome of a metadata-only comparison.</summary>
        /// <param name="availability">The detected relationship between revisions.</param>
        /// <param name="remoteCommit">The exact observed source revision.</param>
        /// <param name="installedCommit">The last successful installation revision, if known.</param>
        /// <param name="installedVersion">The installed content version label.</param>
        /// <param name="availableVersion">The available content version label.</param>
        /// <param name="estimate">Optional exact-candidate metadata from the explicit Check action.</param>
        internal DocumentationCheckResult(
            DOCUMENTATION_AVAILABILITY availability,
            string remoteCommit,
            string installedCommit, string installedVersion, string availableVersion,
            CommandmentsDownloadEstimate estimate = null)
        {
            Availability = availability;
            RemoteCommit = remoteCommit;
            InstalledCommit = installedCommit;
            InstalledVersion = installedVersion;
            AvailableVersion = availableVersion;
            Estimate = estimate;
        }

        internal DOCUMENTATION_AVAILABILITY Availability { get; }
        internal string RemoteCommit { get; }
        internal string InstalledCommit { get; }
        internal string InstalledVersion { get; }
        internal string AvailableVersion { get; }
        /// <summary>Candidate-bound size observation, available only from an explicit Check.</summary>
        internal CommandmentsDownloadEstimate Estimate { get; }
    }

}
