// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEditor;
using Geurts.GameForge.God.Editor.Commandments;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Supported read-only Editor operation gate for optional owners. Does not start or wait for any work.</summary>
    public static class ForgeEditorOperations
    {
        /// <summary>Rechecks shared conflicts, the local documentation foundation and the actual owner lifecycle before a mutation.</summary>
        /// <param name="ownerPackageId">The installed package whose supported authoring action will change project content.</param>
        /// <returns>The actionable blocking reason, or null when the owner may perform its own fresh input checks.</returns>
        public static string MutationReason(string ownerPackageId)
        {
            string conflict = UnavailableReason;
            if (conflict != null) return conflict;
            var foundation = CommandmentsIntegration.InspectLocalFoundation();
            if (!foundation.Ready) return foundation.Reason;
            var god = BrickHost.Current?.Find(BrickHost.GodId);
            if (god == null || god.Status != BRICK_STATUS.RUNNING) return "Game Forge God is not observed running. Resolve its lifecycle status before authoring.";
            var owner = BrickHost.Current?.Find(ownerPackageId);
            return owner?.Status == BRICK_STATUS.RUNNING ? null : "The installed owner is not observed running: " + ownerPackageId + ". Enable it in God and resolve its reported lifecycle state.";
        }
        /// <summary>Current shared conflict, or null when an explicit owner operation may preflight.</summary>
        public static string UnavailableReason => EditorApplication.isPlayingOrWillChangePlaymode ? "Exit Play Mode before project authoring." :
            EditorApplication.isCompiling ? "Wait for Unity script compilation to finish." :
            EditorApplication.isUpdating ? "Wait for Unity asset imports to finish." :
            BuildPipeline.isBuildingPlayer ? "Wait for the current Unity player build to finish." :
            EditorUtility.scriptCompilationFailed ? "Resolve script compilation errors first." :
            PackageOperations.instance.Busy ? "Wait for God package operations to finish." :
            CommandmentsHost.LegacyOwnerPresent ? CommandmentsHost.TransitionMessage :
            CommandmentsIntegration.IsBusy ? "Wait for Commandments work to finish." :
            ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels")?.Busy == true ? "Wait for Angels project work to finish." :
            BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ? "Wait for Forge scene setup to finish." : null;
    }
}
