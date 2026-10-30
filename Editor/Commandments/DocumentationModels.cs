// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God.Editor.Commandments
{
    internal sealed class ManagedAiRoute : IEquatable<ManagedAiRoute>
    {
        internal ManagedAiRoute(string source, string destination)
        {
            Source = source;
            Destination = destination;
        }

        internal string Source { get; }
        internal string Destination { get; }

        public bool Equals(ManagedAiRoute other)
        {
            return other != null &&
                   string.Equals(Source, other.Source, StringComparison.Ordinal) &&
                   string.Equals(Destination, other.Destination, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ManagedAiRoute);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((Source != null ? Source.GetHashCode() : 0) * 397) ^
                       (Destination != null ? Destination.GetHashCode() : 0);
            }
        }
    }

    internal sealed class DocumentationCompanionContract
    {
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

    internal sealed class DocumentationDownload
    {
        internal DocumentationDownload(string workingDirectory, string candidateRoot)
        {
            WorkingDirectory = workingDirectory;
            CandidateRoot = candidateRoot;
        }

        internal string WorkingDirectory { get; }
        internal string CandidateRoot { get; }
    }

    internal sealed class PreparedDocumentationUpdate : IDisposable
    {
        private bool _disposed;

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

    internal sealed class DocumentationApplyResult
    {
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

    internal sealed class DocumentationCheckResult
    {
        internal DocumentationCheckResult(
            DOCUMENTATION_AVAILABILITY availability,
            string remoteCommit,
            string installedCommit, string installedVersion, string availableVersion, CommandmentsDownloadEstimate estimate = null)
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
        internal CommandmentsDownloadEstimate Estimate { get; }
    }

}
