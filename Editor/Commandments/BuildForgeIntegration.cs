// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace Geurts.GameForge.God.Editor.Commandments
{
    // Internal transition spelling delegates to the same supported optional Angels owner.
    internal static class BuildForgeIntegration
    {
        public static bool IsBusy => CommandmentsSetupIntegration.IsBusy;
        public static byte[] LoadGitIgnore(string root) => CommandmentsSetupIntegration.LoadGitIgnore(root);
        public static byte[] LoadCodexGuide(string root) => CommandmentsSetupIntegration.LoadCodexGuide(root);
        public static bool IsGitIgnoreInstalled(string root) => CommandmentsSetupIntegration.IsGitIgnoreInstalled(root);
        public static bool IsCodexGuideInstalled(string root, string target) => CommandmentsSetupIntegration.IsCodexGuideInstalled(root, target);
        public static bool InstallGitIgnore(string root) => CommandmentsSetupIntegration.InstallGitIgnore(root);
        public static bool InstallCodexGuide(string root, string target) => CommandmentsSetupIntegration.InstallCodexGuide(root, target);
    }
}
