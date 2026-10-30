// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Globalization;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Shared wording for the God card, standalone/embedded view and existing update confirmation.</summary>
    internal static class DocumentationSourcePresentation
    {
        /// <summary>Distinguishes declared local content, comparison history and observed remote identity.</summary>
        internal static string Identity(CommandmentsSourceInformation source)
        {
            return "Documentation source: " + source.RepositoryUrl + " (" + source.Branch + ")\n" +
                "Local snapshot: " + source.LocalDirectory + "\n" +
                "Local declared version: " + source.LocalVersion + "\n" +
                "Local version observed: " + (source.LocalObservedAtUtc?.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture) ?? "Not read") + "\n" +
                "Last successful Update commit: " + (source.LastSuccessfulUpdateCommit ?? "Not recorded") + "\n" +
                Candidate(source) + "\nLocal files are not verified against the recorded commit; source freshness requires a new explicit Check.";
        }

        /// <summary>Formats candidate identity and observation time without claiming live source freshness.</summary>
        internal static string Candidate(CommandmentsSourceInformation source)
        {
            return "Observed candidate: " + source.AvailableVersion +
                (string.IsNullOrEmpty(source.AvailableCommit) ? "" : " · " + source.AvailableCommit) +
                (source.ObservedAtUtc.HasValue ? "\nObserved: " + source.ObservedAtUtc.Value.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture) : "") +
                "\nPublication: Unknown (matching release evidence has not been checked).";
        }

        /// <summary>Shows a candidate-bound estimate or an actionable unknown state, never installed disk size.</summary>
        internal static string Estimate(CommandmentsDownloadEstimate estimate)
        {
            return (estimate?.SizeLabel ?? "Download size not checked. Choose Check before Update to request an estimate.") +
                (estimate == null ? "" : (estimate.SourceSizeLabel == "" ? "" : "\n" + estimate.SourceSizeLabel) +
                    "\nFor candidate " + estimate.Version + " · " + estimate.Commit) +
                "\nInstalled/extracted disk size: Unknown (not estimated). Temporary space required: Unknown." +
                "\nSource file size is not download size or installed disk allocation. Update resolves main again; its target and size may differ.";
        }
    }
}
