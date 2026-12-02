#if !GEURTS_LEGACY_COMPANION
// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using QFSW.QC;
using UnityEngine.Scripting;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Read-only editor status exposed through the required Quantum Console integration.</summary>
    internal static class DocumentationConsoleCommands
    {
        /// <summary>Reports current documentation and God package activity through the Editor console commands.</summary>
        /// <returns>The multiline status report.</returns>
        [Command("GeurtsGameForge.Commandments.Status", "Shows current documentation and package update status in the Unity Editor."), Preserve]
        [Command("GeurtsGameForge.Documentation.Status", "Compatibility alias for GeurtsGameForge.Commandments.Status.")]
        internal static string ReadStatus()
        {
            return DocumentationPackageConstants.DisplayName + "\nCommandments: " + DocumentationUpdaterController.StatusMessage +
                   "\nPackage: " + (PackageOperations.instance.Busy ? "God package operation active" : "Managed by Game Forge God");
        }
    }
}

#endif
