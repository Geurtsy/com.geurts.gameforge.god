// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace Geurts.GameForge.God.Editor.Commandments
{
    // Internal transition spelling delegates to the same supported optional Angels owner.
    /// <summary>Bridges Build Forge callers to the God-owned Commandments setup actions.</summary>
    internal static class BuildForgeIntegration
    {
        public static bool IsBusy => CommandmentsSetupIntegration.IsBusy;
        /// <summary>Loads the approved Git ignore template for the selected project.</summary>
        /// <param name="root">The Unity project root.</param>
        /// <returns>The template bytes supplied by the Commandments setup owner.</returns>
        public static byte[] LoadGitIgnore(string root) => CommandmentsSetupIntegration.LoadGitIgnore(root);
        /// <summary>Loads the installed Commandments Codex guide template.</summary>
        /// <param name="root">The Unity project root.</param>
        /// <returns>The template bytes supplied by the Commandments setup owner.</returns>
        public static byte[] LoadCodexGuide(string root) => CommandmentsSetupIntegration.LoadCodexGuide(root);
        /// <summary>Checks whether the expected Git ignore is already installed.</summary>
        /// <param name="root">The Unity project root.</param>
        /// <returns>Whether the approved Git ignore is installed.</returns>
        public static bool IsGitIgnoreInstalled(string root) => CommandmentsSetupIntegration.IsGitIgnoreInstalled(root);
        /// <summary>Checks the destination against the approved Codex guide.</summary>
        /// <param name="root">The Unity project root.</param>
        /// <param name="target">The guide destination to inspect.</param>
        /// <returns>Whether the destination contains the approved guide.</returns>
        public static bool IsCodexGuideInstalled(string root, string target) => CommandmentsSetupIntegration.IsCodexGuideInstalled(root, target);
        /// <summary>Installs the approved Git ignore through the Commandments setup owner.</summary>
        /// <param name="root">The Unity project root.</param>
        /// <returns>Whether the installer reports success.</returns>
        public static bool InstallGitIgnore(string root) => CommandmentsSetupIntegration.InstallGitIgnore(root);
        /// <summary>Installs the approved Codex guide at the selected location.</summary>
        /// <param name="root">The Unity project root.</param>
        /// <param name="target">The chosen guide destination.</param>
        /// <returns>Whether the installer reports success.</returns>
        public static bool InstallCodexGuide(string root, string target) => CommandmentsSetupIntegration.InstallCodexGuide(root, target);
    }
}
