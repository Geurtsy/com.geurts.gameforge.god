// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.IO;
using Geurts.GameForge.Documentation;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Verifies setup files against the installed documentation, without storing completion flags.</summary>
    internal static class BuildForgeFiles
    {
        internal static bool GitIgnoreComplete(string root, out string detail)
        {
            bool matches = BuildForgeIntegration.IsGitIgnoreInstalled(root);
            string target = ForgeProjectLayout.SafePath(root, ".gitignore");
            if (Directory.Exists(target)) throw new IOException("A folder occupies .gitignore. Move it before installing the file.");
            if (!File.Exists(target)) { detail = "Install the approved Unity ignore rules at the project root."; return false; }
            detail = matches ? "The approved .gitignore is installed." :
                "Your existing .gitignore differs from the template and will be preserved. Review it manually; this step remains incomplete.";
            return matches;
        }

        internal static string InstallGitIgnore(string root)
        {
            if (BuildForgeIntegration.InstallGitIgnore(root)) return "Installed and verified .gitignore.";
            if (!File.Exists(ForgeProjectLayout.SafePath(root, ".gitignore"))) return ".gitignore installation cancelled.";
            GitIgnoreComplete(root, out string detail);
            return detail;
        }

        internal static bool CodexGuideComplete(string root, string target, out string detail)
        {
            bool complete = BuildForgeIntegration.IsCodexGuideInstalled(root, target);
            detail = complete ? "Installed and verified: " + target : "Choose the folder where Codex should find AGENTS.md. Current target: " + target;
            return complete;
        }
    }
}
