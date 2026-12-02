// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Globalization;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Formats already observed documentation evidence without reading content or making requests.</summary>
    internal static class DocumentationSourcePresentation
    {
        /// <summary>Shows the local manifest separately from candidate and comparison information.</summary>
        internal static string Identity(CommandmentsSourceInformation source) =>
            "Local snapshot version · " + source.LocalVersion + FormatTime(source.LocalObservedAtUtc) + "\n" +
            "Last successful Update commit · " + (source.LastSuccessfulUpdateCommit ?? "Unknown") + "\n" + Candidate(source);

        /// <summary>Reports the authoritative source and candidate, with the time and limits of the observation.</summary>
        internal static string Candidate(CommandmentsSourceInformation source) =>
            "Source · " + source.RepositoryUrl + " (" + source.Branch + ")\n" +
            "Candidate · " + source.AvailableVersion + (source.AvailableCommit == null ? "" : " · " + source.AvailableCommit) +
            FormatTime(source.ObservedAtUtc) + "\nPublication · Unknown";

        /// <summary>Shows candidate-bound metadata before the measured transfer has begun.</summary>
        internal static string Estimate(CommandmentsDownloadEstimate estimate)
        {
            string transfer = estimate?.SizeLabel ?? "Download size unavailable. Check for updates to request an estimate.";
            return transfer + (estimate == null ? "" : FormatTime(estimate.CheckedAtUtc) +
                (estimate.SourceFileBytes.HasValue ? "\n" + estimate.SourceSizeLabel : "")) +
                "\nInstalled/extracted disk size · Unknown";
        }

        /// <summary>Formats the observation in UTC without implying that it remains current.</summary>
        private static string FormatTime(DateTimeOffset? time) => time.HasValue ? " · observed " +
            time.Value.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture) : "";
    }
}
