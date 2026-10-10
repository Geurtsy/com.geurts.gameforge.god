// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Shared containment and regular-path validation for explicitly selected Editor operations. Performs no writes.</summary>
    public static class ForgeProjectPaths
    {
        /// <summary>Resolves a safe relative path and rejects linked ancestors or ambiguous Windows names.</summary>
        /// <param name="root">Explicit ownership root used to contain this operation&apos;s filesystem access.</param>
        /// <param name="relative">Caller-supplied string input selecting the relative for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string SafePath(string root, string relative) => ForgeProjectLayout.SafePath(root, relative);
        /// <summary>Checks regular destination type without creating it. Missing destinations are permitted.</summary>
        /// <param name="root">Explicit ownership root used to contain this operation&apos;s filesystem access.</param>
        /// <param name="relative">Caller-supplied string input selecting the relative for this operation.</param>
        /// <param name="directory">Caller-supplied bool input selecting the directory for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string RequireRegularTarget(string root, string relative, bool directory)
        {
            string target = SafePath(root, relative);
            if (directory && File.Exists(target)) throw new IOException("A file blocks the selected directory: " + relative);
            if (!directory && Directory.Exists(target)) throw new IOException("A directory blocks the selected file: " + relative);
            return target;
        }
    }
}
