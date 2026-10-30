// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God.Editor.Commandments;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Immutable observations about Commandments content, separate from God/package versions and local integrity.</summary>
    /// <remarks>The local manifest and last successful Update record are independent observations.
    /// Neither proves that mutable local content matches a commit or that the remote source is still current.</remarks>
    public sealed class CommandmentsSourceInformation
    {
        /// <summary>The official content repository used by this service, not inferred local Git provenance.</summary>
        public string RepositoryUrl => DocumentationPackageConstants.RepositoryUrl;
        /// <summary>The source branch resolved only by an explicit remote action.</summary>
        public string Branch => DocumentationPackageConstants.RepositoryBranch;
        /// <summary>The exact managed local snapshot directory; reading this value performs no filesystem access.</summary>
        public string LocalDirectory { get; }
        /// <summary>Last separately read local manifest version, or an explicit unknown/missing state.</summary>
        public string LocalVersion { get; }
        /// <summary>Time of the last separate local version observation; null until observed.</summary>
        public DateTimeOffset? LocalObservedAtUtc { get; }
        /// <summary>Comparison-only record of the last fully successful Update; not a commit attestation for local files.</summary>
        public string LastSuccessfulUpdateCommit { get; }
        /// <summary>Version declared by the last observed candidate, independent of the local manifest.</summary>
        public string AvailableVersion { get; }
        /// <summary>Exact commit of the last observed candidate, or null until a successful remote observation.</summary>
        public string AvailableCommit { get; }
        /// <summary>Time of the candidate observation; it does not certify continuing remote freshness.</summary>
        public DateTimeOffset? ObservedAtUtc { get; }

        /// <summary>Captures already observed state without reading content, preferences or the network.</summary>
        internal CommandmentsSourceInformation(string localDirectory, UpdateStatus status)
        {
            LocalDirectory = localDirectory;
            LocalVersion = status.InstalledVersion;
            LocalObservedAtUtc = status.LocalObservedAtUtc;
            LastSuccessfulUpdateCommit = status.InstalledCommit;
            AvailableVersion = status.AvailableVersion;
            AvailableCommit = status.RemoteCommit;
            ObservedAtUtc = status.SourceObservedAtUtc;
        }
    }

    /// <summary>Candidate-bound size observations, distinguishing compressed transfer and uncompressed source files.</summary>
    /// <remarks>No extracted disk size is inferred. A null length means unavailable, never zero bytes.
    /// The later confirmed Update resolves main again, so its target and transfer length may differ.</remarks>
    public sealed class CommandmentsDownloadEstimate
    {
        /// <summary>The exact candidate commit queried.</summary>
        public string Commit { get; }
        /// <summary>Manifest version observed at that commit, or Unavailable when optional version metadata failed.</summary>
        public string Version { get; }
        /// <summary>Positive server-reported compressed ZIP length, otherwise null.</summary>
        public long? CompressedBytes { get; }
        /// <summary>Time of the metadata observation, retained only in memory.</summary>
        public DateTimeOffset CheckedAtUtc { get; }
        /// <summary>Visible reason why no reliable estimate is available; null for a known length.</summary>
        public string UnavailableReason { get; }
        /// <summary>Approximate uncompressed source-file bytes from a complete verified-scope tree, otherwise null.
        /// Includes embedded archive files as stored. Not transfer bytes, installed allocation or temporary-space requirements.</summary>
        public long? SourceFileBytes { get; }
        /// <summary>Number of regular source files included in SourceFileBytes, otherwise null.</summary>
        public int? SourceFileCount { get; }
        /// <summary>Verified root tree identity associated with Commit, otherwise null.</summary>
        public string SourceTree { get; }
        /// <summary>Reason why a fallback source-file estimate is unavailable, otherwise null.</summary>
        public string SourceUnavailableReason { get; }
        /// <summary>Concise, explicitly estimated or unavailable text for a wrapped UI label.</summary>
        public string SizeLabel => CompressedBytes.HasValue
            ? "Estimated download: " + CommandmentsDownloadProgress.FormatSize(CompressedBytes.Value) + " (compressed ZIP)"
            : "Download size unavailable: " + UnavailableReason;
        /// <summary>Separately labelled source-file estimate; never implies a compression ratio or disk requirement.</summary>
        public string SourceSizeLabel => SourceFileBytes.HasValue
            ? "Approximate source file size: " + CommandmentsDownloadProgress.FormatSize(SourceFileBytes.Value) +
                " (uncompressed; " + SourceFileCount + " tracked files, including embedded archives)"
            : CompressedBytes.HasValue ? "" : "Source file size unavailable: " + SourceUnavailableReason;

        /// <summary>Creates one candidate-bound observation, rejecting zero and negative sizes as unknown.</summary>
        internal CommandmentsDownloadEstimate(string commit, string version, long? compressedBytes, string unavailableReason,
            long? sourceFileBytes = null, int? sourceFileCount = null, string sourceTree = null, string sourceUnavailableReason = null)
        {
            Commit = commit;
            Version = version;
            CompressedBytes = compressedBytes.GetValueOrDefault() > 0 ? compressedBytes : null;
            UnavailableReason = CompressedBytes.HasValue ? null : unavailableReason ?? "the server supplied no reliable length.";
            SourceFileBytes = sourceFileBytes >= 0 && sourceFileCount > 0 && sourceTree != null ? sourceFileBytes : null;
            SourceFileCount = SourceFileBytes.HasValue ? sourceFileCount : null;
            SourceTree = SourceFileBytes.HasValue ? sourceTree : null;
            SourceUnavailableReason = SourceFileBytes.HasValue ? null : sourceUnavailableReason ?? "complete source metadata was not obtained.";
            CheckedAtUtc = DateTimeOffset.UtcNow;
        }
    }
}
