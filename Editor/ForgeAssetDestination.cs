// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Read-only destination checks for explicit first-party asset creation; never creates folders or changes identities.</summary>
    public static class ForgeAssetDestination
    {
        /// <summary>Checks the resolved asset/metadata paths and every existing ancestor, including casing, collisions and redirected ownership.</summary>
        /// <param name="assetPath">A forward-slash Unity path for a new asset below Assets.</param>
        /// <param name="allowNewFolders">Whether the owning action may explicitly create missing ordinary parent folders.</param>
        /// <returns>An actionable blocking reason, or null for a currently safe destination.</returns>
        public static string InspectNew(string assetPath, bool allowNewFolders)
            => InspectPath(assetPath, allowNewFolders, false);

        /// <summary>Checks an ordinary authored parent-folder chain before the caller explicitly creates missing folders.</summary>
        /// <param name="folderPath">The exact project-relative folder below Assets, or Assets itself.</param>
        /// <returns>A blocking ownership, spelling or occupancy reason, or null for a supported folder chain.</returns>
        public static string InspectFolder(string folderPath) => InspectPath(folderPath, true, true);

        /// <summary>Checks the requested destination&apos;s syntax, ownership and existing file or folder state.</summary>
        /// <param name="assetPath">The Unity asset path to inspect.</param>
        /// <param name="allowNewFolders">Whether missing destination folders are permitted.</param>
        /// <param name="folderOnly">Whether the target must be a folder.</param>
        /// <returns>A description of any problem, or null when the target is admissible.</returns>
        private static string InspectPath(string assetPath, bool allowNewFolders, bool folderOnly)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(assetPath) || !(assetPath.StartsWith("Assets/", StringComparison.Ordinal) || folderOnly && assetPath == "Assets") || assetPath.Contains("\\")) return "Choose a project-owned path below Assets using forward slashes.";
                string[] parts = assetPath.Split('/');
                if (parts.Any(part => string.IsNullOrWhiteSpace(part) || part == "." || part == ".." || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal) || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) return "Use ordinary nonempty path segments without traversal or invalid Windows names.";
                if (parts.Any(part => Regex.IsMatch(part, @"^(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase))) return "Choose ordinary asset/folder names instead of reserved Windows device names.";
                string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string full = Path.GetFullPath(Path.Combine(project, assetPath));
                if (!full.StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !(folderOnly && full == Path.GetFullPath(Application.dataPath))) return "The resolved asset destination is outside Assets.";
                if ((full + ".meta").Length >= 260) return "The resolved asset or metadata path reaches the Windows 260-character limit.";
                for (var ancestor = new DirectoryInfo(project); ancestor != null; ancestor = ancestor.Parent)
                    if (ancestor.Exists && (ancestor.Attributes & FileAttributes.ReparsePoint) != 0) return "The project ownership chain contains a symbolic link or junction: " + ancestor.FullName;
                string current = project;
                for (int index = 0; index < parts.Length; index++)
                {
                    string segment = parts[index];
                    if (Directory.Exists(current))
                    {
                        string existing = Directory.EnumerateFileSystemEntries(current).FirstOrDefault(entry => string.Equals(Path.GetFileName(entry), segment, StringComparison.OrdinalIgnoreCase));
                        if (existing != null && Path.GetFileName(existing) != segment) return "Existing path casing differs: " + existing;
                    }
                    current = Path.Combine(current, segment);
                    bool exists = File.Exists(current) || Directory.Exists(current);
                    if (exists && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return "The destination chain contains a symbolic link or junction: " + current;
                    if (index == parts.Length - 1 && !folderOnly)
                    {
                        if (exists || File.Exists(current + ".meta") || Directory.Exists(current + ".meta") || AssetDatabase.LoadMainAssetAtPath(assetPath)) return "The asset destination or its metadata is occupied: " + assetPath;
                    }
                    else
                    {
                        if (File.Exists(current)) return "An expected parent folder is occupied by a file: " + current;
                        if (Directory.Exists(current) && !AssetDatabase.IsValidFolder(string.Join("/", parts.Take(index + 1)))) return "An existing parent folder has no verified Unity folder identity: " + current;
                        if (!Directory.Exists(current) && (!allowNewFolders || File.Exists(current + ".meta") || Directory.Exists(current + ".meta"))) return "A parent folder is missing or has orphaned metadata: " + current;
                    }
                }
                return null;
            }
            catch (Exception error) { return "The asset destination could not be verified: " + error.Message; }
        }
    }
}
