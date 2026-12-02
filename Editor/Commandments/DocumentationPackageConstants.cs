// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Collections.Generic;
using System.IO;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Defines the official source, fixed path mappings, limits and consent message for the content service.</summary>
    internal static class DocumentationPackageConstants
    {
        internal const string PackageName = "com.geurts.gameforge.god";
        internal const string LegacyPreferenceIdentity = "com.geurts.gameforge.documentation";
        internal const string DisplayName = "Geurts Game Forge Commandments";
        internal const string RepositoryUrl = "https://github.com/Geurtsy/GeurtsGameForge_Commandments.git";
        internal const string RepositoryBranch = "main";
        internal const string HeadCommitAdvertisementUrl = RepositoryUrl + "/info/refs?service=git-upload-pack";
        internal const string ArchiveUrlFormat = "https://codeload.github.com/Geurtsy/GeurtsGameForge_Commandments/zip/{0}";
        internal const string ContractRelativePath = "GeurtsTechniques/GeurtsCommandmentsCompanionContract.json";
        internal const string ManagedDocumentationDirectory = "GeurtsGameForgeCommandments";
        internal const string ExpectedSchemaVersion = "3.0.0";
        internal const string RootGuideSchemaVersion = "4.0.0";
        internal static readonly ManagedAiRoute RootGuideRoute = new ManagedAiRoute(
            "GeurtsTechniques/GeurtsAgentTechnique.md", "AGENTS.md");
        internal const string UpdateActionLabel = "Update Geurts Game Forge Commandments";
        internal const int MetadataLimitBytes = 128 * 1024;
        internal const long ArchiveLimitBytes = 64L * 1024L * 1024L;
        internal const long ExtractedLimitBytes = 128L * 1024L * 1024L;

        internal static readonly IReadOnlyList<ManagedAiRoute> ExpectedManagedAiRoutes =
            Array.AsReadOnly(new[]
            {
                new ManagedAiRoute(
                    "Tools/AIAgentInstructionTemplates/copilot-instructions.md",
                    ".github/copilot-instructions.md"),
                new ManagedAiRoute(
                    "Tools/AIAgentInstructionTemplates/instructions/geurts-unity.instructions.md",
                    ".github/instructions/geurts-unity.instructions.md"),
                new ManagedAiRoute(
                    "Tools/AIAgentInstructionTemplates/instructions/geurts-game-design.instructions.md",
                    ".github/instructions/geurts-game-design.instructions.md")
            });

        internal static readonly IReadOnlyList<string> RequiredRoutingEntries =
            Array.AsReadOnly(new[]
            {
                "AI_READ_FIRST.md",
                "GeurtsTechniques/GeurtsAgentTechnique.md",
                "GeurtsTechniqueManifest.md"
            });

        /// <summary>Resolves the owning Unity project from its Assets directory.</summary>
        /// <param name="assetsPath">The Unity-provided absolute Assets path.</param>
        /// <returns>The normalized parent project root.</returns>
        internal static string GetProjectRootFromAssetsPath(string assetsPath)
        {
            if (string.IsNullOrWhiteSpace(assetsPath))
            {
                throw new ArgumentException("The Unity Assets path is unavailable.", nameof(assetsPath));
            }

            DirectoryInfo parent = Directory.GetParent(Path.GetFullPath(assetsPath));
            if (parent == null)
            {
                throw new InvalidOperationException("The Unity project root could not be resolved.");
            }

            return parent.FullName;
        }

        /// <summary>Explains the managed replacement paths and portable root preservation boundary.</summary>
        /// <returns>The single update confirmation body.</returns>
        internal static string BuildConfirmationMessage()
        {
            return
                "This update will directly replace the managed documentation folder and these system-managed project AI instruction files:\n\n" +
                "- GeurtsGameForgeCommandments/\n" +
                "- .github/copilot-instructions.md\n" +
                "- .github/instructions/geurts-unity.instructions.md\n" +
                "- .github/instructions/geurts-game-design.instructions.md\n\n" +
                "Existing content at those paths will be overwritten and lost. There is no backup or rollback. " +
                "The project-root AGENTS.md will also receive a portable managed route to " +
                "./GeurtsGameForgeCommandments/AGENTS.md when the candidate uses the root-routing contract. " +
                "Existing instructions outside that managed block are preserved; conflicting or unsupported guides block the update before replacement. " +
                "Docs/GameDesign/ and every unlisted project path will not be accessed or changed.";
        }
    }
}
