// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEditor;
using Geurts.GameForge.God.Editor.Commandments;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Supported read-only Editor operation gate for optional owners. Does not start or wait for any work.</summary>
    public static class ForgeEditorOperations
    {
        /// <summary>Current shared conflict, or null when an explicit owner operation may preflight.</summary>
        public static string UnavailableReason => EditorApplication.isPlayingOrWillChangePlaymode ? "Exit Play Mode before project authoring." :
            EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer ? "Wait for Unity compilation, imports and builds to finish." :
            EditorUtility.scriptCompilationFailed ? "Resolve script compilation errors first." :
            PackageOperations.instance.Busy ? "Wait for God package operations to finish." :
            CommandmentsHost.LegacyOwnerPresent ? CommandmentsHost.TransitionMessage :
            CommandmentsIntegration.IsBusy ? "Wait for Commandments work to finish." :
            ForgeSetupRegistry.FindOwner<IForgeProjectTools>("com.geurts.gameforge.angels")?.Busy == true ? "Wait for Angels project work to finish." :
            BuildForgeSetup.Busy || DeveloperConsoleSetup.Busy ? "Wait for Forge scene setup to finish." : null;
    }
}
