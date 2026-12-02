// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God.Editor.Commandments;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Immutable observations about Commandments content, separate from God/package versions and local integrity.</summary>
    /// <remarks>The local manifest and last successful Update record are independent observations.
    /// Neither proves that mutable local content matches a commit or that the remote source is still current.</remarks>
    internal sealed class CommandmentsSourceInformation
    {
        /// <summary>The official content repository used by this service, not inferred local Git provenance.</summary>
        internal string RepositoryUrl => DocumentationPackageConstants.RepositoryUrl;
        /// <summary>The source branch resolved only by an explicit remote action.</summary>
        internal string Branch => DocumentationPackageConstants.RepositoryBranch;
        /// <summary>Last separately read local manifest version, or an explicit unknown/missing state.</summary>
        internal string LocalVersion { get; }
        /// <summary>Time of the last separate local version observation; null until observed.</summary>
        internal DateTimeOffset? LocalObservedAtUtc { get; }
        /// <summary>Comparison-only record of the last fully successful Update; not a commit attestation for local files.</summary>
        internal string LastSuccessfulUpdateCommit { get; }
        /// <summary>Version declared by the last observed candidate, independent of the local manifest.</summary>
        internal string AvailableVersion { get; }
        /// <summary>Exact commit of the last observed candidate, or null until a successful remote observation.</summary>
        internal string AvailableCommit { get; }
        /// <summary>Time of the candidate observation; it does not certify continuing remote freshness.</summary>
        internal DateTimeOffset? ObservedAtUtc { get; }

        /// <summary>Captures already observed state without reading content, preferences or the network.</summary>
        internal CommandmentsSourceInformation(UpdateStatus status)
        {
            LocalVersion = status.LocalObservedVersion;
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
    internal sealed class CommandmentsDownloadEstimate
    {
        /// <summary>The exact candidate commit queried.</summary>
        internal string Commit { get; }
        /// <summary>Manifest version observed at that commit, or Unavailable when optional version metadata failed.</summary>
        internal string Version { get; }
        /// <summary>Positive server-reported compressed ZIP length, otherwise null.</summary>
        internal long? CompressedBytes { get; }
        /// <summary>Time of the metadata observation, retained only in memory.</summary>
        internal DateTimeOffset CheckedAtUtc { get; }
        /// <summary>Visible reason why no reliable estimate is available; null for a known length.</summary>
        internal string UnavailableReason { get; }
        /// <summary>Approximate uncompressed source-file bytes from a complete verified-scope tree, otherwise null.
        /// Includes embedded archive files as stored. Not transfer bytes, installed allocation or temporary-space requirements.</summary>
        internal long? SourceFileBytes { get; }
        /// <summary>Number of regular source files included in SourceFileBytes, otherwise null.</summary>
        internal int? SourceFileCount { get; }
        /// <summary>Verified root tree identity associated with Commit, otherwise null.</summary>
        internal string SourceTree { get; }
        /// <summary>Reason why a fallback source-file estimate is unavailable, otherwise null.</summary>
        internal string SourceUnavailableReason { get; }
        /// <summary>Concise, explicitly estimated or unavailable text for a wrapped UI label.</summary>
        internal string SizeLabel => CompressedBytes.HasValue
            ? "Estimated download: " + CommandmentsDownloadProgress.FormatSize(CompressedBytes.Value) + " (compressed ZIP)"
            : "Download size unavailable: " + UnavailableReason;
        /// <summary>Separately labelled source-file estimate; never implies a compression ratio or disk requirement.</summary>
        internal string SourceSizeLabel => SourceFileBytes.HasValue
            ? "Approximate uncompressed source file size: " + CommandmentsDownloadProgress.FormatSize(SourceFileBytes.Value) +
                " (" + SourceFileCount + " tracked files, including embedded archives)"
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
