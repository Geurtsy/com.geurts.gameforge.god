// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Shared containment and regular-path validation for explicitly selected Editor operations. Performs no writes.</summary>
    public static class ForgeProjectPaths
    {
        /// <summary>Resolves a safe relative path and rejects linked ancestors or ambiguous Windows names.</summary>
        public static string SafePath(string root, string relative) => ForgeProjectLayout.SafePath(root, relative);
        /// <summary>Checks regular destination type without creating it. Missing destinations are permitted.</summary>
        public static string RequireRegularTarget(string root, string relative, bool directory)
        {
            string target = SafePath(root, relative);
            if (directory && File.Exists(target)) throw new IOException("A file blocks the selected directory: " + relative);
            if (!directory && Directory.Exists(target)) throw new IOException("A directory blocks the selected file: " + relative);
            return target;
        }
    }
}
